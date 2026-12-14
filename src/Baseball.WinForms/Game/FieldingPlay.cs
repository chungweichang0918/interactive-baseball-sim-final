using System.Numerics;
using Baseball.Services;

namespace Baseball.WinForms.Game;

// Resolution 是場內攻守實際演出的結果；沒有時（界外、全壘打）沿用 Play 交給引擎套用。
// Close 是這次攻守中最後一個「差一點」的壘上判決；Corrected 是判錯時重播後應有的結果。
internal readonly record struct FieldingResult(PlayEvent Play, int ForceBase = 0, bool Relay = false, bool TagHome = false,
    PlayResolution? Resolution = null, BaseCall? Close = null, PlayResolution? Corrected = null);

// 壘審對一個跑者的判決。CalledOut 是壘審喊的，TrulyOut 是實際上球和人誰先到。
internal readonly record struct BaseCall(int Bag, int From, bool CalledOut, bool TrulyOut, bool Force)
{
    public bool Missed => CalledOut != TrulyOut;
}

internal readonly record struct FieldBall(Vector2 Position, float Height);

// 球打進場內後的攻守。球、守備員與跑者各自依速度移動，出局與否只看「球和人誰先到」：
// 封殺是持球的守備員先踩到壘包，觸殺是跑者抵達時球已經在那裡等。
// 球場座標以公尺表示，本壘為原點，Y 軸朝向外野。
internal sealed class FieldingPlay
{
    public static readonly Vector2 Home = Vector2.Zero;
    public static readonly Vector2 Mound = new(0, 18.44f);
    public static readonly Vector2[] Bags = [Home, new(19.4f, 19.4f), new(0, 38.8f), new(-19.4f, 19.4f)];
    public static readonly Vector2[] Fielders =
    [
        Mound, new(0, -2.2f), new(22, 22), new(10, 34), new(-21, 22), new(-11, 35),
        new(-40, 64), new(0, 78), new(40, 64)
    ];
    public static readonly string[] PositionNames = ["投手", "捕手", "一壘手", "二壘手", "三壘手", "游擊手", "左外野手", "中外野手", "右外野手"];

    private const float BaseLength = 27.43f;
    private const float RunSpeed = 7.3f;        // 跑者，公尺／秒
    private const float FieldSpeed = 7.8f;      // 電腦或輔助控制的守備員
    private const float ManualSpeed = 9.4f;     // 玩家親自操控時稍快，彌補反應時間
    private const float ThrowSpeed = 36f;
    private const float Transfer = 0.40f;       // 接到球到傳出去
    private const float Reach = 2.6f;
    private const float Fence = 119f;
    private const float PlayDeadline = 18f;
    private const float Lead = 0.10f;           // 離壘距離，以壘間距為單位

    private sealed class Runner
    {
        public int From;            // 0 打者，1～3 原本所在的壘
        public float At;            // 目前位置，以壘為單位，本壘 0、一壘 1 … 回到本壘 4
        public int Target;
        public float StartAt;
        public bool Forced;         // 被迫進壘，可封殺
        public bool Doomed;         // 球已經在目標壘等著，抵達就會被觸殺
        public bool Out, ForcedOut, Scored;
        public float TagUpAt = -1;  // 飛球接殺後起跑的時間
        public float FinishedAt = -1;
        public bool Leading;        // 離壘站著觀望，還沒決定要不要跑
        public int Safe;            // 已經安全站上的最遠壘包
        public float Pace = 1;      // 腳程倍率
        public float HoldUntil = -1; // 剛決定折返，這段時間內不再改變主意搶下一個壘
        public float ArrivedAt = -10;   // 踩上壘包的時間，用來判斷是不是和球幾乎同時到
        public int ArrivedBag;
        public bool ArrivedForced, Judged, CloseTag;
        public bool Moving => !Out && !Scored && !Leading && At != Target;
        public Runner Copy() => (Runner)MemberwiseClone();
    }

    private readonly GameEngine engine;
    private readonly PlayEvent planned;
    private readonly int assist;
    private readonly Random random;
    private readonly bool grounder;
    private readonly bool overFence;
    private readonly Vector2 direction;
    private readonly float distance;        // 飛球落點離本壘的距離
    private readonly float rollDistance, rollTime;
    private readonly float speed0, drag;    // 滾地球的初速與減速
    private readonly float bobble;          // 球在全壘打牆邊彈跳，守備員要多花的時間
    private readonly float buntScramble;    // 觸擊球每次好不好抓不一樣，腳程快的打者因此有機會跑出安打
    private Vector2[] positions = [.. Fielders];
    private Vector2[] velocities = new Vector2[9];
    private Runner?[] runners = new Runner?[4];
    private int holder = -1;
    private int throwReceiver = -1;
    private Vector2 throwFrom;
    private float throwStarted, throwRelease, throwEnds;
    private float pickupBufferedUntil = -1, pickupAt, caughtAt, reachedBallAt = -1;
    private float firstControlAt = float.PositiveInfinity;
    private int queuedThrow, carryBag, outsMade;
    private bool caught, takeOver;
    private FieldingResult? result;
    private bool sureHit;          // 平飛球落地前沒有任何人接得到，跑者一打出去就可以放心跑
    private readonly Random umpire;
    private BaseCall? close;
    private int callSerial;
    public float CloseSeconds { get; set; } = 0.17f;   // 球和人相差不到這個時間就是壘審容易看錯的「bang-bang play」

    // 壘審在差一點的判決上看錯的機率。
    public double MissRate { get; set; } = 0.28;
    // 壘審最近一次喊出的判決，Serial 每次遞增，畫面與音效據此播放。
    public (int Bag, bool Out, int Serial) Call { get; private set; }

