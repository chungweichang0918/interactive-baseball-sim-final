
using System.Drawing.Drawing2D;
using Baseball.Models;
using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

public sealed partial class GameView
{
    private const string JhengHei = "Microsoft JhengHei UI";
    private const string Segoe = "Segoe UI";

    private static readonly Color PanelDark = Color.FromArgb(233, 18, 23, 27);
    private static readonly Color PanelInset = Color.FromArgb(230, 43, 48, 54);
    private static readonly Color PanelEdge = Color.FromArgb(108, 162, 167, 172);
    private static readonly Color Muted = Color.FromArgb(192, 199, 202);
    private static readonly Color HudGold = Color.FromArgb(242, 206, 135);
    private static readonly Color Bronze = Color.FromArgb(204, 173, 110);
    private static readonly PointF[] DiamondBases = [new(52, 105), new(68, 91), new(52, 77), new(36, 91)];

    private static readonly StringFormat AlignLeft = Format(StringAlignment.Near);
    private static readonly StringFormat AlignCentre = Format(StringAlignment.Center);

    private static StringFormat Format(StringAlignment horizontal) => new()
    {
        Alignment = horizontal,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };

    private static void DrawHud(Graphics g, MatchController? match)
    {
        if (match is null)
        {
            DrawIdleOverlay(g);
            return;
        }

        bool follow = match.LivePlay is not null && (match.Phase != MatchPhase.BallInPlay
            || match.PhaseElapsed >= MatchController.ContactHoldMs);
        bool pitching = match.PlayerPitching && !follow;
        DrawScoreboard(g, match);

        if (!follow && match.Phase != MatchPhase.Finished)
        {
            DrawOnDeck(g, match);
            if (!pitching) DrawDefensiveRadar(g);
            DrawPlayerStrips(g, match, pitching);
        }

        if (pitching && match.Phase is MatchPhase.PitchAim or MatchPhase.WindUp)
            DrawPitchMenu(g, match);
        DrawControls(g, match, follow);
        DrawBanner(g, match);
        if (match.Mode == GameMode.Interactive && match.Phase != MatchPhase.Finished) DrawBadges(g, match);
        if (match.IsPaused) DrawPauseOverlay(g);
    }

    // 暫停鈕左邊的小標籤：我方剩下的挑戰次數，以及已經下達的盜壘指令。
    private static void DrawBadges(Graphics g, MatchController match)
    {
        FillPanel(g, new(1075, 22, 92, 28), 4, PanelDark);
        DrawText(g, $"挑戰 {match.ChallengesLeft(match.PlayerIsAway)} 次", 12, FontStyle.Bold, HudGold, new(1075, 22, 92, 28), AlignCentre);
        if (!match.StealOrdered) return;
        FillPanel(g, new(1075, 56, 182, 26), 4, PanelDark);
        DrawText(g, "盜壘指令：投手一動就跑", 12, FontStyle.Bold, Color.FromArgb(99, 223, 158), new(1075, 56, 182, 26), AlignCentre);
    }

    private static void DrawReplayBadge(Graphics g)
    {
        FillPanel(g, new(22, 120, 250, 34), 4, Color.FromArgb(235, 176, 34, 40));
        DrawText(g, "●  REPLAY　慢動作重播", 16, FontStyle.Bold, Color.White, new(34, 120, 236, 34), AlignLeft);
        FillPanel(g, new(22, 158, 250, 24), 4, PanelDark);
        DrawText(g, "Enter、Space 或滑鼠左鍵略過", 12, FontStyle.Bold, Muted, new(34, 158, 236, 24), AlignLeft);
    }

