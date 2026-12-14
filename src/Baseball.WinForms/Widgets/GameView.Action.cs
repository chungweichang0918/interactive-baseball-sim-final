
using System.Drawing.Drawing2D;
using Baseball.Services;
using Baseball.WinForms.Data;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

public sealed partial class GameView
{
    private readonly record struct Pose(float Lean, float Arm, float Glove, float Stride, float Lift, float Crouch = 0)
    {
        public Pose Toward(Pose end, float t) => new(
            Lerp(Lean, end.Lean, t), Lerp(Arm, end.Arm, t), Lerp(Glove, end.Glove, t),
            Lerp(Stride, end.Stride, t), Lerp(Lift, end.Lift, t), Lerp(Crouch, end.Crouch, t));
    }

    private readonly record struct Fielder(PointF Feet, float Height);
    private static readonly Fielder[] Fielders =
    [
        new(new(202, 376), 31), new(new(786, 370), 29), new(new(1086, 379), 32),
        new(new(147, 445), 54), new(new(518, 424), 48), new(new(864, 413), 46), new(new(1002, 444), 54)
    ];

    private static readonly Pose ReadyPose = new(0, 48, 132, 0.16f, 0);
    private static readonly Pose SetPose = new(-0.3f, 115, 36, 0.12f, 0);
    private static readonly Pose LiftPose = new(-0.55f, -55, 35, 0.10f, 2.1f);
    private static readonly Pose StridePose = new(-0.30f, -95, 45, 0.32f, 0.6f);
    private static readonly Pose ReleasePose = new(0.68f, -31, 130, 0.34f, 0);
    private static readonly Pose FollowPose = new(1.20f, 67, 147, 0.33f, 0);
    private static readonly Pose PickPose = new(0.90f, 56, 97, 0.33f, 0, 2.8f);
    private static readonly Pose CatchPose = new(-0.22f, 47, -125, 0.20f, 0);
    private static readonly PointF Mound = new(650, 387);
    private const float PitcherHeight = 80;

    private static readonly PointF FirstBase = new(1023, 455);
    private static readonly PointF SecondBase = new(645, 390);
    private static readonly PointF ThirdBase = new(174, 449);

    private const float BatContactMs = 105;
    private const float BatFinishMs = 310;

