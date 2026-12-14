
using System.Drawing.Drawing2D;
using Baseball.Services;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

public sealed partial class GameView
{
    private static readonly PointF PitchCamFeet = new(353, 584);
    private const float PitchCamHeight = 189;
    private static readonly PointF CatcherFeet = new(638, 277);
    private static readonly PointF PitchCamZone = new(640, 228);
    private const float PitchCamHalfWidth = 42;
    private const float PitchCamHalfHeight = 48;

    private static PointF PitchCamTarget(Pitch pitch) =>
        Offset(PitchCamZone, -(float)pitch.X * PitchCamHalfWidth, -(float)pitch.Y * PitchCamHalfHeight);

    private static void DrawBehindPitcher(Graphics g, MatchController match)
    {
        var club = FieldingVisualTeam(match);
        var umpire = club with
        {
            Primary = Color.FromArgb(38, 47, 58), Secondary = Color.FromArgb(28, 35, 43)
        };
        DrawSmallPlayer(g, Offset(CatcherFeet, -3, -13), 103, umpire, PickPose with { Crouch = 1.2f });
        DrawSmallPlayer(g, CatcherFeet, 81, club,
            PickPose with { Crouch = 2.0f, Arm = 66, Glove = -40, Stride = 0.34f });
        using (var mask = new Pen(Color.FromArgb(192, 207, 215), 1.25f))
        {
            var c = Offset(CatcherFeet, 2, -60);
            g.DrawEllipse(mask, c.X - 10, c.Y - 9, 20, 17);
            for (int i = -1; i <= 1; i++)
                g.DrawLine(mask, c.X - 9, c.Y + i * 4, c.X + 9, c.Y + i * 4);
        }
        DrawPitchViewBatter(g, match);
        DrawPitcherRig(g, PitchCamFeet, PitchCamHeight, match, rear: true);
        DrawPitchViewZone(g, match);
        DrawPitchViewBall(g, match);
        if (match.Phase is MatchPhase.PitchAim or MatchPhase.WindUp) DrawReleaseMeter(g, match);
    }

    private static void DrawPitchViewBatter(Graphics g, MatchController match)
    {
        var team = BattingVisualTeam(match);
        bool mirror = match.BatterBatsLeft;
        var state = g.Save();
        if (mirror)
        {
            g.TranslateTransform(PitchCamZone.X * 2, 0);
            g.ScaleTransform(-1, 1);
        }

        var target = match.CurrentPitch is Pitch pitch ? PitchCamTarget(pitch) : PitchCamZone;
        if (mirror) target.X = PitchCamZone.X * 2 - target.X;
        float swing = SwingPose(match);
        float load = match is { Phase: MatchPhase.WindUp }
            ? MathF.Sin(match.WindupMotion * MathF.PI) : 0;
        var feet = new PointF(709, 284);
        float turn = 18 * swing;
        var rearFoot = Offset(feet, 16 - swing * 4, -swing * 6);
        var frontFoot = Offset(feet, -14 - swing * 11, 1);
        var rearKnee = Offset(feet, 13 - turn * 0.72f, -28);
        var frontKnee = Offset(feet, -20 - turn * 0.45f, -24);
        var hips = Offset(feet, 2 - turn * 0.67f + load * 4, -48);
        var shoulder = Offset(feet, -4 - turn + load * 6, -79 + swing * 5);
        var head = Offset(shoulder, -7, -17);
        float contact = Math.Min(1, swing * 2);
        float finish = Math.Max(0, swing * 2 - 1);
        var gripAtContact = new PointF(Lerp(682, target.X, 0.16f), Lerp(219, target.Y, 0.72f));
        var hands = Between(Between(Offset(shoulder, 13 + load * 8, -3), gripAtContact, contact),
            Offset(shoulder, -4, -17), finish);
        float impactAngle = MathF.Atan2(target.Y - gripAtContact.Y, target.X - gripAtContact.X) * 180 / MathF.PI;
        if (impactAngle > 0) impactAngle -= 360;
        float impactLength = MathF.Sqrt(MathF.Pow(target.X - gripAtContact.X, 2) + MathF.Pow(target.Y - gripAtContact.Y, 2)) + 6;
        float angle = Lerp(Lerp(-60 - load * 14, impactAngle, contact), -138, finish);
        float length = Lerp(Lerp(62, impactLength, contact), 56, finish);

        using var shadow = new SolidBrush(Color.FromArgb(73, 31, 31, 26));
        using var pants = new SolidBrush(PantsColor);
        using var pantsDark = new SolidBrush(PantsShade);
        using var cleat = new SolidBrush(Color.FromArgb(27, 38, 48));
        using var skin = new SolidBrush(Skin);
        using var shirt = new SolidBrush(team.Primary);
        using var shirtShade = new SolidBrush(ControlPaint.Dark(team.Primary, 0.16f));
        using var helmet = new SolidBrush(HelmetColor(team));

        g.FillEllipse(shadow, feet.X - 34, feet.Y - 4, 71, 12);
        Limb(g, pantsDark, hips, rearKnee, 23, 16);
        Limb(g, pantsDark, rearKnee, rearFoot, 16, 10);
        Limb(g, pants, hips, frontKnee, 23, 16);
        Limb(g, pants, frontKnee, frontFoot, 16, 11);
        g.FillEllipse(cleat, rearFoot.X - 8, rearFoot.Y - 2, 16, 6);
        g.FillEllipse(cleat, frontFoot.X - 13, frontFoot.Y - 1, 19, 7);
        Limb(g, shirt, hips, shoulder, 25, 31);

        var elbow = Offset(Between(shoulder, hands, 0.53f), -12, 12);
        var rearElbow = Offset(Between(shoulder, hands, 0.38f), 11, 10);
        Limb(g, shirtShade, shoulder, rearElbow, 14, 10);
        Limb(g, skin, rearElbow, hands, 10, 7);
        DrawPitchCamBat(g, hands, angle, length, swing);
        Limb(g, shirt, Offset(shoulder, -5, 0), elbow, 13, 10);
        Limb(g, skin, elbow, hands, 9, 7);
        g.FillEllipse(helmet, hands.X - 5, hands.Y - 5, 10, 10);
        g.FillEllipse(skin, head.X - 9, head.Y - 6, 18, 20);
        g.FillPie(helmet, head.X - 12, head.Y - 11, 24, 23, 173, 198);
        g.FillEllipse(helmet, head.X - 18, head.Y - 1, 23, 5);
        g.Restore(state);
    }

