using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Catomania.Models;
using Catomania.Simulation;

namespace Catomania.Animals;

/// <summary>
/// Base class of the animals that chase the cursor. The chase behavior is shared and implemented
/// by <see cref="AnimalSimulator" />, an animal tunes it with its own options and draws itself
/// with vector shapes in a <see cref="DesignSize" /> x <see cref="DesignSize" /> design space,
/// facing right. Scaling and mirroring are done by the caller.
/// </summary>
public abstract class Animal
{
    /// <summary>
    /// Size of the design space the animal is drawn in.
    /// </summary>
    public const double DesignSize = 100;

    /// <summary>
    /// Vertical coordinate of the ground the animal stands on, in the design space.
    /// </summary>
    protected const double GroundY = 92;

    /// <summary>
    /// Vertical center of the shadow drawn under the animal, in the design space.
    /// </summary>
    protected const double ShadowY = GroundY - 1;

    /// <summary>
    /// Full circle in radians.
    /// </summary>
    protected const double TwoPi = Math.PI * 2;

    // The highest point of the hop, the tallest animal still fits into the design space.
    private const double HopHeight = 14;
    private const double SpinHeight = 16;
    private const double BunnyHopHeight = 8;
    private const double HappyJumpHeight = 12;
    private const double HappyLeanAngle = 7 * Math.PI / 180;

    private const double WiggleRocks = 4;
    private const double WiggleAngle = 8 * Math.PI / 180;
    private const double ShakeJiggles = 7;
    private const double ShakeSkew = 0.2;

    private const int ZzzFadeSteps = 32;

    private static readonly Geometry[] ZzzGeometries = [CreateZ(3), CreateZ(4.1), CreateZ(5.2)];

    // The pens are shared by all animals of a kind or a palette, they are released with them.
    private static readonly ConditionalWeakTable<IPen, IPen[]> FadedZzzPens = new();

    /// <summary>
    /// Gets the kind of the animal.
    /// </summary>
    public abstract AnimalKind Kind { get; }

    /// <summary>
    /// Gets the main body color, the most common color of the drawing.
    /// </summary>
    public abstract Color BodyColor { get; }

    /// <summary>
    /// Gets the eye color.
    /// </summary>
    public abstract Color EyeColor { get; }

    /// <summary>
    /// Gets the sound the animal makes.
    /// </summary>
    public abstract string Sound { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the animal wears a Christmas hat. Each animal puts it on its head in
    /// every pose with <see cref="DrawChristmasHat" />.
    /// </summary>
    public bool WearsChristmasHat { get; set; }

    /// <summary>
    /// Get what the animal says in the speech bubble during its own animal-specific trick, like the
    /// words of the capybara song. The bubble is updated when the text changes.
    /// </summary>
    /// <param name="state">Render state produced by the simulation.</param>
    /// <returns>Text to show, or <c>null</c> when the animal says nothing.</returns>
    public virtual string? GetTrickSpeech(AnimalRenderState state) => null;

    /// <summary>
    /// Create an animal of the kind configured in the settings.
    /// </summary>
    /// <param name="settings">Application settings.</param>
    /// <returns>Animal.</returns>
    public static Animal Create(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        // Add new animals here. Unknown kinds fall back to the cat.
        return settings.Animal switch
        {
            AnimalKind.Panda => new Panda(),
            AnimalKind.Dog => new Dog(settings.DogCoat),
            AnimalKind.Snake => new Snake(settings.SnakeSkin),
            AnimalKind.Parrot => new Parrot(settings.ParrotPlumage),
            AnimalKind.Pig => new Pig(),
            AnimalKind.Frog => new Frog(),
            AnimalKind.Capybara => new Capybara(),
            AnimalKind.Nolu => new Nolu(settings.NoluFur),
            AnimalKind.Muchi => new Muchi(settings.MuchiFur),
            AnimalKind.SobakaBelobaka => new SobakaBelobaka(),
            _ => new Cat(settings.ColorScheme),
        };
    }

    /// <summary>
    /// Create the simulation options that define how the animal moves.
    /// </summary>
    /// <returns>Simulation options.</returns>
    public virtual AnimalSimulatorOptions CreateSimulatorOptions() => new();

    /// <summary>
    /// Draw a frame of the animal in the design space, facing right. The tricks that move the whole
    /// body, like hops and wiggles, are applied here for all animals.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="state">Render state produced by the simulation.</param>
    public void Render(DrawingContext context, AnimalRenderState state)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (GetTrickTransform(state) is not { } transform)
        {
            Draw(context, state);
            return;
        }

        using (context.PushTransform(transform))
        {
            Draw(context, state);
        }
    }

