using Avalonia;
using Avalonia.Media;
using Catomania.Models;
using Catomania.Simulation;

namespace Catomania.Animals;

/// <summary>
/// A cat: walks and runs on four legs, wags its tail and curls up to sleep.
/// </summary>
public sealed class Cat : Animal
{
    // A leg is in the stance (planted) for this fraction of the gait cycle and swings forward for the rest.
    private const double WalkStanceFraction = 0.5;
    private const double RunStanceFraction = 0.35;

    // Distance a foot moves along the body during the stance, in either direction from under the hip.
    private const double WalkReach = 9;
    private const double RunReach = 14;

    // A planted foot moves back by 2 * reach while the body moves forward by stride * stance fraction,
    // the strides are chosen so that both are equal and the feet do not slide.
    private const double WalkStride = 2 * WalkReach / WalkStanceFraction;
    private const double RunStride = 2 * RunReach / RunStanceFraction;

    private const double HipY = 70;

    // The lick trick: the cat sits down, lifts the leg and bends the head down during the first part
    // of the trick, licks, and gets back up during the last part of the same length.
    private const double LickDurationSeconds = 4;
    private const double LickPoseFraction = 0.15;
    private const double LicksPerSecond = 2.5;
    private const double SittingBodyTilt = -0.9;
    private const double LickHeadTilt = 0.7;
    private const double DanglingLegLength = 20;

    // The hunting trick: the cat crouches low and stalks, wiggles the rear faster and faster, gathers itself, pounces
    // and lands with the front paws pinning the prey, holds it, pleased, and gets back up. Fractions of the trick.
    private const double HuntDurationSeconds = 4.5;
    private const double HuntCrouchEnd = 0.1;
    private const double HuntWiggleStart = 0.36;
    private const double HuntGatherStart = 0.6;
    private const double HuntPounceStart = 0.68;
    private const double HuntLandingEnd = 0.82;
    private const double HuntRiseStart = 0.92;
    private const double HuntCrouchDepth = 11;
    private const double HuntGatherDip = 2;
    private const double HuntStalkShift = -1.5;
    private const double HuntGatherShift = -2.5;
    private const double HuntWiggles = 4;
    private const double HuntWiggleShift = 3;
    private const double HuntPounceHeight = 22;
    private const double HuntPounceTilt = 0.3;
    private const double HuntStalkPupil = 0.86;

    // The tail sways at half the phase rate, so its motion repeats every two phase cycles. The cycle is split into
    // enough steps for the tail to move smoothly at any size.
    private const double TailPhasePeriod = 2 * TwoPi;
    private const int TailPhaseSteps = 512;

    // The head is drawn bigger than in life, like the heads of the other animals, it grows around this point.
    private const double HeadScale = 1.3;
    private static readonly Point HeadScaleCenter = new(73, 46);

    // The body tilts around the shoulders during the hunting trick, so the head stays on the prey while the rear
    // goes up and down.
    private static readonly Point Shoulders = new(64, 56);

    // The shapes that never change are created once.
    private static readonly Geometry LeftEar = CreateTriangle(new Point(61, 40), new Point(62.5, 24.5), new Point(74, 32));

    private static readonly Geometry RightEar = CreateTriangle(new Point(76.5, 32), new Point(87.5, 24), new Point(88, 39));

    private static readonly Geometry LeftEarInner = CreateTriangle(
        new Point(63.5, 37), new Point(64.3, 28.5), new Point(71, 33));

    private static readonly Geometry RightEarInner = CreateTriangle(
        new Point(79.5, 33), new Point(85.5, 27.8), new Point(85.8, 36.5));

    private static readonly Geometry Nose = CreateTriangle(
        new Point(74.2, 49.2), new Point(78.6, 49.2), new Point(76.4, 51.7));

    private static readonly Geometry MouthLeft = CreateCurve(
        new Point(76.4, 51.7), new Point(76, 54), new Point(74.5, 54.6), new Point(73.2, 53.8));

    private static readonly Geometry MouthRight = CreateCurve(
        new Point(76.4, 51.7), new Point(77, 54), new Point(78.4, 54.6), new Point(79.6, 53.8));

    // An open smile with the corners turned up, hanging under the nose.
    private static readonly Geometry HappyMouth = CreateHappyMouth();

    private static readonly IBrush Tongue = new SolidColorBrush(Color.FromUInt32(0xFFE5737E));

    private static readonly Geometry HappyTongue = ClipTo(HappyMouth, CreateEllipse(new Point(76.4, 55.9), 2, 1.3));

