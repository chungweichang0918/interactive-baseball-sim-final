using Baseball.Models;

namespace Baseball.WinForms.Data;

// Skill 綜合能力；Role 先發、中繼或終結；Control 控球，愈高愈不會失投；Stamina 體力，決定能投多久。
public sealed record PitcherInfo(int Number, string Name, int Skill, bool ThrowsLeft = false,
    string Role = "先發", int Control = 65, int Stamina = 70)
{
    public string HandLabel => ThrowsLeft ? "左投" : "右投";
    public bool IsStarter => Role == "先發";
    public override string ToString() => $"#{Number} {Name} · {Role} · {HandLabel} · {Skill}";
}

// 球隊的顯示資料。徽章一律由程式以隊色與單字繪製，不使用各隊官方標誌。
public sealed record TeamInfo(
    string Name, string ShortName, string Emblem, Color Primary, Color Secondary, Color OnPrimary,
    IReadOnlyList<PitcherInfo> Pitchers)
{
    public override string ToString() => Name;
}

// 中華職棒六隊名單。姓名、背號與投打慣用手依 2026 球季結束時的名單；每隊 14 名野手（前九人是預設先發）與 12 名投手（4 名先發、8 名後援）。
// 能力值由 2026 例行賽成績換算（打擊率、長打率、全壘打、盜壘、防禦率、三振、保送、局數），
// 換算方式與原始數字見 docs/2026名單與成績.md；它們是遊戲用的估計值，不是官方評比。未標打擊側的球員在遊戲中視為右打。
public static class CpblLeague
{
    // 名單內容改動時要換一個值，已存檔的六隊名單才會在下次載入時更新。
    public const string RosterVersion = "2026-final-5";

    // Skill 是存進球員資料的綜合打擊能力；Contact 擊球、Power 長打、Speed 腳程另供比賽判定使用。
    private sealed record Batter(int Number, string Name, int Skill, BattingSide Side = BattingSide.Unspecified,
        int Contact = 55, int Power = 50, int Speed = 50, string Position = "");

    public sealed record BatterRating(int Contact, int Power, int Speed, string Position);
    private static readonly BatterRating Average = new(55, 50, 50, "");

    // 依球隊與背號查球員的細項能力；自訂球員或查不到的人用平均值。
    public static BatterRating RatingOf(Player player)
    {
        var team = Rosters.FirstOrDefault(r => r.Team.Name == player.TeamName);
        var found = team.Batters?.FirstOrDefault(b => b.Number == player.Number && b.Name == player.Name);
        return found is null ? Average : new(found.Contact, found.Power, found.Speed, found.Position);
    }