    private static void DrawScoreboard(Graphics g, MatchController match)
    {
        var engine = match.Engine;
        var outcome = match.Phase == MatchPhase.Outcome ? match.LastOutcome : null;
        bool top = match.VisualTop;
        int inning = engine.Inning - (outcome is { WasTop: false } && engine.IsTop ? 1 : 0);
        bool finished = match.Phase == MatchPhase.Finished;
        FillPanel(g, new(22, 22, 284, 89), 5, PanelDark);
        using var inningFill = new SolidBrush(Bronze);
        using var hairline = new Pen(Color.FromArgb(94, 205, 184, 138));
        g.FillRectangle(inningFill, 22, 22, 60, 50);
        g.DrawLine(hairline, 83, 72, 298, 72);
        DrawText(g, finished ? "終" : $"{inning}", 26, FontStyle.Bold, Theme.Canvas, new(26, 25, 37, 38),
            AlignCentre, finished ? JhengHei : Segoe);
        if (!finished)
            DrawText(g, top ? "上" : "下", 12, FontStyle.Bold, Theme.Canvas, new(59, 28, 19, 32), AlignCentre);
        DrawTeamScore(g, 91, match.AwayInfo, engine.AwayScore, top && !finished);
        DrawText(g, "–", 24, FontStyle.Bold, Muted, new(177, 26, 30, 39), AlignCentre, Segoe);
        DrawTeamScore(g, 212, match.HomeInfo, engine.HomeScore, !top && !finished, reverse: true);

        DrawBases(g, match, outcome);
        DrawCount(g, "B", 89, engine.Balls, 3, Color.FromArgb(99, 223, 158));
        DrawCount(g, "S", 165, engine.Strikes, 2, HudGold);
        DrawCount(g, "O", 230, outcome is not null && top != engine.IsTop ? 3 : engine.Outs,
            3, Color.FromArgb(252, 110, 96));
    }

    private static void DrawTeamScore(Graphics g, float x, TeamInfo team, int score, bool batting, bool reverse = false)
    {
        float mark = reverse ? x + 53 : x;
        float number = reverse ? x : x + 34;
        using var indicator = new SolidBrush(batting ? HudGold : Color.FromArgb(94, 109, 119));
        g.FillRectangle(indicator, reverse ? mark + 31 : mark - 5, 31, 2, 33);
        DrawEmblem(g, new(mark, 29, 28, 32), team);
        DrawText(g, $"{score}", 29, FontStyle.Bold, Color.White, new(number, 24, 51, 35), AlignCentre, Segoe);
        DrawText(g, team.ShortName, 10, FontStyle.Bold, batting ? HudGold : Muted,
            new(number, 57, 51, 13), AlignCentre);
    }

    private static void DrawCount(Graphics g, string label, float x, int count, int maximum, Color lit)
    {
        DrawText(g, label, 14, FontStyle.Bold, Color.White, new(x, 79, 16, 22), AlignCentre, Segoe);
        using var on = new SolidBrush(lit);
        using var off = new SolidBrush(Color.FromArgb(78, 82, 87));
        for (int i = 0; i < maximum; i++)
            g.FillEllipse(i < count ? on : off, x + 22 + i * 12.5f, 85, 8, 8);
    }

    private static void DrawBases(Graphics g, MatchController match, PlayOutcome? outcome)
    {
        var bases = match.Engine.Bases;
        float time = outcome is null ? 1 : UnitProgress(match.PhaseElapsed, 1060);
        using var empty = new SolidBrush(Color.FromArgb(82, 88, 94));
        using var active = new SolidBrush(HudGold);
        for (int i = 0; i < 3; i++)
        {
            bool occupied = bases[i] is { } runner &&
                (time >= 1 || outcome?.Moves.Any(m => m.Runner.Id == runner.Id) != true);
            var p = DiamondBases[i + 1];
            g.FillPolygon(occupied ? active : empty,
                [Offset(p, 0, -6), Offset(p, 9, 0), Offset(p, 0, 6), Offset(p, -9, 0)]);
        }
        if (outcome is null || time >= 1) return;
        foreach (var move in outcome.Moves)
        {
            float path = Lerp(move.FromBase + 1, move.ToBase + 1, time);
            int leg = Math.Min(3, (int)path);
            var p = Between(DiamondBases[leg], DiamondBases[(leg + 1) % 4], path - leg);
            g.FillEllipse(active, p.X - 3.5f, p.Y - 3.5f, 7, 7);
        }
    }