    public bool Manual { get; }
    public bool HasBall => holder >= 0;
    public int ActiveFielder { get; private set; }
    public Vector2 FielderPosition
    {
        get => positions[ActiveFielder];
        private set => positions[ActiveFielder] = value;
    }
    public Vector2 Landing { get; }
    public float FlightSeconds { get; }
    public float Time { get; private set; }
    public int ThrowTarget { get; private set; }
    public bool ThrowInProgress => ThrowTarget != 0;
    public bool IsThrowWindup => ThrowInProgress && Time < throwRelease;
    public float ThrowMotion => IsThrowWindup ? Math.Clamp((Time - throwStarted) / (throwRelease - throwStarted), 0, 1)
        : Math.Clamp((Time - throwRelease) / 0.26f, 0, 1);
    public float ThrowProgress => ThrowInProgress ? Math.Clamp((Time - throwRelease) / (throwEnds - throwRelease), 0, 1) : 0;
    public int LastThrow { get; private set; }
    public bool LastThrowOut { get; private set; }
    public float LastThrowAt { get; private set; } = -10;
    public bool IsFly => !grounder && InPlay;
    public bool InPlay => planned is not (PlayEvent.HomeRun or PlayEvent.Foul);
    public bool IsCaught => caught;
    public bool OverFence => overFence;
    public bool CanReceive
    {
        get
        {
            if (!InPlay || HasBall || ThrowInProgress || result is not null) return false;
            var ball = Ball;
            return ball.Height <= 2.6f && Vector2.DistanceSquared(FielderPosition, ball.Position) <= Reach * Reach;
        }
    }
    public Vector2 CameraFocus { get; private set; } = new(0, 28);
    public float CameraSeparation { get; private set; }

    // assist：0 全手動；1 沒按方向鍵時自動追球，到位自動接球；2 再加上自動決定傳球。
    // stealingFrom：投球時已經起跑的跑者所在的壘（打帶跑），他會多一段起跑距離。
    // paces：各跑者的腳程倍率，0 是打者、1～3 是壘上跑者；沒給就都用一般速度。
    public FieldingPlay(GameEngine engine, PlayEvent contact, bool manual, int sequence, int assist = 0, int stealingFrom = 0,
        float[]? paces = null)
    {
        this.engine = engine;
        this.assist = assist;
        planned = contact;
        random = new Random(sequence * 7919 + (int)contact * 31 + 5);
        umpire = new Random(sequence * 104729 + 17);
        Manual = manual && InPlay;
        grounder = contact is PlayEvent.GroundOut or PlayEvent.DoublePlay or PlayEvent.Bunt || contact == PlayEvent.Single && random.NextDouble() < 0.55;
        overFence = contact == PlayEvent.HomeRun;

        float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);
        float side = random.Next(2) == 0 ? -1 : 1;
        float angle;
        float hang = 0;
        switch (contact)
        {
            case PlayEvent.GroundOut or PlayEvent.DoublePlay:
                // 打向某位內野手附近。
                int infielder = random.NextDouble() switch { < 0.25 => 4, < 0.55 => 5, < 0.85 => 3, _ => 2 };
                angle = MathF.Atan2(Fielders[infielder].X, Fielders[infielder].Y) + Between(-0.06f, 0.06f);
                speed0 = Between(27, 33); drag = 7.5f;
                break;
            case PlayEvent.Bunt:
                // 點在本壘前方，沿著一壘線或三壘線，或者點回投手面前。
                angle = random.Next(3) switch { 0 => -0.55f, 1 => 0.55f, _ => 0.1f * side } + Between(-0.08f, 0.08f);
                speed0 = Between(9, 12); drag = 4.2f; buntScramble = 0.55f + Between(0, 0.5f);
                // 常常點得刁鑽（貼線、停在三不管地帶），守備要多花一拍。
                if (random.NextDouble() < 0.5) buntScramble += Between(0.3f, 0.7f);
                break;
            case PlayEvent.Single when grounder:
                // 穿過三游、中線或一二壘間的防區。
                angle = (random.Next(3) switch { 0 => -0.53f, 1 => 0.53f, _ => 0.07f * side }) + Between(-0.02f, 0.02f);
                speed0 = Between(40, 44); drag = 9;
                break;
            case PlayEvent.Single:
                angle = Between(-0.62f, 0.62f); distance = Between(44, 54); hang = Between(1.3f, 1.9f);
                rollDistance = 8; rollTime = 1.2f;
                break;
            case PlayEvent.Double:
                // 外野手之間的空檔；沿邊線的則打得淺一點、平一點，右外野手才追不到。
                bool alley = random.NextDouble() < 0.7;
                angle = (alley ? 0.27f : 0.72f) * side + Between(-0.02f, 0.02f);
                distance = alley ? Between(86, 94) : Between(80, 86); hang = alley ? Between(2.4f, 2.8f) : Between(1.6f, 1.85f);
                rollDistance = Fence - distance - 2; rollTime = 2.6f; bobble = 0.5f;
                break;
            case PlayEvent.Triple:
                angle = (random.NextDouble() < 0.6 ? 0.25f : 0.72f) * side + Between(-0.03f, 0.03f);
                distance = Between(100, 108); hang = Between(3.0f, 3.4f);
                rollDistance = Fence - distance - 1; rollTime = 2.2f; bobble = 1.4f;
                break;
            case PlayEvent.HomeRun:
                angle = Between(-0.6f, 0.6f); distance = Between(124, 138); hang = Between(5, 5.8f);
                break;
            case PlayEvent.Foul:
                angle = side * 0.97f; distance = 42; hang = 3;
                break;
            default:
                // 外野手接得到的飛球；高飛犧牲打打得更深。
                int outfielder = 6 + random.Next(3);
                var spot = Fielders[outfielder] + new Vector2(Between(-9, 9),
                    contact == PlayEvent.SacrificeFly ? Between(12, 22) : Between(-8, 10));
                angle = MathF.Atan2(spot.X, spot.Y); distance = spot.Length(); hang = Between(4.3f, 5.2f);
                rollDistance = 6; rollTime = 1.2f;
                break;
        }
        angle = Math.Clamp(angle, -0.74f, contact == PlayEvent.Foul ? 1 : 0.74f);
        if (contact == PlayEvent.Foul) angle = side * 0.97f;
        direction = new(MathF.Sin(angle), MathF.Cos(angle));
        if (grounder)
        {
            float stop = Math.Min(speed0 * speed0 / (2 * drag), Fence);
            Landing = direction * Math.Min(stop, 36);
            FlightSeconds = TimeToRoll(Math.Min(stop, 36));
        }
        else
        {
            Landing = direction * distance;
            FlightSeconds = hang;
        }

