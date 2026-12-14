using System.Numerics;
using Baseball.Models;
using Baseball.Services;
using Baseball.WinForms.Data;

namespace Baseball.WinForms.Game;

public enum MatchPhase { Ready, PitchAim, WindUp, Flight, BallInPlay, Outcome, HalfChange, Finished, Review }

// 挑戰的三個階段：Offer 等玩家決定要不要挑戰；Reviewing 重播審視中；Verdict 宣布結果。
public enum ReviewStage { Offer, Reviewing, Verdict }

// 跑者在一次事件中的移動；FromBase -1 為本壘（打者），ToBase 3 為回本壘得分。
public sealed record RunnerMove(Player Runner, int FromBase, int ToBase);

public sealed record PlayOutcome(
    PlayEvent Play, string Headline, string? Timing, bool Swung, int Runs,
    IReadOnlyList<RunnerMove> Moves, double DurationMs, int Seed,
    Player Batter, BattingLine BatterLine, bool WasTop, double? SwingElapsedAtOutcome);

// 難度：調整玩家打擊的容錯、對手打擊的強度，以及守備時電腦幫多少忙。
// TimingWindowMs 揮棒時機容許誤差；HitBonus 玩家安打機率加成；PitchSlow 對手投球的飛行時間倍率；
// OpponentTiming 對手揮棒時機的失準倍率；OpponentHit 對手安打機率加減；
// FieldingAssist 0 全手動、1 自動跑位與接球、2 連傳球也自動。
public sealed record Difficulty(string Name, double TimingWindowMs, double HitBonus, double PitchSlow,
    double OpponentTiming, double OpponentHit, int FieldingAssist)
{
    public static readonly Difficulty Easy = new("簡單", 250, 0.14, 1.30, 1.25, -0.04, 2);
    public static readonly Difficulty Normal = new("普通", 215, 0.07, 1.15, 1.05, 0.0, 1);
    public static readonly Difficulty Hard = new("困難", PitchSimulator.MaxTimingErrorMs, 0, 1, 1, 0, 0);
    public static readonly Difficulty[] All = [Easy, Normal, Hard];
}

// 依攻守方交替處理選球、投打與場內守備。比賽規則交由 GameEngine 套用。
public sealed class MatchController
{
    // 一球大約五秒：準備 1.9 秒、投球動作 0.85 秒、球飛行約 0.6 秒、結果停留 1.65 秒。
    private const double ReadyMs = 1900;
    internal const double WindUpMs = 850;
    private const double HalfChangeMs = 1900;
    internal const double ContactMomentMs = 75;
    internal const double ContactHoldMs = 360;
    private const double ReleaseMotionMs = 130;
    private const double ReleaseGraceMs = 340;

    private readonly PitchSimulator simulator;
    private double phaseStart;
    private bool takeCommitted;
    private bool halfChangePending;
    private int outcomeCounter;
    private double? releasePressedAt;
    private double releaseError;
    private Vector2 movement;
    private bool contactSwung;
    private string? contactTiming;

    public GameEngine Engine { get; }
    // 未指定時用困難，也就是沒有任何輔助的原始規則。
    public Difficulty Level { get; init; } = Difficulty.Hard;
    public bool PowerSwing { get; private set; }
    public GameMode Mode { get; }
    public TeamInfo AwayInfo { get; }
    public TeamInfo HomeInfo { get; }
    public bool PlayerIsAway { get; }
    public TeamInfo PlayerTeam => PlayerIsAway ? AwayInfo : HomeInfo;
    public bool VisualTop => Phase == MatchPhase.Outcome ? LastOutcome!.WasTop : Engine.IsTop;
    public bool PlayerPitching => Mode == GameMode.Interactive && VisualTop != PlayerIsAway;
    public bool BatterBatsLeft => CpblLeague.BatsLeft(
        Phase == MatchPhase.Outcome ? LastOutcome!.Batter : Engine.CurrentBatter, VisualPitcher);
    public PitcherInfo VisualPitcher => VisualTop ? HomePitcher : AwayPitcher;

    // 目前投手會投的球種與直球均速（真實資料見 Data/PitchArsenals.cs）。
    public Arsenal CurrentArsenal => PitchArsenals.Of(CurrentPitcher);
    public IReadOnlyList<PitchKind> Arsenal => CurrentArsenal.Kinds;
    private int FatigueKph => (int)Math.Round(Fatigue * 5);
    private PitchKind selectedPitch;
    // 換了投手而原本選的球種他不會投時，回到他的主要球種。
    public PitchKind SelectedPitch => Arsenal.Contains(selectedPitch) ? selectedPitch : Arsenal[0];
    public Vector2 Aim { get; private set; } = new(0, 0.05f);
    public bool ReleaseCommitted => releasePressedAt.HasValue;
    public double ReleaseError => releaseError;
    internal double? ContactSwingAge { get; private set; }
    internal FieldingPlay? LivePlay { get; private set; }
    public float WindupMotion
    {
        get
        {
            if (!PlayerPitching) return (float)Math.Clamp(PhaseElapsed / WindUpMs, 0, 1);
            if (releasePressedAt is not double pressed)
                return (float)Math.Min(0.88, 0.88 * PhaseElapsed / WindUpMs);
            double from = Math.Min(0.88, 0.88 * pressed / WindUpMs);
            return (float)(from + (1 - from) * Math.Clamp((PhaseElapsed - pressed) / ReleaseMotionMs, 0, 1));
        }
    }
    public PitcherInfo AwayPitcher { get; private set; }
    public PitcherInfo HomePitcher { get; private set; }

