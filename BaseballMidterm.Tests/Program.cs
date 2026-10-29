using System.Text;
using BaseballMidterm;
using BaseballMidterm.Models;
using BaseballMidterm.Services;

Console.OutputEncoding = Encoding.UTF8;
int passed = 0, failed = 0;

void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"預期拋出 {typeof(T).Name}");
}
void Test(string name, Action action)
{
    try { action(); passed++; Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failed++; Console.WriteLine($"FAIL {name}：{ex.Message}"); }
}
GameEngine NewGame(int innings = 1)
{
    var players = Enumerable.Range(1, 18).Select(i => new Player(Guid.NewGuid(), $"球員{i}", i, 60)).ToArray();
    return new GameEngine(new Team("客隊", players.Take(9)), new Team("主隊", players.Skip(9)), innings);
}
void Repeat(GameEngine g, PlayEvent e, int count)
{
    for (int i = 0; i < count; i++) g.Apply(e);
}
void Walk(GameEngine g) => Repeat(g, PlayEvent.Ball, 4);

Test("球員無效姓名、背號與能力值被拒絕", () =>
{
    Throws<ArgumentException>(() => new Player(Guid.NewGuid(), " ", 1, 50));
    Throws<ArgumentException>(() => new Player(Guid.NewGuid(), "甲", 100, 50));
    Throws<ArgumentException>(() => new Player(Guid.NewGuid(), "甲", 1, 101));
});
Test("數字輸入溢位、格式錯誤與超出範圍分別拋出例外", () =>
{
    Throws<OverflowException>(() => ConsoleInput.ParseNumber("99999999999", 0, 99));
    Throws<OverflowException>(() => ConsoleInput.ParseNumber("-2147483649", 0, 99));
    Throws<FormatException>(() => ConsoleInput.ParseNumber("abc", 0, 99));
    Throws<ArgumentOutOfRangeException>(() => ConsoleInput.ParseNumber("100", 0, 99));
    Assert(ConsoleInput.ParseNumber("2147483647", 0, int.MaxValue) == int.MaxValue, "int 上限應可轉換");
    Assert(ConsoleInput.ParseNumber(" 7 ", 0, 99) == 7, "合法數字轉換錯誤");
});
Test("隊伍需九人且不能讓同一球員代表兩隊", () =>
{
    var p = Enumerable.Range(1, 9).Select(i => new Player(Guid.NewGuid(), $"P{i}", i, 50)).ToArray();
    Throws<ArgumentException>(() => new Team("不足", p.Take(8)));
    Throws<ArgumentException>(() => new Team("重複", Enumerable.Repeat(p[0], 9)));
    Throws<ArgumentException>(() => new GameEngine(new Team("A", p), new Team("B", p)));
});
Test("四壞球保送不列打數且球數歸零", () =>
{
    var g = NewGame();
    Guid batter = g.CurrentBatter.Id;
    Walk(g);
    Assert(g.Bases[0]?.Id == batter && g.Balls == 0 && g.Strikes == 0, "保送狀態錯誤");
    Repeat(g, PlayEvent.GroundOut, 6);
    var s = g.CreateRecord().Batting.Single(s => s.PlayerId == batter);
    Assert(s.Walks == 1 && s.AtBats == 0, "保送誤算打數");
});
Test("兩好球後一般界外球不三振", () =>
{
    var g = NewGame();
    Guid batter = g.CurrentBatter.Id;
    Repeat(g, PlayEvent.Strike, 2);
    Repeat(g, PlayEvent.Foul, 5);
    Assert(g.Outs == 0 && g.Strikes == 2 && g.CurrentBatter.Id == batter, "界外球誤判");
    g.Apply(PlayEvent.Strike);
    Assert(g.Outs == 1 && g.Strikes == 0 && g.CurrentBatter.Id != batter, "三振後狀態錯誤");
});
Test("滿壘保送強迫進壘與打點", () =>
{
    var g = NewGame();
    for (int i = 0; i < 4; i++) Walk(g);
    Assert(g.AwayScore == 1 && g.Bases.All(p => p is not null), "滿壘保送未正確得分");
    Repeat(g, PlayEvent.GroundOut, 6);
    var r = g.CreateRecord();
    Assert(r.Batting.Single(s => s.PlayerName == "球員4").RunsBattedIn == 1, "打點錯誤");
});
Test("一壘無人時保送不推進三壘跑者", () =>
{
    var g = NewGame();
    Guid first = g.CurrentBatter.Id;
    g.Apply(PlayEvent.Triple);
    Walk(g);
    Assert(g.Bases[2]?.Id == first && g.Bases[1] is null && g.AwayScore == 0, "非強迫跑者被推進");
});
Test("一三壘保送只強迫一壘跑者", () =>
{
    var g = NewGame();
    Guid third = g.CurrentBatter.Id;
    g.Apply(PlayEvent.Triple);
    Walk(g);
    Guid first = g.Bases[0]!.Id;
    Walk(g);
    Assert(g.Bases[2]?.Id == third && g.Bases[1]?.Id == first && g.AwayScore == 0, "一三壘保送錯誤");
});
Test("二壘安打按壘數推進", () =>
{
    var g = NewGame();
    Guid first = g.CurrentBatter.Id;
    g.Apply(PlayEvent.Single);
    Guid second = g.CurrentBatter.Id;
    g.Apply(PlayEvent.Double);
    Assert(g.Bases[2]?.Id == first && g.Bases[1]?.Id == second && g.Bases[0] is null, "推進錯誤");
});
Test("滿壘全壘打得四分且清空壘包", () =>
{
    var g = NewGame();
    Repeat(g, PlayEvent.Single, 3);
    g.Apply(PlayEvent.HomeRun);
    Assert(g.AwayScore == 4 && g.Bases.All(p => p is null), "滿貫得分錯誤");
    Repeat(g, PlayEvent.GroundOut, 6);
    var r = g.CreateRecord();
    var hitter = r.Batting.Single(s => s.PlayerName == "球員4");
    Assert(hitter.HomeRuns == 1 && hitter.RunsBattedIn == 4 && hitter.Hits == 1, "全壘打數據錯誤");
    Assert(r.Batting.Sum(s => s.Runs) == 4, "跑者得分錯誤");
});
Test("第三出局換邊並清除壘包、好壞球", () =>
{
    var g = NewGame(3);
    g.Apply(PlayEvent.Single);
    g.Apply(PlayEvent.Ball);
    Repeat(g, PlayEvent.GroundOut, 3);
    Assert(!g.IsTop && g.Inning == 1 && g.Outs == 0 && g.Balls == 0 && g.Strikes == 0
        && g.Bases.All(p => p is null) && g.CurrentBatter.Name == "球員10", "換邊狀態錯誤");
});
Test("換局後打序延續且九棒後回第一棒", () =>
{
    var g = NewGame(4);
    Repeat(g, PlayEvent.GroundOut, 6);
    Assert(g.IsTop && g.Inning == 2 && g.CurrentBatter.Name == "球員4", "打序沒有延續");
    Repeat(g, PlayEvent.GroundOut, 12);
    Assert(g.IsTop && g.Inning == 4 && g.CurrentBatter.Name == "球員1", "九棒輪替錯誤");
});
Test("最後一局主隊已領先時不打下半局", () =>
{
    var g = NewGame(2);
    Repeat(g, PlayEvent.GroundOut, 3);
    g.Apply(PlayEvent.HomeRun);
    Repeat(g, PlayEvent.GroundOut, 6);
    Assert(g.IsFinished && g.IsTop && g.Inning == 2 && g.Result == "主隊獲勝", "未跳過不必要下半局");
});
Test("再見全壘打計入全部得分", () =>
{
    var g = NewGame();
    g.Apply(PlayEvent.HomeRun);
    Repeat(g, PlayEvent.GroundOut, 3);
    Repeat(g, PlayEvent.Single, 3);
    g.Apply(PlayEvent.HomeRun);
    Assert(g.IsFinished && g.HomeScore == 4 && g.AwayScore == 1, "再見全壘打得分錯誤");
    Assert(g.CreateRecord().Batting.Single(s => s.PlayerName == "球員13").RunsBattedIn == 4, "再見打點錯誤");
});
Test("再見非全壘打在致勝分回壘後停止計分", () =>
{
    var g = NewGame();
    Repeat(g, PlayEvent.GroundOut, 3);
    Repeat(g, PlayEvent.Single, 3);
    g.Apply(PlayEvent.Double);
    Assert(g.IsFinished && g.HomeScore == 1, "再見安打多算得分");
});
Test("滿壘再見保送可結束比賽", () =>
{
    var g = NewGame();
    Repeat(g, PlayEvent.GroundOut, 3);
    for (int i = 0; i < 4; i++) Walk(g);
    Assert(g.IsFinished && g.HomeScore == 1, "再見保送未結束");
});
Test("局數結束平手為和局且拒絕後續事件", () =>
{
    var g = NewGame();
    Repeat(g, PlayEvent.GroundOut, 6);
    Assert(g.IsFinished && g.Result == "和局", "和局判定錯誤");
    Throws<InvalidOperationException>(() => g.Apply(PlayEvent.HomeRun));
});
Test("客隊領先時打完最後下半局才結束", () =>
{
    var g = NewGame();
    g.Apply(PlayEvent.HomeRun);
    Repeat(g, PlayEvent.GroundOut, 3);
    Assert(!g.IsFinished, "過早結束比賽");
    Repeat(g, PlayEvent.FlyOut, 3);
    Assert(g.IsFinished && g.Result == "客隊獲勝", "客隊勝負錯誤");
});
Test("未知事件不改變比賽狀態、未完賽不建立紀錄", () =>
{
    var g = NewGame();
    Throws<ArgumentException>(() => g.Apply((PlayEvent)999));
    Assert(g.Outs == 0 && g.AwayScore == 0 && g.Balls == 0, "非法事件改變狀態");
    Throws<InvalidOperationException>(() => g.CreateRecord());
});
Test("產生的正式紀錄是獨立快照", () =>
{
    var g = NewGame();
    Repeat(g, PlayEvent.GroundOut, 6);
    var first = g.CreateRecord();
    first.Batting[0].Hits = 123;
    first.Events.Clear();
    var second = g.CreateRecord();
    Assert(second.Batting[0].Hits == 0 && second.Events.Count == 6, "紀錄修改影響原始狀態");
});

