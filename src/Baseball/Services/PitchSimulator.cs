namespace Baseball.Services;

public enum PitchKind { Fastball, Slider, Curve, Changeup, Forkball, Sinker, Cutter, Sweeper, Knuckleball }

// 投手的一種球：Share 是他投這種球的比例，Kph 是這種球的均速。
public readonly record struct PitchSpec(PitchKind Kind, double Share, int Kph);

// 一球的投球內容。X、Y 為球心相對好球帶的位置，-1～1 之間代表球心在好球帶內。
public readonly record struct Pitch(PitchKind Kind, int SpeedKph, double X, double Y)
{
    // 好球帶半寬、半高與棒球半徑，單位公尺。
    public const double ZoneHalfWidth = 0.216, ZoneHalfHeight = 0.35, BallRadius = 0.0366;

    // 球的表面到好球帶邊界的距離（公尺）：負值代表球有碰到好球帶，正值代表整顆球都在外面。
    public double ZoneGap
    {
        get
        {
            double dx = (Math.Abs(X) - 1) * ZoneHalfWidth, dy = (Math.Abs(Y) - 1) * ZoneHalfHeight;
            double outside = Math.Sqrt(Math.Max(dx, 0) * Math.Max(dx, 0) + Math.Max(dy, 0) * Math.Max(dy, 0));
            return (outside > 0 ? outside : Math.Max(dx, dy)) - BallRadius;
        }
    }

    // 依照規則：球的任何一部分通過好球帶就是好球，不必球心進去。
    public bool InZone => ZoneGap <= 0;

    public string KindName => NameOf(Kind);

    public static string NameOf(PitchKind kind) => kind switch
    {
        PitchKind.Fastball => "直球",
        PitchKind.Slider => "滑球",
        PitchKind.Curve => "曲球",
        PitchKind.Changeup => "變速球",
        PitchKind.Forkball => "指叉球",
        PitchKind.Sinker => "伸卡球",
        PitchKind.Cutter => "卡特球",
        PitchKind.Sweeper => "橫掃球",
        _ => "蝴蝶球"
    };

    // 各球種比同一位投手的直球慢多少（公里／小時）。
    public static int SlowerThanFastball(PitchKind kind) => kind switch
    {
        PitchKind.Fastball => 0, PitchKind.Sinker => 2, PitchKind.Cutter => 7, PitchKind.Slider => 13,
        PitchKind.Forkball => 13, PitchKind.Changeup => 15, PitchKind.Sweeper => 16, PitchKind.Curve => 26,
        _ => 35
    };
}

public sealed class PitchSimulator
{
    // 揮棒與進壘時間相差超過此毫秒數就完全碰不到球。
    public const double MaxTimingErrorMs = 170;

    private readonly Random random;
    public PitchSimulator(Random? random = null) => this.random = random ?? new Random();

    // 主控台版使用：只看揮棒與否和打者能力。
    public PlayEvent Pitch(bool swing, int skill)
    {
        if (!swing) return random.NextDouble() < 0.4 ? PlayEvent.Ball : PlayEvent.Strike;
        double roll = random.NextDouble();
        // 能力提高時，安打區間增加；這是教學用機率，並非真實球員模型。
        double hitChance = 0.15 + skill * 0.003;
        if (roll < hitChance)
        {
            double hit = random.NextDouble();
            return hit < 0.65 ? PlayEvent.Single : hit < 0.87 ? PlayEvent.Double
                : hit < 0.92 ? PlayEvent.Triple : PlayEvent.HomeRun;
        }
        double remaining = (roll - hitChance) / (1 - hitChance);
        return remaining < 0.35 ? PlayEvent.Strike : remaining < 0.55 ? PlayEvent.Foul
            : remaining < 0.8 ? PlayEvent.GroundOut : PlayEvent.FlyOut;
    }