    private static readonly (TeamInfo Team, Batter[] Batters)[] Rosters =
    [
        (new TeamInfo("中信兄弟", "兄弟", "兄", Color.FromArgb(245, 190, 20), Color.FromArgb(30, 30, 34), Color.FromArgb(30, 30, 34),
            [new(32, "羅戈", 71, false, "先發", 71, 91),
             new(30, "勝騎士", 75, false, "先發", 83, 91),
             new(46, "德保拉", 72, true, "先發", 85, 80),
             new(33, "鄭浩均", 53, false, "先發", 56, 79),
             new(21, "李振昌", 64, false, "終結", 64, 38),
             new(58, "呂彥青", 79, true, "中繼", 79, 42),
             new(62, "陳琥", 75, false, "中繼", 47, 43),
             new(20, "江忠城", 80, false, "中繼", 55, 41),
             new(50, "蔡齊哲", 74, false, "中繼", 52, 39),
             new(49, "余謙", 50, false, "中繼", 73, 37),
             new(55, "曾品洋", 86, false, "中繼", 35, 36),
             new(14, "魏碩成", 50, true, "中繼", 35, 36)]),
        [
            new(28, "張仁瑋", 65, BattingSide.Right, 72, 53, 62, "內野"),
            new(9, "王威晨", 61, BattingSide.Left, 69, 47, 52, "內野"),
            new(90, "江坤宇", 60, BattingSide.Right, 66, 48, 48, "內野"),
            new(39, "詹子賢", 56, BattingSide.Right, 58, 52, 45, "外野"),
            new(29, "陳俊秀", 58, BattingSide.Right, 57, 59, 45, "內野"),
            new(92, "岳政華", 53, BattingSide.Left, 47, 65, 51, "外野"),
            new(66, "黃韋盛", 61, BattingSide.Right, 65, 53, 51, "內野"),
            new(65, "高宇杰", 60, BattingSide.Right, 68, 45, 47, "捕手"),
            new(98, "岳東華", 60, BattingSide.Left, 63, 55, 49, "內野"),
            new(4, "張士綸", 69, BattingSide.Left, 81, 48, 67, "內野"),
            new(88, "宋晟睿", 62, BattingSide.Right, 58, 68, 59, "外野"),
            new(1, "曾頌恩", 70, BattingSide.Right, 67, 77, 47, "外野"),
            new(61, "王政順", 46, BattingSide.Left, 53, 34, 45, "內野"),
            new(13, "許庭綸", 43, BattingSide.Right, 34, 59, 45, "外野")
        ]),
        (new TeamInfo("統一7-ELEVEn獅", "統一", "獅", Color.FromArgb(240, 125, 15), Color.FromArgb(0, 105, 75), Color.White,
            [new(50, "布雷克", 86, false, "先發", 84, 90),
             new(87, "喬登", 88, false, "先發", 55, 83),
             new(42, "獅帝芬", 76, false, "先發", 59, 86),
             new(88, "銳力獅", 78, false, "先發", 78, 77),
             new(29, "鍾允華", 79, false, "終結", 59, 43),
             new(28, "高塩將樹", 82, false, "中繼", 61, 42),
             new(37, "邱浩鈞", 77, false, "中繼", 36, 39),
             new(57, "吳承諭", 80, false, "中繼", 72, 40),
             new(30, "李其峰", 74, false, "中繼", 48, 38),
             new(62, "李軍", 72, true, "中繼", 49, 37),
             new(33, "鄭澔", 62, true, "中繼", 46, 37),
             new(41, "王鏡銘", 76, false, "中繼", 66, 34)]),
        [
            new(24, "陳傑憲", 72, BattingSide.Left, 79, 58, 53, "外野"),
            new(14, "邱智呈", 56, BattingSide.Left, 58, 53, 55, "外野"),
            new(32, "蘇智傑", 65, BattingSide.Left, 58, 79, 52, "外野"),
            new(35, "潘傑楷", 67, BattingSide.Left, 74, 54, 51, "內野"),
            new(2, "林子豪", 60, BattingSide.Left, 62, 56, 47, "內野"),
            new(73, "陳聖平", 55, BattingSide.Left, 51, 63, 51, "內野"),
            new(8, "朱迦恩", 67, BattingSide.Left, 67, 68, 54, "外野"),
            new(65, "陳重羽", 63, BattingSide.Right, 74, 43, 54, "捕手"),
            new(67, "林泓弦", 46, BattingSide.Left, 50, 40, 46, "內野"),
            new(38, "張皓崴", 59, BattingSide.Left, 67, 44, 61, "內野"),
            new(6, "李丞齡", 58, BattingSide.Right, 51, 70, 47, "外野"),
            new(25, "林培緯", 60, BattingSide.Right, 68, 46, 45, "內野"),
            new(13, "陳鏞基", 56, BattingSide.Right, 64, 42, 50, "內野"),
            new(4, "張翔", 51, BattingSide.Right, 50, 54, 45, "捕手")
        ]),
        (new TeamInfo("樂天桃猿", "樂天", "猿", Color.FromArgb(150, 25, 50), Color.FromArgb(235, 235, 235), Color.White,
            [new(49, "威能帝", 80, false, "先發", 81, 83),
             new(23, "艾菩樂", 76, false, "先發", 78, 90),
             new(44, "曾家輝", 77, false, "先發", 67, 84),
             new(19, "陳克羿", 65, false, "先發", 57, 78),
             new(17, "陳冠宇", 85, true, "終結", 58, 43),
             new(22, "朱承洋", 77, false, "終結", 72, 36),
             new(0, "蘇俊璋", 84, false, "中繼", 72, 41),
             new(64, "王志煊", 76, true, "中繼", 47, 36),
             new(77, "莊昕諺", 82, false, "中繼", 59, 41),
             new(1, "舒治浩", 60, false, "中繼", 39, 38),
             new(54, "林子崴", 81, true, "中繼", 72, 50),
             new(46, "邱駿威", 70, false, "中繼", 65, 40)]),
        [
            new(98, "陳晨威", 70, BattingSide.Left, 73, 63, 71, "外野"),
            new(15, "林子偉", 55, BattingSide.Left, 56, 52, 68, "內野"),
            new(39, "林立", 61, BattingSide.Right, 68, 48, 52, "內野"),
            new(74, "威克", 66, BattingSide.Right, 50, 96, 56, "外野"),
            new(5, "梁家榮", 57, BattingSide.Left, 61, 49, 47, "內野"),
            new(11, "林泓育", 58, BattingSide.Right, 59, 56, 45, "捕手"),
            new(95, "李勛傑", 56, BattingSide.Right, 49, 69, 45, "內野"),
            new(94, "馬傑森", 60, BattingSide.Right, 66, 50, 47, "內野"),
            new(2, "宋嘉翔", 38, BattingSide.Left, 35, 44, 45, "捕手"),
            new(6, "林承飛", 38, BattingSide.Right, 34, 46, 45, "內野"),
            new(65, "林政華", 54, BattingSide.Left, 56, 49, 59, "外野"),
            new(66, "何品室融", 36, BattingSide.Left, 30, 46, 58, "外野"),
            new(79, "林智平", 54, BattingSide.Right, 60, 42, 45, "內野"),
            new(56, "劉子杰", 52, BattingSide.Right, 55, 45, 45, "內野")
        ]),
        (new TeamInfo("富邦悍將", "富邦", "悍", Color.FromArgb(0, 70, 150), Color.FromArgb(200, 215, 235), Color.White,
            [new(44, "魔力藍", 74, true, "先發", 71, 88),
             new(69, "鈴木駿輔", 81, false, "先發", 71, 84),
             new(66, "李東洺", 77, false, "先發", 53, 82),
             new(12, "江國豪", 75, false, "先發", 47, 73),
             new(60, "曾峻岳", 91, false, "終結", 70, 43),
             new(19, "張奕", 86, false, "中繼", 64, 44),
             new(13, "廖任磊", 52, false, "中繼", 40, 41),
             new(94, "林栚呈", 69, false, "中繼", 55, 40),
             new(32, "賴鴻誠", 53, true, "中繼", 54, 38),
             new(38, "李吳永勤", 54, true, "中繼", 43, 37),
             new(17, "李建勳", 59, false, "中繼", 49, 38),
             new(34, "王浩原", 58, false, "中繼", 43, 34)]),
        [
            new(29, "申皓瑋", 58, BattingSide.Right, 60, 53, 51, "外野"),
            new(2, "林澤彬", 64, BattingSide.Left, 76, 43, 52, "內野"),
            new(99, "張育成", 76, BattingSide.Right, 67, 93, 55, "內野"),
            new(46, "范國宸", 70, BattingSide.Right, 66, 78, 47, "內野"),
            new(14, "王苡丞", 56, BattingSide.Left, 53, 62, 50, "內野"),
            new(95, "戴培峰", 46, BattingSide.Left, 47, 44, 46, "捕手"),
            new(5, "王念好", 52, BattingSide.Right, 44, 68, 48, "內野"),
            new(25, "林書逸", 47, BattingSide.Left, 50, 42, 48, "外野"),
            new(97, "池恩齊", 44, BattingSide.Left, 47, 38, 62, "內野"),
            new(78, "董子恩", 58, BattingSide.Right, 65, 46, 48, "內野"),
            new(6, "葉子霆", 41, BattingSide.Right, 43, 38, 57, "內野"),
            new(82, "孔念恩", 62, BattingSide.Left, 68, 50, 59, "外野"),
            new(0, "童堉誠", 50, BattingSide.Left, 55, 40, 54, "外野"),
            new(85, "劉俊豪", 36, BattingSide.Left, 39, 30, 45, "內野")
        ]),
        (new TeamInfo("味全龍", "味全", "龍", Color.FromArgb(205, 30, 40), Color.FromArgb(250, 250, 250), Color.White,
            [new(33, "蔣銲", 90, false, "先發", 63, 87),
             new(37, "鋼龍", 81, false, "先發", 67, 88),
             new(95, "梅賽鍶", 84, true, "先發", 80, 87),
             new(10, "魔神龍", 75, true, "先發", 68, 82),
             new(99, "林凱威", 76, false, "終結", 65, 43),
             new(59, "陳冠偉", 81, false, "中繼", 72, 43),
             new(71, "林子昱", 83, false, "中繼", 77, 42),
             new(0, "李超", 88, false, "中繼", 60, 39),
             new(77, "林鋅杰", 66, false, "中繼", 35, 38),
             new(39, "呂偉晟", 76, false, "中繼", 37, 36),
             new(42, "趙璟榮", 80, false, "中繼", 50, 36),
             new(54, "王伯洋", 83, true, "中繼", 35, 33)]),
        [
            new(21, "李凱威", 56, BattingSide.Left, 60, 48, 63, "二壘"),
            new(2, "郭天信", 59, BattingSide.Left, 57, 63, 67, "中外野"),
            new(25, "張政禹", 58, BattingSide.Left, 66, 43, 76, "游擊"),
            new(46, "劉基鴻", 58, BattingSide.Right, 55, 65, 50, "三壘"),
            new(11, "朱育賢", 59, BattingSide.Left, 51, 73, 45, "一壘"),
            new(1, "陳子豪", 46, BattingSide.Left, 40, 56, 47, "右外野"),
            new(34, "張祐銘", 78, BattingSide.Left, 70, 93, 45, "右外野"),
            new(63, "蔣少宏", 47, BattingSide.Right, 46, 49, 45, "捕手"),
            new(50, "曾聖安", 35, BattingSide.Left, 30, 43, 56, "中外野"),
            new(23, "劉俊緯", 59, BattingSide.Right, 63, 52, 54, "游擊"),
            new(4, "吉力吉撈·鞏冠", 46, BattingSide.Right, 43, 52, 47, "一壘"),
            new(9, "林辰勳", 54, BattingSide.Right, 62, 38, 45, "捕手"),
            new(24, "王順和", 60, BattingSide.Right, 60, 59, 63, "中外野"),
            new(81, "張祐嘉", 44, BattingSide.Left, 49, 36, 52, "右外野")
        ]),
        (new TeamInfo("台鋼雄鷹", "台鋼", "鷹", Color.FromArgb(0, 90, 70), Color.FromArgb(225, 180, 70), Color.White,
            [new(30, "艾速特", 79, true, "先發", 55, 87),
             new(98, "坎南", 75, false, "先發", 73, 83),
             new(69, "黃子鵬", 80, false, "先發", 74, 85),
             new(20, "江承諺", 70, true, "先發", 64, 82),
             new(14, "林詩翔", 75, false, "終結", 42, 36),
             new(66, "陳柏清", 64, true, "中繼", 57, 43),
             new(84, "許峻暘", 85, false, "中繼", 56, 39),
             new(46, "黃群", 78, true, "中繼", 41, 40),
             new(17, "陳宇宏", 57, false, "中繼", 56, 43),
             new(18, "李欣穎", 82, false, "中繼", 55, 38),
             new(19, "施子謙", 71, false, "中繼", 55, 36),
             new(52, "韋宏亮", 64, false, "中繼", 56, 37)]),
        [
            new(1, "曾子祐", 59, BattingSide.Right, 65, 47, 51, "游擊"),
            new(3, "陳文杰", 62, BattingSide.Left, 64, 57, 54, "中外野"),
            new(9, "王柏融", 59, BattingSide.Left, 57, 63, 52, "左外野"),
            new(94, "魔鷹", 80, BattingSide.Left, 70, 99, 47, "一壘"),
            new(39, "吳念庭", 53, BattingSide.Left, 59, 41, 48, "三壘"),
            new(6, "王博玄", 63, BattingSide.Left, 74, 42, 68, "右外野"),
            new(24, "紀慶然", 50, BattingSide.Left, 56, 39, 53, "中外野"),
            new(95, "永田颯太郎", 68, BattingSide.Left, 81, 45, 49, "二壘"),
            new(60, "劉時豪", 50, BattingSide.Left, 51, 49, 47, "捕手"),
            new(88, "藍寅倫", 64, BattingSide.Left, 71, 50, 65, "右外野"),
            new(13, "陳世嘉", 35, BattingSide.Left, 30, 36, 45, "捕手"),
            new(64, "宋柏翰", 53, BattingSide.Left, 48, 63, 45, "一壘"),
            new(44, "曾昱磬", 35, BattingSide.Left, 33, 40, 61, "二壘"),
            new(59, "郭阜林", 52, BattingSide.Right, 56, 46, 45, "三壘")
        ]),
    ];

