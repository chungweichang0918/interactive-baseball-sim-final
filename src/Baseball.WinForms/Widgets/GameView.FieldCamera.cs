
using System.Drawing.Drawing2D;
using System.Numerics;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

public sealed partial class GameView
{
    private readonly record struct FieldCamera(Vector2 Focus, float Scale)
    {
        private const float Tilt = 0.78f;

        public PointF Project(Vector2 point, float height = 0) => new(
            640 + (point.X - Focus.X) * Scale,
            383 - (point.Y - Focus.Y) * Scale * Tilt - height * Scale * 0.69f);

        public void Apply(Graphics g)
        {
            var origin = Project(Vector2.Zero);
            g.TranslateTransform(origin.X, origin.Y);
            g.ScaleTransform(Scale, -Scale * Tilt);
        }
    }

    private static readonly PointF[] InfieldCut =
    [
        new(0, -5), new(11, 5), new(23, 17), new(23, 24), new(18, 33),
        new(8, 42), new(0, 45), new(-8, 42), new(-18, 33), new(-23, 24), new(-23, 17), new(-11, 5)
    ];

    private static FieldCamera TrackPlay(FieldingPlay play)
    {
        var center = play.CameraFocus;
        float travel = Ease(UnitProgress(play.Time, 0.67));
        float scale = Math.Clamp(7.4f - 0.032f * play.CameraSeparation - 0.013f * Math.Max(0, center.Y - 39), 4.6f, 7.4f);
        return new FieldCamera(center, Lerp(9.5f, scale, travel));
    }

    private static void DrawFieldCamera(Graphics g, MatchController match, FieldingPlay play)
    {
        var camera = TrackPlay(play);
        DrawAerialStadium(g, camera);
        var defense = FieldingVisualTeam(match);
        var offense = BattingVisualTeam(match);
        for (int i = 0; i < FieldingPlay.Fielders.Length; i++)
        {
            bool active = i == play.ActiveFielder;
            var feet = camera.Project(play.FielderAt(i));
            bool move = play.InPlay && active && !play.HasBall && !play.ThrowInProgress;
            float run = move ? MathF.Sin(play.Time * 24) * 0.57f : 0;
            var pose = active && play.ThrowInProgress ? FieldThrowPose(play)
                : active && play.HasBall ? SetPose : active && play.CanReceive ? CatchPose : ReadyPose;
            if (active && play.Manual)
                DrawFieldMarker(g, feet, play.CanReceive ? HudGold : BallBlue, 17);
            DrawSmallPlayer(g, feet, camera.Scale * 4.45f, defense, pose, run);
        }
        for (int baseNumber = 0; baseNumber <= 3; baseNumber++)
        {
            if (!play.RunnerVisible(baseNumber)) continue;
            var feet = camera.Project(play.RunnerAt(baseNumber));
            float stride = MathF.Sin(play.Time * 24 + baseNumber) * 0.69f;
            DrawSmallPlayer(g, feet, camera.Scale * 4.2f, offense, ReadyPose, stride);
        }

        if (play.InPlay && !play.HasBall && !play.ThrowInProgress && play.Time < play.FlightSeconds + 0.76f)
            DrawLandingGuide(g, camera.Project(play.Landing), play);
        if (play.Manual && (play.HasBall || play.ThrowInProgress))
            DrawThrowTargets(g, camera, play);
        DrawTrackedBall(g, camera, play);
        if (match.Phase == MatchPhase.BallInPlay) DrawFieldPrompt(g, play);
    }