    public static void DrawEmblem(Graphics g, RectangleF r, TeamInfo team)
    {
        using var path = new GraphicsPath();
        path.AddLines(new PointF[] { new(r.X + r.Width * 0.5f, r.Y), new(r.Right, r.Y + r.Height * 0.16f),
            new(r.Right, r.Y + r.Height * 0.58f) });
        path.AddBezier(r.Right, r.Y + r.Height * 0.58f, r.Right - r.Width * 0.06f, r.Y + r.Height * 0.84f,
            r.X + r.Width * 0.72f, r.Y + r.Height * 0.94f, r.X + r.Width * 0.5f, r.Bottom);
        path.AddBezier(r.X + r.Width * 0.5f, r.Bottom, r.X + r.Width * 0.28f, r.Y + r.Height * 0.94f,
            r.X + r.Width * 0.06f, r.Y + r.Height * 0.84f, r.X, r.Y + r.Height * 0.58f);
        path.AddLine(r.X, r.Y + r.Height * 0.58f, r.X, r.Y + r.Height * 0.16f);
        path.CloseFigure();
        using var fill = new SolidBrush(team.Primary);
        using var border = new Pen(team.Secondary, Math.Max(1.5f, r.Width * 0.06f));
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        DrawText(g, team.Emblem, r.Height * 0.54f, FontStyle.Bold, team.OnPrimary,
            new(r.X - 4, r.Y, r.Width + 8, r.Height * 0.92f), AlignCentre);
    }

    private static void DrawDefensiveRadar(Graphics g)
    {
        using var ground = new SolidBrush(Color.FromArgb(215, 19, 23, 27));
        using var boundary = new Pen(Color.FromArgb(190, Bronze), 1);
        using var dot = new SolidBrush(HudGold);
        var bounds = new RectangleF(1105, 55, 147, 147);
        g.FillPie(ground, bounds.X, bounds.Y, bounds.Width, bounds.Height, 225, 90);
        g.DrawArc(boundary, bounds, 225, 90);
        foreach (var fielder in FieldingPlay.Fielders)
        {
            float x = 1179 + fielder.X * 0.88f;
            float y = 122 - fielder.Y * 0.66f;
            g.FillEllipse(dot, x - 2.4f, y - 2.4f, 4.8f, 4.8f);
        }
        FillPanel(g, new(1129, 126, 100, 20), 4, PanelDark, frame: false);
        DrawText(g, "守備站位", 11, FontStyle.Bold, Muted, new(1129, 126, 100, 20), AlignCentre);
    }

    private static void DrawOnDeck(Graphics g, MatchController match)
    {
        var engine = match.Engine;
        var lineup = match.VisualTop ? engine.AwayTeam.Lineup : engine.HomeTeam.Lineup;
        var batter = match.Phase == MatchPhase.Outcome ? match.LastOutcome!.Batter : engine.CurrentBatter;
        int order = BatterOrder(lineup, batter);
        FillPanel(g, new(316, 22, 294, 29), 4, PanelDark);
        DrawText(g, "NEXT", 12, FontStyle.Bold, Muted, new(321, 22, 47, 29), AlignCentre, Segoe);
        for (int i = 0; i < 2; i++)
        {
            var next = lineup[(order + i) % lineup.Count];
            float x = 371 + i * 117;
            FillPanel(g, new(x, 25, 114, 23), 2, PanelInset, frame: false);
            DrawText(g, next.Name, 12, FontStyle.Bold, Color.White, new(x + 5, 25, 81, 23), AlignLeft);
            string hand = CpblLeague.BatsLeft(next, match.VisualPitcher) ? "左" : "右";
            FillPanel(g, new(x + 87, 28, 22, 17), 2, Bronze, frame: false);
            DrawText(g, hand, 12, FontStyle.Bold, Theme.Canvas, new(x + 87, 28, 22, 17), AlignCentre);
        }
    }

