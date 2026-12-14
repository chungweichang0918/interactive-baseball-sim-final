using Baseball.Models;
using System.Diagnostics;
using System.Numerics;
using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;
using Baseball.WinForms.Widgets;

namespace Baseball.WinForms.Forms;

// 主畫面只做兩件事：把按鍵交給 MatchController，再把狀態畫出來。
// 保送推進、計分、換局等規則一律留在 GameEngine，這裡不做任何判定。
public partial class FormMain : Form
{
    private const string UiFont = "Microsoft JhengHei UI";
    private static readonly Color AccentText = Theme.Gold;
    private static readonly Color MutedText = Color.FromArgb(176, 197, 215);

    private readonly BaseballData data;
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private readonly HashSet<Keys> heldKeys = [];
    private readonly Dictionary<Control, RectangleF> hudLayout;
    private readonly List<Font> hudFonts = [];
    private MatchController? match;
    private bool logVisible;
    private readonly GameSound sound = new();
    private readonly HudButton btnSeason = new() { Name = "btnSeason", Text = "賽季模式" };
    // 賽季模式：正在進行的賽季，以及現在這一場是不是賽季裡的比賽。
    private Season? season;
    private SeasonGame? seasonGame;
    // 慢動作重播：把場內攻守的每一刻存成快照，重要的球演完後慢慢放一次。
    private readonly List<FieldingPlay> tape = [];
    private FieldingPlay? taping;
    private double replayCursor = -1;
    private bool Replaying => replayCursor >= 0;
    private bool swingHeard;

    public FormMain(BaseballData data)
    {
        InitializeComponent();
        this.data = data;
        data.Changed += data_Changed;
        view.MouseMove += view_MouseMove;
        view.MouseDown += view_MouseDown;
        MouseWheel += view_MouseWheel;
        BuildLogMenu();
        btnSeason.Click += btnSeason_Click;
        view.Controls.Add(btnSeason);
        FormClosed += (_, _) => sound.Dispose();
        hudLayout = new Dictionary<Control, RectangleF>
        {
            [btnSeason] = new(458, 466, 364, 34),
            [btnPlayers] = new(458, 424, 172, 34),
            [btnRecords] = new(650, 424, 172, 34),
            [btnLog] = new(458, 466, 172, 34),
            [btnPause] = new(1175, 22, 82, 28),
            [pnlLog] = new(1012, 188, 245, 260),
            [btnAbandon] = new(650, 466, 172, 34),
            [btnRetry] = new(1097, 675, 160, 28),
            [btnNewGame] = new(534, 348, 212, 48),
        };
        btnNewGame.FillColor = Theme.Gold;
        btnNewGame.ForeColor = Theme.Canvas;
        btnAbandon.FillColor = Theme.Red;
        btnPause.FillColor = Color.FromArgb(31, 37, 42);
        LayoutHud();
        UpdateControls();
    }

    public MatchController? CurrentMatch => match;

    private void view_Resize(object? sender, EventArgs e) => LayoutHud();

    // 按鈕與賽事訊息框依虛擬座標擺放，字體隨畫面縮放。
    private void LayoutHud()
    {
        if (hudLayout is null) return;
        float scale = view.CurrentScale;
        var oldFonts = hudFonts.ToArray();
        hudFonts.Clear();
        foreach (var (control, box) in hudLayout)
        {
            control.Bounds = view.ToClient(box);
            control.Font = CreateFont(control == btnNewGame ? 21 : 14, FontStyle.Bold);
        }
        lblLogTitle.Font = CreateFont(14, FontStyle.Bold);
        lblLogTitle.Height = Math.Max(16, (int)(29 * scale));
        rtbLog.Font = chosenLogFont ?? CreateFont(13, FontStyle.Regular);
        pnlLog.Padding = new Padding((int)(10 * scale), (int)(3 * scale), (int)(8 * scale), (int)(7 * scale));
        foreach (var font in oldFonts) font.Dispose();

        Font CreateFont(float pixels, FontStyle style)
        {
            var font = new Font(UiFont, Math.Max(8, pixels * scale), style, GraphicsUnit.Pixel);
            hudFonts.Add(font);
            return font;
        }
    }