    // 板凳與牛棚：還沒上場、可以換上來的人。
    public IReadOnlyList<Player> AwayBench { get; init; } = [];
    public IReadOnlyList<Player> HomeBench { get; init; } = [];
    public IReadOnlyList<PitcherInfo> AwayBullpen { get; init; } = [];
    public IReadOnlyList<PitcherInfo> HomeBullpen { get; init; } = [];
    private readonly HashSet<Guid> usedBatters = [];
    private readonly HashSet<int>[] usedPitchers = [[], []];
    private readonly int[] pitches = new int[2];        // [0] 客隊投手、[1] 主隊投手已投的球數
    private readonly int[] runsAllowed = new int[2];

    // 目前投手的球數與疲勞程度（0 到 1）。球數超過體力負荷後，球威與控球逐漸下滑。
    public int PitchCount => pitches[Engine.IsTop ? 1 : 0];
    public double Fatigue => Math.Clamp((PitchCount - CurrentPitcher.Stamina * 1.1) / 35.0, 0, 1);
    private int PitcherSkill => (int)Math.Round(CurrentPitcher.Skill - Fatigue * 25);
    private int PitcherControl => (int)Math.Round(CurrentPitcher.Control * (1 - Fatigue * 0.3));

    // ── 裁判與挑戰 ──
    // 主審在好球帶邊緣、壘審在差一點的攻防上會看錯。每隊每場有兩次挑戰，挑戰成功不扣次數：
    // 好壞球用 ABS（電子好球帶）立刻判定，壘上的出局與安全用電視輔助判決。
    // 測試用：調整壘審看錯的機率，以及多接近才算差一點。
    public double? UmpireMissRate { get; set; }
    public float? CloseWindow { get; set; }
    // 裁判看錯的頻率倍率：1 是一般，小於 1 比較準，大於 1 比較常誤判。
    public double UmpireErrorScale { get; set; } = 1;
    public const int ChallengesPerGame = 2;
    private readonly int[] challenges = [ChallengesPerGame, ChallengesPerGame];
    private Action? applyCalled, applyTruth;
    private bool reviewMissed, reviewAway;
    public int ChallengesLeft(bool away) => challenges[away ? 0 : 1];
    public ReviewStage Stage { get; private set; }
    public bool ReviewIsPitch { get; private set; }
    public bool ReviewByPlayer { get; private set; }
    public int ReviewBag { get; private set; }
    public string ReviewCall { get; private set; } = "";
    public string ReviewVerdict { get; private set; } = "";
    public bool? Overturned { get; private set; }
    public int MissedCalls { get; private set; }
    public int Overturns { get; private set; }
    // 裁判喊出判決的當下觸發：strike、strike3、ball、ball4、out、safe。
    public event EventHandler<string>? Called;
    private int heardCall;
    private bool heardCatch;
    private const double PitchOfferMs = 2800, BaseOfferMs = 8000, PitchReviewMs = 2600, BaseReviewMs = 4600, VerdictMs = 1900;

    // 玩家按下挑戰。
    public void Challenge()
    {
        if (IsPaused || Phase != MatchPhase.Review || Stage != ReviewStage.Offer) return;
        StartReviewing($"{PlayerTeam.Name} 提出挑戰");
    }

    private void StartReviewing(string message)
    {
        Stage = ReviewStage.Reviewing;
        phaseStart = Clock;
        LastMessage = message;
        Logged?.Invoke(this, $"{Engine.Inning}局{(Engine.IsTop ? "上" : "下")} {message}（{(ReviewIsPitch ? "ABS 好球帶" : "電視輔助判決")}，{ReviewCall}）");
    }

    // 一個可以挑戰的判決：吃虧的一方是玩家就停下來等他決定，是電腦就由電腦自己判斷要不要挑戰。
    private bool OfferReview(bool isPitch, bool hurtAway, bool missed, int bag, string call, string truthText, Action called, Action truth)
    {
        if (Mode != GameMode.Interactive || challenges[hurtAway ? 0 : 1] <= 0) return false;
        bool player = hurtAway == PlayerIsAway;
        if (!player && !simulator.Chance(missed ? 0.65 : 0.05)) return false;
        (ReviewIsPitch, ReviewByPlayer, ReviewBag, ReviewCall, reviewMissed, reviewAway) = (isPitch, player, bag, call, missed, hurtAway);
        ReviewVerdict = missed ? $"改判：{truthText}" : "維持原判";
        Overturned = null;
        (applyCalled, applyTruth) = (called, truth);
        Stage = ReviewStage.Offer;
        Enter(MatchPhase.Review);
        if (!player) StartReviewing($"{(hurtAway ? AwayInfo : HomeInfo).Name} 提出挑戰");
        return true;
    }