    // The tails move with the phase only, the shapes are made for a fixed number of phase steps and reused,
    // rather than built on every frame.
    private static readonly Geometry?[] UprightTails = new Geometry?[TailPhaseSteps];
    private static readonly Geometry?[] DraggedTails = new Geometry?[TailPhaseSteps];
    private static readonly Geometry?[] LickingTails = new Geometry?[TailPhaseSteps];
    private static readonly Geometry?[] HuntingTails = new Geometry?[TailPhaseSteps];

    private static readonly double[] EyeXs = [69, 79];

    private static readonly Geometry[] ClosedEyes = Array.ConvertAll(EyeXs, x => CreateCurve(
        new Point(x - 3, 42.5), new Point(x - 1.5, 46), new Point(x + 1.5, 46), new Point(x + 3, 42.5)));

    private static readonly Geometry SleepingTail = CreateCurve(
        new Point(76, 84), new Point(92, 90), new Point(66, 97), new Point(38, 92));

    private static readonly Geometry SleepingLeftEar = CreateTriangle(
        new Point(19, 67), new Point(18, 53), new Point(29, 60));

    private static readonly Geometry SleepingRightEar = CreateTriangle(
        new Point(31, 62), new Point(39, 54), new Point(38, 67));

    private static readonly Geometry SleepingLeftEarInner = CreateTriangle(
        new Point(21.5, 64.5), new Point(21, 57), new Point(27, 61));

    private static readonly Geometry SleepingRightEarInner = CreateTriangle(
        new Point(32.5, 63), new Point(36.5, 58.5), new Point(36, 65));

    private static readonly Geometry SleepingLeftEye = CreateCurve(
        new Point(21, 72.5), new Point(22.5, 76), new Point(25, 76), new Point(26.5, 72.5));

    private static readonly Geometry SleepingRightEye = CreateCurve(
        new Point(30, 72.5), new Point(31.5, 76), new Point(34, 76), new Point(35.5, 72.5));

    private static readonly Geometry SleepingNose = CreateTriangle(
        new Point(26.6, 78.4), new Point(30.4, 78.4), new Point(28.5, 80.4));

    /// <summary>
    /// Initializes a new instance of the <see cref="Cat" /> class.
    /// </summary>
    /// <param name="colorScheme">Fur color scheme.</param>
    public Cat(CatColorScheme colorScheme = CatColorScheme.Ginger)
    {
        ColorScheme = colorScheme;
        Palette = CatPalette.FromScheme(colorScheme);
    }

    /// <summary>
    /// Gets the fur color scheme.
    /// </summary>
    public CatColorScheme ColorScheme { get; }

    /// <summary>
    /// Gets the palette used to draw the cat.
    /// </summary>
    public CatPalette Palette { get; }

    /// <inheritdoc />
    public override AnimalKind Kind => AnimalKind.Cat;

    /// <inheritdoc />
    public override Color BodyColor => Palette.FurColor;

    /// <inheritdoc />
    public override Color EyeColor => Palette.EyeColor;

    /// <inheritdoc />
    public override string Sound => "Meow!";

    /// <inheritdoc />
    public override AnimalSimulatorOptions CreateSimulatorOptions() => new()
    {
        WalkStrideLength = WalkStride / DesignSize,
        RunStrideLength = RunStride / DesignSize,
        Tricks = [.. new AnimalSimulatorOptions().Tricks, AnimalTrick.CatLick, AnimalTrick.CatHunt],
        TrickDurations = new Dictionary<AnimalTrick, double>
        {
            [AnimalTrick.CatLick] = LickDurationSeconds,
            [AnimalTrick.CatHunt] = HuntDurationSeconds,
        },

        // Lands with the front paws pinning the cursor.
        Pounce = new PounceOptions
        {
            Trick = AnimalTrick.CatHunt,
            TakeoffProgress = HuntPounceStart,
            LandingProgress = HuntLandingEnd,
            PawOffset = new ScreenPoint(0.27, 0.42),
        },
    };

    /// <inheritdoc />
    public override string? GetTrickSpeech(AnimalRenderState state)
        => state.Trick == AnimalTrick.CatLick
            && state.State != AnimalAnimationState.Dragged
            && IsLicking(state.TrickProgress)
            ? "Slurp, slurp..."
            : null;