    private static void DrawPlayerStrips(Graphics g, MatchController match, bool pitching)
    {
        var engine = match.Engine;
        var outcome = match.Phase == MatchPhase.Outcome ? match.LastOutcome : null;
        var pitcher = match.VisualPitcher;
        var batter = outcome?.Batter ?? engine.CurrentBatter;
        var stats = outcome?.BatterLine ?? engine.CurrentBatterLine;
        var lineup = match.VisualTop ? engine.AwayTeam.Lineup : engine.HomeTeam.Lineup;
        bool hasPitch = match.CurrentPitch is not null && match.Phase is MatchPhase.Outcome or MatchPhase.Flight;
        string pitchDetail = hasPitch && match.CurrentPitch is Pitch pitch
            ? $"{pitch.KindName}   {pitch.SpeedKph} km/h"
            : $"球數 {match.PitchCount}　均速 {match.CurrentArsenal.FastballKph}{(match.Fatigue > 0.3 ? "　體力下滑" : "")}";

        float side = match.BatterBatsLeft ? 24 : 1008;
        DrawPlayerStrip(g, pitching ? 756 : side, pitching ? 602 : 515, "投手",
            $"#{pitcher.Number}  {pitcher.Name}", pitcher.HandLabel, pitchDetail, hasPitch ? BallBlue : Muted);
        DrawPlayerStrip(g, pitching ? 1008 : side, 602, $"{BatterOrder(lineup, batter)} 棒",
            $"#{batter.Number}  {batter.Name}", match.BatterBatsLeft ? "左打" : "右打",
            $"打擊 {batter.BattingSkill}　·　本場 {stats.AtBats} 打數 {stats.Hits} 安打", HudGold);
    }

    private static void DrawPlayerStrip(Graphics g, float x, float y, string role, string name, string hand,
        string detail, Color accent)
    {
        FillPanel(g, new(x, y, 248, 52), 4, PanelDark);
        FillPanel(g, new(x + 1, y + 1, 49, 29), 3, Bronze, frame: false);
        DrawText(g, role, 13, FontStyle.Bold, Theme.Canvas, new(x + 1, y + 1, 49, 29), AlignCentre);
        DrawText(g, name, 16, FontStyle.Bold, Color.White, new(x + 57, y + 1, 139, 29), AlignLeft);
        FillPanel(g, new(x + 198, y + 5, 43, 21), 3, PanelInset, frame: false);
        DrawText(g, hand, 12, FontStyle.Bold, Color.White, new(x + 198, y + 5, 43, 21), AlignCentre);
        DrawText(g, detail, 12, FontStyle.Bold, accent, new(x + 9, y + 30, 231, 21), AlignLeft);
    }

    private static int BatterOrder(IReadOnlyList<Player> lineup, Player player)
    {
        for (int i = 0; i < lineup.Count; i++)
            if (lineup[i].Id == player.Id) return i + 1;
        return 0;
    }

    private static void DrawPitchMenu(Graphics g, MatchController match)
    {
        FillPanel(g, new(24, 657, 436, 43), 5, PanelDark);
        var arsenal = match.Arsenal;
        float width = 425f / arsenal.Count;
        for (int i = 0; i < arsenal.Count; i++)
        {
            bool active = arsenal[i] == match.SelectedPitch;
            var chip = new RectangleF(31 + i * width, 663, width - 3, 31);
            FillPanel(g, chip, 3, active ? Bronze : PanelInset, frame: false);
            DrawText(g, $"{i + 1}  {Pitch.NameOf(arsenal[i])}", 13, FontStyle.Bold, active ? Theme.Canvas : Color.White,
                chip, AlignCentre);
        }
    }