    private void AdvanceReview()
    {
        switch (Stage)
        {
            case ReviewStage.Offer:
                if (PhaseElapsed >= (ReviewIsPitch ? PitchOfferMs : BaseOfferMs)) ConcludeReview(false);
                break;
            case ReviewStage.Reviewing:
                if (PhaseElapsed < (ReviewIsPitch ? PitchReviewMs : BaseReviewMs)) break;
                Stage = ReviewStage.Verdict;
                phaseStart = Clock;
                Overturned = reviewMissed;
                if (reviewMissed) Overturns++; else challenges[reviewAway ? 0 : 1]--;
                LastMessage = reviewMissed ? $"挑戰成功，{ReviewVerdict}" : "挑戰失敗，維持原判";
                Logged?.Invoke(this, $"　{LastMessage}（{(reviewAway ? AwayInfo : HomeInfo).Name} 剩 {challenges[reviewAway ? 0 : 1]} 次挑戰）");
                break;
            case ReviewStage.Verdict:
                if (PhaseElapsed >= VerdictMs) ConcludeReview(reviewMissed);
                break;
        }
    }

    private void ConcludeReview(bool overturn)
    {
        var apply = overturn ? applyTruth : applyCalled;
        applyCalled = applyTruth = null;
        apply!();
    }

    // 主審對沒揮棒的球的判決。越貼近好球帶邊緣越容易看錯。
    private PlayEvent CallPitch(Pitch pitch, PlayEvent truth, out bool close)
    {
        // 球皮離好球帶邊界 3.5 公分以內（不論擦到或沒擦到）就是容易看錯的球。
        double edge = Math.Abs(pitch.ZoneGap);
        close = edge < 0.035;
        if (!close || !simulator.Chance(Math.Min(0.9, (0.06 + 0.3 * (1 - edge / 0.035)) * UmpireErrorScale))) return truth;
        MissedCalls++;
        return truth == PlayEvent.Strike ? PlayEvent.Ball : PlayEvent.Strike;
    }

    private void Announce(PlayEvent play, bool swung)
    {
        if (play == PlayEvent.Strike && Engine.Strikes == 2) Called?.Invoke(this, "strike3");
        else if (play == PlayEvent.Strike && !swung) Called?.Invoke(this, "strike");
        else if (play == PlayEvent.Ball) Called?.Invoke(this, Engine.Balls == 3 ? "ball4" : "ball");
    }

    // 這一球打者擺出觸擊。
    public bool BuntAttempt { get; private set; }
    // 盜壘：StealOrdered 是玩家下的指令，投手一出手跑者就起跑；StealFrom 是正在跑的人原本所在的壘。
    public bool StealOrdered { get; private set; }
    public int StealFrom { get; private set; }
    public bool? StealSafe { get; private set; }
    private double stealStarted = -1;
    public double StealElapsedMs => StealFrom == 0 ? 0 : Clock - stealStarted;
    public double StealProgress => StealFrom == 0 ? 0 : Math.Clamp(StealElapsedMs / 3300.0, 0, 1);

    // 各跑者的腳程倍率（0 打者，1～3 壘上跑者），由腳程能力換算。
    private float[] Paces()
    {
        var paces = new float[4];
        for (int i = 0; i < 4; i++)
        {
            var who = i == 0 ? Engine.CurrentBatter : Engine.Bases[i - 1];
            paces[i] = who is null ? 1 : 0.92f + CpblLeague.RatingOf(who).Speed / 100f * 0.16f;
        }
        return paces;
    }
    private int StealCandidate => Engine.CanSteal(2) ? 2 : Engine.CanSteal(1) ? 1 : 0;

    // 換人只能在兩球之間，而且是打席剛開始的時候。
    public bool CanSubstitute => Phase is MatchPhase.Ready or MatchPhase.PitchAim && Engine.Balls == 0 && Engine.Strikes == 0;
    public IEnumerable<Player> AvailableBench(bool away) =>
        (away ? AwayBench : HomeBench).Where(p => !usedBatters.Contains(p.Id));
    public IEnumerable<PitcherInfo> AvailableBullpen(bool away) =>
        (away ? AwayBullpen : HomeBullpen).Where(p => !usedPitchers[away ? 0 : 1].Contains(p.Number)
            && p.Number != (away ? AwayPitcher : HomePitcher).Number);

    public bool PinchHit(Player replacement)
    {
        if (!CanSubstitute || usedBatters.Contains(replacement.Id)) return false;
        string entry = Engine.PinchHit(replacement);
        usedBatters.Add(replacement.Id);
        LastMessage = $"{replacement.Name} 代打上場";
        Logged?.Invoke(this, entry);
        return true;
    }

    // 守備方換投手。換下來的人不能再上場。
    public bool ChangePitcher(PitcherInfo next)
    {
        if (!CanSubstitute) return false;
        int side = Engine.IsTop ? 1 : 0;
        if (usedPitchers[side].Contains(next.Number) || next.Number == CurrentPitcher.Number) return false;
        usedPitchers[side].Add(CurrentPitcher.Number);
        string from = CurrentPitcher.Name;
        if (side == 1) HomePitcher = next; else AwayPitcher = next;
        pitchLog.Change(side == 1, next.Name);
        pitches[side] = 0; runsAllowed[side] = 0;
        LastMessage = $"{next.Name} 接替 {from} 投球";
        Logged?.Invoke(this, $"{Engine.Inning}局{(Engine.IsTop ? "上" : "下")} {FieldingInfo.Name}：{LastMessage}");
        return true;
    }

