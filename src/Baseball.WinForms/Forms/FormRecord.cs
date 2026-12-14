using Baseball.Models;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 比賽紀錄只讀不改：選取場次後顯示當場快照，不以球員目前的姓名或能力覆蓋。
public partial class FormRecord : Form
{
    // 表格要顯示的文字欄位；Record 保留原物件，選取時直接取用打擊數據與事件。
    private sealed record GameRow(GameRecord Record, string PlayedAt, string Matchup, string Result, string Status);

    private readonly BaseballData data;

    public FormRecord(BaseballData data)
    {
        InitializeComponent();
        this.data = data;
        dgvGames.AutoGenerateColumns = false;
        dgvBatting.AutoGenerateColumns = false;
        // 用程式新增的控制項要自己依螢幕顯示比例換算位置與大小。
        int S(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96f);
        btnExport = new Button { Text = "匯出這場…", Location = new Point(S(370), S(14)), Size = new Size(S(112), S(29)) };
        btnDelete = new Button { Text = "刪除這場", Location = new Point(S(490), S(14)), Size = new Size(S(112), S(29)) };
        btnPrint = new Button { Text = "列印這場…", Location = new Point(S(610), S(14)), Size = new Size(S(112), S(29)) };
        btnExport.Click += btnExport_Click;
        btnDelete.Click += btnDelete_Click;
        btnPrint.Click += btnPrint_Click;
        Controls.Add(btnExport);
        Controls.Add(btnDelete);
        Controls.Add(btnPrint);
        ApplyFilter();
        Theme.Apply(this, "比賽紀錄");
    }

    private void ApplyFilter()
    {
        string keyword = txtTeamFilter.Text.Trim();
        bsGames.DataSource = data.AllRecords
            .Where(r => r.AwayTeam.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || r.HomeTeam.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.PlayedAt)
            .Select(r => new GameRow(
                r,
                $"{r.PlayedAt.ToLocalTime():yyyy/MM/dd HH:mm}",
                $"{r.AwayTeam} {r.AwayScore}：{r.HomeScore} {r.HomeTeam}",
                r.Result,
                data.IsPending(r) ? "尚未儲存" : "已儲存"))
            .ToList();
        ShowDetail(bsGames.Current as GameRow);
    }

    private void ShowDetail(GameRow? row)
    {
        bsBatting.DataSource = row?.Record.Batting ?? [];
        lstEvents.DataSource = row?.Record.Events ?? [];
        btnExport.Enabled = btnDelete.Enabled = btnPrint.Enabled = row is not null;
        lblDetail.Text = row is null ? "沒有符合條件的比賽" : $"{row.Matchup}｜{row.Result}｜共 {row.Record.ScheduledInnings} 局";
    }

    private Button btnExport = null!, btnDelete = null!, btnPrint = null!;

