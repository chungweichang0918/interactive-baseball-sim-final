using Baseball.Models;

namespace Baseball.Services;

// 新事件一律加在最後，主控台展示模式的 1～9 對應不變。
public enum PlayEvent { Ball, Strike, Foul, Single, Double, Triple, HomeRun, GroundOut, FlyOut, DoublePlay, SacrificeFly, Bunt }

// 一名跑者在一次攻守中的下場。From：0 是打者，1～3 是原本所在的壘；To：最後站上的壘，4 代表回本壘得分。
// Out 為出局；Force 表示這個出局是封殺（含打者在一壘前出局），第三個出局若是封殺，該次攻守不計分。
public sealed record RunnerFate(int From, int To, bool Out = false, bool Force = false);

// 球打進場內後，由守備與跑壘實際演出的完整結果。
public sealed record PlayResolution(string Summary, IReadOnlyList<RunnerFate> Runners,
    bool Hit = false, int HitBases = 0, bool SacrificeFly = false, bool SacrificeBunt = false);

// 純比賽邏輯，不依賴 Console、檔案或音效，可供期末 WinForms 重用。
public sealed class GameEngine
{
    private readonly Team[] teams;
    private readonly int[] nextBatter = new int[2];
    private readonly Player?[] bases = new Player?[3];
    private readonly Dictionary<Guid, BattingLine> batting;
    private readonly List<string> events = [];
    private readonly Guid id = Guid.NewGuid();
    private readonly DateTimeOffset startedAt = DateTimeOffset.Now;
    private readonly int[,] runsByInning;

    public int ScheduledInnings { get; }
    // 預定局數打完還平手時可以延長到第幾局；等於預定局數代表不打延長賽。
    public int MaxInnings { get; }
    // 實際打到第幾局（有延長賽時會超過預定局數）。
    public int InningsPlayed => Math.Max(ScheduledInnings, Inning);
    public int Inning { get; private set; } = 1;
    public bool IsTop { get; private set; } = true;
    public int Outs { get; private set; }
    public int Balls { get; private set; }
    public int Strikes { get; private set; }
    public int AwayScore { get; private set; }
    public int HomeScore { get; private set; }
    public bool IsFinished { get; private set; }
    public Team AwayTeam => teams[0];
    public Team HomeTeam => teams[1];
    public Player CurrentBatter => teams[IsTop ? 0 : 1].Lineup[nextBatter[IsTop ? 0 : 1]];
    public IReadOnlyList<Player?> Bases => Array.AsReadOnly(bases);
    public BattingLine CurrentBatterLine => batting[CurrentBatter.Id].Copy();
    // 雙殺需要一壘有跑者、未滿兩出局；高飛犧牲打需要三壘有跑者、未滿兩出局。
    public bool CanDoublePlay => bases[0] is not null && Outs < 2;
    public bool CanSacrificeFly => bases[2] is not null && Outs < 2;
    public int RunsIn(bool away, int inning) => runsByInning[away ? 0 : 1, inning - 1];
    public IReadOnlyList<BattingLine> BattingOf(bool away) => batting.Values
        .Where(s => s.TeamName == (away ? AwayTeam : HomeTeam).Name).Select(s => s.Copy()).ToList();
    public string Result => !IsFinished ? "進行中" : AwayScore == HomeScore ? "和局" :
        $"{(AwayScore > HomeScore ? AwayTeam.Name : HomeTeam.Name)}獲勝";

    // extraInnings：預定局數打完平手時最多再打幾局；還是平手就以和局收場。
    public GameEngine(Team away, Team home, int innings = 3, int extraInnings = 0)
    {
        if (innings is < 1 or > 9) throw new ArgumentException("局數須介於 1～9。");
        if (extraInnings is < 0 or > 6) throw new ArgumentException("延長賽最多 6 局。");
        if (away.Name == home.Name) throw new ArgumentException("兩隊名稱不可相同。");
        if (away.Lineup.Select(p => p.Id).Intersect(home.Lineup.Select(p => p.Id)).Any())
            throw new ArgumentException("同一位球員不可同時加入兩隊。");
        teams = [away, home];
        ScheduledInnings = innings;
        MaxInnings = innings + extraInnings;
        runsByInning = new int[2, MaxInnings];
        batting =teams.SelectMany(t => t.Lineup.Select(p => new BattingLine
        {
            PlayerId = p.Id, PlayerName = p.Name, TeamName = t.Name
        })).ToDictionary(s => s.PlayerId);
    }