    private static void DrawControls(Graphics g, MatchController match, bool follow)
    {
        if (match.IsPaused || match.Engine.IsFinished) return;
        string? hint = match.Mode == GameMode.RuleDemo
            ? "1–9 指定事件　 0 雙殺　 - 犧牲飛　 Enter 跳過"
            : match.Phase is MatchPhase.Outcome or MatchPhase.HalfChange ? "Enter 或 滑鼠右鍵  繼續"
            : match.Phase == MatchPhase.Review ? match.Stage == ReviewStage.Offer ? "C  提出挑戰     Enter  不挑戰" : "判決審視中"
            : follow ? match.LivePlay?.Manual == true
                ? "WASD  追球     C  換人     Space  接球     1–4  傳壘" : null
            : match.PlayerPitching ? match.Phase == MatchPhase.PitchAim
                ? "滑鼠或 WASD 瞄準   左鍵或 Space 投球   滾輪選球種" : null
            : "左鍵/Space 揮棒  右鍵/Enter 看球  F 強力  B 觸擊  R 盜壘  P 換人";
        if (hint is null) return;

        float width = hint.Length > 40 ? 492 : hint.Length > 23 ? 326 : 236;
        var panel = new RectangleF((VirtualWidth - width) / 2, 674, width, 26);
        FillPanel(g, panel, 4, PanelDark, frame: false);
        DrawText(g, hint, 12, FontStyle.Bold, Color.White, panel, AlignCentre);
    }

    private static void DrawBanner(Graphics g, MatchController match)
    {
        if (match.Phase is MatchPhase.HalfChange or MatchPhase.Finished)
        {
            bool finished = match.Phase == MatchPhase.Finished;
            var band = new RectangleF(445, 175, 390, 68);
            FillPanel(g, band, 5, PanelDark);
            DrawText(g, finished ? "比賽結束" : "攻守交換", 24, FontStyle.Bold, HudGold,
                new(453, 179, 374, 31), AlignCentre);
            string detail = finished ? match.Engine.Result : match.Mode == GameMode.Interactive
                ? $"{match.PlayerTeam.ShortName} · 我方{(match.PlayerPitching ? "守備" : "打擊")}"
                : $"{match.BattingInfo.Name} 進攻";
            DrawText(g, detail, 15, FontStyle.Bold, Color.White, new(453, 212, 374, 24), AlignCentre);
            return;
        }
        if (match.Phase == MatchPhase.Review)
        {
            // 挑戰：好壞球用 ABS 電子好球帶，壘上的判決用電視輔助判決。
            var box = new RectangleF(400, 150, 480, match.ReviewIsPitch && match.Stage != ReviewStage.Offer ? 300 : 112);
            FillPanel(g, box, 5, PanelDark);
            DrawText(g, match.ReviewIsPitch ? "ABS 電子好球帶挑戰" : "電視輔助判決", 20, FontStyle.Bold, HudGold,
                new(408, 154, 464, 30), AlignCentre);
            DrawText(g, match.ReviewCall, 15, FontStyle.Bold, Color.White, new(408, 186, 464, 24), AlignCentre);
            string line = match.Stage switch
            {
                ReviewStage.Offer => $"按 C 挑戰（剩 {match.ChallengesLeft(match.PlayerIsAway)} 次），Enter 不挑戰",
                ReviewStage.Reviewing => $"{(match.ReviewByPlayer ? match.PlayerTeam.Name : "對手")} 提出挑戰，審視中…",
                _ => match.ReviewVerdict
            };
            var verdictColor = match.Stage != ReviewStage.Verdict ? HudGold
                : match.Overturned == true ? Color.FromArgb(90, 210, 140) : Color.FromArgb(240, 100, 85);
            DrawText(g, line, match.Stage == ReviewStage.Verdict ? 18 : 13, FontStyle.Bold, verdictColor, new(408, 214, 464, 30), AlignCentre);
            if (match.ReviewIsPitch && match.Stage != ReviewStage.Offer && match.CurrentPitch is Pitch pitch)
            {
                var zone = new RectangleF(590, 262, 100, 160);
                using var line2 = new Pen(Color.White, 2);
                g.DrawRectangle(line2, zone.X, zone.Y, zone.Width, zone.Height);
                if (match.Stage == ReviewStage.Verdict || match.PhaseElapsed > 1300)
                {
                    float x = Math.Clamp(640 + (match.PlayerPitching ? -1 : 1) * (float)pitch.X * 50, 420, 860), y = Math.Clamp(342 - (float)pitch.Y * 80, 250, 438);
                    using var dot = new SolidBrush(pitch.InZone ? Color.FromArgb(90, 210, 140) : Color.FromArgb(240, 100, 85));
                    g.FillEllipse(dot, x - 8.5f, y - 8.5f, 17, 17);   // 與好球帶同比例的球
                }
            }
            return;
        }
        if (match is not { Phase: MatchPhase.Outcome, LastOutcome: { } outcome }) return;

        var panel = new RectangleF(22, 120, 260, outcome.Runs > 0 || outcome.Timing is not null ? 59 : 38);
        FillPanel(g, panel, 4, PanelDark);
        using var accent = new SolidBrush(HudGold);
        g.FillRectangle(accent, 22, 120, 3, panel.Height);
        DrawText(g, outcome.Headline, 18, FontStyle.Bold, Color.White, new(34, 123, 236, 29), AlignLeft);
        if (outcome.Runs > 0 || outcome.Timing is not null)
            DrawText(g, outcome.Runs > 0 ? $"本球得 {outcome.Runs} 分" : outcome.Timing!,
                12, FontStyle.Bold, HudGold, new(34, 152, 236, 21), AlignLeft);
    }