    // 玩家下盜壘指令（再按一次取消）。只有進攻時、壘上有人可盜才有作用。
    public void OrderSteal()
    {
        if (PlayerPitching || Mode != GameMode.Interactive || StealCandidate == 0) return;
        if (Phase is MatchPhase.Ready or MatchPhase.WindUp) StealOrdered = !StealOrdered;
    }

    // 玩家擺出觸擊：球飛行中按下，取代揮棒。
    public void Bunt()
    {
        if (IsPaused || PlayerPitching || Mode != GameMode.Interactive || Phase != MatchPhase.Flight) return;
        if (SwingStartedAt is not null || takeCommitted) return;
        SwingStartedAt = PhaseElapsed;
        BuntAttempt = true;
    }

    // 電腦調度：投手累了或失分太多就換人；最後一局小幅領先時派終結者。
    private void ManageBullpen()
    {
        bool computerFields = Mode == GameMode.Interactive && Engine.IsTop == PlayerIsAway;
        if (!computerFields || Engine.Balls != 0 || Engine.Strikes != 0) return;
        int side = Engine.IsTop ? 1 : 0;
        var pen = AvailableBullpen(side == 0).Where(p => !p.IsStarter).ToList();
        if (pen.Count == 0) return;
        int lead = side == 1 ? Engine.HomeScore - Engine.AwayScore : Engine.AwayScore - Engine.HomeScore;
        bool saveSituation = Engine.Inning >= Engine.ScheduledInnings && lead is >= 1 and <= 3
            && CurrentPitcher.Role != "終結" && pen.Any(p => p.Role == "終結") && Engine.ScheduledInnings >= 5;
        bool tired = Fatigue > 0.4 || runsAllowed[side] >= 4 && PitchCount >= 20;
        if (!saveSituation && !tired) return;
        var next = saveSituation ? pen.First(p => p.Role == "終結")
            : pen.Where(p => p.Role != "終結").DefaultIfEmpty(pen[0]).MaxBy(p => p.Skill)!;
        Phase = MatchPhase.Ready;   // 換投發生在打席開始前
        ChangePitcher(next);
    }

    public MatchPhase Phase { get; private set; } = MatchPhase.Ready;
    public bool IsPaused { get; set; }
    public double Clock { get; private set; }
    public double PhaseElapsed => Clock - phaseStart;
    public Pitch? CurrentPitch { get; private set; }
    public double FlightMs { get; private set; }
    public double? SwingStartedAt { get; private set; }
    public PlayOutcome? LastOutcome { get; private set; }
    public string LastMessage { get; private set; } = "比賽開始";

    public PitcherInfo CurrentPitcher => Engine.IsTop ? HomePitcher : AwayPitcher;
    public TeamInfo BattingInfo => Engine.IsTop ? AwayInfo : HomeInfo;
    public TeamInfo FieldingInfo => Engine.IsTop ? HomeInfo : AwayInfo;

    // 每球的播報文字。
    // 每位投手這一場的成績（局數、失分、三振、保送、勝敗與救援），比賽結束後取用。
    private readonly PitchingLog pitchLog;
    public IReadOnlyList<PitcherGame> PitchingLines => pitchLog.Finish(Engine);

    public event EventHandler<string>? Logged;
    // 引擎判定比賽結束的當下觸發，用來立刻存檔。
    public event EventHandler? GameEnded;
    // 最後一球的結果演完後觸發，用來顯示賽後畫面。
    public event EventHandler? ResultReady;

    public MatchController(GameEngine engine, GameMode mode, TeamInfo away, TeamInfo home,
        PitcherInfo awayPitcher, PitcherInfo homePitcher, PitchSimulator? simulator = null, bool playerIsAway = true)
    {
        Engine = engine;
        Mode = mode;
        AwayInfo = away;
        HomeInfo = home;
        AwayPitcher = awayPitcher;
        HomePitcher = homePitcher;
        pitchLog = new PitchingLog(awayPitcher.Name, homePitcher.Name);
        PlayerIsAway = playerIsAway;
        this.simulator = simulator ?? new PitchSimulator();
    }

    public void Advance(double deltaMs)
    {
        if (IsPaused || Phase == MatchPhase.Finished) return;
        if (deltaMs <= 0) return;
        double elapsedBefore = PhaseElapsed;
        Clock += deltaMs;
        switch (Phase)
        {
            case MatchPhase.Ready:
                if (Mode != GameMode.Interactive || PhaseElapsed < ReadyMs) break;
                if (PlayerPitching) Enter(MatchPhase.PitchAim);
                else BeginWindUp();
                break;
            case MatchPhase.PitchAim:
                MoveAim(deltaMs);
                break;
            case MatchPhase.WindUp:
                if (!PlayerPitching)
                {
                    if (PhaseElapsed >= WindUpMs) Enter(MatchPhase.Flight);
                    break;
                }
                if (!ReleaseCommitted && PhaseElapsed >= WindUpMs + ReleaseGraceMs) CommitRelease();
                if (releasePressedAt is double release && PhaseElapsed >= release + ReleaseMotionMs) ReleasePitch();
                break;
            case MatchPhase.Flight:
                bool decided = SwingStartedAt is not null || takeCommitted;
                double deadline = PlayerPitching ? Math.Max(FlightMs, SwingStartedAt ?? 0)
                    : decided ? FlightMs : FlightMs + Level.TimingWindowMs;
                if (PhaseElapsed >= deadline) ResolvePitch();
                break;
            case MatchPhase.BallInPlay:
                double liveDelta = Math.Max(0, PhaseElapsed - Math.Max(ContactMomentMs, elapsedBefore));
                if (liveDelta <= 0) break;
                var finished = LivePlay!.Advance((float)(liveDelta / 1000), movement);
                if (LivePlay.Call.Serial != heardCall)
                {
                    heardCall = LivePlay.Call.Serial;
                    Called?.Invoke(this, LivePlay.Call.Out ? "out" : "safe");
                }
                if (LivePlay.IsCaught && !heardCatch) { heardCatch = true; Called?.Invoke(this, "out"); }
                if (finished is { } result) FinishPlay(result);
                break;
            case MatchPhase.Review:
                AdvanceReview();
                break;
            case MatchPhase.Outcome:
                if (PhaseElapsed >= LastOutcome!.DurationMs) FinishOutcome();
                break;
            case MatchPhase.HalfChange:
                if (PhaseElapsed >= HalfChangeMs) Enter(MatchPhase.Ready);
                break;
        }
    }