    public string Apply(PlayEvent play)
    {
        if (IsFinished) throw new InvalidOperationException("比賽已結束，不能繼續輸入事件。");
        if (!Enum.IsDefined(play)) throw new ArgumentException("未知的比賽事件。");
        if (play == PlayEvent.Bunt) throw new ArgumentException("觸擊打進場內後要由 ApplyResolution 結算。");
        // 條件不成立時退回一般出局，呼叫端不必自行判斷規則。
        if (play == PlayEvent.DoublePlay && !CanDoublePlay) play = PlayEvent.GroundOut;
        if (play == PlayEvent.SacrificeFly && !CanSacrificeFly) play = PlayEvent.FlyOut;
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {CurrentBatter.Name}：";
        var stat = batting[CurrentBatter.Id];
        string message;
        switch (play)
        {
            case PlayEvent.Ball:
                Balls++;
                message = $"壞球（{Balls} 壞球、{Strikes} 好球）";
                if (Balls == 4)
                {
                    stat.Walks++;
                    ForceWalk(stat);
                    message = "四壞球保送";
                    EndPlateAppearance();
                }
                break;
            case PlayEvent.Strike:
                Strikes++;
                message = $"好球（{Balls} 壞球、{Strikes} 好球）";
                if (Strikes == 3)
                {
                    stat.Strikeouts++;
                    stat.AtBats++;
                    Outs++;
                    message = "三振出局";
                    EndPlateAppearance();
                }
                break;
            case PlayEvent.Foul:
                if (Strikes < 2) Strikes++;
                message = $"界外球（{Balls} 壞球、{Strikes} 好球）";
                break;
            case PlayEvent.GroundOut:
            case PlayEvent.FlyOut:
                stat.AtBats++;
                Outs++;
                message = play == PlayEvent.GroundOut ? "滾地球出局，跑者留壘" : "飛球接殺，跑者留壘";
                EndPlateAppearance();
                break;
            case PlayEvent.DoublePlay:
                // 打者與一壘跑者出局，其餘跑者留壘；雙殺不計打點。
                stat.AtBats++;
                Outs += 2;
                bases[0] = null;
                message = "滾地球雙殺";
                EndPlateAppearance();
                break;
            case PlayEvent.SacrificeFly:
                // 高飛犧牲打不計打數，三壘跑者回本壘並記打點。
                Outs++;
                if (bases[2] is Player scorer) Score(scorer, stat);
                bases[2] = null;
                message = "高飛犧牲打，三壘跑者回本壘";
                EndPlateAppearance();
                break;
            default:
                int distance = play switch
                {
                    PlayEvent.Single => 1, PlayEvent.Double => 2, PlayEvent.Triple => 3, _ => 4
                };
                stat.AtBats++;
                stat.Hits++;
                if (distance == 4) stat.HomeRuns++;
                Hit(distance, stat);
                message = play switch
                {
                    PlayEvent.Single => "一壘安打", PlayEvent.Double => "二壘安打",
                    PlayEvent.Triple => "三壘安打", _ => "全壘打"
                };
                EndPlateAppearance();
                break;
        }
        return RecordPlay(prefix, message);
    }

    // 一壘永遠可封殺打者。其他壘只在前方壘包連續有人時成立。
    public bool IsForceAt(int baseNumber)
    {
        if (baseNumber is < 1 or > 4) return false;
        for (int i = 0; i < baseNumber - 1; i++)
            if (bases[i] is null) return false;
        return true;
    }