    private static float UnitProgress(double elapsed, double duration) => (float)Math.Clamp(elapsed / duration, 0, 1);
    private static float Ease(float t) => t * t * (3 - 2 * t);
    private static PointF Between(PointF a, PointF b, float t) => new(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t));
    private static PointF Offset(PointF p, float x, float y) => new(p.X + x, p.Y + y);

    private static TeamInfo BattingVisualTeam(MatchController? match) => match switch
    {
        { Phase: MatchPhase.Outcome, LastOutcome: { } play } => play.WasTop ? match.AwayInfo : match.HomeInfo,
        { } live => live.BattingInfo,
        _ => PlaceholderTeam
    };

    private static TeamInfo FieldingVisualTeam(MatchController? match) => match switch
    {
        { Phase: MatchPhase.Outcome, LastOutcome: { } play } => play.WasTop ? match.HomeInfo : match.AwayInfo,
        { } live => live.FieldingInfo,
        _ => PlaceholderTeam
    };

    private static PointF Shoulder(PointF feet, float unit, Pose pose) =>
        Offset(feet, pose.Lean * unit, (-7.6f + Math.Abs(pose.Lean) * 0.45f + pose.Crouch) * unit);

    private static PointF ThrowHand(PointF feet, float height, Pose pose)
    {
        float unit = height / 10;
        return Polar(Offset(Shoulder(feet, unit, pose), unit, 0), pose.Arm, unit * 3.55f);
    }

    private static PointF GloveHand(PointF feet, float height, Pose pose)
    {
        float unit = height / 10;
        return Polar(Offset(Shoulder(feet, unit, pose), -unit, 0), pose.Glove, unit * 3.45f);
    }

    private static void DrawSmallPlayer(Graphics g, PointF feet, float height, TeamInfo team, Pose pose, float run = 0, bool rear = false)
    {
        float u = height / 10;
        var lightBounds = new RectangleF(feet.X - u * 3, feet.Y - height, u * 6, height);
        using var pants = new LinearGradientBrush(lightBounds, Color.FromArgb(247, 245, 229),
            Color.FromArgb(134, 149, 152), LinearGradientMode.Horizontal);
        using var seam = new SolidBrush(PantsShade);
        using var jersey = new LinearGradientBrush(lightBounds, ControlPaint.Light(team.Primary, 0.21f),
            ControlPaint.Dark(team.Primary, 0.33f), LinearGradientMode.Horizontal);
        using var sleeve = new SolidBrush(ControlPaint.Dark(team.Primary, 0.20f));
        using var cap = new LinearGradientBrush(lightBounds, ControlPaint.Light(HelmetColor(team), 0.20f),
            ControlPaint.Dark(HelmetColor(team), 0.26f), LinearGradientMode.Horizontal);
        using var skin = new LinearGradientBrush(lightBounds, Skin,
            Color.FromArgb(143, 88, 64), LinearGradientMode.Horizontal);
        using var mitt = new SolidBrush(Color.FromArgb(91, 49, 28));
        using var shoe = new SolidBrush(Color.FromArgb(26, 34, 42));
        using var shadow = new SolidBrush(Color.FromArgb(88, 7, 15, 23));
        g.FillEllipse(shadow, feet.X - 3.15f * u, feet.Y - u * 0.35f, 6.3f * u, 0.78f * u);

        var hip = Offset(feet, pose.Lean * 0.45f * u, (-4.4f + pose.Crouch * 0.63f) * u);
        var left = Offset(feet, (-pose.Stride * 8 - run) * u, -pose.Lift * u - Math.Max(run, 0) * u);
        var right = Offset(feet, (pose.Stride * 8 + run) * u, Math.Min(run, 0) * u);
        var leftKnee = Offset(Between(hip, left, 0.54f), -pose.Lift * 0.9f * u, -pose.Lift * 0.4f * u);
        var rightKnee = Offset(Between(hip, right, 0.54f), 0.35f * u, 0);
        Limb(g, seam, hip, leftKnee, u * 1.5f, u * 1.1f);
        Limb(g, seam, leftKnee, left, u * 1.1f, u * 0.7f);
        Limb(g, pants, hip, rightKnee, u * 1.6f, u * 1.2f);
        Limb(g, pants, rightKnee, right, u * 1.2f, u * 0.8f);
        g.FillEllipse(shoe, left.X - u, left.Y - u * 0.25f, u * 1.6f, u * 0.65f);
        g.FillEllipse(shoe, right.X - u * 0.45f, right.Y - u * 0.25f, u * 1.6f, u * 0.65f);

        var shoulder = Shoulder(feet, u, pose);
        Limb(g, jersey, hip, shoulder, u * 2.3f, u * 3.05f);
        var glove = GloveHand(feet, height, pose);
        var hand = ThrowHand(feet, height, pose);
        DrawArm(Offset(shoulder, -u, 0), glove, -1);
        DrawArm(Offset(shoulder, u, 0), hand, 1);
        g.FillEllipse(mitt, glove.X - u * 0.74f, glove.Y - u * 0.65f, u * 1.48f, u * 1.3f);
        var head = Offset(shoulder, u * 0.22f, -1.62f * u);
        g.FillEllipse(skin, head.X - u * 0.73f, head.Y - u * 0.64f, u * 1.46f, u * 1.70f);
        g.FillPie(cap, head.X - u * 0.89f, head.Y - u, 1.78f * u, u * 1.8f, 180, 180);
        if (rear)
        {
            using var hair = new SolidBrush(Color.FromArgb(55, 44, 38));
            g.FillRectangle(hair, head.X - u * 0.67f, head.Y - u * 0.17f, u * 1.33f, u * 0.33f);
            g.FillRectangle(cap, head.X - u * 0.81f, head.Y - u * 0.36f, u * 1.62f, u * 0.38f);
            using var seamInk = new Pen(Color.FromArgb(120, 71, 81, 85), u * 0.08f);
            g.DrawLines(seamInk, new PointF[] { Offset(hip, u * 0.51f, 0), Offset(rightKnee, u * 0.4f, 0), Offset(right, u * 0.2f, 0) });
            using var stitches = new Pen(Color.FromArgb(180, 204, 153, 99), u * 0.05f);
            g.DrawArc(stitches, glove.X - u * 0.48f, glove.Y - u * 0.48f, u * 0.94f, u * 0.92f, 208, 157);
            using var collar = new Pen(Color.FromArgb(140, team.Secondary), Math.Max(1, u * 0.13f));
            g.DrawArc(collar, shoulder.X - u * 0.54f, shoulder.Y - u * 0.86f, u * 1.08f, u * 0.79f, 18, 150);
        }
        else g.FillEllipse(cap, head.X - u * 0.82f, head.Y - u * 0.24f, u * 2.10f, u * 0.46f);

        void DrawArm(PointF root, PointF end, float side)
        {
            var elbow = Offset(Between(root, end, 0.52f), side * u * 0.30f, u * 0.42f);
            Limb(g, sleeve, root, elbow, u * 1.0f, u * 0.82f);
            Limb(g, skin, elbow, end, u * 0.68f, u * 0.52f);
        }
    }

    private static Color HelmetColor(TeamInfo team) => team.Secondary.GetBrightness() > 0.88f ? team.Primary : team.Secondary;

    private static void DrawPitcher(Graphics g, MatchController? match) =>
        DrawPitcherRig(g, Mound, PitcherHeight, match, rear: false);

    private static Pose PitchingPose(MatchController? match)
    {
        var pose = ReadyPose;
        if (match is { Phase: MatchPhase.WindUp })
        {
            float t = match.WindupMotion * (float)MatchController.WindUpMs;
            pose = t switch
            {
                < 200 => ReadyPose.Toward(SetPose, Ease(t / 200)),
                < 500 => SetPose.Toward(LiftPose, Ease((t - 200) / 300)),
                < 745 => LiftPose.Toward(StridePose, Ease((t - 500) / 245)),
                _ => StridePose.Toward(ReleasePose, Ease(UnitProgress(t - 745, MatchController.WindUpMs - 745)))
            };
        }
        else if (match is { Phase: MatchPhase.Flight })
        {
            float t = (float)match.PhaseElapsed;
            pose = t < 170
                ? ReleasePose.Toward(FollowPose, Ease(t / 170))
                : FollowPose.Toward(ReadyPose, Ease(UnitProgress(t - 170, 380)));
        }
        return pose;
    }

    private static bool MirrorPitcher(MatchController? match, bool rear) =>
        rear == (match?.VisualPitcher.ThrowsLeft ?? false);

    private static PointF PitcherRelease(PointF feet, float height, MatchController? match, bool rear)
    {
        var hand = ThrowHand(feet, height, ReleasePose);
        return MirrorPitcher(match, rear) ? new PointF(feet.X * 2 - hand.X, hand.Y) : hand;
    }

    private static void DrawPitcherRig(Graphics g, PointF feet, float height, MatchController? match, bool rear)
    {
        var team = FieldingVisualTeam(match);
        var pose = PitchingPose(match);
        bool mirror = MirrorPitcher(match, rear);
        var state = g.Save();
        if (mirror)
        {
            g.TranslateTransform(feet.X * 2, 0);
            g.ScaleTransform(-1, 1);
        }
        DrawSmallPlayer(g, feet, height, team, pose, rear: rear);
        g.Restore(state);

        if (rear && match is not null)
        {
            var shoulder = Shoulder(feet, height / 10, pose);
            float x = mirror ? feet.X * 2 - shoulder.X : shoulder.X;
            DrawText(g, $"{match.VisualPitcher.Number}", height * 0.125f, FontStyle.Bold, team.OnPrimary,
                new RectangleF(x - height * 0.16f, shoulder.Y - 1, height * 0.32f, height * 0.27f), AlignCentre, Segoe);
        }
    }

    private static PointF PitchTarget(Pitch pitch) => new(
        ZoneCenterX + (float)pitch.X * ZoneHalfWidth,
        ZoneCenterY - (float)pitch.Y * ZoneHalfHeight);

    private static PointF PitchPosition(Pitch pitch, float t, PointF start, bool mirrored)
    {
        // 球靠近本壘時，透視變化加速。位移在進壘時收斂到判定點。
        float near = t / (4.0f - 3.0f * Math.Min(t, 1));
        float arc = 4 * near * (1 - Math.Min(near, 1));
        var bend = pitch.Kind switch
        {
            PitchKind.Slider => new PointF(48, -8),
            PitchKind.Curve => new PointF(23, -60),
            PitchKind.Changeup => new PointF(8, -22),
            PitchKind.Forkball => new PointF(-5, -43),
            PitchKind.Sinker => new PointF(-22, -24),
            PitchKind.Cutter => new PointF(20, -8),
            PitchKind.Sweeper => new PointF(70, -12),
            PitchKind.Knuckleball => new PointF(10, -38),
            _ => new PointF(2, -5)
        };
        return Offset(Between(start, PitchTarget(pitch), near), (mirrored ? -bend.X : bend.X) * arc, bend.Y * arc);
    }

    private static readonly Color BallBlue = Color.FromArgb(116, 226, 255);

    private static void DrawPitchEffects(Graphics g, MatchController? match)
    {
        if (match is not { Phase: MatchPhase.Flight, CurrentPitch: Pitch pitch }) return;
        float t = (float)(match.PhaseElapsed / match.FlightMs);
        if (t > 1.25f) return;
        var release = PitcherRelease(Mound, PitcherHeight, match, rear: false);
        bool mirror = MirrorPitcher(match, rear: false);
        var position = PitchPosition(pitch, t, release, mirror);
        float near = UnitProgress(t, 4 - 3 * Math.Min(t, 1));
        float radius = Lerp(2.9f, 14, near);
        int alpha = (int)(255 * (1 - UnitProgress(t - 1, 0.25)));
        Span<PointF> trail = stackalloc PointF[7];
        for (int i = 0; i < trail.Length; i++)
            trail[i] = PitchPosition(pitch, Math.Max(0, t - (trail.Length - 1 - i) * 0.023f), release, mirror);
        DrawTrail(g, trail, radius * 0.95f, BallBlue, alpha);
        if (t < 0.12f)
            DrawPulse(g, release, t / 0.12f, 6, 28, BallBlue, 140);
        DrawBaseball(g, position, radius, t * 900, alpha);
    }

    private enum ContactKind { None, Foul, Ground, Fly, Hit, HomeRun }

    private readonly record struct FieldPlay(ContactKind Kind, PointF From, PointF Landing, PointF Cover,
        int FielderIndex, float BallMs, float Lift, bool Relay, bool Sacrifice)
    {
        public bool IsActive => Kind != ContactKind.None;
        public bool HasFielder => FielderIndex >= 0;
        public bool IsOut => Kind is ContactKind.Ground or ContactKind.Fly;
        public Pose GatherPose => Kind == ContactKind.Fly ? CatchPose : PickPose;

        public PointF ReceivePoint => !HasFielder ? Landing
            : GloveHand(Cover, Fielders[FielderIndex].Height, GatherPose);
    }

    private static FieldPlay CreateFieldPlay(PlayOutcome outcome, PointF from)
    {
        int side = (outcome.Seed / 7919) % 2;
        int outfield = (outcome.Seed / 7919) % 3;
        var outfielder = Fielders[outfield];
        var outfieldCover = Offset(outfielder.Feet, outfield == 0 ? -61 : side == 0 ? 66 : -68, 18);
        int infielder = side == 0 ? 4 : 5;
        var infieldCover = Offset(Fielders[infielder].Feet, side == 0 ? 61 : -65, 13);
        return outcome.Play switch
        {
            PlayEvent.Foul => new(ContactKind.Foul, from, new(side == 0 ? -62 : 1340, 242), default, -1, 620, 82, false, false),
            PlayEvent.GroundOut or PlayEvent.DoublePlay => new(ContactKind.Ground, from, infieldCover, infieldCover,
                infielder, 550, 14, outcome.Play == PlayEvent.DoublePlay, false),
            PlayEvent.FlyOut or PlayEvent.SacrificeFly => new(ContactKind.Fly, from, outfieldCover, outfieldCover,
                outfield, 870, 187, false, outcome.Play == PlayEvent.SacrificeFly),
            PlayEvent.Single => new(ContactKind.Hit, from, Offset(outfieldCover, 0, 12), Offset(outfieldCover, 18, 11),
                outfield, 690, 38, false, false),
            PlayEvent.Double => new(ContactKind.Hit, from, new(side == 0 ? 103 : 1161, 373), new(side == 0 ? 129 : 1135, 376),
                side == 0 ? 0 : 2, 800, 114, false, false),
            PlayEvent.Triple => new(ContactKind.Hit, from, new(side == 0 ? 501 : 930, 366), new(side == 0 ? 524 : 910, 371),
                1, 900, 158, false, false),
            PlayEvent.HomeRun => new(ContactKind.HomeRun, from, new(side == 0 ? 425 : 886, 231), default,
                -1, 1140, 214, false, false),
            _ => default
        };
    }

    private static float ContactDelay(PlayOutcome outcome) => outcome.SwingElapsedAtOutcome is double elapsed
        ? Math.Max(0, BatContactMs - (float)elapsed)
        : BatContactMs;

    private static (FieldPlay Play, float Time) LiveFieldPlay(MatchController? match)
    {
        if (match is not { Phase: MatchPhase.Outcome, LastOutcome: { } outcome }) return default;
        var from = match.CurrentPitch is Pitch pitch ? PitchTarget(pitch) : new PointF(ZoneCenterX, ZoneCenterY);
        return (CreateFieldPlay(outcome, from), (float)match.PhaseElapsed - ContactDelay(outcome));
    }

    private static float SwingPose(MatchController? match)
    {
        float age;
        if (match is { Phase: MatchPhase.Flight, SwingStartedAt: double start })
        {
            age = (float)(match.PhaseElapsed - start);
            if (Math.Abs(start - match.FlightMs) <= PitchSimulator.MaxTimingErrorMs)
                age = Math.Min(age, BatContactMs);
        }
        else if (match is { Phase: MatchPhase.BallInPlay })
        {
            age = BatContactMs + (float)Math.Max(0, match.PhaseElapsed - MatchController.ContactMomentMs);
            if (match.PhaseElapsed < MatchController.ContactMomentMs)
                age = Lerp((float)Math.Min(BatContactMs, match.ContactSwingAge ?? 0), BatContactMs,
                    UnitProgress(match.PhaseElapsed, MatchController.ContactMomentMs));
        }
        else if (match is { Phase: MatchPhase.Outcome, LastOutcome: { } outcome })
        {
            bool contact = CreateFieldPlay(outcome, PointF.Empty).IsActive;
            if (!contact && !outcome.Swung) return 0;
            age = (float)(match.PhaseElapsed + (outcome.SwingElapsedAtOutcome ?? 0));
            if (contact && outcome.SwingElapsedAtOutcome > BatContactMs)
                age = BatContactMs + (float)match.PhaseElapsed;
        }
        else return 0;

        return age switch
        {
            < BatContactMs => 0.5f * Ease(UnitProgress(age, BatContactMs)),
            < BatFinishMs => 0.5f + 0.5f * Ease(UnitProgress(age - BatContactMs, BatFinishMs - BatContactMs)),
            _ => 1 - Ease(UnitProgress(age - BatFinishMs - 185, 260))
        };
    }

    private const float TransferMs = 140;
    private const float ThrowMs = 310;
    private const float RelayTransferMs = 155;

    private static bool MakesThrow(FieldPlay play) => play.Kind is ContactKind.Ground or ContactKind.Hit || play.Sacrifice;

    private static PointF ThrowBase(FieldPlay play) => play.Relay || play.Kind == ContactKind.Hit ? SecondBase
        : play.Sacrifice ? ThirdBase : FirstBase;

    private static float GatherAt(FieldPlay play) => play.BallMs + (play.Kind == ContactKind.Hit ? 235 : 0);

    private static void DrawFielders(Graphics g, MatchController? match, FieldPlay play, float time)
    {
        var team = FieldingVisualTeam(match);
        bool active = play.HasFielder && play.IsActive && time >= 0;
        for (int i = 0; i < Fielders.Length; i++)
        {
            var player = Fielders[i];
            var feet = player.Feet;
            var pose = ReadyPose;
            float run = 0;
            if (active && i == play.FielderIndex)
            {
                float arrival = GatherAt(play);
                float chase = UnitProgress(time, arrival);
                feet = Between(feet, play.Cover, Ease(chase));
                run = MathF.Sin(time * 0.036f) * 0.72f * MathF.Sin(chase * MathF.PI);
                pose = ReadyPose.Toward(play.GatherPose, Ease(UnitProgress(chase - 0.68f, 0.32)));
                if (MakesThrow(play) && time >= arrival)
                    pose = TransferPose(play.GatherPose, time - arrival, TransferMs);
                else if (time > arrival + 230)
                    pose = play.GatherPose.Toward(ReadyPose, Ease(UnitProgress(time - arrival - 230, 220)));

                if (time < arrival + 260)
                    DrawFielderRing(g, feet, time, time >= arrival);
            }
            else if (active && MakesThrow(play))
            {
                var bag = ThrowBase(play);
                int receiver = ReceiverIndex(play);
                bool relayFirst = play.Relay && i == 6;
                if (i == receiver || relayFirst)
                {
                    float catchAt = GatherAt(play) + TransferMs + ThrowMs;
                    if (relayFirst)
                    {
                        bag = FirstBase;
                        catchAt += RelayTransferMs + ThrowMs;
                    }
                    float approach = UnitProgress(time - 130, catchAt - 215);
                    feet = Between(feet, bag, Ease(approach));
                    run = MathF.Sin(time * 0.036f) * 0.56f * MathF.Sin(approach * MathF.PI);
                    pose = ReadyPose.Toward(CatchPose, Ease(UnitProgress(time - catchAt + 210, 170)));
                    if (play.Relay && i == receiver && time >= catchAt)
                        pose = TransferPose(CatchPose, time - catchAt, RelayTransferMs);
                    else if (time > catchAt + 160)
                        pose = CatchPose.Toward(ReadyPose, Ease(UnitProgress(time - catchAt - 160, 200)));
                }
            }
            DrawSmallPlayer(g, feet, player.Height, team, pose, run);
        }
    }

    private static int ReceiverIndex(FieldPlay play) => play.Relay || play.Kind == ContactKind.Hit
        ? (play.FielderIndex == 5 ? 4 : 5)
        : play.Sacrifice ? 3 : 6;

    private static Pose TransferPose(Pose gather, float time, float duration)
    {
        if (time < duration)
        {
            float t = time / duration;
            return t < 0.45f
                ? gather.Toward(StridePose, Ease(t / 0.45f))
                : StridePose.Toward(ReleasePose, Ease((t - 0.45f) / 0.55f));
        }
        return ReleasePose.Toward(ReadyPose, Ease(UnitProgress(time - duration, 215)));
    }

    private static void DrawFielderRing(Graphics g, PointF feet, float time, bool received)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(time * 0.016f);
        using var ring = new Pen(Color.FromArgb((int)Lerp(90, 198, pulse), received ? HudGold : BallBlue), 1.6f);
        g.DrawEllipse(ring, feet.X - 22, feet.Y - 4, 44, 10);
    }

    private static PointF BattedPosition(FieldPlay play, float t)
    {
        var end = play.Kind == ContactKind.Hit ? play.Landing : play.ReceivePoint;
        float travel = 1 - (1 - t) * (1 - t);
        if (play.Kind == ContactKind.Ground)
        {
            var ground = Between(new PointF(play.From.X, 635), end, travel);
            float drop = Lerp(play.From.Y - 635, 0, Ease(UnitProgress(t, 0.29)));
            float bounce = play.Lift * Math.Abs(MathF.Sin(t * MathF.PI * 3)) * (1 - t);
            return Offset(ground, 0, drop - bounce);
        }
        return Offset(Between(play.From, end, travel), 0, -play.Lift * 4 * t * (1 - t));
    }

    private static void DrawFieldBall(Graphics g, FieldPlay play, float time)
    {
        if (!play.IsActive || time < 0) return;
        if (time < 275)
            DrawContactFlash(g, play.From, time, play.Kind == ContactKind.HomeRun);
        if (time < play.BallMs)
        {
            float t = UnitProgress(time, play.BallMs);
            float radius = Lerp(13, 3.1f, 1 - (1 - t) * (1 - t));
            var position = BattedPosition(play, t);
            Span<PointF> trail = stackalloc PointF[8];
            for (int i = 0; i < trail.Length; i++)
                trail[i] = BattedPosition(play, Math.Max(0, t - (trail.Length - 1 - i) * 0.020f));

            if (play.Kind is ContactKind.Ground or ContactKind.Hit or ContactKind.Fly)
            {
                float along = 1 - (1 - t) * (1 - t);
                var shadow = Between(new PointF(ZoneCenterX, 647), play.Landing, along);
                using var shade = new SolidBrush(Color.FromArgb(72, 16, 20, 23));
                g.FillEllipse(shade, shadow.X - radius, shadow.Y - radius * 0.22f, radius * 2, radius * 0.50f);
            }
            DrawTrail(g, trail, radius * 1.22f, HudGold, 255);
            DrawBaseball(g, position, radius, t * 1550, 255);
            return;
        }

        float sinceLanding = time - play.BallMs;
        if (play.Kind == ContactKind.Hit && sinceLanding < 235)
        {
            float t = UnitProgress(sinceLanding, 235);
            var roll = Offset(Between(play.Landing, play.ReceivePoint, t), 0, -8 * MathF.Sin(t * MathF.PI));
            DrawBaseball(g, roll, 3.1f, time * 1.5f, 255);
        }
        if (play.Kind is ContactKind.Ground or ContactKind.Hit && sinceLanding < 260)
            DrawDust(g, play.Landing, sinceLanding / 260);
        if (!play.HasFielder) return;

        float sinceGather = time - GatherAt(play);
        if (MakesThrow(play) && sinceGather is >= 0 and < TransferMs)
        {
            var pose = TransferPose(play.GatherPose, sinceGather, TransferMs);
            var feet = play.Cover;
            float height = Fielders[play.FielderIndex].Height;
            var hand = Between(GloveHand(feet, height, pose), ThrowHand(feet, height, pose), UnitProgress(sinceGather, TransferMs));
            DrawBaseball(g, hand, 3.0f, time, 255);
        }
        if (sinceGather is >= 0 and < 245)
            DrawPulse(g, play.ReceivePoint, sinceGather / 245, 4, 22, play.IsOut ? BallBlue : HudGold, 198);
        if (!MakesThrow(play)) return;

        var receiver = Fielders[ReceiverIndex(play)];
        var bag = ThrowBase(play);
        var target = GloveHand(bag, receiver.Height, CatchPose);
        var start = ThrowHand(play.Cover, Fielders[play.FielderIndex].Height, ReleasePose);
        float throwTime = sinceGather - TransferMs;
        DrawThrow(g, start, target, throwTime);
        if (play.Relay)
        {
            var relayStart = ThrowHand(SecondBase, receiver.Height, ReleasePose);
            var relayTarget = GloveHand(FirstBase, Fielders[6].Height, CatchPose);
            DrawThrow(g, relayStart, relayTarget, throwTime - ThrowMs - RelayTransferMs);
        }
    }

    private static void DrawThrow(Graphics g, PointF start, PointF end, float time)
    {
        if (time < 0) return;
        if (time >= ThrowMs)
        {
            if (time < ThrowMs + 240)
                DrawPulse(g, end, (time - ThrowMs) / 240, 5, 25, BallBlue, 225);
            return;
        }
        float t = time / ThrowMs;
        Span<PointF> trail = stackalloc PointF[7];
        for (int i = 0; i < trail.Length; i++)
        {
            float a = Math.Max(0, t - (trail.Length - 1 - i) * 0.030f);
            trail[i] = Offset(Between(start, end, a), 0, -18 * 4 * a * (1 - a));
        }
        DrawTrail(g, trail, 4.3f, BallBlue, 255);
        DrawBaseball(g, trail[^1], 3.8f, time * 2, 255);
    }

    private static void DrawTrail(Graphics g, ReadOnlySpan<PointF> points, float width, Color color, int alpha)
    {
        using var stroke = new Pen(color) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (int i = 1; i < points.Length; i++)
        {
            if (points[i - 1] == points[i]) continue;
            float t = i / (float)(points.Length - 1);
            stroke.Color = Color.FromArgb((int)(alpha * t * 0.56f), color);
            stroke.Width = Lerp(0.8f, width, t);
            g.DrawLine(stroke, points[i - 1], points[i]);
        }
    }

    private static void DrawPulse(Graphics g, PointF center, float t, float start, float end, Color color, int alpha)
    {
        float radius = Lerp(start, end, Ease(t));
        using var edge = new Pen(Color.FromArgb((int)(alpha * (1 - t)), color), Lerp(2.3f, 0.9f, t));
        g.DrawEllipse(edge, center.X - radius, center.Y - radius, radius * 2, radius * 2);
    }

    private static void DrawContactFlash(Graphics g, PointF center, float time, bool homer)
    {
        float t = time / 275;
        DrawPulse(g, center, t, 8, homer ? 100 : 70, HudGold, 240);
        using var ray = new Pen(Color.FromArgb((int)(245 * (1 - t)), Color.FromArgb(255, 229, 164)), 2.6f)
            { EndCap = LineCap.Round, StartCap = LineCap.Round };
        for (int i = 0; i < 9; i++)
        {
            float angle = i * 40 + 12;
            float radius = 10 + t * (i % 2 == 0 ? 59 : 42);
            g.DrawLine(ray, Polar(center, angle, radius * 0.68f), Polar(center, angle, radius + 12 * (1 - t)));
        }
    }

    private static void DrawDust(Graphics g, PointF center, float t)
    {
        using var dust = new SolidBrush(Color.FromArgb((int)(132 * (1 - t)), 231, 179, 121));
        for (int i = -3; i <= 3; i++)
        {
            float x = center.X + i * Lerp(1, 8, t);
            float y = center.Y - (5 - Math.Abs(i)) * t * 4;
            float size = Lerp(2, 6 + Math.Abs(i), t);
            g.FillEllipse(dust, x - size, y - size / 2, size * 2, size);
        }
    }
}