    // 列印選取的比賽成績單：PrintDialog 選印表機，PrintDocument 負責把內容畫到紙上。
    private void btnPrint_Click(object? sender, EventArgs e)
    {
        if (bsGames.Current is not GameRow row) return;
        using var document = CreateBoxScore(row.Record);
        using var dialog = new PrintDialog { Document = document, UseEXDialog = true, AllowSomePages = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            document.Print();
        }
        catch (Exception ex) when (ex is System.Drawing.Printing.InvalidPrinterException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, $"無法列印：{ex.Message}", "列印失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // 成績單的版面：標題、比分、打擊成績表、逐球紀錄；一頁放不下會自動換頁。
    internal static System.Drawing.Printing.PrintDocument CreateBoxScore(GameRecord record)
    {
        string[] headers = ["球隊", "打者", "打數", "安打", "全壘打", "保送", "三振", "得分", "打點"];
        float[] widths = [0.20f, 0.20f, 0.085f, 0.085f, 0.09f, 0.085f, 0.085f, 0.085f, 0.085f];
        // 每一列要印的東西：表格列是一組儲存格，其餘是一段文字。
        var rows = new List<(string[] Cells, int Style)>      // Style：0 內文、1 標題、2 小標、3 表頭、4 表格列
        {
            (["棒球互動模擬　比賽成績單"], 1),
            ([$"{record.PlayedAt.ToLocalTime():yyyy/MM/dd HH:mm}　{record.AwayTeam} {record.AwayScore}：{record.HomeScore} {record.HomeTeam}　{record.Result}"], 2),
            ([""], 0), (["打擊成績"], 2), (headers, 3)
        };
        rows.AddRange(record.Batting.Select(b => (new[]
        {
            b.TeamName, b.PlayerName, $"{b.AtBats}", $"{b.Hits}", $"{b.HomeRuns}", $"{b.Walks}", $"{b.Strikeouts}", $"{b.Runs}", $"{b.RunsBattedIn}"
        }, 4)));
        rows.Add(([""], 0));
        rows.Add((["逐球紀錄"], 2));
        rows.AddRange(record.Events.Select(text => (new[] { text }, 0)));

        var document = new System.Drawing.Printing.PrintDocument { DocumentName = $"{record.AwayTeam} 對 {record.HomeTeam} 成績單" };
        int next = 0, page = 0;
        document.BeginPrint += (_, _) => { next = 0; page = 0; };
        document.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            var area = e.MarginBounds;
            using var title = new Font("Microsoft JhengHei UI", 16F, FontStyle.Bold);
            using var heading = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold);
            using var body = new Font("Microsoft JhengHei UI", 9.5F);
            using var rule = new Pen(Color.Gray, 1);
            float y = area.Top;
            page++;
            while (next < rows.Count)
            {
                var (cells, style) = rows[next];
                var font = style == 1 ? title : style is 2 or 3 ? heading : body;
                float height = style >= 3 ? font.GetHeight(g) + 6 : g.MeasureString(cells[0].Length == 0 ? " " : cells[0], font, area.Width).Height + 2;
                // 放不下就留到下一頁；一頁至少印一列，避免永遠印不完。
                if (y + height > area.Bottom - 24 && y > area.Top) break;
                if (style >= 3)
                {
                    float x = area.Left;
                    for (int i = 0; i < cells.Length; i++)
                    {
                        var box = new RectangleF(x, y + 3, area.Width * widths[i], height);
                        using var format = new StringFormat { Alignment = i < 2 ? StringAlignment.Near : StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                        g.DrawString(cells[i], font, Brushes.Black, box, format);
                        x += box.Width;
                    }
                    g.DrawLine(rule, area.Left, y + height, area.Right, y + height);
                }
                else g.DrawString(cells[0], font, Brushes.Black, new RectangleF(area.Left, y, area.Width, height));
                y += height + (style == 1 ? 6 : 0);
                next++;
            }
            using var footer = new StringFormat { Alignment = StringAlignment.Center };
            g.DrawString($"第 {page} 頁", body, Brushes.Gray, new RectangleF(area.Left, area.Bottom - 16, area.Width, 16), footer);
            e.HasMorePages = next < rows.Count;
        };
        return document;
    }

    // 刪除選取的比賽紀錄：先確認，取消時不動資料。
    private void btnDelete_Click(object? sender, EventArgs e)
    {
        if (bsGames.Current is not GameRow row) return;
        var answer = MessageBox.Show(this, $"確定要刪除這場比賽紀錄嗎？\n\n{row.PlayedAt}　{row.Matchup}\n\n刪除後無法復原。",
            "刪除比賽紀錄", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        try
        {
            data.DeleteRecord(row.Record);
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show(this, $"紀錄未能刪除：{ex.Message}", "刪除失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        ApplyFilter();
    }

    // 把選取的比賽存成文字檔：比分、每位打者的成績、逐球紀錄。
    private void btnExport_Click(object? sender, EventArgs e)
    {
        if (bsGames.Current is not GameRow row) return;
        using var dialog = new SaveFileDialog
        {
            Title = "匯出比賽紀錄", Filter = "文字檔 (*.txt)|*.txt", DefaultExt = "txt",
            FileName = $"{row.Record.PlayedAt.ToLocalTime():yyyyMMdd-HHmm} {row.Record.AwayTeam} 對 {row.Record.HomeTeam}.txt"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var lines = new List<string>
        {
            $"{row.PlayedAt}　{row.Matchup}", $"{row.Result}｜共 {row.Record.ScheduledInnings} 局", "",
            "球隊\t打者\t打數\t安打\t全壘打\t保送\t三振\t得分\t打點"
        };
        lines.AddRange(row.Record.Batting.Select(b =>
            $"{b.TeamName}\t{b.PlayerName}\t{b.AtBats}\t{b.Hits}\t{b.HomeRuns}\t{b.Walks}\t{b.Strikeouts}\t{b.Runs}\t{b.RunsBattedIn}"));
        lines.Add("");
        lines.AddRange(row.Record.Events);
        try
        {
            File.WriteAllLines(dialog.FileName, lines, new System.Text.UTF8Encoding(true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"檔案無法寫入：{ex.Message}", "匯出失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void txtTeamFilter_TextChanged(object? sender, EventArgs e) => ApplyFilter();

    private void bsGames_CurrentChanged(object? sender, EventArgs e) => ShowDetail(bsGames.Current as GameRow);
}