    // 視窗版使用：先決定這一球的球種、球速與進壘點。投手能力愈高，進好球帶的比例與球速愈高。
    // control 有值時由它決定進好球帶的比例，否則沿用綜合能力。
    // repertoire：這位投手的球種、使用比例與各球種均速，電腦照比例配球；slowerKph：疲勞掉的球速。
    // 沒給 repertoire 時用通用的配球與由能力估計的球速。
    public Pitch NextPitch(int pitcherSkill, int control = -1, IReadOnlyList<PitchSpec>? repertoire = null, int slowerKph = 0)
    {
        double kindRoll = random.NextDouble();
        PitchKind kind;
        int speed;
        if (repertoire is { Count: > 0 })
        {
            double pick = kindRoll * repertoire.Sum(p => p.Share);
            var chosen = repertoire[^1];
            foreach (var spec in repertoire)
            {
                if ((pick -= spec.Share) >= 0) continue;
                chosen = spec;
                break;
            }
            kind = chosen.Kind;
            speed = chosen.Kph - slowerKph + random.Next(-2, 3);
        }
        else
        {
            kind = kindRoll < 0.5 ? PitchKind.Fastball : kindRoll < 0.68 ? PitchKind.Slider
                : kindRoll < 0.8 ? PitchKind.Curve : kindRoll < 0.92 ? PitchKind.Changeup : PitchKind.Forkball;
            speed = Speed(kind, pitcherSkill);
        }

        double x, y;
        if (random.NextDouble() < (control >= 0 ? 0.46 + control * 0.0022 : 0.54 + pitcherSkill * 0.001))
        {
            // 包含只有球皮擦到邊的好球。
            x = Between(-1.12, 1.12);
            y = Between(-1.07, 1.07);
        }
        else if (random.NextDouble() < 0.5)
        {
            x = Between(1.19, 1.6) * Sign();
            y = Between(-1.3, 1.3);
        }
        else
        {
            x = Between(-1.3, 1.3);
            y = Between(1.12, 1.6) * Sign();
        }
        return new Pitch(kind, speed, x, y);
    }

    // 視窗版使用：依好壞球、揮棒時機與雙方能力決定事件；timingErrorMs 為 null 代表不揮棒。
    // 這裡只產生事件，壘包、計分等規則仍由 GameEngine.Apply() 判定。機率為遊戲用途，並非真實球員模型。
    // windowMs：揮棒時機的容許誤差；hitBonus：安打機率的加減（難度調整用）。
    // power：強力揮棒，時機要更準、較容易揮空，但打中時長打與全壘打明顯變多。
    public PlayEvent Resolve(Pitch pitch, double? timingErrorMs, int batterSkill, int pitcherSkill,
        bool canDoublePlay, bool canSacrificeFly, double windowMs = MaxTimingErrorMs, double hitBonus = 0, bool power = false,
        int batterPower = -1)
    {
        if (timingErrorMs is not double error) return pitch.InZone ? PlayEvent.Strike : PlayEvent.Ball;

        double quality = 1 - Math.Abs(error) / (power ? windowMs * 0.7 : windowMs);
        if (quality <= 0) return PlayEvent.Strike;

        double contact = (0.62 + 0.38 * quality) * (pitch.InZone ? 1 : 0.6)
            * (0.92 + (batterSkill - pitcherSkill) * 0.004) * (power ? 0.9 : 1);
        if (random.NextDouble() > contact) return PlayEvent.Strike;
        if (random.NextDouble() < 0.24 + (1 - quality) * 0.3) return PlayEvent.Foul;

        double hitChance = 0.15 + batterSkill * 0.0026 + quality * 0.12 - pitcherSkill * 0.0012
            - (pitch.InZone ? 0 : 0.08) + hitBonus;
        if (random.NextDouble() < hitChance)
        {
            // 有長打能力值時以它決定全壘打的機率，否則沿用綜合能力。
            double homeRun = 0.012 + Math.Max(0, (batterPower >= 0 ? batterPower : batterSkill) - 45) * 0.0018 + Math.Pow(quality, 3) * 0.07;
            if (power) homeRun = homeRun * 2.4 + 0.04;
            double roll = random.NextDouble();
            if (roll < homeRun) return PlayEvent.HomeRun;
            if (roll < homeRun + 0.025) return PlayEvent.Triple;
            if (roll < homeRun + 0.025 + (power ? 0.32 : 0.2)) return PlayEvent.Double;
            return PlayEvent.Single;
        }

        if (random.NextDouble() < 0.52)
            return canDoublePlay && random.NextDouble() < 0.4 ? PlayEvent.DoublePlay : PlayEvent.GroundOut;
        return canSacrificeFly && random.NextDouble() < 0.65 ? PlayEvent.SacrificeFly : PlayEvent.FlyOut;
    }