    // Space：只有球在飛行中才算揮棒，每球一次。
    public void Swing(bool power = false)
    {
        if (IsPaused || PlayerPitching || Mode != GameMode.Interactive || Phase != MatchPhase.Flight) return;
        if (SwingStartedAt is not null || takeCommitted) return;
        SwingStartedAt = PhaseElapsed;
        PowerSwing = power;
    }

    // Enter：飛行中代表不揮棒；結果或換局畫面時略過等待。
    public void TakeOrSkip()
    {
        if (IsPaused) return;
        switch (Phase)
        {
            case MatchPhase.Flight when !PlayerPitching && SwingStartedAt is null:
                takeCommitted = true;
                break;
            case MatchPhase.Outcome:
                FinishOutcome();
                break;
            case MatchPhase.HalfChange:
                Enter(MatchPhase.Ready);
                break;
            case MatchPhase.Review when Stage == ReviewStage.Offer:
                ConcludeReview(false);      // 不挑戰
                break;
            case MatchPhase.Review when Stage == ReviewStage.Verdict:
                ConcludeReview(reviewMissed);
                break;
        }
    }

    // 場內的攻守演完。有差一點的壘上判決時，吃虧的一方可以要求電視輔助判決。
    private void FinishPlay(FieldingResult result)
    {
        if (result.Close is { } call && result.Resolution is not null && (!call.Missed || result.Corrected is not null))
        {
            if (call.Missed) MissedCalls++;
            bool hurtAway = call.CalledOut == Engine.IsTop;     // 判出局是進攻方吃虧，判安全是守備方吃虧
            string bag = FieldingPlay.BagName(call.Bag);
            var fixedResult = result.Corrected is { } corrected
                ? result with
                {
                    Resolution = corrected,
                    Play = !corrected.Hit ? PlayEvent.GroundOut : corrected.HitBases switch
                    { 1 => PlayEvent.Single, 2 => PlayEvent.Double, 3 => PlayEvent.Triple, _ => PlayEvent.HomeRun }
                }
                : result;
            if (OfferReview(false, hurtAway, call.Missed, call.Bag, $"{bag}審判定{(call.CalledOut ? "出局" : "安全")}",
                    call.TrulyOut ? "出局" : "安全上壘",
                    () => ApplyPlay(result.Play, contactSwung, contactTiming, result),
                    () => ApplyPlay(fixedResult.Play, contactSwung, contactTiming, fixedResult)))
                return;
        }
        ApplyPlay(result.Play, contactSwung, contactTiming, result);
    }

    // 規則展示模式：直接指定事件。
    public void ApplyDemo(PlayEvent play)
    {
        if (IsPaused || Mode != GameMode.RuleDemo || Phase != MatchPhase.Ready) return;
        CurrentPitch = null;
        ApplyPlay(play, swung: false, timing: null);
    }

    public void SetMovement(Vector2 direction)
    {
        movement = direction.LengthSquared() > 1 ? Vector2.Normalize(direction) : direction;
    }

    public void PrimaryAction()
    {
        if (IsPaused || Mode != GameMode.Interactive) return;
        switch (Phase)
        {
            case MatchPhase.PitchAim:
                BeginWindUp();
                break;
            case MatchPhase.WindUp when PlayerPitching && !ReleaseCommitted:
                CommitRelease();
                break;
            case MatchPhase.Flight:
                Swing();
                break;
            case MatchPhase.BallInPlay when PhaseElapsed >= ContactHoldMs:
                LivePlay?.Receive();
                break;
        }
    }

    public void SelectNumber(int number)
    {
        if (IsPaused || Mode != GameMode.Interactive) return;
        if (Phase == MatchPhase.PitchAim && number >= 1 && number <= Arsenal.Count)
            selectedPitch = Arsenal[number - 1];
        if (Phase == MatchPhase.BallInPlay && PhaseElapsed >= ContactHoldMs)
            LivePlay?.SelectThrow(number);
    }

    public void SwitchFielder()
    {
        if (!IsPaused && Phase == MatchPhase.BallInPlay && PhaseElapsed >= ContactHoldMs)
            LivePlay?.SwitchFielder();
    }