    /// <inheritdoc />
    protected override void Draw(DrawingContext context, AnimalRenderState state)
    {
        if (state.State == AnimalAnimationState.Sleep)
        {
            DrawSleeping(context, Palette, state.Phase);
        }
        else if (state.State == AnimalAnimationState.Idle && state.Trick == AnimalTrick.CatLick)
        {
            DrawLicking(context, Palette, state);
        }
        else if (state.State == AnimalAnimationState.Idle && state.Trick == AnimalTrick.CatHunt)
        {
            DrawHunting(context, Palette, state);
        }
        else
        {
            DrawUpright(context, Palette, state);
        }
    }

    private void DrawUpright(DrawingContext context, CatPalette palette, AnimalRenderState state)
    {
        var phase = state.Phase;
        var isDragged = state.State == AnimalAnimationState.Dragged;
        var isRunning = state.State == AnimalAnimationState.Run;

        var gait = state.State switch
        {
            AnimalAnimationState.Run => new Gait(RunReach, 5, RunStanceFraction),
            AnimalAnimationState.Walk => new Gait(WalkReach, 2.5, WalkStanceFraction),
            _ => new Gait(0, 0, 1),
        };

        // The legs move in diagonal pairs, so a pair is in the middle of the stance twice per cycle.
        // The body is lowest then.
        var midStance = 2 * (phase - (Math.PI * gait.StanceFraction));
        var bob = state.State switch
        {
            AnimalAnimationState.Run => -(1 - Math.Cos(midStance)) * 1.5,
            AnimalAnimationState.Walk => Math.Cos(midStance) * 1.2,
            AnimalAnimationState.Dragged => GetDraggedBob(phase),
            _ => Math.Sin(phase * 0.5) * 0.6,
        };
        var stretch = isRunning ? 1.05 : 1.0;

        if (!isDragged)
        {
            DrawShadow(context, palette.ShadowBrush, state, 50, 30 * stretch, 4);
        }

        DrawTail(context, palette, bob, phase, isDragged);
        DrawLeg(context, palette, 30, bob, phase, gait, isDragged, true);
        DrawLeg(context, palette, 60, bob, phase + Math.PI, gait, isDragged, true);

        // Body.
        context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(46, 64 + bob), 22 * stretch, 13);
        context.DrawEllipse(palette.Fur, null, new Point(30, 66 + bob), 10, 11);
        context.DrawEllipse(palette.Fur, null, new Point(62, 66 + bob), 10.5, 11.5);
        context.DrawEllipse(palette.Belly, null, new Point(48, 71 + bob), 15, 6);
        DrawStripes(context, palette, bob);

        DrawLeg(context, palette, 38, bob, phase + Math.PI, gait, isDragged, false);
        DrawLeg(context, palette, 68, bob, phase, gait, isDragged, false);

