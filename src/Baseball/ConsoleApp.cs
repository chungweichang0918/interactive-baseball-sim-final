using System.Data.Common;
using Baseball.Models;
using Baseball.Services;

namespace Baseball;

public sealed class ConsoleApp
{
    private readonly IRepository<Player> playerStore;
    private readonly IRepository<GameRecord> recordStore;
    private List<Player> players = [];
    private List<GameRecord> records = [];
    private readonly List<GameRecord> pending = [];
    private readonly PitchSimulator simulator = new();

    // JSON 檔案版：沒有 SQL Server 時使用。
    public ConsoleApp(string dataDirectory)
    {
        playerStore = new JsonRepository<Player>(Path.Combine(dataDirectory, "players.json"), DataValidation.Players);
        recordStore = new JsonRepository<GameRecord>(Path.Combine(dataDirectory, "games.json"), DataValidation.Records);
    }

    // SQL Server 版。資料庫還是空的時候，從 legacyDirectory 的舊 JSON 檔匯入一次。
    public ConsoleApp(SqlServerDatabase database, string? legacyDirectory = null)
    {
        playerStore = new SqlPlayerRepository(database);
        recordStore = new SqlGameRepository(database);
        this.legacyDirectory = legacyDirectory;
    }

    private readonly string? legacyDirectory;

    private void ImportLegacyFiles()
    {
        if (legacyDirectory == null || !Directory.Exists(legacyDirectory)) return;
        var oldPlayers = new JsonRepository<Player>(Path.Combine(legacyDirectory, "players.json"), DataValidation.Players).Load();
        var oldRecords = new JsonRepository<GameRecord>(Path.Combine(legacyDirectory, "games.json"), DataValidation.Records).Load();
        if (oldPlayers.Count > 0) { playerStore.Save(oldPlayers); players = oldPlayers; }
        if (oldRecords.Count > 0) { recordStore.Save(oldRecords); records = oldRecords; }
        if (oldPlayers.Count + oldRecords.Count > 0)
            Console.WriteLine($"已從舊的 JSON 檔匯入 {oldPlayers.Count} 位球員、{oldRecords.Count} 場比賽。");
    }

    public void Run()
    {
        players = playerStore.Load();
        records = recordStore.Load();
        if (players.Count == 0 && records.Count == 0) ImportLegacyFiles();
        if (players.Count == 0)
        {
            string[] names = ["陳子豪", "林宇翔", "王柏安", "張育辰", "李承恩", "黃俊傑", "吳冠廷", "劉家宏", "蔡明軒",
                "周威廷", "許哲維", "鄭凱文", "謝宗翰", "洪品睿", "郭書豪", "邱信宏", "曾奕翔", "廖宥翔"];
            players = names.Select((name, i) => new Player(Guid.NewGuid(), name, i + 1, 50 + i % 6 * 6)).ToList();
            playerStore.Save(players);
            Console.WriteLine("已建立 18 位虛構示範球員。");
        }
        Console.WriteLine("棒球互動模擬｜期中主控台原型");
        Console.WriteLine("教學規則：固定安打推進、無延長賽；完整規則與音效列入期末擴充。");
        while (true)
        {
            Console.WriteLine($"\n1 球員管理　2 開始比賽　3 查詢比賽紀錄　4 重試儲存（{pending.Count} 筆）　0 離開");
            int choice = ConsoleInput.Number("請選擇：", 0, 4);
            if (choice == 0)
            {
                if (pending.Count > 0) Console.WriteLine($"提醒：{pending.Count} 筆紀錄尚未存入檔案，關閉後會遺失。");
                return;
            }
            try
            {
                switch (choice)
                {
                    case 1: ManagePlayers(); break;
                    case 2: StartGame(); break;
                    case 3: ShowRecords(); break;
                    case 4: SavePending(); break;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or DbException)
            {
                Console.WriteLine($"操作未完成：{ex.Message}");
            }
        }
    }

    private void ListPlayers(string keyword = "")
    {
        Console.WriteLine("序號  背號  姓名                 打擊能力");
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (keyword.Length > 0 && !p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                && p.Number.ToString() != keyword) continue;
            Console.WriteLine($"{i + 1,4}  {p.Number,4}  {p.Name,-16} {p.BattingSkill,3}");
        }
    }