    // 滑鼠直接指定瞄準位置（鍵盤則是用方向鍵慢慢移動）。
    public void AimAt(Vector2 aim)
    {
        if (IsPaused || Phase != MatchPhase.PitchAim) return;
        Aim = Vector2.Clamp(aim, new(-1.52f), new(1.52f));
    }

    private void MoveAim(double ms)
    {
        var target = Aim + movement * (float)(ms * 0.0021);
        Aim = Vector2.Clamp(target, new(-1.52f), new(1.52f));
    }

    private void BeginWindUp()
    {
        CurrentPitch = PlayerPitching ? null : simulator.NextPitch(PitcherSkill, PitcherControl, CurrentArsenal.Pitches, FatigueKph);
        // 玩家打擊時，難度可以讓球飛慢一點，比較好抓時機。
        if (CurrentPitch is Pitch pitch) FlightMs = FlightTime(pitch) * Level.PitchSlow;
        PowerSwing = false;
        BuntAttempt = false;
        StealFrom = 0;
        StealSafe = null;
        // 電腦跑者：腳程快的人偶爾在投手一動就起跑。
        if (PlayerPitching && StealCandidate is int quick and > 0 && Engine.Bases[quick - 1] is Player thief
            && CpblLeague.RatingOf(thief).Speed >= 60 && simulator.Chance(0.09)) StealOrdered = true;
        // 盜壘的人在投手開始動作時起跑，不是等球出手。
        StartSteal();
        releasePressedAt = null;
        SwingStartedAt = null;
        takeCommitted = false;
        Enter(MatchPhase.WindUp);
    }

    private void CommitRelease()
    {
        releasePressedAt = PhaseElapsed;
        releaseError = PhaseElapsed - WindUpMs;
    }

    private void ReleasePitch()
    {
        var pitch = simulator.AimPitch(SelectedPitch, PitcherSkill, -Aim.X, Aim.Y, releaseError, PitcherControl,
            CurrentArsenal.KphOf(SelectedPitch) - FatigueKph);
        CurrentPitch = pitch;
        FlightMs = FlightTime(pitch);
        double quality = 1 - Math.Clamp(Math.Abs(releaseError) / 300, 0, 1);
        SwingStartedAt = FlightMs + simulator.OpponentSwing(pitch, Engine.CurrentBatter.BattingSkill, Engine.Strikes, quality, Level.OpponentTiming);
        // 電腦的戰術：無人出局、得點圈前有跑者而打者不強時，偶爾下犧牲觸擊；腳程快的跑者偶爾盜壘。
        if (Engine.Outs == 0 && Engine.Bases[2] is null && (Engine.Bases[0] is not null || Engine.Bases[1] is not null)
            && Engine.CurrentBatter.BattingSkill < 52 && Engine.Strikes < 2 && simulator.Chance(0.30))
        {
            BuntAttempt = true;
            SwingStartedAt = FlightMs;
        }
        Enter(MatchPhase.Flight);
    }

    private static double FlightTime(Pitch pitch) => 620 * 150.0 / pitch.SpeedKph;

    private void ResolvePitch()
    {
        var pitch = CurrentPitch!.Value;
        double? error = SwingStartedAt - FlightMs;
        pitches[Engine.IsTop ? 1 : 0]++;
        if (BuntAttempt)
        {
            ResolveBunt(pitch);
            return;
        }
        // 玩家打擊套用容錯與加成；電腦打擊套用對手的強度調整。
        var play = PlayerPitching
            ? simulator.Resolve(pitch, error, Engine.CurrentBatter.BattingSkill, PitcherSkill,
                Engine.CanDoublePlay, Engine.CanSacrificeFly, PitchSimulator.MaxTimingErrorMs, Level.OpponentHit,
                batterPower: CpblLeague.RatingOf(Engine.CurrentBatter).Power)
            : simulator.Resolve(pitch, error, Engine.CurrentBatter.BattingSkill, PitcherSkill,
                Engine.CanDoublePlay, Engine.CanSacrificeFly, Level.TimingWindowMs, Level.HitBonus, PowerSwing,
                CpblLeague.RatingOf(Engine.CurrentBatter).Power);
        string? timing = PlayerPitching ? DescribeRelease() : DescribeTiming(error);
        if (FieldingPlay.IsContact(play))
        {
            contactSwung = error is not null;
            contactTiming = timing;
            ContactSwingAge = PhaseElapsed - SwingStartedAt;
            LivePlay = new FieldingPlay(Engine, play, PlayerPitching, outcomeCounter, Level.FieldingAssist,
                play is PlayEvent.Foul or PlayEvent.HomeRun ? 0 : StealFrom, Paces());
            heardCall = 0; heardCatch = false;
            LivePlay.MissRate = Math.Min(0.9, LivePlay.MissRate * UmpireErrorScale);
            if (UmpireMissRate is double rate) LivePlay.MissRate = rate;
            if (CloseWindow is float window) LivePlay.CloseSeconds = window;
            if (play != PlayEvent.Foul) { StealFrom = 0; StealSafe = null; }
            Enter(MatchPhase.BallInPlay);
            return;
        }
        bool swung = error is not null;
        if (!swung)
        {
            // 沒揮棒的球由主審判定，貼邊的球可能判錯；吃虧的一方可以用 ABS 挑戰。
            var truth = play;
            play = CallPitch(pitch, truth, out bool close);
            Announce(play, false);
            var called = play;
            bool hurtAway = (called == PlayEvent.Strike) == Engine.IsTop;   // 判好球是打擊方吃虧
            if (close && StealFrom == 0 && OfferReview(true, hurtAway, called != truth, 0,
                    $"主審判定{(called == PlayEvent.Strike ? "好球" : "壞球")}", truth == PlayEvent.Strike ? "好球" : "壞球",
                    () => ApplyPlay(called, false, timing), () => ApplyPlay(truth, false, timing)))
                return;
        }
        else Announce(play, true);
        ApplyPlay(play, swung, timing);
        ResolveSteal(pitch);
    }