    private void UpdateControls()
    {
        bool live = match is { Engine.IsFinished: false };
        btnNewGame.Visible = match is null;
        btnSeason.Visible = match is null;
        bool menu = match is null || match.IsPaused;
        btnPlayers.Visible = menu;
        btnRecords.Visible = menu;
        btnLog.Visible = live && menu;
        btnAbandon.Visible = live && menu;
        btnPause.Visible = live;
        btnPause.Text = match?.IsPaused == true ? "繼續" : "暫停";
        btnLog.Enabled = match is not null;
        btnLog.Text = logVisible && match is not null ? "隱藏訊息" : "賽事訊息";
        pnlLog.Visible = logVisible && match is { LivePlay: null };
        btnRetry.Text = $"重試儲存（{data.Pending.Count}）";
        btnRetry.Visible = data.Pending.Count > 0;
    }

    private void gameTimer_Tick(object? sender, EventArgs e)
    {
        if (match is not { IsPaused: false } game) return;
        var phase = game.Phase;
        SyncClock();
        if (Replaying || phase is MatchPhase.WindUp or MatchPhase.Flight or MatchPhase.BallInPlay or MatchPhase.Outcome or MatchPhase.Review
            || phase == MatchPhase.PitchAim && Direction() != Vector2.Zero)
            view.Invalidate();
    }

    // 計時以實際經過的毫秒為準；按鍵時先同步一次，讓揮棒時機不受畫面更新間隔影響。
    private void SyncClock()
    {
        double elapsed = stopwatch.Elapsed.TotalMilliseconds;
        stopwatch.Restart();
        if (match is not { } game) return;
        if (Replaying)
        {
            // 重播期間比賽停住，只把快照往前放（一秒六十格的 0.45 倍）。
            replayCursor += Math.Min(elapsed, 120) * 0.06 * 0.45;
            if (replayCursor >= tape.Count + 30) EndReplay();
            else view.ReplayFrame = tape[Math.Min((int)replayCursor, tape.Count - 1)];
            return;
        }
        var phase = game.Phase;
        game.SetMovement(Direction());
        game.Advance(Math.Min(elapsed, 120));
        if (game is { Phase: MatchPhase.BallInPlay, LivePlay: { } play })
        {
            if (play != taping) { taping = play; tape.Clear(); }
            if (tape.Count < 1500) tape.Add(play.Snapshot());
        }
        PlaySounds(game, phase, elapsed);
        if (phase != game.Phase && game.Phase == MatchPhase.Outcome && ShouldReplay(game)) StartReplay(game);
        if (phase != game.Phase)
        {
            UpdateControls();
            view.Invalidate();
        }
    }

    // ── 慢動作重播 ──
    // 全壘打、雙殺、結束半局的出局，以及挑戰後改判的攻防會重播；Enter、Space 或滑鼠左鍵略過。
    private bool ShouldReplay(MatchController game)
    {
        if (!GameOptions.Replays || game.LivePlay is null || game.LastOutcome is not { } outcome || tape.Count < 40) return false;
        if (game.Engine.IsFinished) return false;
        bool inningOver = outcome.WasTop != game.Engine.IsTop;
        return outcome.Play is PlayEvent.HomeRun or PlayEvent.DoublePlay || outcome.Headline.Contains("改判")
            || inningOver && outcome.Play is PlayEvent.GroundOut or PlayEvent.FlyOut;
    }

    private void StartReplay(MatchController game)
    {
        // 全壘打從擊球開始看；其他的看最後兩秒半。
        replayCursor = game.LastOutcome!.Play == PlayEvent.HomeRun ? 0 : Math.Max(0, tape.Count - 150);
        view.ReplayFrame = tape[(int)replayCursor];
    }