    private void ManagePlayers()
    {
        while (true)
        {
            Console.WriteLine("\n球員管理：1 列出　2 新增　3 修改　4 姓名／背號查詢　0 返回");
            switch (ConsoleInput.Number("請選擇：", 0, 4))
            {
                case 0: return;
                case 1: ListPlayers(); break;
                case 2: EditPlayer(null); break;
                case 3:
                    ListPlayers();
                    int index = ConsoleInput.Number("球員序號（0 取消）：", 0, players.Count);
                    if (index != 0) EditPlayer(index - 1);
                    break;
                case 4: ListPlayers(ConsoleInput.Read("關鍵字（空白顯示全部）：")); break;
            }
        }
    }

    private void EditPlayer(int? index)
    {
        if (index is null && players.Count >= 100)
        {
            Console.WriteLine("背號 0～99 已全數使用，無法新增。");
            return;
        }
        Player? old = index.HasValue ? players[index.Value] : null;
        string name = ConsoleInput.Text(old is null ? "姓名：" : $"姓名（Enter 保留 {old.Name}）：", old?.Name);
        int number;
        while (true)
        {
            number = ConsoleInput.Number("背號 0～99（修改時 Enter 保留）：", 0, 99, old?.Number);
            if (!players.Any(p => p.Number == number && p.Id != old?.Id)) break;
            Console.WriteLine("此背號已使用，請改用其他背號。");
        }
        int skill = ConsoleInput.Number("打擊能力 1～100（修改時 Enter 保留）：", 1, 100, old?.BattingSkill);
        var updated = new Player(old?.Id ?? Guid.NewGuid(), name, number, skill);
        var next = new List<Player>(players);
        if (index.HasValue) next[index.Value] = updated; else next.Add(updated);
        playerStore.Save(next);
        players = next;
        Console.WriteLine("球員資料已儲存；既有比賽紀錄保留當時的姓名與數據。");
    }

    // opponent 為已選好的客隊：隊名與球員重複時當場要求重新輸入，不必等到建立比賽才失敗。
    private Team ChooseTeam(string prompt, string defaultName, int offset, Team? opponent = null)
    {
        string name;
        while (true)
        {
            name = ConsoleInput.Text($"{prompt}隊名（Enter 使用 {defaultName}）：", defaultName);
            if (name != opponent?.Name) break;
            Console.WriteLine($"隊名不可與{opponent.Name}相同，請重新輸入。");
        }
        while (true)
        {
            string text = ConsoleInput.Read($"輸入 9 位球員序號，以逗號分隔（Enter 使用 {offset + 1}～{offset + 9}）：");
            if (text.Length == 0)
            {
                Team? team = CheckOpponent(players.Skip(offset).Take(9).ToList());
                if (team is not null) return team;
                continue;
            }
            string[] tokens = text.Replace('，', ',').Split(',');
            var indices = new List<int>();
            try
            {
                foreach (string token in tokens)
                    indices.Add(ConsoleInput.ParseNumber(token.Trim(), 1, players.Count) - 1);
            }
            catch (OverflowException ex)
            {
                Console.WriteLine($"球員序號溢位：{ex.Message}");
                continue;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException) { }
            if (tokens.Length == 9 && indices.Count == 9 && indices.Distinct().Count() == 9)
            {
                Team? team = CheckOpponent(indices.Select(i => players[i]).ToList());
                if (team is not null) return team;
                continue;
            }
            Console.WriteLine("請輸入 9 個有效且不重複的球員序號。");
        }

        Team? CheckOpponent(List<Player> lineup)
        {
            var taken = lineup.Where(p => opponent?.Lineup.Any(o => o.Id == p.Id) == true).ToList();
            if (taken.Count == 0) return new Team(name, lineup);
            Console.WriteLine($"以下球員已在{opponent!.Name}，同一位球員不可同時加入兩隊：" +
                string.Join("、", taken.Select(p => $"{players.IndexOf(p) + 1} {p.Name}")) + "。請重新輸入。");
            return null;
        }
    }

