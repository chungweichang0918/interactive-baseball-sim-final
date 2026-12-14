using Baseball.Models;
using Baseball.Services;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Forms;

// 賽後畫面：逐局比分與兩隊打擊成績。內容直接取自引擎，比賽紀錄已於完賽時存檔。
public partial class FormGameResult : Form
{
    public FormGameResult(MatchController match, string saveStatus)
    {
        InitializeComponent();
        var engine = match.Engine;
        lblResult.Text = $"{engine.AwayTeam.Name} {engine.AwayScore}：{engine.HomeScore} {engine.HomeTeam.Name}　{engine.Result}";
        lblSaveStatus.Text = saveStatus;
        BuildLineScore(engine);
        grpAway.Text = $"{engine.AwayTeam.Name} 打擊成績";
        grpHome.Text = $"{engine.HomeTeam.Name} 打擊成績";
        FillBatting(dgvAway, engine.BattingOf(away: true));
        FillBatting(dgvHome, engine.BattingOf(away: false));
        Theme.Apply(this, "比賽結束");
    }

    // DataGridView 在首次顯示時會自動選取第一列，這裡清掉，避免看起來像有列被特別標示。
    private void FormGameResult_Shown(object? sender, EventArgs e)
    {
        foreach (var grid in new[] { dgvLine, dgvAway, dgvHome }) grid.ClearSelection();
    }

    private void BuildLineScore(GameEngine engine)
    {
        dgvLine.Columns.Add("team", "球隊");
        dgvLine.Columns[0].FillWeight = 260;
        for (int inning = 1; inning <= engine.InningsPlayed; inning++) dgvLine.Columns.Add($"i{inning}", $"{inning}");
        dgvLine.Columns.Add("r", "R");
        dgvLine.Columns.Add("h", "H");

        AddLineRow(engine, away: true);
        AddLineRow(engine, away: false);
        dgvLine.ClearSelection();
    }

    private void AddLineRow(GameEngine engine, bool away)
    {
        var cells = new List<object> { (away ? engine.AwayTeam : engine.HomeTeam).Name };
        for (int inning = 1; inning <= engine.InningsPlayed; inning++)
        {
            // 最後一局主隊已領先而未打下半局時，依慣例標示 X。
            bool notPlayed = !away && inning == engine.Inning && engine.IsTop;
            cells.Add(notPlayed ? "X" : $"{engine.RunsIn(away, inning)}");
        }
        cells.Add(away ? engine.AwayScore : engine.HomeScore);
        cells.Add(engine.BattingOf(away).Sum(s => s.Hits));
        dgvLine.Rows.Add(cells.ToArray());
    }

    private static void FillBatting(DataGridView grid, IReadOnlyList<BattingLine> lines)
    {
        grid.Columns.Add("name", "球員");
        grid.Columns[0].FillWeight = 260;
        foreach (string header in new[] { "AB", "H", "HR", "BB", "K", "R", "RBI", "AVG" }) grid.Columns.Add(header, header);
        grid.Columns["AVG"]!.FillWeight = 130;
        foreach (var s in lines)
            grid.Rows.Add(s.PlayerName, s.AtBats, s.Hits, s.HomeRuns, s.Walks, s.Strikeouts, s.Runs, s.RunsBattedIn, s.Average.ToString("0.000"));
        grid.ClearSelection();
    }
}
