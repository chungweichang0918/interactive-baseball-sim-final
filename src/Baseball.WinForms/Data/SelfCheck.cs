using System.Text;
using Baseball.Models;
using Baseball.Services;

namespace Baseball.WinForms.Data;

// 自動驗收：用獨立的測試資料庫實際跑一遍新增、查詢、修改、刪除、重新載入，以及 CSV 匯出匯入。
// 以 `--self-check 報告檔路徑` 啟動，結果寫進報告檔；不會動到正式資料庫。
public static class SelfCheck
{
    public const string DatabaseName = "BaseballGame_WinFormsCheck";

    // 移除自動驗收用的資料庫；正式的 BaseballGame 不受影響。
    public static void Clean() => new SqlServerDatabase().WithDatabase(DatabaseName).Drop();

    public static int Run(string reportPath)
    {
        var report = new StringBuilder();
        int failed = 0;
        void Check(string id, string what, bool passed, string detail = "")
        {
            if (!passed) failed++;
            report.AppendLine($"{id}\t{(passed ? "通過" : "失敗")}\t{what}{(detail.Length > 0 ? "｜" + detail : "")}");
        }

        string folder = Path.Combine(Path.GetTempPath(), "baseball-self-check-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            var database = new SqlServerDatabase().WithDatabase(DatabaseName);
            BaseballData Open()
            {
                var opened = BaseballData.FromSqlServer(database);
                opened.Load();
                return opened;
            }

            var data = Open();
            string team = "驗收測試隊";
            foreach (var old in data.Players.Where(p => p.TeamName == team).ToList()) data.DeletePlayer(old.Id);

            // T01 新增與查詢
            var added = new Player(Guid.NewGuid(), "測試一號", 7, 60, team, BattingSide.Left);
            data.SavePlayer(added);
            var found = Open().Players.SingleOrDefault(p => p.Id == added.Id);
            Check("T01", "新增後重新查詢得到同一筆資料", found is { Name: "測試一號", Number: 7, BattingSkill: 60, Bats: BattingSide.Left });

            // T02 修改
            data.SavePlayer(new Player(added.Id, "測試一號改", 17, 75, team, BattingSide.Right));
            found = Open().Players.SingleOrDefault(p => p.Id == added.Id);
            Check("T02", "修改後重新查詢結果一致", found is { Name: "測試一號改", Number: 17, BattingSkill: 75, Bats: BattingSide.Right });

            // 重複鍵：同隊同背號
            bool refused = false;
            try { data.SavePlayer(new Player(Guid.NewGuid(), "撞號", 17, 50, team)); }
            catch (ArgumentException) { refused = true; }
            Check("T08a", "同隊背號重複時拒絕存檔", refused && Open().Players.Count(p => p.TeamName == team) == 1);

            // T04 重新啟動後資料還在（重新開一個資料物件，等同關閉再開）
            Check("T04", "重新載入後資料仍在", Open().Players.Any(p => p.Id == added.Id));

            // T07 匯出再匯入
            string csv = Path.Combine(folder, "players.csv");
            data.SavePlayer(new Player(Guid.NewGuid(), "測試二號", 22, 55, team, BattingSide.Switch));
            PlayerCsv.Export(csv, data.PlayersOf(team));
            var roundTrip = PlayerCsv.Import(csv);
            Check("T07a", "匯出的 CSV 可以原樣讀回", roundTrip.Count == 2
                && roundTrip.Any(p => p is { Name: "測試一號改", Number: 17, BattingSkill: 75, Bats: BattingSide.Right })
                && roundTrip.Any(p => p is { Name: "測試二號", Number: 22, Bats: BattingSide.Switch }));
            File.WriteAllText(csv, PlayerCsv.Header + "\n" + $"{team},17,匯入改名,80,左打\n{team},33,匯入新人,45,\n", new UTF8Encoding(true));
            var (inserted, updated) = data.ImportPlayers(PlayerCsv.Import(csv));
            var after = Open().PlayersOf(team);
            Check("T07b", "匯入：同隊同背號更新、其餘新增", inserted == 1 && updated == 1 && after.Count == 3
                && after.Any(p => p.Id == added.Id && p.Name == "匯入改名" && p.BattingSkill == 80)
                && after.Any(p => p.Name == "匯入新人" && p.Number == 33));

            // T08 壞掉的檔案：資料不動、不中止
            int before = Open().Players.Count;
            string[] broken =
            [
                "姓名,背號\n王小明,1\n",                                           // 欄位名稱不對
                PlayerCsv.Header + $"\n{team},abc,背號不是數字,50,右打\n",
                PlayerCsv.Header + $"\n{team},5,,50,右打\n",                        // 姓名空白
                PlayerCsv.Header + $"\n{team},5,能力超出範圍,500,右打\n",
                PlayerCsv.Header + $"\n{team},5,重複一,50,\n{team},5,重複二,50,\n",
                PlayerCsv.Header + $"\n{team},5,打擊側亂填,50,雙刀流\n",
                PlayerCsv.Header + "\n"                                             // 沒有資料
            ];
            int rejected = 0;
            foreach (string content in broken)
            {
                File.WriteAllText(csv, content, Encoding.UTF8);
                try { data.ImportPlayers(PlayerCsv.Import(csv)); }
                catch (InvalidDataException) { rejected++; }
            }
            bool missing = false;
            try { PlayerCsv.Import(Path.Combine(folder, "不存在.csv")); }
            catch (IOException) { missing = true; }
            Check("T08b", "格式錯誤的檔案全部被拒絕且資料不變", rejected == broken.Length && missing && Open().Players.Count == before,
                $"{rejected}/{broken.Length} 個壞檔被拒絕");

            // T03 刪除
            var doomed = after.First(p => p.Name == "匯入新人");
            data.DeletePlayer(doomed.Id);
            Check("T03", "刪除後查不到這一筆，其他資料保留", Open().PlayersOf(team) is { Count: 2 } rest && rest.All(p => p.Id != doomed.Id));

            // 內建球隊不能刪到少於九人
            bool guarded = false;
            var league = CpblLeague.Teams[0];
            var roster = data.PlayersOf(league.Name);
            try
            {
                var trimmed = Open();
                foreach (var p in roster) trimmed.DeletePlayer(p.Id);
            }
            catch (InvalidOperationException) { guarded = true; }
            Check("T08c", "球隊至少保留九人，刪到剩九人時拒絕", guarded && Open().PlayersOf(league.Name).Count == BaseballData.MinimumRoster);

            // 比賽紀錄：新增、查詢、刪除（子表一併刪除）
            data = Open();
            var record = new GameRecord
            {
                Id = Guid.NewGuid(), PlayedAt = DateTimeOffset.Now, AwayTeam = "客隊", HomeTeam = "主隊", AwayScore = 3, HomeScore = 2,
                ScheduledInnings = 9, Result = "客隊獲勝", Events = ["一局上 測試事件"],
                Batting = Enumerable.Range(0, 18).Select(i => new BattingLine
                {
                    PlayerId = Guid.NewGuid(), PlayerName = $"打者{i}", TeamName = i < 9 ? "客隊" : "主隊", AtBats = 4, Hits = 1,
                    // 球員得分加總要等於球隊比分：客隊 3 分、主隊 2 分。
                    Runs = i == 0 ? 3 : i == 9 ? 2 : 0
                }).ToList()
            };
            data.AddRecord(record);
            bool stored = Open().AllRecords.Any(r => r.Id == record.Id && r.Batting.Count == 18 && r.Events.Count == 1);
            data.DeleteRecord(record);
            Check("T03b", "比賽紀錄可新增、查詢、刪除", stored && Open().AllRecords.All(r => r.Id != record.Id));

            // 收尾：把測試隊清掉
            data = Open();
            foreach (var p in data.PlayersOf(team).ToList()) data.DeletePlayer(p.Id);
        }
        catch (Exception ex)
        {
            failed++;
            report.AppendLine($"ERROR\t失敗\t{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            try { Directory.Delete(folder, true); } catch (IOException) { }
            // 驗收完就把測試用的資料庫整個移除，不在伺服器上留東西。
            try { Clean(); report.AppendLine("CLEAN\t通過\t測試用資料庫已移除"); }
            catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
            { failed++; report.AppendLine($"CLEAN\t失敗\t測試用資料庫未能移除：{ex.Message}"); }
        }
        report.AppendLine(failed == 0 ? "全部通過" : $"{failed} 項失敗");
        File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(true));
        return failed == 0 ? 0 : 1;
    }
}