string testDirectory = Path.Combine(Environment.CurrentDirectory, "TestResults", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(testDirectory);
Test("球員 JSON 中文往返與重複背號驗證", () =>
{
    var repo = new JsonRepository<Player>(Path.Combine(testDirectory, "players.json"), DataValidation.Players);
    var p = new Player(Guid.NewGuid(), "測試球員", 12, 80);
    repo.Save([p]);
    var actual = repo.Load().Single();
    Assert(actual.Id == p.Id && actual.Name == p.Name && actual.BattingSkill == 80, "球員存讀不一致");
    Throws<InvalidDataException>(() => repo.Save([p, new Player(Guid.NewGuid(), "乙", 12, 50)]));
    Assert(repo.Load().Count == 1, "驗證失敗仍寫入資料");
});
Test("正式比賽 JSON 往返保留比分與打擊數據", () =>
{
    var g = NewGame();
    g.Apply(PlayEvent.HomeRun);
    Repeat(g, PlayEvent.GroundOut, 6);
    var repo = new JsonRepository<GameRecord>(Path.Combine(testDirectory, "games.json"), DataValidation.Records);
    repo.Save([g.CreateRecord()]);
    var r = repo.Load().Single();
    Assert(r.AwayScore == 1 && r.Batting.Count == 18 && r.Events.Count == 7
        && r.Batting[0].Average == 1 && r.Result == "客隊獲勝", "比賽存讀不一致");
});
Test("損壞 JSON 拒絕讀取與覆寫", () =>
{
    string path = Path.Combine(testDirectory, "broken.json");
    const string broken = "{broken json";
    File.WriteAllText(path, broken);
    var repo = new JsonRepository<Player>(path, DataValidation.Players);
    Throws<InvalidDataException>(() => repo.Load());
    Throws<InvalidDataException>(() => repo.Save([]));
    Assert(File.ReadAllText(path) == broken, "損壞資料遭覆寫");
});
Test("合法 JSON 但無效球員／比賽結構遭拒絕", () =>
{
    string path = Path.Combine(testDirectory, "invalid-player.json");
    File.WriteAllText(path, "[{\"Id\":\"00000000-0000-0000-0000-000000000000\",\"Name\":\"甲\",\"Number\":1,\"BattingSkill\":50}]");
    Throws<InvalidDataException>(() => new JsonRepository<Player>(path, DataValidation.Players).Load());
    var repo = new JsonRepository<GameRecord>(Path.Combine(testDirectory, "invalid-games.json"), DataValidation.Records);
    Throws<InvalidDataException>(() => repo.Save([new GameRecord()]));
});
Test("大量隨機投打可完賽且比分、安打與打數保持一致", () =>
{
    var simulator = new PitchSimulator(new Random(12345));
    for (int n = 0; n < 100; n++)
    {
        var g = NewGame(3);
        int pitches = 0;
        while (!g.IsFinished && pitches++ < 10000)
            g.Apply(simulator.Pitch(pitches % 3 != 0, g.CurrentBatter.BattingSkill));
        Assert(g.IsFinished, "隨機比賽無法結束");
        DataValidation.Records([g.CreateRecord()]);
        Assert(g.Bases.Where(p => p is not null).Select(p => p!.Id).Distinct().Count()
            == g.Bases.Count(p => p is not null), "同一跑者同時佔多個壘包");
    }
});

Console.WriteLine($"\n測試結果：{passed} 通過，{failed} 失敗。");
Console.WriteLine($"測試資料：{testDirectory}");
return failed == 0 ? 0 : 1;
