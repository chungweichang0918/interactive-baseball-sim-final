using System.Drawing.Drawing2D;
using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

// 比賽主畫面：球場、投打動畫與抬頭資訊都在這裡繪製，全部使用 1280×720 的虛擬座標再依視窗縮放。
// 這個控制項只讀取 MatchController 的狀態，不做任何規則判定。
public sealed partial class GameView : Control
{
    public const float VirtualWidth = 1280;
    public const float VirtualHeight = 720;

    private const float ZoneCenterX = 640;
    private const float ZoneCenterY = 386;
    private const float ZoneHalfWidth = 53;
    private const float ZoneHalfHeight = 62;

    private static readonly Color Skin = Color.FromArgb(226, 176, 136);
    private static readonly Color PantsColor = Color.FromArgb(240, 240, 236);
    private static readonly Color PantsShade = Color.FromArgb(202, 204, 208);
    private static readonly TeamInfo PlaceholderTeam = new("客隊", "客隊", "棒",
        Color.FromArgb(40, 90, 170), Color.FromArgb(235, 235, 235), Color.White, []);

    private Bitmap? backdrop;
    private Bitmap? pitchingBackdrop;
    private Bitmap? battingPlate;
    private Bitmap? pitchingPlate;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public MatchController? Match { get; set; }

    // 慢動作重播時要畫的那一格；有值的時候畫面改畫這個快照，並標上「REPLAY」。
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal FieldingPlay? ReplayFrame { get; set; }

    public GameView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    private float ViewScale => Math.Max(0.1f, Math.Min(ClientSize.Width / VirtualWidth, ClientSize.Height / VirtualHeight));

    private PointF ViewOrigin => new(
        (ClientSize.Width - VirtualWidth * ViewScale) / 2,
        (ClientSize.Height - VirtualHeight * ViewScale) / 2);

    public float CurrentScale => ViewScale;

    // 把滑鼠在視窗上的位置換成投球畫面的瞄準位置（好球帶範圍是 -1 到 1）。
    public System.Numerics.Vector2 AimAt(Point client)
    {
        var origin = ViewOrigin;
        float x = (client.X - origin.X) / ViewScale, y = (client.Y - origin.Y) / ViewScale;
        return new((x - PitchCamZone.X) / PitchCamHalfWidth, -(y - PitchCamZone.Y) / PitchCamHalfHeight);
    }