    private static void DrawPitchCamBat(Graphics g, PointF hands, float angle, float length, float swing)
    {
        var tip = Polar(hands, angle, length);
        if (swing is > 0.17f and < 0.84f)
        {
            using var motion = new Pen(Color.FromArgb(112, HudGold), 3.0f);
            g.DrawBezier(motion, Polar(hands, angle + 53, length * 0.86f),
                Polar(hands, angle + 32, length), Polar(hands, angle + 9, length * 1.04f), tip);
        }
        using var timber = new LinearGradientBrush(Polar(hands, angle, -8), tip,
            Color.FromArgb(84, 51, 34), Color.FromArgb(213, 156, 94));
        Limb(g, timber, Polar(hands, angle, -8), Polar(hands, angle, length * 0.53f), 3.5f, 5);
        Limb(g, timber, Polar(hands, angle, length * 0.53f), tip, 5, 8.5f);
    }

    private static void DrawPitchViewZone(Graphics g, MatchController match)
    {
        if (match.Phase is not (MatchPhase.Ready or MatchPhase.PitchAim or MatchPhase.WindUp or MatchPhase.Flight)) return;
        var zone = new RectangleF(PitchCamZone.X - PitchCamHalfWidth, PitchCamZone.Y - PitchCamHalfHeight,
            PitchCamHalfWidth * 2, PitchCamHalfHeight * 2);
        using var fill = new SolidBrush(Color.FromArgb(40, Theme.Canvas));
        using var grid = new Pen(Color.FromArgb(146, 224, 245, 251), 1);
        g.FillRectangle(fill, zone);
        g.DrawRectangle(grid, zone.X, zone.Y, zone.Width, zone.Height);
        for (int i = 1; i < 3; i++)
        {
            g.DrawLine(grid, zone.X, zone.Y + zone.Height * i / 3, zone.Right, zone.Y + zone.Height * i / 3);
            g.DrawLine(grid, zone.X + zone.Width * i / 3, zone.Y, zone.X + zone.Width * i / 3, zone.Bottom);
        }

        var point = Offset(PitchCamZone, match.Aim.X * PitchCamHalfWidth, -match.Aim.Y * PitchCamHalfHeight);
        if (match.Phase == MatchPhase.PitchAim)
        {
            using var aim = new Pen(HudGold, 2.5f);
            using var shadow = new Pen(Color.FromArgb(160, Theme.Canvas), 5.0f);
            g.DrawEllipse(shadow, point.X - 10, point.Y - 10, 20, 20);
            g.DrawEllipse(aim, point.X - 10, point.Y - 10, 20, 20);
            g.DrawLine(aim, point.X - 15, point.Y, point.X + 15, point.Y);
            g.DrawLine(aim, point.X, point.Y - 15, point.X, point.Y + 15);
        }
        if (match.Phase == MatchPhase.WindUp)
        {
            float t = (float)(match.PhaseElapsed / MatchController.WindUpMs);
            if (!match.ReleaseCommitted)
            {
                float radius = 11 + 42 * Math.Abs(1 - t);
                var color = Math.Abs(match.PhaseElapsed - MatchController.WindUpMs) <= 65 ? HudGold : BallBlue;
                using var ring = new Pen(color, 2.5f);
                g.DrawEllipse(ring, point.X - radius, point.Y - radius, radius * 2, radius * 2);
            }
            else
            {
                DrawPulse(g, point, UnitProgress(Math.Abs(match.ReleaseError), 500), 10, 22, HudGold, 210);
            }
        }
    }