    /// <summary>
    /// Draw a frame of the animal in the design space, facing right.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="state">Render state produced by the simulation.</param>
    protected abstract void Draw(DrawingContext context, AnimalRenderState state);

    /// <summary>
    /// Draw the shadow on the ground. It stays on the ground during the tricks and shrinks while the animal hops.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="brush">Shadow brush.</param>
    /// <param name="state">Render state produced by the simulation.</param>
    /// <param name="centerX">Horizontal center of the shadow.</param>
    /// <param name="radiusX">Horizontal radius.</param>
    /// <param name="radiusY">Vertical radius.</param>
    protected static void DrawShadow(
        DrawingContext context,
        IBrush brush,
        AnimalRenderState state,
        double centerX,
        double radiusX,
        double radiusY)
    {
        ArgumentNullException.ThrowIfNull(context);
        var center = new Point(centerX, ShadowY);
        if (GetTrickTransform(state) is not { } transform || !transform.TryInvert(out var inverse))
        {
            context.DrawEllipse(brush, null, center, radiusX, radiusY);
            return;
        }

        // Undo the trick transform pushed by Render.
        var shrink = 1 - (0.35 * GetHopHeight(state) / HopHeight);
        using (context.PushTransform(inverse))
        {
            context.DrawEllipse(brush, null, center, radiusX * shrink, radiusY * shrink);
        }
    }

    /// <summary>
    /// Get how far the animal is into the flight of a hop during the hopping tricks, for the animals that
    /// stretch or move their limbs in the air. The hop itself is applied by <see cref="Render" />.
    /// </summary>
    /// <param name="state">Render state produced by the simulation.</param>
    /// <returns>Zero on the ground, rises to one at the top of the hop and falls back to zero on landing.</returns>
    protected static double GetHopFlight(AnimalRenderState state)
    {
        if (!IsHopping(state))
        {
            return 0;
        }

        var progress = GetHopProgress(state).Progress;
        const double crouch = AnimalSimulator.HopCrouchFraction;
        var flight = Math.Clamp((progress - crouch) / (1 - (2 * crouch)), 0, 1);
        return Math.Sin(Math.PI * flight);
    }

    /// <summary>
    /// Create a filled triangle.
    /// </summary>
    /// <param name="a">First vertex.</param>
    /// <param name="b">Second vertex.</param>
    /// <param name="c">Third vertex.</param>
    /// <returns>Triangle geometry.</returns>
    protected static Geometry CreateTriangle(Point a, Point b, Point c)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(a, true);
        context.LineTo(b);
        context.LineTo(c);
        context.EndFigure(true);