    private void EndReplay()
    {
        replayCursor = -1;
        view.ReplayFrame = null;
        stopwatch.Restart();
        view.Invalidate();
    }

    // ── 音效 ──
    private void PlaySounds(MatchController game, MatchPhase before, double elapsed)
    {
        var phase = game.Phase;
        if (phase == MatchPhase.Flight && game.SwingStartedAt is double start && game.PhaseElapsed >= start && !swingHeard && !game.BuntAttempt)
        {
            swingHeard = true;
            sound.Play("swing", 500);
        }
        if (phase != before)
        {
            if (phase is MatchPhase.WindUp or MatchPhase.Ready) swingHeard = false;
            if (phase == MatchPhase.BallInPlay) sound.Play("bat_crack");
            if (phase == MatchPhase.Outcome && game.LastOutcome is { } outcome)
            {
                if (game.LivePlay is null) sound.Play("glove_pop", 600);
                if (outcome.Runs > 0) sound.Play("cheer", 750);
                else if (outcome.Play is PlayEvent.GroundOut or PlayEvent.FlyOut or PlayEvent.DoublePlay) sound.Play("groan", 450);
            }
        }
        // 應援曲：進攻方有錄音檔才會播。得點圈有人換嗆司曲，二三壘都有人用第二首。
        bool atBat = phase is not (MatchPhase.HalfChange or MatchPhase.Finished) && !game.IsPaused && game.Mode == GameMode.Interactive;
        var bases = game.Engine.Bases;
        int team = CpblLeague.Teams.ToList().IndexOf(game.VisualTop ? game.AwayInfo : game.HomeInfo);
        string own = $"{team}-{game.Engine.CurrentBatter.Number}";
        bool chance = bases[1] is not null || bases[2] is not null, bigChance = bases[1] is not null && bases[2] is not null;
        string[] songs = !atBat ? [] : bigChance ? [$"{team}-chance2", $"{team}-chance", own]
            : chance ? [$"{team}-chance", own] : [own];
        sound.Cheer(songs, game.LivePlay is not null, elapsed);
    }

    private Vector2 Direction() => new(
        Axis(Keys.D, Keys.Right, Keys.A, Keys.Left),
        Axis(Keys.W, Keys.Up, Keys.S, Keys.Down));

    private int Axis(Keys positive, Keys positiveArrow, Keys negative, Keys negativeArrow) =>
        (heldKeys.Contains(positive) || heldKeys.Contains(positiveArrow) ? 1 : 0)
        - (heldKeys.Contains(negative) || heldKeys.Contains(negativeArrow) ? 1 : 0);

