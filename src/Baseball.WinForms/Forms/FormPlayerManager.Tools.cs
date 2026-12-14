using Baseball.Models;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 球員管理的其餘功能：球隊篩選按鈕（迴圈動態建立、共用一個事件）、刪除、CSV 匯入與匯出、
// 以及表格上的滑鼠右鍵選單與 Delete 鍵。
public partial class FormPlayerManager
{
    private readonly List<Button> teamButtons = [];
    private string? teamFilter;         // null 代表顯示所有球隊
    private Button btnDelete = null!;

    // 畫面設計工具建立的控制項會依螢幕顯示比例自動放大；用程式新增的要自己換算，
    // 否則在 150%、200% 的螢幕上會變得很小又擠在一起。
    private int S(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96f);

    private void BuildTools()
    {
        var btnImport = new Button { Text = "匯入", Location = new Point(S(372), S(14)), Size = new Size(S(60), S(29)), TabIndex = 6 };
        var btnExport = new Button { Text = "匯出", Location = new Point(S(438), S(14)), Size = new Size(S(60), S(29)), TabIndex = 7 };
        btnImport.Click += btnImport_Click;
        btnExport.Click += btnExport_Click;
        Controls.Add(btnImport);
        Controls.Add(btnExport);
        txtSearch.Size = new Size(S(296), S(25));

        // 球隊篩選：用迴圈依球隊名單建立按鈕，球隊增減時不必改畫面。
        // 每顆按鈕把自己代表的隊名放在 Tag，全部共用 TeamFilter_Click。
        var strip = new FlowLayoutPanel
        {
            Location = new Point(S(18), S(50)), Size = new Size(S(480), S(34)), WrapContents = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        string?[] teams = [null, .. CpblLeague.Teams.Select(team => team.Name)];
        for (int i = 0; i < teams.Length; i++)
        {
            var button = new Button
            {
                Text = teams[i] is null ? "全部" : CpblLeague.Teams[i - 1].ShortName,
                Tag = teams[i], Size = new Size(S(64), S(30)), Margin = new Padding(0, 0, S(4), 0), TabStop = false
            };
            button.Click += TeamFilter_Click;
            teamButtons.Add(button);
            strip.Controls.Add(button);
        }
        Controls.Add(strip);
        dgvPlayers.Location = new Point(S(18), S(90));
        dgvPlayers.Size = new Size(S(480), ClientSize.Height - S(90) - S(18));

        btnDelete = new Button { Text = "刪除這位球員", Location = new Point(S(96), S(346)), Size = new Size(S(170), S(36)), TabIndex = 6 };
        btnDelete.Click += (_, _) => DeleteSelected();
        grpEditor.Controls.Add(btnDelete);
        grpEditor.Height = S(400);
        lblStatus.Location = new Point(S(516), S(456));
        lblStatus.Height = S(62);

        // 滑鼠：在某一列按右鍵會先選取那一列，再跳出選單。
        var menu = new ContextMenuStrip();
        menu.Items.Add("刪除這位球員", null, (_, _) => DeleteSelected());
        menu.Items.Add("匯出目前清單…", null, btnExport_Click);
        dgvPlayers.ContextMenuStrip = menu;
        dgvPlayers.CellMouseDown += dgvPlayers_CellMouseDown;
        // 鍵盤：選取一列後按 Delete 刪除。
        dgvPlayers.KeyDown += dgvPlayers_KeyDown;
    }

    // 共用事件：七顆篩選按鈕都進到這裡，靠 sender 的 Tag 知道是哪一隊。
    private void TeamFilter_Click(object? sender, EventArgs e)
    {
        if (sender is not Button button) return;
        teamFilter = button.Tag as string;
        HighlightFilter();
        ApplyFilter(editing?.Id);
    }

    private void HighlightFilter()
    {
        foreach (var button in teamButtons)
        {
            bool chosen = Equals(button.Tag, teamFilter);
            button.BackColor = chosen ? Theme.Slate : Theme.Gold;
            button.ForeColor = chosen ? Color.White : Color.FromArgb(40, 30, 10);
        }
    }

    private void dgvPlayers_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
        dgvPlayers.ClearSelection();
        dgvPlayers.CurrentCell = dgvPlayers.Rows[e.RowIndex].Cells[0];
        dgvPlayers.Rows[e.RowIndex].Selected = true;
    }

    private void dgvPlayers_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Delete) return;
        e.Handled = true;
        DeleteSelected();
    }

    // 刪除前一定先確認；按「否」時資料完全不動。
    private void DeleteSelected()
    {
        if (editing is not Player player) return;
        var answer = MessageBox.Show(this,
            $"確定要刪除 {player.TeamName} #{player.Number} {player.Name} 嗎？\n\n刪除後無法復原；已儲存的比賽紀錄不受影響。",
            "刪除球員", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
        {
            lblStatus.Text = "已取消刪除，資料沒有變動。";
            return;
        }
        try
        {
            data.DeletePlayer(player.Id);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "無法刪除", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show(this, $"球員未能刪除：{ex.Message}", "刪除失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        lblStatus.Text = $"已刪除 {player.TeamName} #{player.Number} {player.Name}。";
        ApplyFilter();
        StartNewPlayer();
    }

    // 匯出：把表格目前顯示的球員（已套用搜尋與球隊篩選）存成 CSV。
    private void btnExport_Click(object? sender, EventArgs e)
    {
        var rows = (bsPlayers.DataSource as List<Player>) ?? [];
        if (rows.Count == 0)
        {
            MessageBox.Show(this, "目前清單沒有球員可以匯出。", "匯出球員", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new SaveFileDialog
        {
            Title = "匯出球員名單", Filter = "CSV 檔案 (*.csv)|*.csv", DefaultExt = "csv",
            FileName = $"{teamFilter ?? "全部球員"}.csv", OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            lblStatus.Text = "已取消匯出。";
            return;
        }
        try
        {
            PlayerCsv.Export(dialog.FileName, rows);
            lblStatus.Text = $"已匯出 {rows.Count} 名球員到 {Path.GetFileName(dialog.FileName)}。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"檔案無法寫入：{ex.Message}", "匯出失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // 匯入：先把整個檔案讀完並檢查，確認後才寫入資料庫。取消或檔案有問題時資料不會變動。
    private void btnImport_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "匯入球員名單", Filter = "CSV 檔案 (*.csv)|*.csv|所有檔案 (*.*)|*.*", CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            lblStatus.Text = "已取消匯入，資料沒有變動。";
            return;
        }
        List<Player> incoming;
        try
        {
            incoming = PlayerCsv.Import(dialog.FileName);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{ex.Message}\n\n資料沒有變動。", "匯入失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        int updates = incoming.Count(p => data.IsNumberTaken(p.TeamName, p.Number, Guid.Empty));
        var answer = MessageBox.Show(this,
            $"檔案裡有 {incoming.Count} 名球員：{incoming.Count - updates} 名新增，{updates} 名會更新（同隊同背號）。\n\n要匯入嗎？",
            "匯入球員", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            lblStatus.Text = "已取消匯入，資料沒有變動。";
            return;
        }
        try
        {
            var (added, updated) = data.ImportPlayers(incoming);
            lblStatus.Text = $"匯入完成：新增 {added} 名，更新 {updated} 名。";
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException || BaseballData.IsStorageError(ex))
        {
            MessageBox.Show(this, $"{ex.Message}\n\n資料沒有變動。", "匯入失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        ApplyFilter();
        StartNewPlayer();
    }
}