        // 打者一定要跑一壘。壘上跑者：滾地球與平飛安打時被迫的人立刻起跑；高飛球先看球會不會被接。
        bool waitAndSee = !grounder && hang >= 3.9f;
        runners[0] = new Runner { From = 0, At = 0, Target = InPlay || overFence ? 1 : 0, StartAt = 0.28f, Forced = true };
        for (int b = 1; b <= 3; b++)
        {
            if (engine.Bases[b - 1] is null) continue;
            bool forced = engine.IsForceAt(b + 1) && !waitAndSee;
            // 離壘：投球時跑者已經往前站幾步。觀望高飛球的人留在壘上，接殺後不必折返。
            runners[b] = new Runner
            {
                From = b, At = waitAndSee || !InPlay && !overFence ? b : b + Lead, Target = InPlay && forced || overFence ? b + 1 : b,
                StartAt = grounder ? 0.15f : 0.45f, Forced = forced, Safe = b,
                Leading = InPlay && !forced && !waitAndSee
            };
        }
        if (overFence) foreach (var runner in runners) if (runner is not null) { runner.Target = 4; runner.Forced = false; }
        for (int i = 0; i < 4 && paces is not null; i++) if (runners[i] is not null) runners[i]!.Pace = paces[i];
        // 觸擊時壘上的人都在球離手時就起跑；打帶跑的跑者起步更早。
        for (int b = 1; b <= 3 && InPlay; b++)
        {
            if (runners[b] is not Runner runner) continue;
            bool running = contact == PlayEvent.Bunt || b == stealingFrom;
            if (!running) continue;
            runner.Target = b + 1; runner.Leading = false; runner.StartAt = 0;
            runner.At = b + (b == stealingFrom ? 0.24f : Lead);
        }

