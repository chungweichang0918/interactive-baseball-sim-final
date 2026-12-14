using Baseball.Models;
using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 開賽設定：選兩支球隊、先發打線與投手。名單順序就是打序，可用上下移調整。
// 隊名、陣容與局數的最終檢查交給 Team 和 GameEngine 建構子。
public partial class FormGameSetup : Form
{
    private const int LineupSize = 9;

    private readonly BaseballData data;
    private bool loading;
    private readonly ComboBox awayHand;
    private readonly ComboBox homeHand;
    private readonly Dictionary<Guid, BattingSide> gameBattingSides = [];

    public MatchController? CreatedMatch { get; private set; }

    public FormGameSetup(BaseballData data)
    {
        InitializeComponent();
        this.data = data;
        awayHand = AddHandChoice(grpAway, cmbAwayPitcher);
        homeHand = AddHandChoice(grpHome, cmbHomePitcher);
        BindBattingSide(clbAway, cmbAwayBats);
        BindBattingSide(clbHome, cmbHomeBats);
        rdoInteractive.CheckedChanged += (_, _) => cmbControlledTeam.Enabled = rdoInteractive.Checked;
        AddOptions();
        foreach (var team in CpblLeague.Teams)
        {
            cmbAway.Items.Add(team);
            cmbHome.Items.Add(team);
        }
        cmbAway.SelectedIndex = 0;
        cmbHome.SelectedIndex = 1;
        Theme.Apply(this, "比賽設定");
    }