    private static void DrawReleaseMeter(Graphics g, MatchController match)
    {
        var panel = new RectangleF(480, 350, 320, 62);
        FillPanel(g, panel, 9, PanelDark);
        bool measuring = match.Phase == MatchPhase.WindUp;
        double error = match.ReleaseCommitted ? match.ReleaseError : match.PhaseElapsed - MatchController.WindUpMs;
        float ratio = measuring ? (float)Math.Clamp(error / 340, -1, 1) : -1;
        bool onTime = measuring && Math.Abs(error) <= 65;
        string message = measuring ? match.ReleaseCommitted ? "出手" : "金色區間按 Space"
            : "出手時機";
        DrawText(g, message, 13, FontStyle.Bold, onTime ? HudGold : Color.White, new(488, 353, 304, 23), AlignCentre);
        DrawText(g, "早", 12, FontStyle.Bold, Muted, new(494, 378, 24, 20), AlignCentre);
        DrawText(g, "晚", 12, FontStyle.Bold, Muted, new(762, 378, 24, 20), AlignCentre);
        FillPanel(g, new(522, 385, 236, 8), 4, PanelInset, frame: false);
        using var hot = new SolidBrush(Color.FromArgb(188, HudGold));
        using var marker = new SolidBrush(onTime ? HudGold : BallBlue);
        g.FillRectangle(hot, 618, 385, 44, 8);
        float x = 640 + ratio * 116;
        g.FillEllipse(marker, x - 5, 383, 10, 12);
    }

    private static void DrawPitchViewBall(Graphics g, MatchController match)
    {
        if (match.CurrentPitch is not Pitch pitch) return;
        var target = PitchCamTarget(pitch);
        if (match.Phase == MatchPhase.Flight)
        {
            float t = UnitProgress(match.PhaseElapsed, match.FlightMs);
            var start = PitcherRelease(PitchCamFeet, PitchCamHeight, match, rear: true);
            Span<PointF> trail = stackalloc PointF[7];
            for (int i = 0; i < trail.Length; i++)
            {
                float u = Math.Max(0, t - (trail.Length - 1 - i) * 0.030f);
                float near = 1 - (1 - u) * (1 - u) * (1 - u * 0.42f);
                float arc = 4 * u * (1 - u);
                float bend = pitch.Kind switch { PitchKind.Slider => 33, PitchKind.Sweeper => 46, PitchKind.Cutter => 15, PitchKind.Sinker => -16, PitchKind.Curve => 17, PitchKind.Forkball => 8, _ => 4 };
                float lift = pitch.Kind is PitchKind.Curve or PitchKind.Forkball or PitchKind.Knuckleball ? 40 : pitch.Kind is PitchKind.Sinker or PitchKind.Changeup ? 24 : 14;
                if (match.VisualPitcher.ThrowsLeft) bend = -bend;
                trail[i] = Offset(Between(start, target, near), arc * bend, -arc * lift);
            }
            DrawTrail(g, trail, Lerp(10, 4, t), BallBlue, 255);
            DrawBaseball(g, trail[^1], Lerp(10, 4.4f, t), t * 1100, 255);
        }
        else if (match.Phase == MatchPhase.BallInPlay)
        {
            DrawCameraContact(g, match, target, 5.5f);
        }
        else if (match.Phase == MatchPhase.Outcome && match.LivePlay is null)
        {
            float t = UnitProgress(match.PhaseElapsed, 440);
            DrawPulse(g, target, t, 5, 25, pitch.InZone ? HudGold : BallBlue, 200);
            if (t < 1) DrawBaseball(g, target, 4.5f, 0, (int)(222 * (1 - t)));
        }
    }

    private static void DrawCameraContact(Graphics g, MatchController match, PointF contact, float radius)
    {
        float age = (float)(match.PhaseElapsed - MatchController.ContactMomentMs);
        if (age < 0)
        {
            DrawBaseball(g, contact, radius, (float)match.Clock, 255);
            return;
        }
        bool homer = match.LivePlay?.OverFence == true;
        if (age < 275) DrawContactFlash(g, contact, age, homer);
        float direction = Math.Sign(match.LivePlay?.Landing.X ?? 1);
        float t = UnitProgress(age, MatchController.ContactHoldMs - MatchController.ContactMomentMs);
        float travel = 1 - (1 - t) * (1 - t);
        var ball = Offset(contact, direction * travel * 104, (match.PlayerPitching ? 1 : -1) * travel * 82);
        DrawBaseball(g, ball, Lerp(radius, radius * (match.PlayerPitching ? 1.26f : 0.36f), t), (float)match.Clock, 255);
    }
}