        ActiveFielder = EligibleFielders().MinBy(i => Intercept(i, Fielders[i], 0).Time);
        sureHit = !grounder && InPlay && Enumerable.Range(0, 9).All(i => Intercept(i, Fielders[i], 0).Time >= FlightSeconds - 0.02f);
    }

    public static bool IsContact(PlayEvent play) => play is not (PlayEvent.Ball or PlayEvent.Strike);

    public static Vector2 Bag(int baseNumber) => Bags[baseNumber % 4];

    public static string BagName(int bag) => bag switch { 1 => "一壘", 2 => "二壘", 3 => "三壘", _ => "本壘" };

    private float TimeToRoll(float metres)
    {
        // d = v t - a t² / 2
        float inside = speed0 * speed0 - 2 * drag * metres;
        return inside <= 0 ? speed0 / drag : (speed0 - MathF.Sqrt(inside)) / drag;
    }

    // 擊出的球在某一刻的位置，還沒被任何人碰到時才有意義。
    private FieldBall Batted(float time)
    {
        time = Math.Max(0, time);
        if (grounder)
        {
            float stop = speed0 / drag;
            float t = Math.Min(time, stop);
            float d = Math.Min(speed0 * t - drag * t * t / 2, Fence);
            float hop = MathF.Abs(MathF.Sin(time * 9)) * 0.5f * Math.Max(0, 1 - time / 1.2f);
            return new(direction * d, 0.12f + hop);
        }
        if (time < FlightSeconds)
        {
            float u = time / FlightSeconds;
            return new(direction * (distance * u), 1.0f * (1 - u) + 4.9f * time * (FlightSeconds - time));
        }
        if (overFence || !InPlay) return new(direction * distance, 0);
        float roll = Math.Clamp((time - FlightSeconds) / Math.Max(0.1f, rollTime), 0, 1);
        float along = Math.Min(distance + rollDistance * (1 - (1 - roll) * (1 - roll)), Fence);
        return new(direction * along, 0.9f * MathF.Abs(MathF.Sin(roll * MathF.PI * 2)) * (1 - roll));
    }

    public FieldBall Ball
    {
        get
        {
            if (ThrowInProgress)
            {
                float t = Math.Clamp((Time - throwRelease) / (throwEnds - throwRelease), 0, 1);
                float arc = Math.Min(4.5f, Vector2.Distance(throwFrom, Bag(ThrowTarget)) * 0.045f);
                return new(Vector2.Lerp(throwFrom, Bag(ThrowTarget), t), 1.7f - t * 0.5f + arc * 4 * t * (1 - t));
            }
            return HasBall ? new(positions[holder], 1.15f) : Batted(Time);
        }
    }

    public FieldBall BallAt(float time) => HasBall || ThrowInProgress ? Ball : Batted(time);

    // 接到球的那一刻：時間、手套伸出去多遠、球有多高。畫面用來決定要不要演出撲接或跳接。
    private const float ThrowStance = 0.85f;
    private int lastThrower = -1;
    // 這位守備員是不是正在做傳球動作（從引臂到收尾）。
    public bool Throwing(int index) => index == lastThrower && Time < throwStarted + ThrowStance;
    public float ThrowAge => Time - throwStarted;
    public float PickupTime { get; private set; } = -10;
    public float PickupStretch { get; private set; }
    public float PickupHeight { get; private set; }

    // 跑者快到壘包、球也正往那個壘送：滑壘。打者跑一壘是直接衝過去，不滑。
    public bool RunnerSliding(int from)
    {
        if (runners[from] is not { Moving: true } runner || runner.Target <= runner.At) return false;
        if (runner.From == 0 && runner.Target == 1) return false;
        if (runner.Target - runner.At > 0.16f) return false;
        return ThrowInProgress && ThrowTarget == runner.Target
            || HasBall && Vector2.Distance(positions[holder], Bag(runner.Target)) < 4f
            || LastThrow == runner.Target && Time - LastThrowAt < 1.5f;
    }

    // 這一刻的完整狀態（球、守備員、跑者）。重播時把一連串快照依序畫出來，不會再往前推進。
    public FieldingPlay Snapshot()
    {
        var copy = (FieldingPlay)MemberwiseClone();
        copy.positions = [.. positions];
        copy.velocities = [.. velocities];
        copy.runners = [.. runners.Select(r => r?.Copy())];
        return copy;
    }

    public Vector2 FielderAt(int index) => positions[index];
    public Vector2 FielderVelocity(int index) => velocities[index];
    public bool ReceivingThrow(int index) => ThrowInProgress && index == throwReceiver;

    // 某位守備員從所在位置出發，最早能在哪裡碰到球。
    private (float Time, Vector2 Point) Intercept(int fielder, Vector2 from, float now)
    {
        // 投手離打者近、收球動作還沒結束，反應慢也搆得短，強勁的球會從身邊穿過去。
        // 外野手離得遠，判斷球路也要多一點時間。
        float ready = Math.Max(now, planned == PlayEvent.Bunt ? (fielder == 0 ? 0.75f : 0.6f) : fielder == 0 ? 0.36f : fielder >= 6 ? 0.45f : 0.22f);
        float stretch = fielder == 0 ? 0.3f : 1.0f;
        float end = grounder ? speed0 / drag : FlightSeconds + rollTime;
        // 掃描的時間點固定在 0.05 秒的格線上。若從「現在」起算，格線每一格畫面都會位移，
        // 算出來的接球點跟著前後跳動，站在落點等球的外野手就會一直原地來回踩步。
        for (float t = MathF.Ceiling(Math.Max(now, 0.1f) / 0.05f) * 0.05f; t <= end + 0.01f; t += 0.05f)
        {
            var ball = Batted(t);
            if (ball.Height > 2.4f) continue;
            if (Vector2.Distance(from, ball.Position) <= FieldSpeed * Math.Max(0, t - ready) + stretch)
                return (t, ball.Position);
        }
        var rest = Batted(end + 1).Position;
        return (Math.Max(end, ready + Vector2.Distance(from, rest) / FieldSpeed), rest);
    }

    // 深遠的球由外野手負責，很淺的球投手與捕手也能處理，其餘交給內野手。
    private IEnumerable<int> EligibleFielders()
    {
        float depth = grounder ? Math.Min(speed0 * speed0 / (2 * drag), Fence) : distance + rollDistance;
        if (!grounder && distance >= 44) return Enumerable.Range(6, 3);
        if (depth < 26) return Enumerable.Range(0, 6);
        return grounder ? Enumerable.Range(2, 7) : Enumerable.Range(2, 4);
    }

    public void SwitchFielder()
    {
        if (!Manual || HasBall || ThrowInProgress || result is not null) return;
        var goal = Time < FlightSeconds && !grounder ? Landing : Ball.Position;
        var near = EligibleFielders().OrderBy(i => Vector2.DistanceSquared(positions[i], goal)).Take(3).ToArray();
        ActiveFielder = near[(Array.IndexOf(near, ActiveFielder) + 1) % near.Length];
        reachedBallAt = -1;
    }

    // 各壘由誰補位。處理球的人不在原本的壘上時，由旁邊的人遞補：例如一壘手去撿球，投手就跑去補一壘。
    private int CoverOf(int bag, int busy)
    {
        int second = direction.X > 0 ? 5 : 3;
        int third = busy == 4 ? 5 : 4;
        if (second == busy || second == third) second = second == 5 ? 3 : 5;
        if (second == busy) second = 0;
        return (bag % 4) switch
        {
            1 => busy == 2 ? (busy == 0 ? 3 : 0) : 2,
            2 => second,
            3 => third,
            _ => busy == 1 ? 0 : 1
        };
    }

    private float RunTime(Vector2 from, Vector2 to) => Vector2.Distance(from, to) / FieldSpeed;

    // 從某處把球傳到某個壘，含轉傳與等補位球員到位的時間。長傳比較慢。
    private float ThrowTime(Vector2 from, int bag, int thrower)
    {
        float metres = Vector2.Distance(from, Bag(bag));
        float flight = metres / ThrowSpeed * (1 + metres / 300);
        // 觸擊球要衝上前徒手抓、邊跑邊傳，比一般滾地球多花時間。
        float handling = Transfer + (thrower >= 6 ? 0.35f : 0) + (LastThrow == 0 ? buntScramble : 0);
        return Math.Max(handling + flight, RunTime(positions[CoverOf(bag, thrower)], Bag(bag)) + 0.02f);
    }

    private float TimeToReach(Runner runner) =>
        Math.Max(0, runner.StartAt - Time) + Math.Abs(runner.Target - runner.At) * BaseLength / (RunSpeed * runner.Pace);

    public bool RunnerVisible(int runnerBase)
    {
        if (planned == PlayEvent.Foul) return runnerBase != 0 && runners[runnerBase] is not null;
        return runners[runnerBase] is { Out: false } runner && !(runner.Scored && Time - runner.FinishedAt > 0.5f);
    }

    public Vector2 RunnerAt(int runnerBase)
    {
        if (runners[runnerBase] is not Runner runner || planned == PlayEvent.Foul) return Bag(runnerBase);
        float at = Math.Clamp(runner.At, 0, 4);
        int leg = Math.Min(3, (int)at);
        return Vector2.Lerp(Bag(leg), Bag(leg + 1), at - leg);
    }

    public string Instruction
    {
        get
        {
            if (ThrowInProgress) return $"傳向{BagName(ThrowTarget)}";
            if (Time - LastThrowAt < 0.6f)
                return LastThrowOut ? $"{BagName(LastThrow)}出局" : $"{BagName(LastThrow)}安全";
            if (caught) return HasBall && runners.Any(r => r is { Moving: true }) ? "接殺！跑者起跑，快傳球" : "飛球接殺";
            if (HasBall) return "已接球 · 選擇傳球壘包";
            return CanReceive ? (IsFly && Time < FlightSeconds ? "Space 接殺" : "Space 接球")
                : IsFly && Time < FlightSeconds ? "追向落點" : "追上滾動的球";
        }
    }

    // 這個壘現在傳過去有機會抓到人。
    public bool IsForceTarget(int baseNumber) => runners.Any(r => r is { Moving: true } && r.Target == baseNumber % 4 + (baseNumber == 4 ? 4 : 0)
        && r.At < r.Target);

    public void Receive()
    {
        if (!Manual || HasBall || ThrowInProgress) return;
        pickupBufferedUntil = Time + 0.34f;
    }

    public void SelectThrow(int bag)
    {
        if (!Manual || bag is < 1 or > 4 || ThrowInProgress) return;
        queuedThrow = bag;
    }

    public FieldingResult? Advance(float seconds, Vector2 movement)
    {
        if (result is not null) return result;
        if (!float.IsFinite(seconds) || seconds <= 0) return result;
        seconds = Math.Min(seconds, 0.12f);
        Span<Vector2> before = stackalloc Vector2[9];
        positions.CopyTo(before);
        Time += seconds;

        if (!InPlay)
        {
            // 全壘打與界外球沒有守備可言，跑者繞壘（或留在原地）後直接結束。
            MoveRunners(seconds);
            if (Time >= FlightSeconds + 0.25f) result = new(planned);
            TrackCamera(seconds);
            return result;
        }

        if (movement.LengthSquared() > 1) movement = Vector2.Normalize(movement);
        bool playerMoves = Manual && movement.LengthSquared() >= 0.01f;
        // 全手動時若球已經停下很久還沒人去撿，就交給最近的守備員，避免跑者無止盡地繞壘。
        if (Manual && assist == 0 && !HasBall && !ThrowInProgress && firstControlAt == float.PositiveInfinity && Time > 9) takeOver = true;
        bool automatic = !Manual || takeOver || assist > 0 && !playerMoves;

        if (ThrowInProgress && Time >= throwEnds) CompleteThrow();
        MoveFielders(seconds, movement, automatic);
        if (!HasBall && !ThrowInProgress) TryPickup(automatic);
        if (HasBall) HandleBall(seconds, movement);
        MoveRunners(seconds);
        // 兩個人不能站同一個壘：前面的人停下來了，後面跟上來的要折返。
        foreach (var ahead in runners)
        {
            if (ahead is null || ahead.Out || ahead.Scored || ahead.At != ahead.Target) continue;
            foreach (var behind in runners)
                if (behind is { Moving: true } && behind != ahead && behind.Target == (int)ahead.At && behind.At < ahead.At && !behind.Forced)
                {
                    behind.Target = (int)MathF.Floor(behind.At);
                    behind.HoldUntil = Time + 2.5f;
                }
        }
        if (HasBall) for (int bag = 1; bag <= 4; bag++)
            if (Vector2.Distance(positions[holder], Bag(bag)) < 1.6f) ResolveBag(bag);
        if (Finished()) Finish();

        for (int i = 0; i < positions.Length; i++) velocities[i] = (positions[i] - before[i]) / seconds;
        // 攻守結束後大家都停下來；畫面還會停留一下，不能讓人照著最後一刻的速度繼續原地跑。
        if (result is not null) Array.Clear(velocities);
        TrackCamera(seconds);
        return result;
    }

    private void MoveFielders(float seconds, Vector2 movement, bool automatic)
    {
        for (int i = 0; i < positions.Length; i++)
        {
            if (i == holder) continue;
            // 剛把球傳出去的人要站穩把動作做完，不會邊傳邊往回走。
            if (i == lastThrower && Time < throwStarted + ThrowStance) continue;
            Vector2 target;
            float pace = FieldSpeed;
            if (ThrowInProgress && i == throwReceiver) target = Bag(ThrowTarget);
            else if (i == ActiveFielder && !HasBall && !ThrowInProgress)
            {
                if (!automatic)
                {
                    var p = positions[i] + movement * (ManualSpeed * seconds);
                    positions[i] = new(Math.Clamp(p.X, -88, 88), Math.Clamp(p.Y, -6, Fence));
                    continue;
                }
                target = Intercept(i, positions[i], Time).Point;
                // 飛球還在空中、人已經到落點附近：站定等球，不再為了半步的差距挪動。
                if (!grounder && Time < FlightSeconds && Vector2.Distance(positions[i], target) < 0.9f) continue;
            }
            else
            {
                int busy = HasBall ? holder : ActiveFielder;
                target = Fielders[i];
                for (int bag = 1; bag <= 4; bag++) if (CoverOf(bag, busy) == i) target = Bag(bag);
                if (target == Fielders[i])
                {
                    // 沒有補位任務的人：投手往球的方向靠，外野手往球跑去支援。
                    var ball = Ball.Position;
                    if (i == 0) target = new(Math.Sign(direction.X) * 6, 16);
                    else if (i >= 6) target += Vector2.Clamp(ball - target, new(-14, -14), new(14, 14)) * 0.5f;
                }
            }
            if (Time < 0.22f) continue;
            positions[i] = MoveTo(positions[i], target, pace * seconds);
        }
    }

    private void TryPickup(bool automatic)
    {
        if (!CanReceive || Time < 0.15f) { if (!CanReceive) reachedBallAt = -1; return; }
        if (!automatic && Time > pickupBufferedUntil) return;
        bool inAir = !grounder && Time < FlightSeconds;
        if (!inAir && bobble > 0)
        {
            // 球在牆邊彈跳，要多花一點時間才能抓穩。
            if (reachedBallAt < 0) reachedBallAt = Time;
            if (Time - reachedBallAt < bobble) return;
        }
        var reached = Batted(Time);
        PickupTime = Time;
        PickupStretch = Vector2.Distance(FielderPosition, reached.Position);
        PickupHeight = reached.Height;
        holder = ActiveFielder;
        pickupAt = Time;
        firstControlAt = Math.Min(firstControlAt, Time);
        if (!inAir) return;

        // 接殺：打者出局，其他跑者要回原壘；外野夠深時三壘跑者可以等接到後起跑回本壘。
        caught = true;
        caughtAt = Time;
        runners[0]!.Out = true;
        outsMade++;
        for (int b = 1; b <= 3; b++)
        {
            if (runners[b] is not Runner runner) continue;
            runner.Forced = false; runner.Doomed = false;
            runner.Target = b;
            if (b == 3 && engine.Outs + outsMade < 3)
            {
                float home = BaseLength / (RunSpeed * 1.04f * runner.Pace);
                if (ThrowTime(positions[holder], 4, holder) > home) runner.TagUpAt = Time + 0.12f;
            }
        }
    }

    // 持球的人接下來做什麼：玩家自己選，或由電腦決定。
    private void HandleBall(float seconds, Vector2 movement)
    {
        bool playerDecides = Manual && !takeOver && assist < 2;
        if (queuedThrow != 0 && Manual && Time - pickupAt >= 0.14f)
        {
            int bag = queuedThrow;
            queuedThrow = 0;
            if (Vector2.Distance(positions[holder], Bag(bag)) > 3) { StartThrow(bag); return; }
        }
        if (playerDecides)
        {
            if (movement.LengthSquared() > 0)
            {
                var p = positions[holder] + movement * (ManualSpeed * 0.85f * seconds);
                positions[holder] = new(Math.Clamp(p.X, -88, 88), Math.Clamp(p.Y, -6, Fence));
            }
            return;
        }
        if (carryBag != 0)
        {
            positions[holder] = MoveTo(positions[holder], Bag(carryBag), FieldSpeed * seconds);
            if (Vector2.Distance(positions[holder], Bag(carryBag)) < 0.5f) carryBag = 0;
            return;
        }
        if (Time - pickupAt < 0.18f) return;
        var (target, run) = Decide();
        if (target == 0) return;
        if (run) carryBag = target;
        else StartThrow(target);
    }

    // 電腦的處理原則：能阻止得分先顧本壘；計畫中的雙殺先傳二壘再轉傳；否則抓最有把握的出局數；
    // 抓不到人時把球傳到領先跑者前方的壘，不讓他繼續推進。
    private (int Bag, bool Run) Decide()
    {
        var from = positions[holder];
        (int Bag, float Margin, bool Run) best = default;
        float bestRank = float.MinValue;
        foreach (var runner in runners)
        {
            if (runner is not { Moving: true } || runner.At > runner.Target) continue;
            int bag = runner.Target;
            // 外野手不會想把打者刺殺在一壘，那是內野安打才有的事。
            if (bag == 1 && holder >= 6) continue;
            float byThrow = Vector2.Distance(from, Bag(bag)) < 1.6f ? 0 : ThrowTime(from, bag, holder);
            float byFoot = RunTime(from, Bag(bag));
            bool run = byFoot <= byThrow;
            float margin = TimeToReach(runner) - Math.Min(byThrow, byFoot) - 0.08f;
            // 外野手要有十足把握才會直接傳去抓人。
            if (margin <= (holder >= 6 ? 0.5f : 0)) continue;
            float rank = bag == 4 ? 100
                : bag == 2 && planned == PlayEvent.DoublePlay && engine.Outs + outsMade < 2 && LastThrow == 0 ? 50
                : bag == 1 ? 20 : 10 + bag;
            if (rank > bestRank) { bestRank = rank; best = (bag, margin, run); }
        }
        if (best.Bag != 0) return (best.Bag, best.Run);

        var lead = runners.Where(r => r is { Moving: true }).OrderByDescending(r => r!.Target).FirstOrDefault();
        int hold = lead?.Target ?? (from.Length() > 50 ? 2 : 0);
        // 打者正跑向一壘時，把球回傳到二壘擋住他，而不是傳一壘。
        if (hold == 1) hold = 2;
        if (hold is 0 or > 4 || Vector2.Distance(from, Bag(hold)) < 12 || LastThrow == hold) return (0, false);
        return (hold, false);
    }

    private void StartThrow(int bag)
    {
        int thrower = holder;
        lastThrower = thrower;
        throwReceiver = CoverOf(bag, thrower);
        ThrowTarget = bag;
        throwFrom = positions[thrower];
        throwStarted = Time;
        throwRelease = Time + 0.20f;
        float metres = Vector2.Distance(throwFrom, Bag(bag));
        float flight = metres / ThrowSpeed * (1 + metres / 300) + Transfer - 0.20f + (thrower >= 6 ? 0.35f : 0)
            + (LastThrow == 0 ? buntScramble : 0);
        // 補位的人還沒到，球就等他：傳球者會算好時間，不會傳到沒人的壘包。
        throwEnds = Math.Max(throwRelease + flight, Time + RunTime(positions[throwReceiver], Bag(bag)) + 0.02f);
        holder = -1;
        carryBag = 0;
        queuedThrow = 0;
    }

    private void CompleteThrow()
    {
        int bag = ThrowTarget;
        ThrowTarget = 0;
        LastThrow = bag;
        LastThrowAt = Time;
        ActiveFielder = throwReceiver;
        positions[throwReceiver] = Bag(bag);
        holder = throwReceiver;
        pickupAt = Time;
        firstControlAt = Math.Min(firstControlAt, Time);
        LastThrowOut = ResolveBag(bag);
    }

    // 持球的人踩在壘上：正要進這個壘的跑者，被迫進壘的當場封殺；不是被迫的，還跑不到一半就折返，否則抵達時觸殺。
    private bool ResolveBag(int bag)
    {
        bool anyOut = false;
        foreach (var runner in runners)
        {
            if (runner is null) continue;
            // 被迫進壘的跑者剛好先一步踩到壘包：實際上安全，但壘審可能看成出局。
            if (!runner.Out && !runner.Scored && !runner.Judged && runner.ArrivedBag == bag && runner.ArrivedForced
                && Time - runner.ArrivedAt < CloseSeconds && runner.At < bag + 0.04f)
            {
                runner.Judged = true;
                if (Judge(runner, bag, trulyOut: false, close: true, force: true))
                {
                    runner.Out = runner.ForcedOut = true;
                    runner.At = runner.Target = bag;
                    outsMade++;
                    anyOut = true;
                    ReleaseForces(runner.From);
                }
                Announce(bag, runner.Out);
                continue;
            }
            if (!runner.Moving || runner.Target != bag || runner.At >= runner.Target) continue;
            if (runner.Forced)
            {
                bool tight = TimeToReach(runner) < CloseSeconds;
                if (!Judge(runner, bag, trulyOut: true, tight, force: true))
                {
                    // 壘審看成跑者先到：他安全上壘。
                    runner.Forced = false; runner.Judged = true;
                    Announce(bag, false);
                    continue;
                }
                runner.Out = runner.ForcedOut = true;
                outsMade++;
                anyOut = true;
                ReleaseForces(runner.From);
                Announce(bag, true);
            }
            else if (runner.At - MathF.Floor(runner.At) < 0.5f && runner.TagUpAt < 0 && !runner.Doomed)
            {
                runner.Target = (int)MathF.Floor(runner.At);
                runner.HoldUntil = Time + 2.5f;
            }
            else if (!runner.Judged)
            {
                // 觸殺要接球後再碰到人，跑者只差一步時來不及。
                float gap = TimeToReach(runner);
                runner.Judged = true;
                runner.CloseTag = MathF.Abs(gap - 0.35f) < CloseSeconds;
                runner.Doomed = Judge(runner, bag, gap > 0.35f, runner.CloseTag, force: false);
            }
        }
        return anyOut;
    }

    // 壘審的判決：差距明顯時一定判對，差一點時有機率看錯。回傳壘審喊的是不是出局。
    private bool Judge(Runner runner, int bag, bool trulyOut, bool close, bool force)
    {
        bool calledOut = close && umpire.NextDouble() < MissRate ? !trulyOut : trulyOut;
        if (close) this.close = new BaseCall(bag, runner.From, calledOut, trulyOut, force);
        return calledOut;
    }

    private void Announce(int bag, bool isOut) => Call = (bag, isOut, ++callSerial);

    // 後面的跑者出局後，前面的人就不再被迫進壘。
    private void ReleaseForces(int retiredFrom)
    {
        foreach (var runner in runners)
            if (runner is not null && runner.From > retiredFrom) runner.Forced = false;
    }

    private void MoveRunners(float seconds)
    {
        // 平飛或高飛球落地沒被接到：原本在觀望的跑者開始跑。
        bool landed = !grounder && !caught && Time >= FlightSeconds;
        foreach (var runner in runners.OrderByDescending(r => r?.At ?? -1))
        {
            if (runner is null || runner.Out || runner.Scored) continue;
            if (runner.At == runner.Target || runner.Leading)
            {
                if (overFence || !InPlay) continue;
                if (runner.TagUpAt >= 0)
                {
                    if (Time < runner.TagUpAt) continue;
                    runner.TagUpAt = -1; runner.Target = runner.From + 1; runner.StartAt = Time;
                    continue;
                }
                if (caught) { runner.Leading = false; continue; }
                if (!grounder && !landed && !sureHit) continue;
                int next = (int)MathF.Floor(runner.At) + 1;
                if (next > 4) continue;
                bool atOwnBase = MathF.Floor(runner.At) == runner.From && runner.Safe == runner.From;
                bool mustGo = atOwnBase && runner.From > 0 && engine.IsForceAt(next) && landed;
                if (mustGo || Time >= runner.HoldUntil && WorthTrying(runner, next))
                {
                    runner.Forced = mustGo;
                    runner.Target = next;
                    runner.Leading = false;
                    if (atOwnBase) runner.StartAt = Math.Max(runner.StartAt, Time);
                }
                continue;
            }
            if (Time < runner.StartAt) continue;
            float step = RunSpeed * runner.Pace * seconds / BaseLength;
            if (runner.Target > runner.At)
            {
                runner.At = Math.Min(runner.Target, runner.At + step);
                if (runner.At < runner.Target) continue;
                if (runner.Doomed && HasBall && Vector2.Distance(positions[holder], Bag(runner.Target)) < 2.4f)
                {
                    runner.Out = true;
                    outsMade++;
                    ReleaseForces(runner.From);
                    Announce(runner.Target, true);
                    continue;
                }
                if (runner.CloseTag) { runner.CloseTag = false; Announce(runner.Target, false); }
                runner.ArrivedAt = Time; runner.ArrivedBag = runner.Target; runner.ArrivedForced = runner.Forced;
                runner.Judged = false;
                runner.Doomed = false; runner.Forced = false;
                runner.Safe = Math.Max(runner.Safe, runner.Target);
                if (runner.Target >= 4) { runner.Scored = true; runner.FinishedAt = Time; }
            }
            else runner.At = Math.Max(runner.Target, runner.At - step);
        }
    }

    // 跑者要不要多搶一個壘：估計球多久會到那個壘，比自己慢才跑。
    private bool WorthTrying(Runner runner, int next)
    {
        // 前面的壘有人停著就不能去；前面的人還在跑則先跟上，他若停下來自己再折返。
        if (runners.Any(r => r is not null && r != runner && !r.Out && !r.Scored && r.At == next && r.Target == next))
            return false;
        if (next == 1) return true;
        // 打者上壘後要多搶一個壘，得有明顯的餘裕；原本就是長打的球則照常判斷。
        float caution = runner.From == 0 && planned is not (PlayEvent.Double or PlayEvent.Triple) ? 0.9f : 0.25f;
        float mine = (next - runner.At) * BaseLength / (RunSpeed * runner.Pace) + (runner.At == MathF.Floor(runner.At) || runner.Leading ? 0.2f : 0);
        float ball;
        if (ThrowInProgress)
            ball = throwEnds - Time + (ThrowTarget == next ? 0 : Transfer + Vector2.Distance(Bag(ThrowTarget), Bag(next)) / ThrowSpeed);
        else if (HasBall) ball = ThrowTime(positions[holder], next, holder);
        else
        {
            var (when, where) = Intercept(ActiveFielder, positions[ActiveFielder], Time);
            ball = Math.Max(0, when - Time) + bobble + ThrowTime(where, next, ActiveFielder);
            // 內野手面前的滾地球，沒被迫的跑者不冒險。
            if (grounder && where.Length() < 42) return false;
        }
        return mine + caution < ball;
    }

    private bool Finished()
    {
        if (engine.Outs + outsMade >= 3) return true;
        if (Time >= PlayDeadline) return true;
        if (ThrowInProgress || !HasBall) return false;
        if (runners.Any(r => r is { Moving: true } || r is { TagUpAt: >= 0 })) return false;
        // 球在手上、所有人都停了：稍等一下讓玩家或電腦有機會再處理，沒有動作就結束。
        return Time - pickupAt >= (Manual && assist < 2 && !takeOver ? 0.7f : 0.45f) && carryBag == 0 && queuedThrow == 0;
    }

    private void Finish()
    {
        var fates = new List<RunnerFate>();
        foreach (var runner in runners)
        {
            if (runner is null) continue;
            int reached = runner.Scored ? 4 : Math.Clamp((int)MathF.Floor(runner.At + 0.001f), runner.From, 3);
            fates.Add(new RunnerFate(runner.From, runner.Out ? 0 : reached, runner.Out,
                runner.ForcedOut || runner.From == 0 && runner.Out && !caught && runner.Safe == 0));
        }
        var batter = runners[0]!;
        int batterBase = batter.Out ? 0 : Math.Clamp((int)MathF.Floor(batter.At + 0.001f), 1, 4);
        bool forceOnBases = runners.Any(r => r is { ForcedOut: true, From: > 0 });
        bool scored = runners.Any(r => r is { Scored: true });
        // 打者安全上壘後才在搶下一個壘時出局，仍然算安打。
        bool stretched = batter.Out && batter.Safe >= 1 && !caught;
        if (stretched) batterBase = batter.Safe;
        bool hit = (!batter.Out || stretched) && !forceOnBases;
        bool sacrifice = caught && scored;
        // 犧牲觸擊：打者出局，換來跑者推進。
        bool sacrificeBunt = planned == PlayEvent.Bunt && batter.Out && !stretched && !caught
            && runners.Any(r => r is { From: > 0, Out: false } && (r.Scored || r.Safe > r.From));
        PlayEvent play = caught ? (sacrifice ? PlayEvent.SacrificeFly : PlayEvent.FlyOut)
            : batter.Out && !stretched ? (outsMade >= 2 ? PlayEvent.DoublePlay : PlayEvent.GroundOut)
            : hit ? batterBase switch { 1 => PlayEvent.Single, 2 => PlayEvent.Double, 3 => PlayEvent.Triple, _ => PlayEvent.HomeRun }
            : PlayEvent.GroundOut;
        string summary = caught
            ? outsMade >= 2 ? "飛球接殺後再抓到跑者，雙殺" : sacrifice ? "高飛犧牲打，跑者回本壘" : "飛球接殺"
            : sacrificeBunt ? "犧牲觸擊成功，跑者推進"
            : batter.Out && !stretched ? (outsMade >= 2 ? "滾地球雙殺" : planned == PlayEvent.Bunt ? "觸擊出局" : "滾地球出局")
            : hit ? batterBase switch { 1 => planned == PlayEvent.Bunt ? "觸擊安打" : "一壘安打", 2 => "二壘安打", 3 => "三壘安打", _ => "場內全壘打" }
                + (stretched ? "，搶攻下一個壘出局" : runners.Any(r => r is { Out: true, From: > 0 }) ? "，跑者出局" : "")
            : outsMade >= 2 ? "野手選擇，雙殺" : "野手選擇，跑者被封殺";
        // 差一點的判決如果判錯，另外算出重播後應有的結果，供挑戰成功時改判。
        PlayResolution? corrected = null;
        if (close is { Missed: true } c)
        {
            var revised = fates.Select(f => f.From != c.From ? f
                : c.TrulyOut ? new RunnerFate(f.From, 0, true, c.Force) : new RunnerFate(f.From, c.Bag, false, false)).ToList();
            bool coherent = engine.Outs + revised.Count(f => f.Out) <= 3
                && revised.Where(f => !f.Out && f.To is >= 1 and <= 3).GroupBy(f => f.To).All(g => g.Count() == 1);
            if (coherent)
            {
                var atBat = revised.First(f => f.From == 0);
                bool revisedHit = !caught && (!atBat.Out || stretched) && !revised.Any(f => f.Out && f.Force && f.From > 0);
                corrected = new PlayResolution(
                    $"重播改判：{BagName(c.Bag)}{(c.TrulyOut ? "出局" : "安全上壘")}", revised, revisedHit,
                    revisedHit ? Math.Max(1, atBat.Out ? batterBase : atBat.To) : 0, sacrifice, sacrificeBunt && atBat.Out);
            }
            else close = null;
        }
        result = new(play, Resolution: new PlayResolution(summary, fates, hit, hit ? batterBase : 0, sacrifice, sacrificeBunt),
            Close: close, Corrected: corrected);
    }

    private void TrackCamera(float seconds)
    {
        var ball = Ball.Position;
        var focus = ThrowInProgress ? Vector2.Lerp(ball, Bag(ThrowTarget), 0.13f)
            : HasBall ? ball : Vector2.Lerp(ball, Landing, 0.18f);
        float separation = Manual ? Vector2.Distance(ball, FielderPosition) : 0;
        if (Manual) focus = Vector2.Lerp(focus, FielderPosition, Time < 0.8f ? 0.24f : 0.42f);
        focus = Vector2.Clamp(focus, new(-53, 24), new(53, 109));
        float blend = 1 - MathF.Exp(-seconds * 6);
        CameraFocus = Vector2.Lerp(CameraFocus, focus, blend);
        CameraSeparation += (separation - CameraSeparation) * blend;
    }

    private static Vector2 MoveTo(Vector2 current, Vector2 goal, float distance)
    {
        var vector = goal - current;
        float length = vector.Length();
        return length <= distance || length < 0.0001f ? goal : current + vector / length * distance;
    }
}