    public static IReadOnlyList<TeamInfo> Teams { get; } = Rosters.Select(r => r.Team).ToList();

    public static TeamInfo? Find(string name) => Teams.FirstOrDefault(t => t.Name == name);

    public static BattingSide EffectiveBattingSide(Player player)
    {
        if (player.Bats != BattingSide.Unspecified) return player.Bats;
        var team = Rosters.FirstOrDefault(r => r.Team.Name == player.TeamName);
        return team.Batters?.FirstOrDefault(b => b.Name == player.Name && b.Number == player.Number)?.Side == BattingSide.Left
            ? BattingSide.Left : BattingSide.Right;
    }

    public static bool BatsLeft(Player player, PitcherInfo pitcher) => EffectiveBattingSide(player) switch
    {
        BattingSide.Left => true,
        BattingSide.Switch => !pitcher.ThrowsLeft,
        _ => false
    };

    public static string BattingLabel(Player player) => EffectiveBattingSide(player) switch
    {
        BattingSide.Left => "左打",
        BattingSide.Switch => "左右開弓",
        _ => "右打"
    };

    public static List<Player> CreatePlayers() => Rosters
        .SelectMany(r => r.Batters.Select(b => new Player(Guid.NewGuid(), b.Name, b.Number, b.Skill, r.Team.Name, b.Side)))
        .ToList();
}