        DrawHead(context, palette, bob, state);
    }

    private static void DrawLeg(
        DrawingContext context,
        CatPalette palette,
        double hipX,
        double bob,
        double phase,
        Gait gait,
        bool isDragged,
        bool isFar)
    {
        var hip = new Point(hipX, HipY + bob);
        Point foot;
        if (isDragged)
        {
            // Lifted from the ground, the legs hang and dangle.
            foot = new Point(hipX + (Math.Sin(phase) * 2.5), hip.Y + DanglingLegLength);
        }
        else
        {
            var (offsetX, lift) = GetFootOffset(phase, gait);
            foot = new Point(hipX + offsetX, GroundY - lift);
        }

        DrawLimb(context, palette, isFar ? palette.FurDark : palette.Fur, hip, foot);
    }

    private static void DrawLimb(DrawingContext context, CatPalette palette, IBrush fur, Point hip, Point foot)
    {
        // The leg is drawn pointing down from the hip, then rotated towards the foot.
        var length = Point.Distance(hip, foot);
        var angle = Math.Atan2(foot.X - hip.X, foot.Y - hip.Y);
        using (context.PushTransform(Matrix.CreateRotation(-angle) * Matrix.CreateTranslation(hip.X, hip.Y)))
        {
            context.DrawRectangle(fur, palette.OutlinePen, new Rect(-3.75, 0, 7.5, length), 3.5, 3.5);
            context.DrawEllipse(palette.Belly, null, new Point(0, length - 1.5), 3.4, 2);
        }
    }

    private static bool IsLicking(double progress)
        => progress > LickPoseFraction && progress < 1 - LickPoseFraction;

    // The cat sits on its rump, sticks the near hind leg up in the air and bends the head down to lick
    // the groin with the eyes closed, the head bobbing with every lick.
    private void DrawLicking(DrawingContext context, CatPalette palette, AnimalRenderState state)
    {
        var progress = Math.Clamp(state.TrickProgress, 0, 1);

        // Goes from 0 (standing) to 1 (sitting with the leg up) at the start and back at the end.
        var t = Math.Clamp(Math.Min(progress, 1 - progress) / LickPoseFraction, 0, 1);
        var pose = t * t * (3 - (2 * t));
        var isLicking = IsLicking(progress);

        // Every lick pushes the tongue out and draws the head up along the fur.
        var lick = isLicking
            ? Math.Max(0, Math.Sin(progress * LickDurationSeconds * LicksPerSecond * TwoPi))
            : 0;

        DrawShadow(context, palette.ShadowBrush, state, 46, 30, 4);

        // The tail lies on the ground, the tip twitches.
        var tailStep = GetTailStep(state.Phase, out var tailPhase);
        var tailTip = new Point(7, 86 + (Math.Sin(tailPhase * 1.5) * 2));
        var tail = LickingTails[tailStep] ??= CreateCurve(new Point(30, 84), new Point(20, 92), new Point(9, 93), tailTip);
        context.DrawGeometry(null, palette.TailOutlinePen, tail);
        context.DrawGeometry(null, palette.TailPen, tail);
        context.DrawEllipse(palette.FurDark, palette.OutlinePen, tailTip, 4.2, 4.2);

        // The far hind leg is folded under the rump, the front legs stand straight.
        context.DrawEllipse(palette.FurDark, palette.OutlinePen, new Point(47, 90), 5.5, 2.5);
        DrawLimb(context, palette, palette.FurDark, new Point(58, 70), new Point(60, GroundY));

        // Body, sitting on the rump with the chest up.
        using (context.PushTransform(Matrix.CreateRotation(SittingBodyTilt) * Matrix.CreateTranslation(45, 72)))
        {
            context.DrawEllipse(palette.Fur, palette.OutlinePen, default, 21, 15);
            context.DrawEllipse(palette.Belly, null, new Point(3, 6.5), 14, 5.5);
            for (var i = 0; i < 3; i++)
            {
                var x = -9 + (i * 7);
                context.DrawLine(palette.StripePen, new Point(x, -13), new Point(x + 1.5, -6));
            }
        }

        DrawLimb(context, palette, palette.Fur, new Point(62, 70), new Point(65, GroundY));

        // The near hind leg goes up in the air, the haunch covers its base.
        var hip = new Point(36, 82);
        DrawLimb(context, palette, palette.Fur, hip, Lerp(new Point(48, GroundY), new Point(28, 46), pose));
        context.DrawEllipse(palette.Fur, palette.OutlinePen, hip, 9.5, 8.5);

        // The head turns down around its center and moves to the groin, then bobs up a little on every lick.
        var center = new Point(74, 46);
        var headPose = Matrix.CreateTranslation(-center.X, -center.Y)
            * Matrix.CreateRotation(LickHeadTilt * pose)
            * Matrix.CreateTranslation(center.X - (20 * pose) + lick, center.Y + (22 * pose) - (2 * lick));
        var headState = state with { IsBlinking = state.IsBlinking || isLicking };
        DrawHead(context, palette, 0, headState, headPose, isLicking ? lick : null);
    }

    private static Point Lerp(Point from, Point to, double amount) => from + ((to - from) * amount);

    // Eases from 0 to 1 as the value goes from 0 to 1, clamped outside.
    private static double Smooth(double value)
    {
        var t = Math.Clamp(value, 0, 1);
        return t * t * (3 - (2 * t));
    }

    // Too focused on the prey to blink until it is caught.
    private static bool IsStalking(AnimalRenderState state)
        => state is { State: AnimalAnimationState.Idle, Trick: AnimalTrick.CatHunt }
            && state.TrickProgress < HuntLandingEnd;

    // The cat crouches low with the pupils wide, the tail held low with the tip twitching. It wiggles the rear faster
    // and faster, treading with the hind feet, gathers itself lower and back and pounces: nose up on the way up,
    // stretched out with the front paws reaching forward, nose down on the way down. It lands with the front paws
    // pinning the prey, holds it with a happy face and gets back up.
    private void DrawHunting(DrawingContext context, CatPalette palette, AnimalRenderState state)
    {
        var pose = GetHuntPose(state.TrickProgress);
        var body = Matrix.CreateTranslation(-Shoulders.X, -Shoulders.Y)
            * Matrix.CreateRotation(pose.Tilt)
            * Matrix.CreateTranslation(Shoulders.X + pose.Shift, Shoulders.Y + pose.Depth - pose.Lift);
        var rear = Matrix.CreateTranslation(pose.Wiggle, 0) * body;

        DrawShadow(context, palette.ShadowBrush, state, 50 + pose.Shift, 30 * (1 - (0.3 * pose.Lift / HuntPounceHeight)), 4);

        var tailStep = GetTailStep(state.Phase, out var tailPhase);
        var twitch = Math.Sin(tailPhase * 3);
        var tailTip = new Point(13 + twitch, 64 + (2.5 * twitch));
        var tail = HuntingTails[tailStep] ??= CreateCurve(new Point(26, 66), new Point(17, 66), new Point(10, 77), tailTip);
        using (context.PushTransform(rear))
        {
            DrawTailShape(context, palette, tail, tailTip);
        }

        DrawHuntingLeg(context, palette, palette.FurDark, rear, new Point(30, 70), pose, false, -pose.Tread);
        DrawHuntingLeg(context, palette, palette.FurDark, body, new Point(60, 70), pose, true, 0);

        using (context.PushTransform(body))
        {
            context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(46 + (pose.Wiggle / 2), 64), 22, 13);
            context.DrawEllipse(palette.Fur, null, new Point(30 + pose.Wiggle, 66), 10, 11);
            context.DrawEllipse(palette.Fur, null, new Point(62, 66), 10.5, 11.5);
            context.DrawEllipse(palette.Belly, null, new Point(48 + (pose.Wiggle / 2), 71), 15, 6);
            DrawStripes(context, palette, 0);
        }

        // The near hind leg is folded under the haunch.
        DrawHuntingLeg(context, palette, palette.Fur, rear, new Point(38, 70), pose, false, pose.Tread);
        if (pose.Crouch > 0)
        {
            using (context.PushTransform(rear))
            {
                context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(35, 71), 8.5 * pose.Crouch, 8 * pose.Crouch);
            }
        }

        DrawHuntingLeg(context, palette, palette.Fur, body, new Point(68, 70), pose, true, 0);

        // The head is held low and forward. It turns on the neck less than the body does, so the eyes stay on the prey,
        // and looks down at the prey under the paws.
        var neck = new Point(66, 54);
        var neckOnBody = body.Transform(neck);
        var head = Matrix.CreateTranslation(-neck.X, -neck.Y)
            * Matrix.CreateRotation(pose.HeadTilt)
            * Matrix.CreateTranslation(neckOnBody.X + pose.HeadForward, neckOnBody.Y + pose.HeadDrop);
        DrawHead(context, palette, 0, state, head);
    }

    // The leg goes from the hip, which moves with the body, to the paw on the ground or stretched out in the air.
    // The front paws step forward to pin the prey.
    private static void DrawHuntingLeg(
        DrawingContext context,
        CatPalette palette,
        IBrush fur,
        Matrix body,
        Point hip,
        HuntPose pose,
        bool isFront,
        double lift)
    {
        var start = body.Transform(hip);
        var forward = isFront ? (5 * pose.Crouch) + (8 * pose.Pin) : 4 * pose.Crouch;
        var onGround = new Point(start.X + forward, GroundY - Math.Max(0, lift));
        var reach = isFront ? new Vector(14, 3) : new Vector(-14, 7);
        var (sin, cos) = Math.SinCos(pose.Tilt);
        var inAir = start + new Vector((reach.X * cos) - (reach.Y * sin), (reach.X * sin) + (reach.Y * cos));
        DrawLimb(context, palette, fur, start, Lerp(onGround, inAir, pose.Reach));
    }

    private static HuntPose GetHuntPose(double progress)
    {
        progress = Math.Clamp(progress, 0, 1);
        var rise = Smooth((progress - HuntRiseStart) / (1 - HuntRiseStart));
        var crouchIn = Smooth(progress / HuntCrouchEnd);
        var crouch = crouchIn * (1 - rise);

        // The rear goes up and wiggles faster and faster, then settles.
        var wiggle = Math.Clamp((progress - HuntWiggleStart) / (HuntGatherStart - HuntWiggleStart), 0, 1);
        var rearUp = Math.Sin(Math.PI * wiggle);
        var wiggleSway = Math.Sin(wiggle * wiggle * HuntWiggles * TwoPi) * rearUp;

        var gather = Smooth((progress - HuntGatherStart) / (HuntPounceStart - HuntGatherStart));
        var flight = Math.Clamp((progress - HuntPounceStart) / (HuntLandingEnd - HuntPounceStart), 0, 1);
        var arc = Math.Sin(Math.PI * flight);
        var travel = Smooth(flight);
        var crouched = gather * (1 - flight);

        // The head turns down to the prey and the front paws step forward to pin it as the cat comes down.
        var pin = Smooth((flight - 0.5) / 0.5) * (1 - rise);

        var tilt = (0.05 * crouch)
            + (0.1 * rearUp)
            - (0.06 * crouched)
            - (HuntPounceTilt * Math.Sin(TwoPi * flight))
            + (0.08 * pin);

        // The cat settles back while stalking and gathering and lands where it stood.
        return new HuntPose(
            Crouch: crouch,
            Depth: (HuntCrouchDepth * crouch) + (HuntGatherDip * crouched),
            Shift: ((HuntStalkShift * crouchIn) + (HuntGatherShift * gather)) * (1 - travel),
            Lift: HuntPounceHeight * arc,
            Tilt: tilt,
            Wiggle: HuntWiggleShift * wiggleSway,
            Tread: 2 * wiggleSway,
            Reach: arc,
            Pin: pin,
            HeadDrop: (7 * crouch) + (3 * pin),
            HeadForward: crouch - (3 * pin),
            HeadTilt: (0.25 * tilt) + (0.12 * pin));
    }

    private static void DrawTail(DrawingContext context, CatPalette palette, double bob, double phase, bool isDragged)
    {
        var step = GetTailStep(phase, out var tailPhase);

        // Each part of the tail follows the previous one with a delay, so the sway runs to the tip as a wave.
        double Sway(double delay) => Math.Sin((tailPhase * 0.5) - delay) * 6;

        if (isDragged)
        {
            // The tip hangs down, the base moves with the body.
            var draggedBob = GetDraggedBob(tailPhase);
            var draggedTip = new Point(26, 93);
            var draggedTail = DraggedTails[step] ??= CreateCurve(
                new Point(28, 66 + draggedBob),
                new Point(20, 76 + draggedBob + Sway(0)),
                new Point(20, 86),
                draggedTip);
            DrawTailShape(context, palette, draggedTail, draggedTip);
            return;
        }

        // The whole tail moves up and down with the body.
        var tip = new Point(13 + (Sway(1.2) * 0.5), 34 + (Sway(1.2) * 1.1));
        var tail = UprightTails[step] ??= CreateCurve(
            new Point(26, 62),
            new Point(14, 60 + (Sway(0) * 0.4)),
            new Point(8 + (Sway(0.6) * 0.3), 46 + Sway(0.6)),
            tip);
        using (context.PushTransform(Matrix.CreateTranslation(0, bob)))
        {
            DrawTailShape(context, palette, tail, tip);
        }
    }

    private static void DrawTailShape(DrawingContext context, CatPalette palette, Geometry tail, Point tip)
    {
        context.DrawGeometry(null, palette.TailOutlinePen, tail);
        context.DrawGeometry(null, palette.TailPen, tail);
        context.DrawEllipse(palette.FurDark, palette.OutlinePen, tip, 4.2, 4.2);
    }

    /// <summary>
    /// Get the step of the tail motion closest to the phase.
    /// </summary>
    /// <param name="phase">Animation phase in radians.</param>
    /// <param name="stepPhase">Phase of the step, to compute the tail shape for the step from.</param>
    /// <returns>Index of the step.</returns>
    private static int GetTailStep(double phase, out double stepPhase)
    {
        var step = (int)(Math.Round(phase / TailPhasePeriod * TailPhaseSteps) % TailPhaseSteps);
        if (step < 0)
        {
            step += TailPhaseSteps;
        }

        stepPhase = step * TailPhasePeriod / TailPhaseSteps;
        return step;
    }

    private static double GetDraggedBob(double phase) => (Math.Sin(phase * 0.5) * 1.5) - 2;

    private static void DrawStripes(DrawingContext context, CatPalette palette, double bob)
    {
        for (var i = 0; i < 3; i++)
        {
            var x = 36 + (i * 8);
            context.DrawLine(
                palette.StripePen,
                new Point(x, 54 + bob),
                new Point(x + 1.5, 62 + bob));
        }
    }

    private void DrawHead(
        DrawingContext context,
        CatPalette palette,
        double bob,
        AnimalRenderState state,
        Matrix? pose = null,
        double? tongueOut = null)
    {
        var isDragged = state.State == AnimalAnimationState.Dragged;

        // Jumping for joy, or pleased with the prey caught at the end of the hunt.
        var isHappy = !isDragged
            && (state.Trick == AnimalTrick.Happy
                || (state.Trick == AnimalTrick.CatHunt && state.TrickProgress >= HuntLandingEnd));

        var transform = ScaleAround(HeadScale, HeadScaleCenter.X, HeadScaleCenter.Y)
            * Matrix.CreateTranslation(0, bob * 0.6)
            * (pose ?? Matrix.Identity);
        using (context.PushTransform(transform))
        {
            // Ears are drawn behind the head so their base is hidden.
            context.DrawGeometry(palette.Fur, palette.OutlinePen, LeftEar);
            context.DrawGeometry(palette.Fur, palette.OutlinePen, RightEar);
            context.DrawGeometry(palette.EarInner, null, LeftEarInner);
            context.DrawGeometry(palette.EarInner, null, RightEarInner);

            context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(74, 44.5), 14.5, 13);

            // Forehead stripes.
            context.DrawLine(palette.StripePen, new Point(70, 33.5), new Point(69.5, 37.5));
            context.DrawLine(palette.StripePen, new Point(75.5, 32.8), new Point(75.5, 37));

            context.DrawEllipse(AnimalStyle.Cheek, null, new Point(64.8, 48), 2.4, 1.5);
            context.DrawEllipse(AnimalStyle.Cheek, null, new Point(85.6, 47.6), 1.9, 1.5);

            // Muzzle.
            context.DrawEllipse(palette.Belly, null, new Point(76.5, 50), 8, 5.5);

            DrawEyes(context, palette, state);

            // Nose.
            context.DrawGeometry(palette.Nose, null, Nose);

            if (isDragged)
            {
                // Surprised open mouth.
                context.DrawEllipse(palette.Pupil, null, new Point(76.4, 54.6), 2.1, 1.5);
            }
            else if (tongueOut is { } tongue)
            {
                // Licking, the tongue sticks out of the open mouth.
                context.DrawEllipse(palette.Pupil, null, new Point(76.4, 54), 1.8, 1.2);
                context.DrawEllipse(Tongue, palette.OutlinePen, new Point(76.4, 55.6 + (1.5 * tongue)), 2.3, 1.8 + (1.5 * tongue));
            }
            else if (isHappy)
            {
                DrawHappyMouth(context, palette);
            }
            else
            {
                context.DrawGeometry(null, palette.FacePen, MouthLeft);
                context.DrawGeometry(null, palette.FacePen, MouthRight);
            }

            // Short whiskers, so the bigger head still fits into the design space.
            context.DrawLine(palette.WhiskerPen, new Point(62, 49), new Point(55.5, 47.5));
            context.DrawLine(palette.WhiskerPen, new Point(62, 51), new Point(55.5, 52));
            context.DrawLine(palette.WhiskerPen, new Point(87.5, 48.5), new Point(92.5, 47.3));
            context.DrawLine(palette.WhiskerPen, new Point(87.5, 50.5), new Point(92.5, 51.3));

            DrawChristmasHat(context, new Point(74, 35), 0.8, 0.1);
        }
    }

    private static void DrawEyes(DrawingContext context, CatPalette palette, AnimalRenderState state)
    {
        var isDragged = state.State == AnimalAnimationState.Dragged;
        var isStalking = IsStalking(state);
        for (var i = 0; i < EyeXs.Length; i++)
        {
            var x = EyeXs[i];
            var center = new Point(x, 43);
            if (state.IsBlinking && !isStalking)
            {
                context.DrawGeometry(null, palette.FacePen, ClosedEyes[i]);
                continue;
            }

            if (isStalking)
            {
                // Wide open with the pupils dilated, fixed on the prey.
                DrawGlossyEye(context, palette.Eye, center, 3.6, 4.2, HuntStalkPupil);
                continue;
            }

            DrawGlossyEye(context, palette.Eye, center, isDragged ? 3.6 : 3.3, isDragged ? 4.4 : 3.8, isDragged);
        }
    }

    private static void DrawHappyMouth(DrawingContext context, CatPalette palette)
    {
        context.DrawLine(palette.FacePen, new Point(76.4, 51.7), new Point(76.4, 52.6));
        context.DrawGeometry(palette.Pupil, null, HappyMouth);
        context.DrawGeometry(Tongue, null, HappyTongue);
    }

    private static Geometry CreateHappyMouth()
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(72.8, 52.2), true);
            context.QuadraticBezierTo(new Point(76.4, 53.3), new Point(80, 52.2));
            context.CubicBezierTo(new Point(79.6, 55.4), new Point(78.2, 56.6), new Point(76.4, 56.6));
            context.CubicBezierTo(new Point(74.6, 56.6), new Point(73.2, 55.4), new Point(72.8, 52.2));
            context.EndFigure(true);
        }

        return geometry;
    }

    private void DrawSleeping(DrawingContext context, CatPalette palette, double phase)
    {
        const double bodyRadiusY = 12;
        var breathe = Math.Sin(phase) * 0.9;

        context.DrawEllipse(palette.ShadowBrush, null, new Point(50, ShadowY), 34, 4.5);

        // Tail wrapped around the body.
        context.DrawGeometry(null, palette.TailOutlinePen, SleepingTail);
        context.DrawGeometry(null, palette.TailPen, SleepingTail);
        context.DrawEllipse(palette.FurDark, palette.OutlinePen, new Point(38, 92), 4.2, 4.2);

        // Body, it rises and falls with the breath while lying on the ground.
        var breath = Matrix.CreateTranslation(0, -GroundY)
            * Matrix.CreateScale(1, (bodyRadiusY + breathe) / bodyRadiusY)
            * Matrix.CreateTranslation(0, GroundY);
        using (context.PushTransform(breath))
        {
            context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(52, GroundY - bodyRadiusY), 30, bodyRadiusY);
            context.DrawEllipse(palette.Belly, null, new Point(56, 86), 20, 5);
            for (var i = 0; i < 3; i++)
            {
                var x = 44 + (i * 9);
                context.DrawLine(palette.StripePen, new Point(x, 70), new Point(x + 1.5, 77));
            }
        }

        // Head resting on the paws, as big as the upright head.
        using (context.PushTransform(ScaleAround(HeadScale, 28, 84)))
        {
            context.DrawGeometry(palette.Fur, palette.OutlinePen, SleepingLeftEar);
            context.DrawGeometry(palette.Fur, palette.OutlinePen, SleepingRightEar);
            context.DrawGeometry(palette.EarInner, null, SleepingLeftEarInner);
            context.DrawGeometry(palette.EarInner, null, SleepingRightEarInner);
            context.DrawEllipse(palette.Fur, palette.OutlinePen, new Point(28, 74), 12.5, 12.5);
            context.DrawEllipse(AnimalStyle.Cheek, null, new Point(19.5, 78), 2.2, 1.4);
            context.DrawEllipse(AnimalStyle.Cheek, null, new Point(37.5, 78), 2.2, 1.4);
            context.DrawEllipse(palette.Belly, null, new Point(29, 80), 7, 4.5);

            // Closed eyes.
            context.DrawGeometry(null, palette.FacePen, SleepingLeftEye);
            context.DrawGeometry(null, palette.FacePen, SleepingRightEye);

            context.DrawGeometry(palette.Nose, null, SleepingNose);

            DrawChristmasHat(context, new Point(28, 63), 0.8, -0.1);
        }

        context.DrawEllipse(palette.Belly, palette.OutlinePen, new Point(41, 88), 5.5, 3.5);

        DrawZzz(context, palette.ZzzPen, new Point(58, 56), phase);
    }

    /// <summary>
    /// The pose of the cat at a moment of the hunting trick.
    /// </summary>
    /// <param name="Crouch">How low the cat crouches, from 0 standing to 1.</param>
    /// <param name="Depth">How far the body is lowered.</param>
    /// <param name="Shift">Horizontal shift of the whole cat, negative backwards.</param>
    /// <param name="Lift">Height of the pounce.</param>
    /// <param name="Tilt">Rotation of the body in radians, positive raises the rear.</param>
    /// <param name="Wiggle">Horizontal shift of the rear.</param>
    /// <param name="Tread">Lift of the near hind paw treading, negative lifts the far one.</param>
    /// <param name="Reach">How far the legs stretch out in the air, from 0 to 1.</param>
    /// <param name="Pin">How far the front paws step forward to pin the prey, from 0 to 1.</param>
    /// <param name="HeadDrop">How far the head is lowered on the neck.</param>
    /// <param name="HeadForward">How far the head is pushed forward on the neck, negative pulls it back.</param>
    /// <param name="HeadTilt">Rotation of the head in radians, positive turns the nose down.</param>
    private readonly record struct HuntPose(
        double Crouch,
        double Depth,
        double Shift,
        double Lift,
        double Tilt,
        double Wiggle,
        double Tread,
        double Reach,
        double Pin,
        double HeadDrop,
        double HeadForward,
        double HeadTilt);
}
