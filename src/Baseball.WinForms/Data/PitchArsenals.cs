using Baseball.Services;

namespace Baseball.WinForms.Data;

// 一位投手的球種（照使用比例排列，最多五種）、各球種的使用比例與均速，以及直球均速。
// Real 為 false 代表查不到資料，用的是通用設定。
public sealed record Arsenal(IReadOnlyList<PitchSpec> Pitches, int FastballKph, bool Real)
{
    public IReadOnlyList<PitchKind> Kinds { get; } = Pitches.Select(p => p.Kind).ToArray();
    public int KphOf(PitchKind kind) => Pitches.FirstOrDefault(p => p.Kind == kind) is { Kph: > 0 } spec
        ? spec.Kph : FastballKph - Pitch.SlowerThanFastball(kind);
}

// 各投手的真實球種與球速。資料來源與說明見 docs/投手球種與球速.md。
public static partial class PitchArsenals
{
    private static readonly (PitchKind Kind, double Share)[] Generic =
    [
        (PitchKind.Fastball, 50), (PitchKind.Slider, 18), (PitchKind.Curve, 12), (PitchKind.Changeup, 12), (PitchKind.Forkball, 8)
    ];
    private static readonly Dictionary<string, Arsenal> Cache = [];

    // 查不到的投手用通用設定：五種球，直球均速由綜合能力估計，其他球種依一般速差換算。
    public static Arsenal Of(PitcherInfo pitcher)
    {
        if (Known.TryGetValue(pitcher.Name, out var real)) return real;
        string key = $"{pitcher.Name}/{pitcher.Skill}";
        if (Cache.TryGetValue(key, out var made)) return made;
        int fastball = 138 + (int)(pitcher.Skill * 0.16);
        return Cache[key] = new Arsenal(
            Generic.Select(g => new PitchSpec(g.Kind, g.Share, fastball - Pitch.SlowerThanFastball(g.Kind))).ToArray(), fastball, false);
    }

    private static Arsenal A(int fastballKph, params (PitchKind Kind, double Share, int Kph)[] pitches) =>
        new(pitches.Select(p => new PitchSpec(p.Kind, p.Share, p.Kph)).ToArray(), fastballKph, true);
}