    private static void DrawAerialStadium(Graphics g, FieldCamera camera)
    {
        using var floor = new SolidBrush(Color.FromArgb(32, 52, 57));
        g.FillRectangle(floor, 0, 0, VirtualWidth, VirtualHeight);
        var state = g.Save();
        camera.Apply(g);

        using var outer = new SolidBrush(Color.FromArgb(136, 98, 73));
        using var grass = new SolidBrush(Color.FromArgb(54, 110, 76));
        using var darkGrass = new SolidBrush(Color.FromArgb(48, 100, 69));
        using var trim = new Pen(Color.FromArgb(241, 188, 106), 0.57f);
        using var wall = new Pen(Color.FromArgb(26, 67, 56), 2.8f);
        g.FillEllipse(outer, -126, -127, 252, 252);
        g.FillEllipse(grass, -121, -122, 242, 242);
        using var lawn = new GraphicsPath();
        lawn.AddEllipse(-120, -121, 240, 240);
        var clipped = g.Save();
        g.SetClip(lawn, CombineMode.Intersect);
        for (int x = -120; x < 120; x += 14)
            g.FillRectangle(darkGrass, x, -30, 7, 152);
        g.Restore(clipped);
        g.DrawArc(wall, -123, -124, 246, 246, 38, 104);
        g.DrawArc(trim, -124, -125, 248, 248, 38, 104);

        using var dirt = new SolidBrush(Color.FromArgb(171, 111, 79));
        using var dirtEdge = new Pen(Color.FromArgb(125, 81, 61), 0.40f) { LineJoin = LineJoin.Round };
        g.FillPolygon(dirt, InfieldCut);
        g.DrawPolygon(dirtEdge, InfieldCut);
        g.FillPolygon(grass, new PointF[] { new(0, 4.8f), new(14.7f, 19.4f), new(0, 34.6f), new(-14.7f, 19.4f) });
        g.FillEllipse(dirt, -4.8f, -4.8f, 9.6f, 9.6f);
        g.FillEllipse(dirt, -3.6f, FieldingPlay.Mound.Y - 3.6f, 7.2f, 7.2f);
        g.DrawEllipse(dirtEdge, -3.6f, FieldingPlay.Mound.Y - 3.6f, 7.2f, 7.2f);
        using var chalk = new Pen(Color.FromArgb(231, 234, 221), 0.36f);
        g.DrawLine(chalk, 0, 0, 88, 88);
        g.DrawLine(chalk, 0, 0, -88, 88);
        g.DrawRectangle(chalk, -2.6f, -1.6f, 1.8f, 3.1f);
        g.DrawRectangle(chalk, 0.8f, -1.6f, 1.8f, 3.1f);
        using var bag = new SolidBrush(Color.FromArgb(251, 244, 216));
        foreach (var basePoint in FieldingPlay.Bags)
        {
            float x = basePoint.X, y = basePoint.Y;
            g.FillPolygon(bag, new PointF[] { new(x, y - 0.9f), new(x + 0.9f, y),
                new(x, y + 0.9f), new(x - 0.9f, y) });
        }
        g.FillRectangle(bag, -1.0f, FieldingPlay.Mound.Y - 0.10f, 2.0f, 0.32f);
        g.Restore(state);
    }