    private static bool IsArrow(Keys key) => key is Keys.Up or Keys.Down or Keys.Left or Keys.Right;
    private static bool IsDirection(Keys key) => IsArrow(key) || key is Keys.W or Keys.A or Keys.S or Keys.D;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (match is { Mode: GameMode.Interactive } && IsArrow(keyData))
        {
            heldKeys.Add(keyData);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void FormMain_KeyDown(object? sender, KeyEventArgs e)
    {
        // 按住不放時作業系統會連續送出 KeyDown，只有第一次算數。
        if (!heldKeys.Add(e.KeyCode))
        {
            e.SuppressKeyPress = match is not null;
            return;
        }
        if (HandleGameKey(e.KeyCode)) e.SuppressKeyPress = true;
    }

    private void FormMain_KeyUp(object? sender, KeyEventArgs e) => heldKeys.Remove(e.KeyCode);

    // ── 滑鼠操作 ──
    // 投球時滑鼠移到哪裡就瞄準哪裡。
    private void view_MouseMove(object? sender, MouseEventArgs e)
    {
        if (match is not { Phase: MatchPhase.PitchAim, PlayerPitching: true, IsPaused: false } game) return;
        game.AimAt(view.AimAt(e.Location));
        view.Invalidate();
    }

    // 左鍵等於空白鍵（投球、出手、揮棒、接球），右鍵等於 Enter（看球、略過結果）。
    private void view_MouseDown(object? sender, MouseEventArgs e)
    {
        if (match is not { Engine.IsFinished: false, Mode: GameMode.Interactive, IsPaused: false } game) return;
        if (Replaying) { EndReplay(); return; }
        SyncClock();
        if (e.Button == MouseButtons.Left)
        {
            if (game.Phase == MatchPhase.PitchAim) game.AimAt(view.AimAt(e.Location));
            game.PrimaryAction();
        }
        else if (e.Button == MouseButtons.Right) Skip(game);
        view.Invalidate();
    }

    // 滾輪切換球種。
    private void view_MouseWheel(object? sender, MouseEventArgs e)
    {
        if (match is not { Phase: MatchPhase.PitchAim, PlayerPitching: true, IsPaused: false } game || e.Delta == 0) return;
        var arsenal = game.Arsenal;
        int current = Math.Max(0, arsenal.ToList().IndexOf(game.SelectedPitch));
        game.SelectNumber((current + (e.Delta < 0 ? 1 : arsenal.Count - 1)) % arsenal.Count + 1);
        view.Invalidate();
    }

    // ── 賽事訊息框：字型、文字顏色、另存 ──
    private Font? chosenLogFont;

    private void BuildLogMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("訊息字型…", null, (_, _) => ChooseLogFont());
        menu.Items.Add("文字顏色…", null, (_, _) => ChooseLogColor());
        menu.Items.Add("另存賽事訊息…", null, (_, _) => SaveLog());
        rtbLog.ContextMenuStrip = menu;
        lblLogTitle.Text += "（右鍵：字型／顏色／另存）";
    }

    private void ChooseLogFont()
    {
        using var dialog = new FontDialog { Font = rtbLog.Font, ShowEffects = false, MinSize = 8, MaxSize = 28 };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        chosenLogFont = dialog.Font;
        rtbLog.Font = dialog.Font;
    }