    private void StartGame()
    {
        if (players.Count < 18) { Console.WriteLine("請先建立至少 18 位球員。"); return; }
        ListPlayers();
        Team away = ChooseTeam("客", "藍鯨隊", 0);
        Team home = ChooseTeam("主", "紅鷹隊", 9, away);
        int innings = ConsoleInput.Number("比賽局數 1～9（Enter 使用 3 局）：", 1, 9, 3);
        var game = new GameEngine(away, home, innings);
        int mode = ConsoleInput.Number("模式：1 互動投打　2 規則展示（直接指定事件）：", 1, 2);
        Console.WriteLine("兩隊均由操作者控制；輸入 q 可中止本場，不存為正式比賽。");
        while (!game.IsFinished)
        {
            ShowScoreboard(game);
            string command = ConsoleInput.Read(mode == 1 ? "s 揮棒／t 不揮棒／q 中止：" :
                "1 壞球　2 好球　3 界外　4 一安　5 二安　6 三安　7 全壘打　8 滾地出局　9 飛球出局／q 中止：").ToLowerInvariant();
            if (command == "q") { Console.WriteLine("本場已中止，未建立正式紀錄。"); return; }
            PlayEvent play;
            if (mode == 1)
            {
                if (command is not ("s" or "t")) { Console.WriteLine("請輸入 s、t 或 q。"); continue; }
                play = simulator.Pitch(command == "s", game.CurrentBatter.BattingSkill);
            }
            else
            {
                try { play = (PlayEvent)(ConsoleInput.ParseNumber(command, 1, 9) - 1); }
                catch (OverflowException ex) { Console.WriteLine($"事件編號溢位：{ex.Message}請輸入 1～9 或 q。"); continue; }
                catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
                { Console.WriteLine("請輸入 1～9 或 q。"); continue; }
            }
            Console.WriteLine(game.Apply(play));
        }
        var record = game.CreateRecord();
        pending.Add(record);
        PrintRecord(record, false);
        SavePending();
    }

    private static void ShowScoreboard(GameEngine g)
    {
        Console.WriteLine($"\n{g.AwayTeam.Name} {g.AwayScore}：{g.HomeScore} {g.HomeTeam.Name}｜{g.Inning}局{(g.IsTop ? "上" : "下")}／共{g.ScheduledInnings}局");
        Console.WriteLine($"出局 {g.Outs}　壞球 {g.Balls}　好球 {g.Strikes}｜打者 #{g.CurrentBatter.Number} {g.CurrentBatter.Name}");
        Console.WriteLine($"一壘：{g.Bases[0]?.Name ?? "空"}　二壘：{g.Bases[1]?.Name ?? "空"}　三壘：{g.Bases[2]?.Name ?? "空"}");
    }

    private void SavePending()
    {
        if (pending.Count == 0) { Console.WriteLine("沒有待存紀錄。"); return; }
        var next = records.Concat(pending).ToList();
        try { recordStore.Save(next); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or DbException)
        {
            Console.WriteLine($"儲存失敗：{ex.Message}\n紀錄暫留記憶體，可由主選單 4 重試；關閉程式後會遺失。");
            return;
        }
        records = next;
        pending.Clear();
        Console.WriteLine("比賽紀錄已儲存。");
    }

    private void ShowRecords()
    {
        var all = records.Concat(pending).OrderByDescending(r => r.PlayedAt).ToList();
        if (all.Count == 0) { Console.WriteLine("目前沒有已完成的比賽紀錄。"); return; }
        string keyword = ConsoleInput.Read("依隊名篩選（Enter 顯示全部）：");
        all = all.Where(r => r.AwayTeam.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || r.HomeTeam.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
        if (all.Count == 0) { Console.WriteLine("沒有符合條件的紀錄。"); return; }
        for (int i = 0; i < all.Count; i++)
        {
            var r = all[i];
            Console.WriteLine($"{i + 1}. {r.PlayedAt.ToLocalTime():yyyy/MM/dd HH:mm} {r.AwayTeam} {r.AwayScore}：{r.HomeScore} {r.HomeTeam}｜{r.Result}{(pending.Contains(r) ? "（尚未儲存）" : "")}");
        }
        int choice = ConsoleInput.Number("查看詳細紀錄（0 返回）：", 0, all.Count);
        if (choice > 0) PrintRecord(all[choice - 1], true);
    }

    private static void PrintRecord(GameRecord r, bool includeEvents)
    {
        Console.WriteLine($"\n{r.AwayTeam} {r.AwayScore}：{r.HomeScore} {r.HomeTeam}｜{r.Result}");
        Console.WriteLine("隊伍／球員：打數 AB、安打 H、全壘打 HR、保送 BB、三振 K、得分 R、打點 RBI、打擊率 AVG");
        foreach (var s in r.Batting)
            Console.WriteLine($"{s.TeamName}／{s.PlayerName}：{s.AtBats} AB  {s.Hits} H  {s.HomeRuns} HR  {s.Walks} BB  {s.Strikeouts} K  {s.Runs} R  {s.RunsBattedIn} RBI  {s.Average:F3} AVG");
        if (includeEvents) foreach (string line in r.Events) Console.WriteLine(line);
    }
}
