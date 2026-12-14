using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Forms;

namespace Baseball.WinForms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 自動驗收：對獨立的測試資料庫跑一遍資料庫與檔案功能，結果寫進指定的報告檔。
        if (args is ["--self-check", var report]) return SelfCheck.Run(Path.GetFullPath(report));
        // 只清除自動驗收留下的測試資料庫（平常驗收完會自己清掉，這是給中途中斷時用的）。
        if (args is ["--clean-check"]) { SelfCheck.Clean(); return 0; }
        ApplicationConfiguration.Initialize();
        // 預設存到 SQL Server；--connection 可指定連線字串，--data-dir 改用舊的 JSON 檔案。
        string legacy = Path.Combine(AppContext.BaseDirectory, "data");
        var data = args switch
        {
            ["--data-dir", var path] => BaseballData.FromDirectory(Path.GetFullPath(path)),
            ["--connection", var connection] => BaseballData.FromSqlServer(new SqlServerDatabase(connection), legacy),
            _ => BaseballData.FromSqlServer(new SqlServerDatabase(), legacy)
        };
        // 輸出各視窗的畫面圖片（寫報告用）：--screens 資料夾。只讀資料，不會修改。
        if (args is ["--screens", var folder])
        {
            data = BaseballData.FromSqlServer(new SqlServerDatabase(), legacy);
            data.Load();
            Directory.CreateDirectory(folder);
            // 賽季畫面用一個暫時資料夾裡模擬到一半的賽季來展示，不碰正式的賽季進度。
            string temp = Path.Combine(Path.GetTempPath(), "baseball-screens-" + Guid.NewGuid().ToString("N")[..8]);
            var sample = BaseballData.FromDirectory(temp);
            sample.Load();
            var rosters = CpblLeague.Teams.Select(team => sample.PlayersOf(team.Name)).ToArray();
            var season = Game.Season.Create(2, 9, 7, rosters);
            season.SimulatePlayerGames(95);
            sample.WriteSetting("season", season.Serialize());
            // 比賽進行中並按下暫停的主畫面。
            var playing = new FormMain(data);
            var teams = CpblLeague.Teams;
            var engine = new GameEngine(new Models.Team(teams[0].Name, data.PlayersOf(teams[0].Name).Take(9)),
                new Models.Team(teams[1].Name, data.PlayersOf(teams[1].Name).Take(9)), 9);
            playing.StartMatch(new Game.MatchController(engine, Game.GameMode.Interactive, teams[0], teams[1],
                teams[0].Pitchers[0], teams[1].Pitchers[0], playerIsAway: false) { Level = Game.Difficulty.Normal });
            (string Name, Form Window)[] windows =
            [
                ("FormMain", new FormMain(data)), ("FormMain-比賽中", playing), ("FormPlayerManager", new FormPlayerManager(data)),
                ("FormRecord", new FormRecord(data)), ("FormGameSetup", new FormGameSetup(data)),
                ("FormSeason-新賽季", new FormSeason(data)), ("FormSeason", new FormSeason(sample))
            ];
            foreach (var (name, form) in windows)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(40, 40);
                form.Show();
                Application.DoEvents();
                if (form == playing)
                {
                    // 先拍投球畫面，再拍暫停畫面。
                    Shoot(form, name);
                    playing.HandleGameKey(Keys.Escape);
                    Application.DoEvents();
                    Shoot(form, "FormMain-暫停");
                    playing.HandleGameKey(Keys.Escape);
                }
                else Shoot(form, name);
                form.Close();
            }
            // 成績單的列印預覽：用預覽控制器把第一頁畫成圖片，不會真的送到印表機。
            if (data.AllRecords.OrderByDescending(r => r.PlayedAt).FirstOrDefault() is { } latest)
            {
                try
                {
                    using var document = FormRecord.CreateBoxScore(latest);
                    var preview = new System.Drawing.Printing.PreviewPrintController();
                    document.PrintController = preview;
                    document.Print();
                    var pages = preview.GetPreviewPageInfo();
                    for (int i = 0; i < Math.Min(2, pages.Length); i++) pages[i].Image.Save(Path.Combine(folder, $"列印預覽-{i + 1}.png"));
                }
                catch (Exception ex) when (ex is System.Drawing.Printing.InvalidPrinterException or System.ComponentModel.Win32Exception)
                {
                    File.WriteAllText(Path.Combine(folder, "列印預覽-失敗.txt"), ex.Message);
                }
            }
            try { Directory.Delete(temp, true); } catch (IOException) { }
            return 0;

            void Shoot(Form form, string name)
            {
                form.Refresh();
                using var picture = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(picture, new Rectangle(Point.Empty, form.Size));
                picture.Save(Path.Combine(folder, name + ".png"));
            }
        }
        try
        {
            data.Load();
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show($"無法載入資料：{ex.Message}\n\n請確認 SQL Server 已啟動，或用 --data-dir 資料夾 改以 JSON 檔案執行。",
                "棒球互動模擬", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        Application.Run(new FormMain(data));
        return 0;
    }
}