    private static void DrawLandingGuide(Graphics g, PointF center, FieldingPlay play)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(play.Time * 11);
        float radius = Lerp(14, 19, pulse);
        using var line = new Pen(Color.FromArgb(play.CanReceive ? 236 : 168, HudGold), 2)
        {
            DashStyle = play.CanReceive ? DashStyle.Solid : DashStyle.Dash
        };
        g.DrawEllipse(line, center.X - radius, center.Y - radius * 0.56f, radius * 2, radius * 1.12f);
        g.DrawLine(line, center.X - 5, center.Y, center.X + 5, center.Y);
        g.DrawLine(line, center.X, center.Y - 4, center.X, center.Y + 4);
    }

    private static void DrawFieldMarker(Graphics g, PointF center, Color color, float radius)
    {
        using var shade = new Pen(Color.FromArgb(190, Theme.Canvas), 4);
        using var light = new Pen(color, 2);
        var ring = new RectangleF(center.X - radius, center.Y - 7, radius * 2, 14);
        g.DrawEllipse(shade, ring);
        g.DrawEllipse(light, ring);
    }

    private static void DrawThrowTargets(Graphics g, FieldCamera camera, FieldingPlay play)
    {
        for (int number = 1; number <= 4; number++)
        {
            var point = camera.Project(FieldingPlay.Bag(number));
            var label = new RectangleF(point.X - 22, point.Y + 11, 44, 24);
            bool selected = play.ThrowTarget == number;
            FillPanel(g, label, 5, selected ? Color.FromArgb(232, 43, 101, 121) : PanelDark);
            DrawText(g, $"{number}", 13, FontStyle.Bold, play.IsForceTarget(number) ? HudGold : Muted,
                label, AlignCentre, Segoe);
        }
    }

    private static Pose FieldThrowPose(FieldingPlay play)
    {
        float t = play.ThrowMotion;
        if (play.IsThrowWindup)
            return t < 0.51f ? SetPose.Toward(StridePose, Ease(t / 0.51f))
                : StridePose.Toward(ReleasePose, Ease((t - 0.51f) / 0.49f));
        return t < 0.62f ? ReleasePose.Toward(FollowPose, Ease(t / 0.62f))
            : FollowPose.Toward(ReadyPose, Ease((t - 0.62f) / 0.38f));
    }

    private static void DrawTrackedBall(Graphics g, FieldCamera camera, FieldingPlay play)
    {
        if (play.IsThrowWindup)
        {
            var feet = camera.Project(play.FielderPosition);
            var hand = ThrowHand(feet, camera.Scale * 4.45f, FieldThrowPose(play));
            DrawBaseball(g, hand, 3.5f, 0, 255);
            return;
        }
        if (play.HasBall)
        {
            if (play.Time - play.LastThrowAt < 0.42f)
            {
                var received = camera.Project(FieldingPlay.Bag(play.LastThrow), 1.3f);
                DrawPulse(g, received, UnitProgress(play.Time - play.LastThrowAt, 0.42), 5, 30,
                    play.LastThrowOut ? HudGold : BallBlue, 230);
            }
            return;
        }
        var ball = play.Ball;
        var shadow = camera.Project(ball.Position);
        using var shade = new SolidBrush(Color.FromArgb(127, 18, 24, 30));
        g.FillEllipse(shade, shadow.X - 6, shadow.Y - 2, 12, 4);

        Span<PointF> tail = stackalloc PointF[9];
        for (int i = 0; i < tail.Length; i++)
        {
            float t = Math.Max(0, play.Time - (tail.Length - 1 - i) * 0.029f);
            var previous = play.BallAt(t);
            tail[i] = camera.Project(previous.Position, previous.Height);
            if (play.ThrowInProgress)
            {
                var feet = camera.Project(play.FielderPosition);
                var hand = ThrowHand(feet, camera.Scale * 4.45f, ReleasePose);
                var origin = camera.Project(play.FielderPosition, 3.2f);
                float blend = 1 - Ease(UnitProgress(play.ThrowProgress - (tail.Length - 1 - i) * 0.036f, 0.32));
                tail[i] = Offset(tail[i], (hand.X - origin.X) * blend, (hand.Y - origin.Y) * blend);
            }
        }
        DrawTrail(g, tail, 7.5f, play.ThrowInProgress ? BallBlue : HudGold, 255);
        DrawBaseball(g, tail[^1], 4.5f, play.Time * 850, 255);
    }

    private static void DrawFieldPrompt(Graphics g, FieldingPlay play)
    {
        var panel = new RectangleF(475, 635, 330, 32);
        FillPanel(g, panel, 4, PanelDark);
        string role = play.Manual ? FieldingPlay.PositionNames[play.ActiveFielder] : "跟球鏡頭";
        FillPanel(g, new(477, 637, 97, 28), 3, Bronze, frame: false);
        DrawText(g, role, 12, FontStyle.Bold, Theme.Canvas, new(477, 637, 97, 28), AlignCentre);
        string action = play.InPlay ? play.Instruction : play.OverFence ? "球飛出外野牆" : "球飛向界外";
        if (!play.Manual && play.InPlay && !play.ThrowInProgress && !play.HasBall)
            action = play.IsFly ? "外野追球" : "內野處理滾地球";
        DrawText(g, action, 14, FontStyle.Bold, play.CanReceive && play.Manual ? HudGold : Color.White,
            new(583, 635, 212, 32), AlignLeft);
    }
}