        return geometry;
    }

    /// <summary>
    /// Draw the Christmas hat on the head when the animal wears it. The hat is 24 units wide at the brim at size 1,
    /// about 17 units tall with the brim, its floppy tip with the pompom hangs back over the left side of the brim.
    /// Call it after the head, under the same transforms, so the hat follows the head.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="brimCenter">Middle of the brim.</param>
    /// <param name="size">Scale of the hat.</param>
    /// <param name="angle">Rotation of the hat around the middle of the brim in radians, positive turns it clockwise,
    /// tilting it forward.</param>
    protected void DrawChristmasHat(DrawingContext context, Point brimCenter, double size = 1, double angle = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!WearsChristmasHat)
        {
            return;
        }

        ChristmasHat.Draw(
            context,
            Matrix.CreateScale(size, size) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(brimCenter.X, brimCenter.Y));
    }

    /// <summary>
    /// Draw a big glossy eye in the style shared by all animals: a colored iris, a large dark pupil and
    /// two highlights in the upper left.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="iris">Brush of the iris.</param>
    /// <param name="center">Center of the eye.</param>
    /// <param name="radiusX">Horizontal radius of the eye.</param>
    /// <param name="radiusY">Vertical radius of the eye.</param>
    /// <param name="isStartled">Whether the eye is wide open with a small pupil.</param>
    protected static void DrawGlossyEye(
        DrawingContext context, IBrush iris, Point center, double radiusX, double radiusY, bool isStartled = false)
        => DrawGlossyEye(context, iris, center, radiusX, radiusY, isStartled ? 0.45 : 0.68);

    /// <summary>
    /// Draw a big glossy eye in the style shared by all animals with the pupil of the given size.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="iris">Brush of the iris.</param>
    /// <param name="center">Center of the eye.</param>
    /// <param name="radiusX">Horizontal radius of the eye.</param>
    /// <param name="radiusY">Vertical radius of the eye.</param>
    /// <param name="pupil">Size of the pupil relative to the eye: 0.68 for a calm eye, 0.45 for a startled one,
    /// more for the dilated pupil of a hunting animal.</param>
    protected static void DrawGlossyEye(
        DrawingContext context, IBrush iris, Point center, double radiusX, double radiusY, double pupil)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.DrawEllipse(iris, null, center, radiusX, radiusY);
        context.DrawEllipse(
            AnimalStyle.Ink, null, new Point(center.X + (radiusX * 0.08), center.Y + (radiusY * 0.1)), radiusX * pupil, radiusY * pupil);
        var highlight = Math.Min(radiusX, radiusY);
        context.DrawEllipse(
            Brushes.White, null, new Point(center.X - (radiusX * 0.32), center.Y - (radiusY * 0.36)), highlight * 0.32, highlight * 0.32);
        context.DrawEllipse(
            Brushes.White, null, new Point(center.X + (radiusX * 0.34), center.Y + (radiusY * 0.34)), highlight * 0.14, highlight * 0.14);
    }

    /// <summary>
    /// Create a transform that scales around the point.
    /// </summary>
    /// <param name="scale">Scale factor.</param>
    /// <param name="x">Horizontal coordinate of the point that stays in place.</param>
    /// <param name="y">Vertical coordinate of the point that stays in place.</param>
    /// <returns>Transform.</returns>
    protected static Matrix ScaleAround(double scale, double x, double y)
        => Matrix.CreateTranslation(-x, -y) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y);

    /// <summary>
    /// Create an open cubic Bezier curve.
    /// </summary>
    /// <param name="start">Start point.</param>
    /// <param name="controlPoint1">First control point.</param>
    /// <param name="controlPoint2">Second control point.</param>
    /// <param name="end">End point.</param>
    /// <returns>Curve geometry.</returns>
    protected static Geometry CreateCurve(Point start, Point controlPoint1, Point controlPoint2, Point end)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, false);
            context.CubicBezierTo(controlPoint1, controlPoint2, end);
            context.EndFigure(false);
        }

        return geometry;
    }

    /// <summary>
    /// Create an ellipse geometry.
    /// </summary>
    /// <param name="center">Center.</param>
    /// <param name="radiusX">Horizontal radius.</param>
    /// <param name="radiusY">Vertical radius.</param>
    /// <returns>Ellipse geometry.</returns>
    protected static Geometry CreateEllipse(Point center, double radiusX, double radiusY)
        => new EllipseGeometry(new Rect(center.X - radiusX, center.Y - radiusY, radiusX * 2, radiusY * 2));

    /// <summary>
    /// Cut the part of the shape that lies inside the clip, once, when the animal is created. Drawing the result
    /// looks the same as drawing the shape under <see cref="DrawingContext.PushGeometryClip" />, without the cost
    /// of an anti-aliased clip on every frame.
    /// </summary>
    /// <param name="clip">Clip geometry.</param>
    /// <param name="shape">Shape to clip.</param>
    /// <returns>Part of the shape inside the clip.</returns>
    protected static Geometry ClipTo(Geometry clip, Geometry shape)
        => new CombinedGeometry(GeometryCombineMode.Intersect, clip, shape);

    /// <summary>
    /// Cut the part of the stroke of the shape that lies inside the clip, see <see cref="ClipTo" />. Fill the result
    /// with the brush of the pen.
    /// </summary>
    /// <param name="clip">Clip geometry.</param>
    /// <param name="shape">Shape to stroke.</param>
    /// <param name="pen">Pen of the stroke.</param>
    /// <returns>Part of the stroke inside the clip.</returns>
    protected static Geometry ClipStrokeTo(Geometry clip, Geometry shape, IPen pen)
        => ClipTo(clip, shape.GetWidenedGeometry(pen));

    /// <summary>
    /// Draw the "zzz" floating up from a sleeping animal.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="pen">Pen of the letters, with a solid color brush.</param>
    /// <param name="origin">Where the letters start, in the design space.</param>
    /// <param name="phase">Animation phase in radians.</param>
    protected static void DrawZzz(DrawingContext context, IPen pen, Point origin, double phase)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The letters fade with pens of a translucent color rather than with an opacity layer, which Skia has to
        // render offscreen and blend back.
        var fadedPens = FadedZzzPens.GetValue(pen, CreateFadedPens);
        for (var i = 0; i < ZzzGeometries.Length; i++)
        {
            var progress = ((phase / TwoPi) + (i / 3.0)) % 1.0;
            var fade = (int)Math.Round(Math.Sin(progress * Math.PI) * ZzzFadeSteps);
            if (fade <= 0)
            {
                continue;
            }

            var x = origin.X + (progress * 16) + i;
            var y = origin.Y - (progress * 20) - (i * 3);
            using (context.PushTransform(Matrix.CreateTranslation(x, y)))
            {
                context.DrawGeometry(null, fadedPens[fade], ZzzGeometries[i]);
            }
        }
    }

    // Index is the opacity in steps of 1 / ZzzFadeSteps, the last pen is fully opaque.
    private static IPen[] CreateFadedPens(IPen pen)
    {
        if (pen.Brush is not ISolidColorBrush brush)
        {
            throw new ArgumentException("The pen of the letters must have a solid color brush.", nameof(pen));
        }

        var pens = new IPen[ZzzFadeSteps + 1];
        for (var i = 0; i < pens.Length; i++)
        {
            var faded = new SolidColorBrush(brush.Color, brush.Opacity * i / ZzzFadeSteps);
            pens[i] = new Pen(faded, pen.Thickness, pen.DashStyle, pen.LineCap, pen.LineJoin, pen.MiterLimit);
        }

        return pens;
    }

    private static Geometry CreateZ(double size)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(0, 0), false);
        context.LineTo(new Point(size, 0));
        context.LineTo(new Point(0, size));
        context.LineTo(new Point(size, size));
        context.EndFigure(false);
        return geometry;
    }

    private static Matrix? GetTrickTransform(AnimalRenderState state)
    {
        var progress = Math.Clamp(state.TrickProgress, 0, 1);

        // Rises and fades out smoothly, so the trick does not jerk at the start and at the end.
        var envelope = Math.Sin(Math.PI * progress);
        return state.Trick switch
        {
            AnimalTrick.Hop or AnimalTrick.Spin or AnimalTrick.BunnyHops => GetHopTransform(state),
            AnimalTrick.Happy => GetHappyTransform(state),
            AnimalTrick.Wiggle => AroundFeet(Matrix.CreateRotation(
                Math.Sin(progress * TwoPi * WiggleRocks) * WiggleAngle * envelope)),
            AnimalTrick.Shake => AroundFeet(Matrix.CreateSkew(
                Math.Sin(progress * TwoPi * ShakeJiggles) * ShakeSkew * envelope, 0)),
            _ => null,
        };
    }

    private static Matrix GetHopTransform(AnimalRenderState state)
    {
        var (height, scaleX, scaleY) = GetHopPose(state);
        return AroundFeet(Matrix.CreateScale(scaleX, scaleY)) * Matrix.CreateTranslation(0, -height);
    }

    // Jumps for joy, leaning to one side and to the other on every next jump.
    private static Matrix GetHappyTransform(AnimalRenderState state)
    {
        var (height, scaleX, scaleY) = GetHopPose(state);
        var (jump, progress) = GetHopProgress(state);
        var lean = (jump % 2 == 0 ? 1 : -1) * HappyLeanAngle * Math.Sin(Math.PI * progress);
        return AroundFeet(Matrix.CreateScale(scaleX, scaleY) * Matrix.CreateRotation(lean))
            * Matrix.CreateTranslation(0, -height);
    }

    // Applies the transform with the point on the ground between the feet as the origin.
    private static Matrix AroundFeet(Matrix transform) => Matrix.CreateTranslation(-DesignSize / 2, -GroundY)
        * transform
        * Matrix.CreateTranslation(DesignSize / 2, GroundY);

    private static bool IsHopping(AnimalRenderState state) => state.Trick is AnimalTrick.Hop
        or AnimalTrick.Spin
        or AnimalTrick.BunnyHops
        or AnimalTrick.Happy;

    private static double GetHopHeight(AnimalRenderState state) => IsHopping(state) ? GetHopPose(state).Height : 0;

    // The tricks made of a series of hops go through the full crouch, flight and landing on each hop.
    private static (int Hop, double Progress) GetHopProgress(AnimalRenderState state)
    {
        var progress = Math.Clamp(state.TrickProgress, 0, 1);
        var count = state.Trick switch
        {
            AnimalTrick.BunnyHops => AnimalSimulator.BunnyHopCount,
            AnimalTrick.Happy => AnimalSimulator.HappyJumpCount,
            _ => 1,
        };

        var hops = progress * count;
        var hop = Math.Min((int)Math.Floor(hops), count - 1);
        return (hop, Math.Min(1, hops - hop));
    }

    private static (double Height, double ScaleX, double ScaleY) GetHopPose(AnimalRenderState state)
    {
        const double crouchFraction = AnimalSimulator.HopCrouchFraction;
        var progress = GetHopProgress(state).Progress;
        var maxHeight = state.Trick switch
        {
            AnimalTrick.BunnyHops => BunnyHopHeight,
            AnimalTrick.Happy => HappyJumpHeight,
            AnimalTrick.Spin => SpinHeight,
            _ => HopHeight,
        };

        var crouch = progress < crouchFraction
            ? progress / crouchFraction
            : progress > 1 - crouchFraction
                ? (1 - progress) / crouchFraction
                : -1;
        if (crouch >= 0)
        {
            // Squashed against the ground before the take-off and after the landing.
            var squash = Math.Sin(Math.PI * crouch);
            return (0, 1 + (0.06 * squash), 1 - (0.1 * squash));
        }

        // In the air, stretched when going up and coming down.
        var flight = (progress - crouchFraction) / (1 - (2 * crouchFraction));
        var stretch = Math.Abs(Math.Cos(Math.PI * flight));
        var scaleX = 1 - (0.04 * stretch);
        if (state.Trick == AnimalTrick.Spin)
        {
            // Turning around: the body narrows to the side view of a flat sprite, flips and widens back.
            // It never gets exactly flat, so the transform stays invertible for the shadow.
            var turn = Math.Cos(TwoPi * flight);
            scaleX *= Math.Abs(turn) < 0.05 ? Math.CopySign(0.05, turn) : turn;
        }

        return (Math.Sin(Math.PI * flight) * maxHeight, scaleX, 1 + (0.06 * stretch));
    }

    /// <summary>
    /// Get the foot position relative to the point on the ground under the hip.
    /// </summary>
    /// <param name="phase">Gait cycle phase of the leg in radians.</param>
    /// <param name="gait">Leg motion of the gait.</param>
    /// <returns>Horizontal offset of the foot from under the hip and its height above the ground.</returns>
    protected static (double OffsetX, double Lift) GetFootOffset(double phase, Gait gait)
    {
        var progress = (phase % TwoPi) / TwoPi;
        if (progress < gait.StanceFraction)
        {
            // Planted: the foot moves back at a constant speed, matching the ground.
            return (gait.Reach * (1 - (2 * progress / gait.StanceFraction)), 0);
        }

        // Swinging forward through the air.
        var swing = (progress - gait.StanceFraction) / (1 - gait.StanceFraction);
        return (-gait.Reach * Math.Cos(Math.PI * swing), Math.Sin(Math.PI * swing) * gait.Lift);
    }

    /// <summary>
    /// Leg motion of a gait.
    /// </summary>
    /// <param name="Reach">Distance the foot moves along the body from under the hip.</param>
    /// <param name="Lift">Height the foot is lifted to while swinging.</param>
    /// <param name="StanceFraction">Fraction of the cycle the foot stays on the ground.</param>
    protected readonly record struct Gait(double Reach, double Lift, double StanceFraction);
}