    private void ChooseLogColor()
    {
        using var dialog = new ColorDialog { Color = rtbLog.ForeColor, FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        // 已經寫進去的訊息一併換色，之後新增的一般訊息也用這個顏色。
        rtbLog.ForeColor = dialog.Color;
        rtbLog.SelectAll();
        rtbLog.SelectionColor = dialog.Color;
        rtbLog.DeselectAll();
    }

    private void SaveLog()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "另存賽事訊息", Filter = "RTF 文件 (*.rtf)|*.rtf|純文字 (*.txt)|*.txt", DefaultExt = "rtf", FileName = "賽事訊息"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            rtbLog.SaveFile(dialog.FileName, dialog.FilterIndex == 1 ? RichTextBoxStreamType.RichText : RichTextBoxStreamType.UnicodePlainText);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"檔案無法寫入：{ex.Message}", "儲存失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void FormMain_Deactivate(object? sender, EventArgs e) => heldKeys.Clear();

    public bool HandleGameKey(Keys key)
    {
        if (match is not { Engine.IsFinished: false } game) return false;
        if (Replaying)
        {
            if (key is Keys.Enter or Keys.Space or Keys.Escape) EndReplay();
            return true;
        }
        SyncClock();
        if (key == Keys.M)
        {
            GameOptions.Muted = sound.Muted = !sound.Muted;
            view.Invalidate();
            return true;
        }
        if (key == Keys.V)
        {
            GameOptions.Replays = !GameOptions.Replays;
            view.Invalidate();
            return true;
        }
        if (key == Keys.Escape)
        {
            game.IsPaused = !game.IsPaused;
            UpdateControls();
            view.Invalidate();
            return true;
        }
        if (game.Mode == GameMode.RuleDemo)
        {
            if (DemoEvent(key) is not PlayEvent play) return key == Keys.Enter && Skip(game);
            game.ApplyDemo(play);
            view.Invalidate();
            return true;
        }
        int number = key switch
        {
            >= Keys.D1 and <= Keys.D5 => key - Keys.D1 + 1,
            >= Keys.NumPad1 and <= Keys.NumPad5 => key - Keys.NumPad1 + 1,
            _ => 0
        };
        if (number != 0) game.SelectNumber(number);
        else if (key == Keys.Space) game.PrimaryAction();
        else if (key == Keys.C) { game.SwitchFielder(); game.Challenge(); }
        else if (key == Keys.F) game.Swing(power: true);
        else if (key == Keys.B) game.Bunt();
        else if (key == Keys.R) game.OrderSteal();
        else if (key == Keys.P) Substitute(game);
        else if (key == Keys.Enter) return Skip(game);
        else return IsDirection(key);
        view.Invalidate();
        return true;
    }

    // P：打席開始前換代打（進攻時）或換投手（守備時）。
    private void Substitute(MatchController game)
    {
        if (!game.CanSubstitute)
        {
            MessageBox.Show(this, "換人只能在打席開始、還沒投第一球的時候。", "換人", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        bool pitching = game.PlayerPitching;
        var choices = pitching
            ? game.AvailableBullpen(game.PlayerIsAway).Select(p => ((object)p, $"#{p.Number}　{p.Name}　{p.Role}　{p.HandLabel}　能力 {p.Skill}　控球 {p.Control}")).ToList()
            : game.AvailableBench(game.PlayerIsAway).Select(p =>
            {
                var rating = CpblLeague.RatingOf(p);
                return ((object)p, $"#{p.Number}　{p.Name}　{CpblLeague.BattingLabel(p)}　擊球 {rating.Contact}　長打 {rating.Power}　腳程 {rating.Speed}");
            }).ToList();
        if (choices.Count == 0)
        {
            MessageBox.Show(this, pitching ? "牛棚已經沒有可用的投手。" : "板凳已經沒有可用的球員。", "換人", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        bool wasPaused = game.IsPaused;
        game.IsPaused = true;
        using var dialog = new Form
        {
            Text = pitching ? $"換投：接替 {game.CurrentPitcher.Name}（已投 {game.PitchCount} 球）" : $"代打：取代 {game.Engine.CurrentBatter.Name}",
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(520, 300), Font = Font
        };
        var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        foreach (var (_, label) in choices) list.Items.Add(label);
        list.SelectedIndex = 0;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(6) };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
        var accept = new Button { Text = "換上場", DialogResult = DialogResult.OK, AutoSize = true };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(accept);
        dialog.Controls.Add(list);
        dialog.Controls.Add(buttons);
        dialog.AcceptButton = accept;
        dialog.CancelButton = cancel;
        list.DoubleClick += (_, _) => dialog.DialogResult = DialogResult.OK;
        if (dialog.ShowDialog(this) == DialogResult.OK && list.SelectedIndex >= 0)
        {
            var chosen = choices[list.SelectedIndex].Item1;
            if (chosen is PitcherInfo arm) game.ChangePitcher(arm);
            else if (chosen is Player bat) game.PinchHit(bat);
        }
        game.IsPaused = wasPaused;
        heldKeys.Clear();
        SyncClock();
        UpdateControls();
    }

    private bool Skip(MatchController game)
    {
        game.TakeOrSkip();
        UpdateControls();
        view.Invalidate();
        return true;
    }

    private static PlayEvent? DemoEvent(Keys key) => key switch
    {
        >= Keys.D1 and <= Keys.D9 => (PlayEvent)(key - Keys.D1),
        >= Keys.NumPad1 and <= Keys.NumPad9 => (PlayEvent)(key - Keys.NumPad1),
        Keys.D0 or Keys.NumPad0 => PlayEvent.DoublePlay,
        Keys.OemMinus or Keys.Subtract => PlayEvent.SacrificeFly,
        _ => null
    };

    public void StartMatch(MatchController created)
    {
        match = created;
        match.Logged += match_Logged;
        match.GameEnded += match_GameEnded;
        match.ResultReady += match_ResultReady;
        match.Called += (_, cue) => sound.Play("ump_" + cue, cue is "ball" or "ball4" ? 600 : 900);
        tape.Clear();
        taping = null;
        sound.Muted = GameOptions.Muted;
        sound.Crowd(true);
        view.Match = match;
        rtbLog.Clear();
        var engine = match.Engine;
        AppendLog($"{engine.AwayTeam.Name} 對 {engine.HomeTeam.Name}｜共 {engine.ScheduledInnings} 局", AccentText);
        AppendLog($"先發投手：{match.AwayPitcher.Name}（客）、{match.HomePitcher.Name}（主）", MutedText);
        if (match.Mode == GameMode.Interactive) AppendLog($"我方球隊 · {match.PlayerTeam.Name}", AccentText);
        stopwatch.Restart();
        UpdateControls();
        view.Invalidate();
    }

    private void match_Logged(object? sender, string text) => AppendLog(text);

    private void match_GameEnded(object? sender, EventArgs e)
    {
        if (match is null) return;
        try
        {
            var record = match.Engine.CreateRecord();
            data.AddRecord(record);
            saveStatus = "比賽紀錄已儲存。";
            // 賽季裡的比賽：把結果記進戰績，和 3D 版共用同一份賽季存檔。
            if (season is not null && seasonGame is not null)
            {
                season.Record(seasonGame, record, match.PitchingLines);
                data.WriteSetting("season", season.Serialize());
                saveStatus = "比賽已記入賽季戰績。";
            }
            AppendLog(saveStatus, AccentText);
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            saveStatus = "比賽紀錄尚未寫入檔案，可按「重試儲存」再試一次。";
            AppendLog(saveStatus, MutedText);
            MessageBox.Show($"比賽紀錄未能寫入：{ex.Message}\n\n紀錄已暫存，可按「重試儲存」再試一次。",
                "儲存失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        UpdateControls();
    }

    private string saveStatus = "";

    // 放到訊息佇列最後，避免在計時器事件裡直接開啟對話方塊。
    private void match_ResultReady(object? sender, EventArgs e) => BeginInvoke(ShowResult);

    private void ShowResult()
    {
        if (match is not { Engine.IsFinished: true } finished) return;
        using (var result = new FormGameResult(finished, saveStatus))
            result.ShowDialog(this);
        match = null;
        view.Match = null;
        sound.Crowd(false);
        sound.Cheer([], false, 5000);
        UpdateControls();
        view.Invalidate();
        // 賽季的比賽打完後回到賽季畫面。
        if (seasonGame is not null) { seasonGame = null; BeginInvoke(OpenSeason); }
    }

    private void btnSeason_Click(object? sender, EventArgs e) => OpenSeason();

    // 開啟賽季畫面；使用者選「親自上場」時，用賽季排定的對戰與先發投手開賽。
    private void OpenSeason()
    {
        using var window = new FormSeason(data);
        if (window.ShowDialog(this) != DialogResult.OK || window.Current is not { } current || window.GameToPlay is not { } game) return;
        var awayInfo = CpblLeague.Teams[game.Away];
        var homeInfo = CpblLeague.Teams[game.Home];
        var awayRoster = data.PlayersOf(awayInfo.Name);
        var homeRoster = data.PlayersOf(homeInfo.Name);
        try
        {
            var engine = new GameEngine(new Team(awayInfo.Name, awayRoster.Take(9)), new Team(homeInfo.Name, homeRoster.Take(9)),
                current.State.PlayInnings, GameSimulator.ExtraInnings);
            var awayPitcher = current.StarterFor(game.Away);
            var homePitcher = current.StarterFor(game.Home);
            var created = new MatchController(engine, GameMode.Interactive, awayInfo, homeInfo, awayPitcher, homePitcher,
                playerIsAway: game.Away == current.PlayerTeam)
            {
                Level = GameOptions.Level, UmpireErrorScale = GameOptions.UmpireScale,
                AwayBench = awayRoster.Skip(9).ToList(), HomeBench = homeRoster.Skip(9).ToList(),
                AwayBullpen = awayInfo.Pitchers.Where(p => p.Number != awayPitcher.Number).ToList(),
                HomeBullpen = homeInfo.Pitchers.Where(p => p.Number != homePitcher.Number).ToList()
            };
            season = current;
            seasonGame = game;
            StartMatch(created);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "無法開始比賽", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AppendLog(string text, Color? color = null)
    {
        rtbLog.SelectionStart = rtbLog.TextLength;
        rtbLog.SelectionColor = color ?? rtbLog.ForeColor;
        rtbLog.AppendText($"{text}{Environment.NewLine}");
        rtbLog.ScrollToCaret();
    }

    private bool ConfirmAbandon(string action) =>
        match is not { Engine.IsFinished: false } || MessageBox.Show(
            $"目前比賽尚未結束，{action}會中止本場且不建立紀錄。確定嗎？",
            "比賽進行中", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    private bool TrySavePending()
    {
        try
        {
            data.SavePending();
            return true;
        }
        catch (Exception ex) when (BaseballData.IsStorageError(ex))
        {
            MessageBox.Show($"仍無法儲存：{ex.Message}", "儲存失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    // 開啟其他視窗時先暫停比賽，關閉後恢復原本的暫停狀態。
    private void WhilePaused(Action action)
    {
        bool wasPaused = match?.IsPaused ?? false;
        if (match is not null) match.IsPaused = true;
        action();
        if (match is not null) match.IsPaused = wasPaused;
        stopwatch.Restart();
    }

    private void btnNewGame_Click(object? sender, EventArgs e)
    {
        using var setup = new FormGameSetup(data);
        if (setup.ShowDialog(this) == DialogResult.OK && setup.CreatedMatch is { } created) StartMatch(created);
    }

    private void btnPlayers_Click(object? sender, EventArgs e) => WhilePaused(() =>
    {
        using var manager = new FormPlayerManager(data);
        manager.ShowDialog(this);
    });

    private void btnRecords_Click(object? sender, EventArgs e) => WhilePaused(() =>
    {
        using var records = new FormRecord(data);
        records.ShowDialog(this);
    });

    private void btnLog_Click(object? sender, EventArgs e)
    {
        logVisible = !logVisible;
        UpdateControls();
    }

    private void btnPause_Click(object? sender, EventArgs e) => HandleGameKey(Keys.Escape);

    private void btnAbandon_Click(object? sender, EventArgs e) => WhilePaused(() =>
    {
        if (!ConfirmAbandon("中止比賽")) return;
        match = null;
        view.Match = null;
        seasonGame = null;
        EndReplay();
        sound.Crowd(false);
        sound.Cheer([], false, 5000);
        rtbLog.Clear();
        UpdateControls();
        view.Invalidate();
    });

    private void btnRetry_Click(object? sender, EventArgs e)
    {
        if (TrySavePending()) AppendLog("待存紀錄已寫入檔案。", AccentText);
    }

    private void data_Changed(object? sender, EventArgs e) => UpdateControls();

    private void FormMain_FormClosing(object? sender, FormClosingEventArgs e)
    {
        bool cancel = false;
        WhilePaused(() =>
        {
            if (!ConfirmAbandon("關閉程式"))
            {
                cancel = true;
                return;
            }
            if (data.Pending.Count == 0) return;
            var answer = MessageBox.Show(
                $"還有 {data.Pending.Count} 筆比賽紀錄沒有寫入檔案，關閉後會遺失。\n\n要先重試儲存嗎？",
                "尚未儲存", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            cancel = answer switch
            {
                DialogResult.Cancel => true,
                DialogResult.Yes => !TrySavePending(),
                _ => false
            };
        });
        e.Cancel = cancel;
    }
}