    // 把虛擬座標的矩形換算成控制項座標，供表單擺放按鈕與賽事訊息框。
    public Rectangle ToClient(RectangleF box)
    {
        var origin = ViewOrigin;
        float scale = ViewScale;
        return Rectangle.Round(new RectangleF(
            origin.X + box.X * scale, origin.Y + box.Y * scale, box.Width * scale, box.Height * scale));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        backdrop?.Dispose();
        pitchingBackdrop?.Dispose();
        backdrop = null;
        pitchingBackdrop = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            backdrop?.Dispose();
            pitchingBackdrop?.Dispose();
            battingPlate?.Dispose();
            pitchingPlate?.Dispose();
        }
        base.Dispose(disposing);
    }

    private Bitmap GetBackdrop(bool pitchCamera)
    {
        ref Bitmap? selected = ref (pitchCamera ? ref pitchingBackdrop : ref backdrop);
        if (selected is not null) return selected;
        float scale = ViewScale;
        selected = new Bitmap(Math.Max(1, (int)(VirtualWidth * scale)), Math.Max(1, (int)(VirtualHeight * scale)),
            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(selected);
        ref Bitmap? plate = ref (pitchCamera ? ref pitchingPlate : ref battingPlate);
        plate ??= StadiumPainter.Load(pitchCamera);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(plate, new Rectangle(0, 0, selected.Width, selected.Height));
        return selected;
    }

    protected override void OnPaintBackground(PaintEventArgs pevent) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        var match = Match;
        var live = ReplayFrame ?? match?.LivePlay;
        bool fieldCamera = ReplayFrame is not null || live is not null && (match!.Phase == MatchPhase.Outcome
            || match.Phase == MatchPhase.BallInPlay && match.PhaseElapsed >= MatchController.ContactHoldMs);
        bool pitchCamera = match?.PlayerPitching == true;
        var origin = ViewOrigin;
        if (fieldCamera)
        {
            if (origin.X > 0.1f || origin.Y > 0.1f) g.Clear(Theme.Canvas);
        }
        else
        {
            var background = GetBackdrop(pitchCamera);
            if (background.Width < ClientSize.Width || background.Height < ClientSize.Height) g.Clear(Theme.Canvas);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImageUnscaled(background, (int)origin.X, (int)origin.Y);
            g.CompositingMode = CompositingMode.SourceOver;
        }

        g.TranslateTransform(origin.X, origin.Y);
        g.ScaleTransform(ViewScale, ViewScale);
        g.SetClip(new RectangleF(0, 0, VirtualWidth, VirtualHeight), CombineMode.Intersect);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        if (fieldCamera) DrawFieldCamera(g, match!, live!);
        else if (pitchCamera) DrawBehindPitcher(g, match!);
        else if (match is not null) DrawAtBat(g, match);
        DrawHud(g, match);
        if (ReplayFrame is not null) DrawReplayBadge(g);
    }

    private static void DrawAtBat(Graphics g, MatchController? match)
    {
        var (fieldPlay, playTime) = LiveFieldPlay(match);
        DrawFielders(g, match, fieldPlay, playTime);
        DrawPitcher(g, match);
        DrawBatter(g, match);
        DrawStrikeZone(g, match);
        DrawPitchEffects(g, match);
        DrawFieldBall(g, fieldPlay, playTime);
        if (match is { Phase: MatchPhase.BallInPlay, CurrentPitch: Pitch pitch })
            DrawCameraContact(g, match, PitchTarget(pitch), 13);
    }

    private static void DrawStrikeZone(Graphics g, MatchController? match)
    {
        if (match is null or { Mode: GameMode.RuleDemo }
            || match.Phase is MatchPhase.BallInPlay or MatchPhase.HalfChange or MatchPhase.Finished) return;

        var zone = RectangleF.FromLTRB(
            ZoneCenterX - ZoneHalfWidth, ZoneCenterY - ZoneHalfHeight,
            ZoneCenterX + ZoneHalfWidth, ZoneCenterY + ZoneHalfHeight);

        if (match is { Phase: MatchPhase.Outcome })
        {
            if (match.CurrentPitch is Pitch resolved && match.LastOutcome is { Play: PlayEvent.Ball or PlayEvent.Strike })
            {
                var target = PitchTarget(resolved);
                float t = UnitProgress(match.PhaseElapsed, 500);
                DrawPulse(g, target, t, 13, 39, resolved.InZone ? HudGold : BallBlue, 210);
                if (t < 1) DrawBaseball(g, target, 7, 0, (int)(225 * (1 - t)));
            }
            return;
        }

        using var fill = new SolidBrush(Color.FromArgb(22, 15, 30, 48));
        g.FillRectangle(fill, zone);
        using var guide = new Pen(Color.FromArgb(93, 216, 239, 250), 1);
        g.DrawRectangle(guide, zone.X, zone.Y, zone.Width, zone.Height);
        for (int i = 1; i < 3; i++)
        {
            float x = zone.X + zone.Width * i / 3;
            float y = zone.Y + zone.Height * i / 3;
            g.DrawLine(guide, x, zone.Y, x, zone.Bottom);
            g.DrawLine(guide, zone.X, y, zone.Right, y);
        }
        using var frame = new Pen(Color.FromArgb(215, 219, 246, 255), 2.2f) { EndCap = LineCap.Round };
        DrawCorner(zone.Left, zone.Top, 1, 1);
        DrawCorner(zone.Right, zone.Top, -1, 1);
        DrawCorner(zone.Left, zone.Bottom, 1, -1);
        DrawCorner(zone.Right, zone.Bottom, -1, -1);

        if (match is { Phase: MatchPhase.Flight, CurrentPitch: Pitch pitch })
        {
            float t = UnitProgress(match.PhaseElapsed, match.FlightMs);
            var target = PitchTarget(pitch);
            bool inWindow = Math.Abs(match.PhaseElapsed - match.FlightMs) <= 35;
            float radius = Lerp(60, 13, t);
            var color = inWindow ? HudGold : BallBlue;
            using var shadow = new Pen(Color.FromArgb(155, 8, 19, 32), 4);
            using var ring = new Pen(color, inWindow ? 3 : 2);
            g.DrawEllipse(shadow, target.X - radius, target.Y - radius, radius * 2, radius * 2);
            g.DrawEllipse(ring, target.X - radius, target.Y - radius, radius * 2, radius * 2);
            g.DrawLine(ring, target.X - 5, target.Y, target.X + 5, target.Y);
            g.DrawLine(ring, target.X, target.Y - 5, target.X, target.Y + 5);
        }

        void DrawCorner(float x, float y, float dx, float dy) =>
            g.DrawLines(frame, new PointF[] { new(x + 16 * dx, y), new(x, y), new(x, y + 16 * dy) });
    }

    private static void DrawBaseball(Graphics g, PointF c, float radius, float spin, int alpha)
    {
        if (alpha <= 0) return;
        using (var body = new SolidBrush(Color.FromArgb(alpha, 250, 248, 240)))
            g.FillEllipse(body, c.X - radius, c.Y - radius, radius * 2, radius * 2);
        using (var edge = new Pen(Color.FromArgb(alpha / 3, 110, 100, 90), 0.8f))
            g.DrawEllipse(edge, c.X - radius, c.Y - radius, radius * 2, radius * 2);
        if (radius < 5) return;
        using var seam = new Pen(Color.FromArgb(alpha, 205, 50, 50), Math.Max(1, radius * 0.12f));
        float wobble = (float)Math.Sin(spin * 0.01f) * radius * 0.3f;
        g.DrawArc(seam, c.X - radius * 1.5f + wobble, c.Y - radius * 0.9f, radius * 1.4f, radius * 1.8f, -60, 120);
        g.DrawArc(seam, c.X + radius * 0.1f + wobble, c.Y - radius * 0.9f, radius * 1.4f, radius * 1.8f, 120, 120);
    }

    private const float BatterWidthScale = 0.73f;
    private const float BatterHeightScale = 0.94f;
    private static readonly PointF BatterOrigin = new(61, 25);

    private static void DrawBatter(Graphics g, MatchController? match)
    {
        var team = BattingVisualTeam(match);
        int number = match switch
        {
            { Phase: MatchPhase.Outcome, LastOutcome: { } play } => play.Batter.Number,
            { Engine.IsFinished: false } => match.Engine.CurrentBatter.Number,
            _ => 1
        };
        var batterState = g.Save();
        bool left = match?.BatterBatsLeft == true;
        if (left)
        {
            g.TranslateTransform(ZoneCenterX * 2, 0);
            g.ScaleTransform(-1, 1);
        }
        g.TranslateTransform(BatterOrigin.X, BatterOrigin.Y);
        g.ScaleTransform(BatterWidthScale, BatterHeightScale);
        float swing = SwingPose(match);
        float load = MathF.Sin(swing * MathF.PI * 2) * -9;
        float shift = swing * 44 + load;
        float stride = 37 * MathF.Sin(swing * MathF.PI / 2);
        using var pants = new LinearGradientBrush(new RectangleF(220, 340, 310, 360), PantsColor, PantsShade, LinearGradientMode.Horizontal)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(143, 153, 155), Color.FromArgb(217, 223, 222), Color.FromArgb(247, 246, 236),
                    Color.FromArgb(200, 205, 202), Color.FromArgb(125, 135, 140)],
                Positions = [0, 0.25f, 0.43f, 0.72f, 1]
            }
        };
        using var shoe = new SolidBrush(Color.FromArgb(34, 38, 52));
        using var stripe = new SolidBrush(team.Primary);
        using (var shadowShape = new GraphicsPath())
        {
            shadowShape.AddEllipse(170, 655, 390, 46);
            using var shadow = new PathGradientBrush(shadowShape)
            {
                CenterColor = Color.FromArgb(148, 20, 17, 12),
                SurroundColors = [Color.FromArgb(0, 20, 17, 12)]
            };
            g.FillPath(shadow, shadowShape);
        }

        // 後腳（靠近鏡頭）與前腳
        var hipBack = new PointF(322 + shift * 0.5f, 372);
        var kneeBack = new PointF(276 + shift * 0.48f, 505);
        var ankleBack = new PointF(308 + swing * 16, 666 - swing * 12);
        var hipFront = new PointF(424 + shift, 376);
        var kneeFront = new PointF(452 + shift + stride * 0.35f, 482);
        var ankleFront = new PointF(401 + stride, 600);
        Limb(g, pants, hipFront, kneeFront, 90, 61);
        Limb(g, pants, kneeFront, ankleFront, 61, 41);
        g.FillEllipse(shoe, ankleFront.X - 38, ankleFront.Y - 6, 88, 32);
        Limb(g, pants, hipBack, kneeBack, 102, 68);
        Limb(g, pants, kneeBack, ankleBack, 68, 44);
        g.FillEllipse(shoe, ankleBack.X - 52, ankleBack.Y - 6, 117, 33);
        using var sole = new Pen(Color.FromArgb(195, 211, 224), 3);
        g.DrawArc(sole, ankleBack.X - 50, ankleBack.Y - 6, 113, 31, 26, 139);
        using var guard = new SolidBrush(Color.FromArgb(200, HelmetColor(team)));
        Limb(g, guard, Offset(kneeFront, -15, 22), Offset(ankleFront, 8, -25), 20, 17);
        using var piping = new Pen(Color.FromArgb(93, 72, 88, 113), 3);
        g.DrawBezier(piping, hipBack.X - 36, hipBack.Y + 25, kneeBack.X - 51, kneeBack.Y - 22,
            ankleBack.X - 27, ankleBack.Y - 73, ankleBack.X - 22, ankleBack.Y - 8);
        Limb(g, stripe, new PointF(hipBack.X - 41, hipBack.Y + 30), new PointF(kneeBack.X - 29, kneeBack.Y), 5, 4);
        using var crease = new Pen(Color.FromArgb(71, 60, 72, 76), 2);
        g.DrawBezier(crease, kneeBack.X - 24, kneeBack.Y + 2, kneeBack.X - 7, kneeBack.Y + 10,
            kneeBack.X + 16, kneeBack.Y - 8, kneeBack.X + 23, kneeBack.Y - 12);
        g.DrawBezier(crease, ankleBack.X - 13, ankleBack.Y - 37, ankleBack.X + 2, ankleBack.Y - 28,
            ankleBack.X + 14, ankleBack.Y - 41, ankleBack.X + 15, ankleBack.Y - 41);

        // 軀幹（背面）
        using var torso = new GraphicsPath();
        torso.AddBezier(286 + shift * 0.4f, 214, 292 + shift * 0.5f, 170, 480 + shift, 168, 512 + shift, 208);
        torso.AddLine(512 + shift, 208, 472 + shift, 374);
        torso.AddBezier(472 + shift, 374, 420 + shift, 392, 330 + shift * 0.5f, 392, 276 + shift * 0.5f, 372);
        torso.CloseFigure();
        using var jersey = new LinearGradientBrush(new RectangleF(270, 160, 260, 240),
            team.Primary, team.Primary, LinearGradientMode.Horizontal)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [ControlPaint.Dark(team.Primary, 0.27f), team.Primary,
                    ControlPaint.Light(team.Primary, 0.14f), ControlPaint.Dark(team.Primary, 0.30f)],
                Positions = [0, 0.28f, 0.50f, 1]
            }
        };
        g.FillPath(jersey, torso);
        using var edge = new Pen(Color.FromArgb(105, ControlPaint.Dark(team.Primary, 0.3f)), 2.2f);
        g.DrawPath(edge, torso);
        using var stitching = new Pen(Color.FromArgb(55, team.OnPrimary), 2);
        g.DrawBezier(stitching, 295 + shift * 0.45f, 271, 288 + shift * 0.5f, 306,
            307 + shift * 0.5f, 341, 319 + shift * 0.5f, 365);
        using var belt = new SolidBrush(Color.FromArgb(30, 30, 36));
        g.FillPolygon(belt, new PointF[]
        {
            new(275 + shift * 0.5f, 366), new(472 + shift, 368), new(470 + shift, 386), new(276 + shift * 0.5f, 386)
        });

        // 背號與隊名
        var state = g.Save();
        g.TranslateTransform(389 + shift * 0.8f, 316);
        if (left) g.ScaleTransform(-1, 1);
        g.RotateTransform(left ? 2 : -2);
        using var ink = new SolidBrush(team.OnPrimary);
        using var nameFont = new Font("Microsoft JhengHei UI", 32, FontStyle.Bold, GraphicsUnit.Pixel);
        using var numberFont = new Font("Segoe UI", 42, FontStyle.Bold, GraphicsUnit.Pixel);
        using var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(team.ShortName, nameFont, ink, -4, -32, centre);
        g.DrawString($"{number}", numberFont, ink, 3, 13, centre);
        g.Restore(state);

        // 手與球棒：揮棒時由肩上掃向好球帶
        var target = match?.CurrentPitch is Pitch pitch ? PitchTarget(pitch) : new PointF(ZoneCenterX, ZoneCenterY);
        if (left) target.X = ZoneCenterX * 2 - target.X;
        target = new PointF(
            (target.X - BatterOrigin.X) / BatterWidthScale,
            (target.Y - BatterOrigin.Y) / BatterHeightScale);
        var impactHands = new PointF(Lerp(490, target.X, 0.26f), Lerp(325, target.Y, 0.74f));
        float impactAngle = MathF.Atan2(target.Y - impactHands.Y, target.X - impactHands.X) * 180 / MathF.PI;
        float impactLength = MathF.Sqrt(MathF.Pow(target.X - impactHands.X, 2) + MathF.Pow(target.Y - impactHands.Y, 2)) + 27;
        float loadMotion = match is { Phase: MatchPhase.WindUp }
            ? MathF.Sin(UnitProgress(match.PhaseElapsed, MatchController.WindUpMs) * MathF.PI) : 0;
        var readyHands = new PointF(469 - 14 * loadMotion, 226 + 11 * loadMotion);
        var finishHands = new PointF(522, 203);
        float contact = Math.Min(1, swing * 2);
        float finish = Math.Max(0, swing * 2 - 1);
        var hands = Between(Between(readyHands, impactHands, contact), finishHands, finish);
        float batAngle = Lerp(Lerp(-137 - 8 * loadMotion, impactAngle, contact), -73, finish);
        float batLength = Lerp(Lerp(207, impactLength, contact), 157, finish);
        if (swing is > 0.16f and < 0.84f)
        {
            var tip = Polar(hands, batAngle, batLength);
            using var streak = new Pen(Color.FromArgb((int)(104 * MathF.Sin(swing * MathF.PI)), HudGold), 5.5f)
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawBezier(streak, Polar(hands, batAngle - 50, batLength * 0.86f),
                Polar(hands, batAngle - 39, batLength * 1.05f),
                Polar(hands, batAngle - 12, batLength * 1.06f), tip);
        }
        DrawBat(g, hands, batAngle, batLength);
        using var sleeve = new LinearGradientBrush(new RectangleF(282, 169, 283, 255),
            ControlPaint.Light(team.Primary, 0.17f), ControlPaint.Dark(team.Primary, 0.17f), LinearGradientMode.ForwardDiagonal);
        using var forearm = new LinearGradientBrush(new RectangleF(303, 191, 333, 300),
            Color.FromArgb(242, 194, 152), Color.FromArgb(151, 90, 62), LinearGradientMode.ForwardDiagonal);
        var shoulderBack = new PointF(304 + shift * 0.5f, 214);
        var shoulderFront = new PointF(500 + shift, 212);
        var elbowBack = new PointF(shoulderBack.X + (hands.X - shoulderBack.X) * 0.3f - contact * 24, Lerp(shoulderBack.Y, hands.Y, 0.72f) + 32);
        var elbowFront = new PointF((shoulderFront.X + hands.X) / 2 + 26, Lerp(shoulderFront.Y, hands.Y, 0.69f) + 46);
        Limb(g, sleeve, shoulderBack, elbowBack, 58, 40);
        Limb(g, forearm, elbowBack, hands, 31, 24);
        Limb(g, sleeve, shoulderFront, elbowFront, 56, 37);
        Limb(g, forearm, elbowFront, hands, 34, 25);
        using var cuff = new SolidBrush(Color.FromArgb(180, team.OnPrimary));
        Limb(g, cuff, Between(shoulderFront, elbowFront, 0.76f), Between(shoulderFront, elbowFront, 0.92f), 41, 38);
        using var glove = new LinearGradientBrush(new RectangleF(hands.X - 22, hands.Y - 20, 44, 40),
            Color.FromArgb(59, 70, 74), Color.FromArgb(14, 18, 25), LinearGradientMode.ForwardDiagonal);
        g.FillEllipse(glove, hands.X - 22, hands.Y - 19, 44, 38);
        using var gloveSeam = new Pen(Color.FromArgb(155, 214, 219, 220), 1.5f);
        g.DrawArc(gloveSeam, hands.X - 18, hands.Y - 14, 32, 28, 199, 152);

        // 頭盔
        float headX = 463 + shift * 0.96f;
        using var neck = new SolidBrush(Color.FromArgb(185, 124, 84));
        g.FillEllipse(neck, headX - 36, 150, 74, 62);
        var helmetColor = HelmetColor(team);
        using var helmet = new LinearGradientBrush(new RectangleF(headX - 66, 74, 132, 110),
            ControlPaint.Light(helmetColor, 0.35f), ControlPaint.Dark(helmetColor, 0.12f), LinearGradientMode.ForwardDiagonal);
        g.FillEllipse(helmet, headX - 64, 80, 128, 104);
        g.FillPolygon(helmet, new PointF[] { new(headX + 34, 148), new(headX + 112, 158), new(headX + 92, 174), new(headX + 28, 172) });
        g.FillEllipse(helmet, headX - 40, 146, 50, 44);
        using (var reflection = new GraphicsPath())
        {
            reflection.AddEllipse(headX - 46, 85, 70, 34);
            using var gloss = new PathGradientBrush(reflection)
            {
                CenterColor = Color.FromArgb(107, 229, 237, 246),
                SurroundColors = [Color.FromArgb(0, 229, 237, 246)]
            };
            g.FillPath(gloss, reflection);
        }
        using var trim = new Pen(Color.FromArgb(120, team.Primary), 2.8f);
        g.DrawArc(trim, headX - 60, 81, 121, 100, 209, 106);
        g.Restore(batterState);
    }

    private static void DrawBat(Graphics g, PointF hands, float angle, float length)
    {
        var tip = Polar(hands, angle, length);
        var knob = Polar(hands, angle, -22);
        using var wood = new LinearGradientBrush(knob, tip, Color.FromArgb(60, 42, 30), Color.FromArgb(150, 100, 58));
        Limb(g, wood, knob, Polar(hands, angle, length * 0.5f), 9, 12);
        Limb(g, wood, Polar(hands, angle, length * 0.5f), tip, 12, 22);
        using var grip = new SolidBrush(Color.FromArgb(35, 38, 45));
        Limb(g, grip, knob, Polar(hands, angle, 27), 9, 10);
        using var lacquer = new Pen(Color.FromArgb(138, 255, 210, 147), 2.5f) { EndCap = LineCap.Round };
        g.DrawLine(lacquer, Polar(hands, angle, length * 0.57f), Polar(hands, angle, length * 0.96f));
    }

    private static void Limb(Graphics g, Brush brush, PointF a, PointF b, float widthA, float widthB)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float length = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy));
        float nx = -dy / length, ny = dx / length;
        ReadOnlySpan<PointF> outline = stackalloc PointF[]
        {
            new(a.X + nx * widthA / 2, a.Y + ny * widthA / 2),
            new(b.X + nx * widthB / 2, b.Y + ny * widthB / 2),
            new(b.X - nx * widthB / 2, b.Y - ny * widthB / 2),
            new(a.X - nx * widthA / 2, a.Y - ny * widthA / 2)
        };
        g.FillPolygon(brush, outline);
        g.FillEllipse(brush, a.X - widthA / 2, a.Y - widthA / 2, widthA, widthA);
        g.FillEllipse(brush, b.X - widthB / 2, b.Y - widthB / 2, widthB, widthB);
    }

    private static PointF Polar(PointF origin, float degrees, float length)
    {
        float radians = degrees * MathF.PI / 180;
        return new PointF(origin.X + MathF.Cos(radians) * length, origin.Y + MathF.Sin(radians) * length);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