    public string ApplyForcePlay(int baseNumber, bool relayToFirst = false)
    {
        if (IsFinished) throw new InvalidOperationException("比賽已結束。");
        if (!IsForceAt(baseNumber) || (relayToFirst && (baseNumber == 1 || Outs >= 2)))
            throw new ArgumentException("目前壘況無法完成此封殺。");

        var batter = CurrentBatter;
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {batter.Name}：";
        var stats = batting[batter.Id];
        stats.AtBats++;
        Outs += relayToFirst ? 2 : 1;
        if (Outs < 3)
        {
            // 先找出原先受迫的跑者，再由三壘往回處理，避免新位置覆蓋舊跑者。
            int forced = Array.FindIndex(bases, runner => runner is null);
            if (forced < 0) forced = bases.Length;
            for (int i = forced - 1; i >= 0; i--)
            {
                var runner = bases[i]!;
                bases[i] = null;
                if (i + 2 == baseNumber) continue;
                if (i == 2) Score(runner, stats, creditRbi: !relayToFirst);
                else bases[i + 1] = runner;
            }
            if (baseNumber != 1 && !relayToFirst) bases[0] = batter;
        }
        EndPlateAppearance();
        string bag = baseNumber switch { 1 => "一壘", 2 => "二壘", 3 => "三壘", _ => "本壘" };
        return RecordPlay(prefix, relayToFirst ? $"{bag}封殺後轉傳一壘，雙殺" : $"{bag}封殺");
    }

    // 套用一次場內攻守的實際結果：每名跑者各自前進、得分或出局，不再假設所有人照安打壘數推進。
    public string ApplyResolution(PlayResolution play)
    {
        if (IsFinished) throw new InvalidOperationException("比賽已結束。");
        var batter = CurrentBatter;
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {batter.Name}：";
        var stats = batting[batter.Id];
        if (!play.SacrificeFly && !play.SacrificeBunt) stats.AtBats++;
        if (play.Hit)
        {
            stats.Hits++;
            if (play.HitBases >= 4) stats.HomeRuns++;
        }
        int outsMade = play.Runners.Count(r => r.Out);
        // 第三個出局是封殺時，這次攻守上任何人回到本壘都不算分。
        bool wipesRuns = Outs + outsMade >= 3 && play.Runners.Any(r => r.Out && r.Force);
        bool doublePlay = outsMade >= 2;
        var before = bases.ToArray();
        Array.Clear(bases);
        bool walkOffPossible = !IsTop && Inning >= ScheduledInnings;
        foreach (var fate in play.Runners.OrderByDescending(r => r.From))
        {
            var runner = fate.From == 0 ? batter : before[fate.From - 1];
            if (runner is null || fate.Out) continue;
            if (fate.To >= 4)
            {
                // 再見分回來後比賽就結束，後面的跑者不再計分。
                bool decided = walkOffPossible && HomeScore > AwayScore;
                if (!wipesRuns && !decided) Score(runner, stats, creditRbi: !doublePlay);
            }
            else if (fate.To >= 1) bases[fate.To - 1] = runner;
        }
        // 沒被提到的跑者留在原壘。
        for (int i = 0; i < 3; i++)
            if (before[i] is Player stay && play.Runners.All(r => r.From != i + 1) && bases[i] is null) bases[i] = stay;
        Outs += outsMade;
        EndPlateAppearance();
        return RecordPlay(prefix, play.Summary);
    }

    public string ApplyFlyTagOutAtHome()
    {
        if (IsFinished || !CanSacrificeFly)
            throw new InvalidOperationException("目前壘況無法在接殺後於本壘觸殺。");
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {CurrentBatter.Name}：";
        batting[CurrentBatter.Id].AtBats++;
        Outs += 2;
        bases[2] = null;
        EndPlateAppearance();
        return RecordPlay(prefix, "飛球接殺後傳本壘觸殺，雙殺");
    }

    private string RecordPlay(string prefix, string message)
    {
        string entry = $"{prefix}{message}｜{AwayTeam.Name} {AwayScore}：{HomeScore} {HomeTeam.Name}";
        events.Add(entry);
        return entry + (IsFinished ? $"\n比賽結束：{Result}" : "");
    }

    private void Score(Player runner, BattingLine batter, bool creditRbi = true)
    {
        if (IsTop) AwayScore++; else HomeScore++;
        runsByInning[IsTop ? 0 : 1, Inning - 1]++;
        batting[runner.Id].Runs++;
        if (creditRbi) batter.RunsBattedIn++;
    }

    private void ForceWalk(BattingLine batter)
    {
        // 只推進被迫移動的跑者；一壘沒人時，二、三壘跑者不移動。
        if (bases[0] is not null)
        {
            if (bases[1] is not null)
            {
                if (bases[2] is Player third) Score(third, batter);
                bases[2] = bases[1];
            }
            bases[1] = bases[0];
        }
        bases[0] = CurrentBatter;
    }

