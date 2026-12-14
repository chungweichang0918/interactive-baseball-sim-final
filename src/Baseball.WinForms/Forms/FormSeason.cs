using Baseball.Models;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 賽季模式：戰績、下一場、最近五場、個人排行，以及親自上場或模擬跳過的按鈕。
// 賽季進度存在資料庫的設定裡，和 3D 版是同一份。畫面全部用版面配置容器排，不同顯示比例都不會跑版。
public sealed class FormSeason : Form
{
    private const string SettingName = "season";
    private readonly BaseballData data;
    private readonly IReadOnlyList<Player>[] rosters;
    private Season? season;
    private int half;
    private bool confirmReset;

    private readonly Label lblStatus = new() { AutoSize = true, Font = new Font("Microsoft JhengHei UI", 12F, FontStyle.Bold) };
    private readonly DataGridView dgvStandings = Grid();
    private readonly DataGridView dgvLeaders = Grid();
    private readonly DataGridView dgvPitching = Grid();
    private readonly Label lblSeries = new() { AutoSize = true, Font = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold) };
    private readonly Label lblNext = new() { AutoSize = true, Font = new Font("Microsoft JhengHei UI", 12F, FontStyle.Bold) };
    private readonly Label lblStarters = new() { AutoSize = true };
    private readonly ListBox lstRecent = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    private readonly FlowLayoutPanel actions = new() { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(12, 8, 12, 12) };
    private readonly FlowLayoutPanel halves = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
    private readonly TableLayoutPanel body = new() { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(14, 10, 14, 4) };
    private readonly Panel setup = new() { Dock = DockStyle.Fill, Padding = new Padding(24) };
    private readonly ComboBox cmbTeam = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly ComboBox cmbInnings = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly ComboBox cmbLevel = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };

    // 使用者按下「親自上場」時要打的那一場；主畫面據此開賽。
    public SeasonGame? GameToPlay { get; private set; }
    public Season? Current => season;

    public FormSeason(BaseballData data)
    {
        this.data = data;
        rosters = CpblLeague.Teams.Select(team => data.PlayersOf(team.Name)).ToArray();
        season = Season.Load(data.ReadSetting(SettingName), rosters);

        Text = "賽季模式";
        Font = new Font("Microsoft JhengHei UI", 10F);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        float scale = DeviceDpi / 96f;
        ClientSize = new Size((int)(1040 * scale), (int)(640 * scale));
        MinimumSize = new Size((int)(900 * scale), (int)(560 * scale));

        BuildBody();
        BuildSetup();
        Controls.Add(body);
        Controls.Add(setup);
        Controls.Add(actions);
        Theme.Apply(this, "賽季模式");
        ShowSeason();
    }

    private static DataGridView Grid() => new()
    {
        ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Dock = DockStyle.Fill,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
    };

    private static Label Heading(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = Color.FromArgb(150, 105, 20), Margin = new Padding(0, 10, 0, 4),
        Font = new Font("Microsoft JhengHei UI", 10F, FontStyle.Bold)
    };

    private void BuildBody()
    {
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        body.RowCount = 1;
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = new Padding(0, 0, 14, 0) };
        left.RowStyles.Add(new RowStyle());
        left.RowStyles.Add(new RowStyle());
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        left.RowStyles.Add(new RowStyle());
        left.RowStyles.Add(new RowStyle());
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        // 全年、上半季、下半季三個選項用迴圈建立，共用同一個事件，靠 Tag 分辨。
        string[] names = ["全年戰績", "上半季", "下半季"];
        for (int i = 0; i < names.Length; i++)
        {
            var choice = new RadioButton { Text = names[i], Tag = i, AutoSize = true, Checked = i == 0, Margin = new Padding(0, 0, 14, 0) };
            choice.CheckedChanged += Half_CheckedChanged;
            halves.Controls.Add(choice);
        }
        left.Controls.Add(lblStatus, 0, 0);
        left.Controls.Add(halves, 0, 1);
        foreach (string column in new[] { "排名", "球隊", "已賽", "勝", "敗", "和", "勝率", "勝差", "近況" })
            dgvStandings.Columns.Add(column, column);
        dgvStandings.Columns[1].FillWeight = 260;
        left.Controls.Add(dgvStandings, 0, 2);
        left.Controls.Add(lblSeries, 0, 3);
        left.Controls.Add(Heading("打擊排行（例行賽）"), 0, 4);
        foreach (string column in new[] { "打擊率", "球隊", "", "全壘打", "球隊", "" }) dgvLeaders.Columns.Add(column + dgvLeaders.Columns.Count, column);
        left.Controls.Add(dgvLeaders, 0, 5);
        foreach (string column in new[] { "防禦率", "", "勝投", "", "三振", "", "救援", "" }) dgvPitching.Columns.Add(column + dgvPitching.Columns.Count, column);
        // 姓名欄比數字欄寬；勝敗（例如 16-4）比其他數字長，再多給一點。
        for (int i = 0; i < 8; i += 2) dgvPitching.Columns[i].FillWeight = 150;
        dgvPitching.Columns[3].FillWeight = 125;
        body.Controls.Add(left, 0, 0);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        for (int i = 0; i < 4; i++) right.RowStyles.Add(new RowStyle());
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        right.RowStyles.Add(new RowStyle());
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        right.Controls.Add(Heading("下一場"), 0, 0);
        right.Controls.Add(lblNext, 0, 1);
        right.Controls.Add(lblStarters, 0, 2);
        right.Controls.Add(Heading("最近五場"), 0, 3);
        right.Controls.Add(lstRecent, 0, 4);
        right.Controls.Add(Heading("投手排行（例行賽）"), 0, 5);
        right.Controls.Add(dgvPitching, 0, 6);
        body.Controls.Add(right, 1, 0);
    }

    private void BuildSetup()
    {
        var box = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        box.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size((int)(720 * DeviceDpi / 96f), 0), Margin = new Padding(0, 0, 0, 16),
            Text = "六隊各打 120 場例行賽（上、下半季各 60 場），之後由兩個半季的冠軍打七戰四勝的台灣大賽。\n"
                + "每一場都可以親自上場，或直接模擬跳過；其他球隊的比賽會自動模擬。模擬的比賽一律打九局；平手會打延長賽，最多到第 12 局，還是平手才記和局。"
        });
        foreach (var team in CpblLeague.Teams) cmbTeam.Items.Add(team.Name);
        cmbTeam.SelectedIndex = 0;
        cmbInnings.Items.AddRange(["3 局", "5 局", "9 局"]);
        cmbInnings.SelectedIndex = 2;
        box.Controls.Add(Row("我的球隊", cmbTeam));
        box.Controls.Add(Row("親自上場打", cmbInnings));
        var start = new Button { Text = "開始新賽季", AutoSize = true, Padding = new Padding(18, 6, 18, 6), Margin = new Padding(0, 16, 0, 0) };
        start.Click += (_, _) =>
        {
            int[] lengths = [3, 5, 9];
            season = Season.Create(cmbTeam.SelectedIndex, lengths[cmbInnings.SelectedIndex], Random.Shared.Next(), rosters);
            Save();
            half = 0;
            ShowSeason();
        };
        box.Controls.Add(start);
        setup.Controls.Add(box);

        static Control Row(string title, Control value)
        {
            var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
            row.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(0, 6, 12, 0), MinimumSize = new Size(110, 0) });
            row.Controls.Add(value);
            return row;
        }
    }

    // 共用事件：三個選項按鈕都進來這裡，從 sender 的 Tag 得知要看哪個半季。
    private void Half_CheckedChanged(object? sender, EventArgs e)
    {
        if (sender is not RadioButton { Checked: true, Tag: int chosen } || season is null) return;
        half = chosen;
        FillStandings();
    }

    private void Save()
    {
        try
        {
            data.WriteSetting(SettingName, season?.Serialize() ?? "");
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show(this, $"賽季進度未能儲存：{ex.Message}", "儲存失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowSeason()
    {
        body.Visible = season is not null;
        setup.Visible = season is null;
        actions.Controls.Clear();
        if (season is null)
        {
            actions.Controls.Add(Action("關閉", Close));
            Theme.Style(actions);
            Theme.Style(setup);
            return;
        }
        var teams = CpblLeague.Teams;
        var state = season.State;
        int played = season.GamesPlayedBy(season.PlayerTeam);
        lblStatus.Text = season.Finished ? $"{teams[season.PlayerTeam].Name}　賽季結束　總冠軍：{teams[state.Champion].Name}"
            : season.RegularSeasonOver ? $"{teams[season.PlayerTeam].Name}　例行賽結束，台灣大賽進行中（七戰四勝）"
            : $"{teams[season.PlayerTeam].Name}　例行賽 {(played < Season.HalfDays ? "上半季" : "下半季")}　已賽 {played} / {Season.RegularDays} 場";
        FillStandings();

        if (state.Finalists.Length == 2)
        {
            var (top, other) = season.SeriesScore();
            lblSeries.Text = $"台灣大賽　{teams[state.Finalists[0]].Name}  {top} : {other}  {teams[state.Finalists[1]].Name}";
        }
        else lblSeries.Text = "";

        dgvLeaders.Rows.Clear();
        var averages = season.AverageLeaders().ToList();
        var homers = season.HomeRunLeaders().ToList();
        for (int i = 0; i < Math.Max(averages.Count, homers.Count); i++)
            dgvLeaders.Rows.Add(
                i < averages.Count ? averages[i].Name : "", i < averages.Count ? teams[averages[i].Team].ShortName : "",
                i < averages.Count ? averages[i].Average.ToString(".000") : "",
                i < homers.Count ? homers[i].Name : "", i < homers.Count ? teams[homers[i].Team].ShortName : "",
                i < homers.Count ? $"{homers[i].HomeRuns}" : "");
        dgvLeaders.ClearSelection();

        dgvPitching.Rows.Clear();
        var eras = season.EraLeaders().ToList();
        var wins = season.WinLeaders().ToList();
        var strikeouts = season.StrikeoutLeaders().ToList();
        var saves = season.SaveLeaders().ToList();
        string Who(SeasonPitching p) => p.Name;
        for (int i = 0; i < new[] { eras.Count, wins.Count, strikeouts.Count, saves.Count }.Max(); i++)
            dgvPitching.Rows.Add(
                i < eras.Count ? Who(eras[i]) : "", i < eras.Count ? eras[i].EarnedRunAverage.ToString("0.00") : "",
                i < wins.Count ? Who(wins[i]) : "", i < wins.Count ? $"{wins[i].Wins}-{wins[i].Losses}" : "",
                i < strikeouts.Count ? Who(strikeouts[i]) : "", i < strikeouts.Count ? $"{strikeouts[i].Strikeouts}" : "",
                i < saves.Count ? Who(saves[i]) : "", i < saves.Count ? $"{saves[i].Saves}" : "");
        dgvPitching.ClearSelection();

        var next = season.NextForPlayer;
        if (next is not null)
        {
            string title = next.Series > 0 ? $"台灣大賽 第 {next.Series} 戰" : $"第 {next.Day} 天";
            lblNext.Text = $"{title}　{teams[next.Away].Name}（客）對 {teams[next.Home].Name}（主）";
            lblStarters.Text = $"預定先發　{season.StarterFor(next.Away).Name}　對　{season.StarterFor(next.Home).Name}";
        }
        else
        {
            lblNext.Text = season.Finished ? "賽季已經結束。" : "我方沒有進入台灣大賽。";
            lblStarters.Text = season.Finished ? "" : "可以直接模擬完剩下的比賽。";
        }

        lstRecent.Items.Clear();
        foreach (var game in state.Games.Where(g => g.Played && g.Involves(season.PlayerTeam)).OrderByDescending(g => g.Day).Take(5))
        {
            bool away = game.Away == season.PlayerTeam;
            int ours = away ? game.AwayScore : game.HomeScore, theirs = away ? game.HomeScore : game.AwayScore;
            string label = game.Series > 0 ? $"台灣大賽 {game.Series}" : $"第 {game.Day} 天";
            lstRecent.Items.Add($"{label}　{(away ? "客場" : "主場")} 對 {teams[away ? game.Home : game.Away].ShortName}　{ours} : {theirs}　{(ours == theirs ? "和" : ours > theirs ? "勝" : "敗")}");
        }
        if (lstRecent.Items.Count == 0) lstRecent.Items.Add("還沒有比賽");

        if (next is not null)
        {
            actions.Controls.Add(Action($"親自上場（{state.PlayInnings} 局）", () =>
            {
                GameOptions.LevelIndex = cmbLevel.SelectedIndex;
                season.SimulateOthersBefore(next);
                Save();
                GameToPlay = next;
                DialogResult = DialogResult.OK;
            }, primary: true));
            actions.Controls.Add(new Label { Text = "難度", AutoSize = true, Margin = new Padding(8, 12, 4, 0) });
            if (cmbLevel.Items.Count == 0) cmbLevel.Items.AddRange([.. Difficulty.All.Select(level => level.Name)]);
            cmbLevel.SelectedIndex = GameOptions.LevelIndex;
            cmbLevel.Margin = new Padding(0, 8, 12, 0);
            actions.Controls.Add(cmbLevel);
            actions.Controls.Add(Action("模擬這一場", () => Simulate(() => season.SimulatePlayerGames(1))));
            actions.Controls.Add(Action("模擬 10 場", () => Simulate(() => season.SimulatePlayerGames(10))));
        }
        if (!season.RegularSeasonOver) actions.Controls.Add(Action("模擬到例行賽結束", () => Simulate(season.SimulateRegularSeason)));
        if (!season.Finished) actions.Controls.Add(Action("模擬完整個賽季", () => Simulate(season.SimulateToEnd)));
        actions.Controls.Add(Action(confirmReset ? "確定刪除這個賽季？" : "重新開始賽季", () =>
        {
            // 按第一次只是詢問，再按一次才真的刪除。
            if (!confirmReset) { confirmReset = true; ShowSeason(); return; }
            confirmReset = false;
            season = null;
            Save();
            ShowSeason();
        }));
        actions.Controls.Add(Action("關閉", Close));
        Theme.Style(actions);
        Theme.Style(body);
    }

    private void Simulate(Action work)
    {
        Cursor = Cursors.WaitCursor;
        work();
        Cursor = Cursors.Default;
        confirmReset = false;
        Save();
        ShowSeason();
    }

    private void FillStandings()
    {
        if (season is null) return;
        dgvStandings.Rows.Clear();
        int rank = 1;
        foreach (var row in season.Standings(half))
        {
            int index = dgvStandings.Rows.Add($"{rank++}", (row.Team == season.PlayerTeam ? "★ " : "") + CpblLeague.Teams[row.Team].Name,
                row.Games, row.Wins, row.Losses, row.Ties, row.Games == 0 ? "—" : row.Percentage.ToString(".000"),
                row.GamesBehind == 0 ? "—" : row.GamesBehind.ToString("0.0"), row.Streak == "" ? "—" : row.Streak);
            if (row.Team == season.PlayerTeam) dgvStandings.Rows[index].DefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
        }
        dgvStandings.ClearSelection();
    }

    private static Button Action(string text, Action work, bool primary = false)
    {
        var button = new Button { Text = text, AutoSize = true, Padding = new Padding(primary ? 16 : 8, 6, primary ? 16 : 8, 6), Margin = new Padding(0, 0, 8, 0) };
        if (primary) button.Font = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold);
        button.Click += (_, _) => work();
        return button;
    }
}