    private void BindBattingSide(CheckedListBox list, ComboBox side)
    {
        side.Items.AddRange(["沿用球員設定", "右打", "左打", "左右開弓"]);
        bool syncing = false;
        list.SelectedIndexChanged += (_, _) =>
        {
            syncing = true;
            side.Enabled = list.SelectedItem is Player;
            side.SelectedIndex = list.SelectedItem is Player p
                ? (int)gameBattingSides.GetValueOrDefault(p.Id) : 0;
            syncing = false;
        };
        side.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || list.SelectedItem is not Player p) return;
            if (side.SelectedIndex == 0) gameBattingSides.Remove(p.Id);
            else gameBattingSides[p.Id] = (BattingSide)side.SelectedIndex;
            list.Invalidate();
        };
        side.SelectedIndex = 0;
        side.Enabled = false;
    }

    private readonly ComboBox cmbLevel = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox cmbUmpire = new() { DropDownStyle = ComboBoxStyle.DropDownList };

    // 難度與裁判誤判頻率。用程式新增的控制項要依螢幕顯示比例換算位置。
    private void AddOptions()
    {
        int S(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96f);
        cmbControlledTeam.Width = S(250);
        var tips = new ToolTip();
        (string Title, ComboBox Box, string[] Items, int Selected, int X, string Tip)[] options =
        [
            ("難度", cmbLevel, [.. Difficulty.All.Select(level => level.Name)], GameOptions.LevelIndex, 384,
                "簡單：揮棒時機寬鬆，守備自動追球、接球、傳球\n普通：時機略寬，守備自動追球與接球\n困難：沒有任何輔助"),
            ("裁判誤判", cmbUmpire, GameOptions.UmpireModes, GameOptions.UmpireMode, 560,
                "主審在好球帶邊緣、壘審在差一點的攻防上看錯的頻率。每隊每場有兩次挑戰（比賽中按 C）。")
        ];
        foreach (var option in options)
        {
            var label = new Label { Text = option.Title, AutoSize = true, Location = new Point(S(option.X), S(473)) };
            option.Box.Location = new Point(S(option.X + (option.Title.Length > 2 ? 76 : 44)), S(470));
            option.Box.Size = new Size(S(96), S(25));
            option.Box.Items.AddRange(option.Items);
            option.Box.SelectedIndex = option.Selected;
            tips.SetToolTip(option.Box, option.Tip);
            tips.SetToolTip(label, option.Tip);
            Controls.Add(label);
            Controls.Add(option.Box);
        }
    }

    private Player MatchBatter(Player p) => gameBattingSides.TryGetValue(p.Id, out BattingSide side)
        ? new Player(p.Id, p.Name, p.Number, p.BattingSkill, p.TeamName, side) : p;

    private static ComboBox AddHandChoice(GroupBox group, ComboBox pitcher)
    {
        int handWidth = (int)Math.Round(pitcher.Width * 0.30);
        int gap = (int)Math.Round(pitcher.Width * 0.027);
        pitcher.Width -= handWidth + gap;
        var hand = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(pitcher.Right + gap, pitcher.Top),
            Size = new Size(handWidth, pitcher.Height), AccessibleName = "投球慣用手"
        };
        hand.Items.AddRange(["名單預設", "右投", "左投"]);
        hand.SelectedIndex = 0;
        pitcher.SelectedIndexChanged += (_, _) => hand.SelectedIndex = 0;
        group.Controls.Add(hand);
        return hand;
    }

    private static PitcherInfo SelectedPitcher(ComboBox list, ComboBox hand)
    {
        var pitcher = (PitcherInfo)list.SelectedItem!;
        return hand.SelectedIndex == 0 ? pitcher : pitcher with { ThrowsLeft = hand.SelectedIndex == 2 };
    }

    private void cmbTeam_SelectedIndexChanged(object? sender, EventArgs e)
    {
        bool isAway = sender == cmbAway;
        if ((isAway ? cmbAway : cmbHome).SelectedItem is not TeamInfo team) return;
        var pitchers = isAway ? cmbAwayPitcher : cmbHomePitcher;
        pitchers.Items.Clear();
        foreach (var pitcher in team.Pitchers) pitchers.Items.Add(pitcher);
        pitchers.SelectedIndex = 0;
        LoadRoster(isAway ? clbAway : clbHome, team);
        int side = cmbControlledTeam.SelectedIndex == 1 ? 1 : 0;
        cmbControlledTeam.Items.Clear();
        cmbControlledTeam.Items.AddRange([$"客隊 · {cmbAway.SelectedItem}", $"主隊 · {cmbHome.SelectedItem}"]);
        cmbControlledTeam.SelectedIndex = side;
        UpdateState();
    }

    private void LoadRoster(CheckedListBox list, TeamInfo team)
    {
        loading = true;
        list.Items.Clear();
        var players = data.PlayersOf(team.Name);
        for (int i = 0; i < players.Count; i++) list.Items.Add(players[i], i < LineupSize);
        loading = false;
        if (list.Items.Count > 0) list.SelectedIndex = 0;
    }

    private void clbLineup_Format(object? sender, ListControlConvertEventArgs e)
    {
        if (e.ListItem is Player player)
            e.Value = $"#{player.Number}　{player.Name}　{CpblLeague.BattingLabel(MatchBatter(player))}　{player.BattingSkill}";
    }

    private void clbLineup_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (loading) return;
        var list = (CheckedListBox)sender!;
        if (e.NewValue == CheckState.Checked && list.CheckedItems.Count >= LineupSize)
        {
            errProvider.SetError(list, $"每隊只能選 {LineupSize} 位先發。");
            e.NewValue = CheckState.Unchecked;
            return;
        }
        errProvider.SetError(list, "");
        // ItemCheck 觸發時 CheckedItems 尚未更新，先把這次的變化算進去。
        UpdateState(list, e.NewValue == CheckState.Checked ? 1 : -1);
    }

    private void UpdateState(CheckedListBox? changing = null, int delta = 0)
    {
        int away = clbAway.CheckedItems.Count + (changing == clbAway ? delta : 0);
        int home = clbHome.CheckedItems.Count + (changing == clbHome ? delta : 0);
        lblAwayCount.Text = $"已選 {away}／{LineupSize} · 名單順序即打序 · 空白鍵勾選";
        lblHomeCount.Text = $"已選 {home}／{LineupSize} · 名單順序即打序 · 空白鍵勾選";
        // 選到相同球隊時立刻提示，不必等到按下開始。
        bool sameTeam = cmbAway.SelectedItem == cmbHome.SelectedItem;
        errProvider.SetError(cmbHome, sameTeam ? "主客隊不可選同一支球隊。" : "");
        btnStart.Enabled = away == LineupSize && home == LineupSize && !sameTeam;
    }

    private void btnMove_Click(object? sender, EventArgs e)
    {
        var list = sender == btnAwayUp || sender == btnAwayDown ? clbAway : clbHome;
        int direction = sender == btnAwayUp || sender == btnHomeUp ? -1 : 1;
        int index = list.SelectedIndex;
        int target = index + direction;
        if (index < 0 || target < 0 || target >= list.Items.Count) return;

        var item = list.Items[index];
        bool isChecked = list.GetItemChecked(index);
        loading = true;
        list.Items.RemoveAt(index);
        list.Items.Insert(target, item);
        list.SetItemChecked(target, isChecked);
        loading = false;
        list.SelectedIndex = target;
    }

    private void btnStart_Click(object? sender, EventArgs e)
    {
        var awayInfo = (TeamInfo)cmbAway.SelectedItem!;
        var homeInfo = (TeamInfo)cmbHome.SelectedItem!;
        try
        {
            GameOptions.LevelIndex = cmbLevel.SelectedIndex;
            GameOptions.UmpireMode = cmbUmpire.SelectedIndex;
            var away = new Team(awayInfo.Name, clbAway.CheckedItems.Cast<Player>().Select(MatchBatter));
            var home = new Team(homeInfo.Name, clbHome.CheckedItems.Cast<Player>().Select(MatchBatter));
            var engine = new GameEngine(away, home, (int)nudInnings.Value, GameSimulator.ExtraInnings);
            var mode = rdoRuleDemo.Checked ? GameMode.RuleDemo : GameMode.Interactive;
            CreatedMatch = new MatchController(engine, mode, awayInfo, homeInfo,
                SelectedPitcher(cmbAwayPitcher, awayHand), SelectedPitcher(cmbHomePitcher, homeHand),
                playerIsAway: cmbControlledTeam.SelectedIndex == 0)
            {
                // 沒勾選先發的球員坐板凳，其餘投手待在牛棚。
                Level = GameOptions.Level,
                UmpireErrorScale = GameOptions.UmpireScale,
                AwayBench = clbAway.Items.Cast<Player>().Where(p => !clbAway.CheckedItems.Contains(p)).Select(MatchBatter).ToList(),
                HomeBench = clbHome.Items.Cast<Player>().Where(p => !clbHome.CheckedItems.Contains(p)).Select(MatchBatter).ToList(),
                AwayBullpen = awayInfo.Pitchers.Where(p => p.Number != SelectedPitcher(cmbAwayPitcher, awayHand).Number).ToList(),
                HomeBullpen = homeInfo.Pitchers.Where(p => p.Number != SelectedPitcher(cmbHomePitcher, homeHand).Number).ToList()
            };
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "無法開始比賽", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