    private void ResolveBunt(Pitch pitch)
    {
        var play = simulator.ResolveBunt(pitch, Engine.CurrentBatter.BattingSkill, Engine.Strikes);
        if (play is PlayEvent.Bunt or PlayEvent.Foul)
        {
            contactSwung = true;
            contactTiming = play == PlayEvent.Bunt ? "觸擊" : "觸擊界外";
            ContactSwingAge = PhaseElapsed - SwingStartedAt;
            LivePlay = new FieldingPlay(Engine, play, PlayerPitching, outcomeCounter, Level.FieldingAssist,
                play == PlayEvent.Bunt ? StealFrom : 0, Paces());
            heardCall = 0; heardCatch = false;
            LivePlay.MissRate = Math.Min(0.9, LivePlay.MissRate * UmpireErrorScale);
            if (UmpireMissRate is double rate) LivePlay.MissRate = rate;
            if (CloseWindow is float window) LivePlay.CloseSeconds = window;
            if (play == PlayEvent.Bunt) { StealFrom = 0; StealSafe = null; }
            Enter(MatchPhase.BallInPlay);
            return;
        }
        Announce(play, true);
        ApplyPlay(play, true, Engine.Strikes >= 2 ? "兩好球後觸擊失敗" : "觸擊沒點到");
        ResolveSteal(pitch);
    }

    // 球沒有打進場內時，起跑的跑者要和捕手的傳球比快。
    private void ResolveSteal(Pitch pitch)
    {
        int from = StealFrom;
        if (from == 0 || Engine.IsFinished || halfChangePending || !Engine.CanSteal(from)
            || LastOutcome is not { } outcome || Engine.Bases[from - 1] is not Player runner)
        {
            if (LastOutcome?.Play != PlayEvent.Foul) StealFrom = 0;
            return;
        }
        (int inning, bool top) = (Engine.Inning, Engine.IsTop);
        bool safe = simulator.StealSucceeds(CpblLeague.RatingOf(runner).Speed, pitch, from + 1);
        pitchLog.Before(Engine);
        string entry = Engine.Steal(from, safe);
        pitchLog.After(Engine, null);
        StealSafe = safe;
        halfChangePending = !Engine.IsFinished && (Engine.Inning != inning || Engine.IsTop != top);
        LastOutcome = outcome with
        {
            Headline = $"{outcome.Headline} · {runner.Name} {(safe ? "盜壘成功" : "盜壘失敗")}",
            DurationMs = Math.Max(outcome.DurationMs, 3900 - StealElapsedMs)
        };
        Logged?.Invoke(this, entry);
    }

    private string DescribeRelease() => Math.Abs(releaseError) <= 55 ? "精準出手"
        : releaseError < 0 ? "出手偏早" : "出手偏晚";

    private string? DescribeTiming(double? error)
    {
        if (error is not double miss) return null;
        double window = Level.TimingWindowMs * (PowerSwing ? 0.7 : 1);
        string timing = miss < -window ? "揮太早" : miss > window ? "揮太晚"
            : Math.Abs(miss) <= 35 ? "完美時機" : miss < 0 ? "稍早" : "稍晚";
        return PowerSwing ? "強力揮棒 · " + timing : timing;
    }

