using Baseball.Models;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 球員表格以 BindingSource 繫結；欄位驗證沿用 Player 建構子，存檔交給 BaseballData。
public partial class FormPlayerManager : Form
{
    private const int MaxPlayers = BaseballData.MaxPlayers;
    private readonly BaseballData data;
    private Player? editing;

    public FormPlayerManager(BaseballData data)
    {
        InitializeComponent();
        this.data = data;
        cmbBats.Items.AddRange(["依名單預設", "右打", "左打", "左右開弓"]);
        foreach (var team in CpblLeague.Teams) cmbTeam.Items.Add(team.Name);
        cmbTeam.SelectedIndex = 0;
        dgvPlayers.AutoGenerateColumns = false;
        BuildTools();
        ApplyFilter();
        StartNewPlayer();
        Theme.Apply(this, "球員管理");
        HighlightFilter();
    }

    private void ApplyFilter(Guid? selectId = null)
    {
        string keyword = txtSearch.Text.Trim();
        var rows = data.Players
            .Where(p => teamFilter is null || p.TeamName == teamFilter)
            .Where(p => keyword.Length == 0 || p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || $"{p.Number}" == keyword
                || p.TeamName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.TeamName).ThenBy(p => p.Number)
            .ToList();
        bsPlayers.DataSource = rows;
        btnNew.Enabled = data.Players.Count < MaxPlayers;

        int index = rows.FindIndex(p => p.Id == selectId);
        dgvPlayers.ClearSelection();
        if (index < 0) return;
        dgvPlayers.CurrentCell = dgvPlayers.Rows[index].Cells[0];
        dgvPlayers.Rows[index].Selected = true;
    }

    private void LoadEditor(Player? player)
    {
        editing = player;
        errProvider.Clear();
        lblEditorMode.Text = player is null ? "新增球員" : $"編輯：{player.Name}";
        btnDelete.Enabled = player is not null;
        if (player is not null && cmbTeam.Items.Contains(player.TeamName)) cmbTeam.SelectedItem = player.TeamName;
        txtPlayerName.Text = player?.Name ?? "";
        nudNumber.Value = player?.Number ?? NextFreeNumber();
        nudSkill.Value = player?.BattingSkill ?? 50;
        cmbBats.SelectedIndex = (int)(player?.Bats ?? BattingSide.Unspecified);
    }

    private void StartNewPlayer()
    {
        dgvPlayers.ClearSelection();
        LoadEditor(null);
        txtPlayerName.Focus();
    }

    private int NextFreeNumber() =>
        Enumerable.Range(0, 100).FirstOrDefault(n => !data.IsNumberTaken(cmbTeam.Text, n, Guid.Empty));

    private void txtSearch_TextChanged(object? sender, EventArgs e) => ApplyFilter(editing?.Id);

    private void dgvPlayers_SelectionChanged(object? sender, EventArgs e)
    {
        if (dgvPlayers.SelectedRows is [{ DataBoundItem: Player player }]) LoadEditor(player);
    }

    private void btnNew_Click(object? sender, EventArgs e) => StartNewPlayer();

    private void btnSave_Click(object? sender, EventArgs e)
    {
        errProvider.Clear();
        int number = (int)nudNumber.Value;
        var id = editing?.Id ?? Guid.NewGuid();
        if (data.IsNumberTaken(cmbTeam.Text, number, id))
        {
            errProvider.SetError(nudNumber, $"背號 {number} 在 {cmbTeam.Text} 已有球員使用，請改用其他背號。");
            return;
        }

        Player player;
        try
        {
            player = new Player(id, txtPlayerName.Text, number, (int)nudSkill.Value, cmbTeam.Text, (BattingSide)cmbBats.SelectedIndex);
        }
        catch (ArgumentException ex)
        {
            errProvider.SetError(txtPlayerName, ex.Message);
            return;
        }

        try
        {
            data.SavePlayer(player);
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show($"球員資料未能儲存：{ex.Message}", "儲存失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        lblStatus.Text = $"已儲存 {player.TeamName} #{player.Number} {player.Name}。既有比賽紀錄仍保留當時的姓名與數據。";
        ApplyFilter(player.Id);
        LoadEditor(player);
    }
}