    private void Hit(int distance, BattingLine batter)
    {
        // 教學版：所有跑者按安打壘數前進，不模擬守備失誤與額外搶壘。
        bool walkOffPossible = !IsTop && Inning >= ScheduledInnings;
        for (int i = 2; i >= 0; i--)
        {
            if (bases[i] is not Player runner) continue;
            bases[i] = null;
            if (i + distance >= 3) Score(runner, batter);
            else bases[i + distance] = runner;
            // 再見安打在致勝分回壘後停止；全壘打需計入所有得分。
            if (distance < 4 && walkOffPossible && HomeScore > AwayScore) return;
        }
        if (distance == 4) Score(CurrentBatter, batter);
        else bases[distance - 1] = CurrentBatter;
    }

    // 盜壘：跑者在投球時搶下一個壘。成功就前進，失敗出局。打席不結束；
    // 若這是第三個出局，半局結束，同一名打者下一局重新上場。
    public bool CanSteal(int fromBase) => !IsFinished && fromBase is 1 or 2
        && bases[fromBase - 1] is not null && bases[fromBase] is null;

    public string Steal(int fromBase, bool safe)
    {
        if (!CanSteal(fromBase)) throw new ArgumentException("目前壘況不能盜壘。");
        var runner = bases[fromBase - 1]!;
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {runner.Name}：";
        string bag = fromBase == 1 ? "二壘" : "三壘";
        bases[fromBase - 1] = null;
        if (safe)
        {
            bases[fromBase] = runner;
            return RecordPlay(prefix, $"盜上{bag}");
        }
        Outs++;
        if (Outs >= 3) EndPlateAppearance(nextBatterUp: false);
        return RecordPlay(prefix, $"盜{bag}失敗，出局");
    }

    // 代打：替補球員接手目前這個棒次，之後也由他守備與打擊。只能在打席開始前換。
    public string PinchHit(Player replacement)
    {
        if (IsFinished) throw new InvalidOperationException("比賽已結束。");
        if (Balls != 0 || Strikes != 0) throw new InvalidOperationException("打席進行中不能換代打。");
        if (batting.ContainsKey(replacement.Id)) throw new ArgumentException("這名球員已經上場過。");
        int side = IsTop ? 0 : 1;
        var team = teams[side];
        var replaced = CurrentBatter;
        team.Replace(nextBatter[side], replacement);
        batting[replacement.Id] = new BattingLine { PlayerId = replacement.Id, PlayerName = replacement.Name, TeamName = team.Name };
        return RecordPlay($"{Inning}局{(IsTop ? "上" : "下")} {team.Name}：", $"{replacement.Name} 代打 {replaced.Name}");
    }

    private void EndPlateAppearance(bool nextBatterUp = true)
    {
        int side = IsTop ? 0 : 1;
        if (nextBatterUp) nextBatter[side] = (nextBatter[side] + 1) % 9;
        Balls = Strikes = 0;
        if (!IsTop && Inning >= ScheduledInnings && HomeScore > AwayScore)
        {
            IsFinished = true;
            return;
        }
        if (Outs < 3) return;
        // 預定局數之後：上半局打完主隊領先就結束；下半局打完分出勝負、或已到延長賽的最後一局就結束。
        if (Inning >= ScheduledInnings && (IsTop ? HomeScore > AwayScore : HomeScore != AwayScore || Inning >= MaxInnings))
        {
            IsFinished = true;
            return;
        }
        Outs = 0;
        Array.Clear(bases);
        if (IsTop) IsTop = false;
        else { IsTop = true; Inning++; }
    }

    public GameRecord CreateRecord()
    {
        if (!IsFinished) throw new InvalidOperationException("完成比賽後才可建立正式紀錄。");
        return new GameRecord
        {
            Id = id, PlayedAt = startedAt, AwayTeam = AwayTeam.Name, HomeTeam = HomeTeam.Name,
            AwayScore = AwayScore, HomeScore = HomeScore, ScheduledInnings = ScheduledInnings,
            Result = Result, Batting = batting.Values.Select(s => s.Copy()).ToList(),
            Events = [.. events]
        };
    }
}