    private void ApplyPlay(PlayEvent play, bool swung, string? timing, FieldingResult fielding = default)
    {
        if (play == PlayEvent.DoublePlay && !Engine.CanDoublePlay) play = PlayEvent.GroundOut;
        if (play == PlayEvent.SacrificeFly && !Engine.CanSacrificeFly) play = PlayEvent.FlyOut;

        var batter = Engine.CurrentBatter;
        var batterLine = Engine.CurrentBatterLine;
        var before = Engine.Bases.ToArray();
        int ballsBefore = Engine.Balls, strikesBefore = Engine.Strikes;
        int runsBefore = Engine.AwayScore + Engine.HomeScore;
        (int inning, bool top) = (Engine.Inning, Engine.IsTop);

        double? swingElapsed = swung ? ContactSwingAge ?? PhaseElapsed - SwingStartedAt : null;
        pitchLog.Before(Engine);
        string entry = fielding switch
        {
            { Resolution: { } resolved } => Engine.ApplyResolution(resolved),
            { TagHome: true } => Engine.ApplyFlyTagOutAtHome(),
            { ForceBase: > 0 } => Engine.ApplyForcePlay(fielding.ForceBase, fielding.Relay),
            _ => Engine.Apply(play)
        };

        pitchLog.After(Engine, fielding is { Resolution: null, TagHome: false, ForceBase: 0 } ? play : null);
        int runs = Engine.AwayScore + Engine.HomeScore - runsBefore;
        runsAllowed[top ? 1 : 0] += runs;
        halfChangePending = !Engine.IsFinished && (Engine.Inning != inning || Engine.IsTop != top);
        IReadOnlyList<RunnerMove> moves = halfChangePending ? []
            : fielding.Resolution is { } played
                ? played.Runners.Where(r => !r.Out && r.To > r.From)
                    .Select(r => new RunnerMove(r.From == 0 ? batter : before[r.From - 1]!, r.From - 1, Math.Min(r.To, 4) - 1)).ToList()
                : TraceMoves(batter, before, runs, play);
        string headline = fielding switch
        {
            { Resolution: { } resolved } => runs > 0 ? $"{resolved.Summary} · {runs} 分" : resolved.Summary,
            { TagHome: true } => "本壘觸殺 · 雙殺",
            { Relay: true } => $"{FieldingPlay.BagName(fielding.ForceBase)}封殺 · 雙殺",
            { ForceBase: > 0 } => $"{FieldingPlay.BagName(fielding.ForceBase)}封殺",
            _ => Headline(play, swung, ballsBefore, strikesBefore, runs)
        };
        LastOutcome = new PlayOutcome(play, headline, timing, swung, runs, moves,
            LivePlay is not null ? (play == PlayEvent.HomeRun ? 1750 : 1250) : OutcomeDuration(play, headline), ++outcomeCounter * 7919, batter, batterLine, top, swingElapsed);
        LastMessage = entry.Split('\n')[0];
        Enter(MatchPhase.Outcome);
        Logged?.Invoke(this, entry);
        if (Engine.IsFinished) GameEnded?.Invoke(this, EventArgs.Empty);
    }

    // 比對事件前後的壘包，算出動畫要顯示的跑者移動。
    private List<RunnerMove> TraceMoves(Player batter, Player?[] before, int runs, PlayEvent play)
    {
        var moves = new List<RunnerMove>();
        var after = Engine.Bases;
        int left = play == PlayEvent.HomeRun ? runs - 1 : runs; // 全壘打的打者自己佔一分
        for (int from = 2; from >= 0; from--)
        {
            if (before[from] is not Player runner) continue;
            int to = IndexOf(after, runner);
            if (to == from) continue;
            if (to >= 0)
            {
                moves.Add(new RunnerMove(runner, from, to));
            }
            else if (left > 0)
            {
                moves.Add(new RunnerMove(runner, from, 3));
                left--;
            }
        }
        int batterBase = IndexOf(after, batter);
        if (play == PlayEvent.HomeRun) moves.Add(new RunnerMove(batter, -1, 3));
        else if (batterBase >= 0) moves.Add(new RunnerMove(batter, -1, batterBase));
        return moves;
    }

    private static int IndexOf(IReadOnlyList<Player?> bases, Player player)
    {
        for (int i = 0; i < bases.Count; i++)
            if (bases[i]?.Id == player.Id) return i;
        return -1;
    }

    private static string Headline(PlayEvent play, bool swung, int balls, int strikes, int runs) => play switch
    {
        PlayEvent.Ball => balls == 3 ? "四壞球保送" : "壞球",
        PlayEvent.Strike when strikes == 2 => "三振出局",
        PlayEvent.Strike => swung ? "揮棒落空" : "好球",
        PlayEvent.Foul => "界外球",
        PlayEvent.Single => "一壘安打",
        PlayEvent.Double => "二壘安打",
        PlayEvent.Triple => "三壘安打",
        PlayEvent.HomeRun => runs >= 4 ? "滿貫全壘打！" : "全壘打！",
        PlayEvent.GroundOut => "滾地球出局",
        PlayEvent.FlyOut => "飛球接殺",
        PlayEvent.DoublePlay => "雙殺！",
        _ => "高飛犧牲打"
    };

    private static double OutcomeDuration(PlayEvent play, string headline) => play switch
    {
        PlayEvent.HomeRun => 3200,
        PlayEvent.Single or PlayEvent.Double or PlayEvent.Triple => 2300,
        PlayEvent.GroundOut or PlayEvent.FlyOut or PlayEvent.DoublePlay or PlayEvent.SacrificeFly => 1900,
        PlayEvent.Foul => 1700,
        _ => headline is "三振出局" or "四壞球保送" ? 2300 : 1650
    };

    private void FinishOutcome()
    {
        LivePlay = null;
        ContactSwingAge = null;
        if (Engine.IsFinished)
        {
            Enter(MatchPhase.Finished);
            ResultReady?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (!halfChangePending)
        {
            Enter(MatchPhase.Ready);
            ManageBullpen();
            return;
        }
        halfChangePending = false;
        string text = $"{Engine.Inning} 局{(Engine.IsTop ? "上" : "下")}｜{BattingInfo.Name} 進攻";
        LastMessage = text;
        Logged?.Invoke(this, $"── 攻守交換：{text} ──");
        Enter(MatchPhase.HalfChange);
    }

    // 投手出手的瞬間，有盜壘指令的跑者起跑。
    private void StartSteal()
    {
        if (!StealOrdered || StealCandidate == 0) { StealOrdered = false; return; }
        StealFrom = StealCandidate;
        StealSafe = null;
        stealStarted = Clock;
        StealOrdered = false;
    }

    private void Enter(MatchPhase phase)
    {
        Phase = phase;
        phaseStart = Clock;
    }
}