    public Pitch AimPitch(PitchKind kind, int pitcherSkill, double x, double y, double releaseError, int control = -1, int kph = 0)
    {
        double mistake = Math.Clamp(Math.Abs(releaseError) / 360, 0, 1);
        double spread = 0.10 + (100 - (control >= 0 ? control : pitcherSkill)) * 0.0015 + mistake * 1.18;
        return new Pitch(kind, (kph > 0 ? kph + random.Next(-2, 3) : Speed(kind, pitcherSkill)) - (int)(mistake * 5),
            x + Between(-spread, spread), y + Between(-spread, spread));
    }

    // timingSpread 大於 1 時電腦打者的揮棒時機更不準。
    public double? OpponentSwing(Pitch pitch, int batterSkill, int strikes, double releaseQuality, double timingSpread = 1)
    {
        double distance = Math.Max(Math.Abs(pitch.X), Math.Abs(pitch.Y));
        double chase = Math.Clamp(0.44 - Math.Max(0, distance - 1) * 0.36, 0.09, 0.44);
        double swing = pitch.InZone ? (strikes == 2 ? 0.92 : 0.77) : chase + strikes * 0.045;
        if (random.NextDouble() > swing) return null;
        double speedFactor = Math.Clamp((pitch.SpeedKph - 115) * 0.55, 0, 27);
        double range = 107 - batterSkill * 0.43 + speedFactor + releaseQuality * 35;
        range *= timingSpread;
        return Between(-range, range);
    }

    public bool Chance(double probability) => random.NextDouble() < probability;

    // 觸擊：好球帶內大多能點進場內，壞球不好點。兩好球後點成界外算三振。
    public PlayEvent ResolveBunt(Pitch pitch, int batterSkill, int strikes)
    {
        double fair = (pitch.InZone ? 0.66 : 0.30) + (batterSkill - 55) * 0.003;
        double foul = pitch.InZone ? 0.22 : 0.28;
        double roll = random.NextDouble();
        if (roll < fair) return PlayEvent.Bunt;
        if (roll < fair + foul) return strikes >= 2 ? PlayEvent.Strike : PlayEvent.Foul;
        return PlayEvent.Strike;
    }

    // 盜壘成功率：看跑者腳程，盜三壘較難；變化球與壞球讓捕手不好傳，直球與好球則相反。
    public bool StealSucceeds(int runnerSpeed, Pitch pitch, int toBase)
    {
        double chance = 0.50 + (runnerSpeed - 50) * 0.013 - (toBase == 3 ? 0.12 : 0)
            + (pitch.Kind == PitchKind.Fastball ? -0.05 : 0.06) + (pitch.InZone ? 0 : 0.04);
        return random.NextDouble() < Math.Clamp(chance, 0.15, 0.93);
    }

    private int Speed(PitchKind kind, int skill)
    {
        int baseSpeed = kind switch
        {
            PitchKind.Fastball => 138, PitchKind.Slider => 124, PitchKind.Curve => 108,
            PitchKind.Changeup => 118, _ => 122
        };
        return baseSpeed + (int)(skill * 0.16) + random.Next(-2, 4);
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);
    private int Sign() => random.Next(2) == 0 ? -1 : 1;
}