    private static void DrawPauseOverlay(Graphics g)
    {
        using var dim = new SolidBrush(Color.FromArgb(146, 8, 11, 16));
        g.FillRectangle(dim, 0, 0, VirtualWidth, VirtualHeight);
        FillPanel(g, new(398, 150, 484, 375), 9, PanelDark);
        DrawText(g, "比賽暫停", 34, FontStyle.Bold, Color.White, new(408, 164, 464, 50), AlignCentre);
        DrawText(g, "Esc  繼續比賽", 16, FontStyle.Bold, HudGold, new(408, 214, 464, 30), AlignCentre);
        // 操作說明與可以切換的選項。
        (string Title, string Keys)[] help =
        [
            ("打擊", "Space／左鍵 揮棒　F 強力揮棒　B 觸擊　Enter／右鍵 看球"),
            ("跑壘", "R 下達或取消盜壘指令（投手出手前）"),
            ("投球", "滑鼠或 WASD 瞄準　1–5 或滾輪 選球種　Space／左鍵 投球"),
            ("守備", "WASD 移動　Space 接球　1–4 傳向壘包　C 切換守備員"),
            ("調度", "P 換代打或換投手（打席開始前）　C 挑戰判決"),
            ("選項", $"M 音效：{(GameOptions.Muted ? "關" : "開")}　　V 慢動作重播：{(GameOptions.Replays ? "開" : "關")}")
        ];
        for (int i = 0; i < help.Length; i++)
        {
            DrawText(g, help[i].Title, 12, FontStyle.Bold, HudGold, new(416, 252 + i * 26, 44, 24), AlignLeft);
            DrawText(g, help[i].Keys, 12, FontStyle.Regular, Color.White, new(460, 252 + i * 26, 416, 24), AlignLeft);
        }
    }

    private static void DrawIdleOverlay(Graphics g)
    {
        using var dim = new SolidBrush(Color.FromArgb(102, 6, 12, 16));
        g.FillRectangle(dim, 0, 0, VirtualWidth, VirtualHeight);
        var panel = new RectangleF(421, 212, 438, 306);
        FillPanel(g, panel, 9, PanelDark);
        DrawText(g, "BASEBALL", 15, FontStyle.Bold, HudGold, new(421, 232, 438, 25), AlignCentre, Segoe);
        DrawText(g, "中職六隊對抗賽", 35, FontStyle.Bold, Color.White, new(421, 265, 438, 48), AlignCentre);
    }

    private static void FillPanel(Graphics g, RectangleF r, float radius, Color color, bool frame = true)
    {
        using var path = Rounded(r, radius);
        using var fill = new SolidBrush(color);
        g.FillPath(fill, path);
        if (!frame) return;
        using var edge = new Pen(PanelEdge);
        g.DrawPath(edge, path);
    }

    internal static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawText(Graphics g, string text, float size, FontStyle style, Color color, RectangleF box,
        StringFormat format, string family = JhengHei)
    {
        using var font = new Font(family, size, style, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        g.DrawString(text, font, brush, box, format);
    }
}
