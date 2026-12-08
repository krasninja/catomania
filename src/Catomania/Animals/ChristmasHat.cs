using Avalonia;
using Avalonia.Media;

namespace Catomania.Animals;

/// <summary>
/// The red Christmas hat with a white fur brim and a pompom the animals wear during the Christmas season. The hat is
/// drawn in its own space: the middle of the brim is at the origin, the brim goes along the horizontal axis, the head
/// is below it and the floppy tip with the pompom hangs back, to the left, behind an animal facing right.
/// </summary>
public static class ChristmasHat
{
    /// <summary>
    /// Width of the brim in the hat space.
    /// </summary>
    public const double BrimWidth = 24;

    /// <summary>
    /// Height of the brim in the hat space.
    /// </summary>
    public const double BrimHeight = 6;

    /// <summary>
    /// The red of the hat.
    /// </summary>
    public static readonly Color RedColor = Color.FromUInt32(0xFFD7263D);

    /// <summary>
    /// The white of the fur brim and the pompom.
    /// </summary>
    public static readonly Color FurColor = Color.FromUInt32(0xFFFBFAF7);

    private static readonly IBrush Red = new SolidColorBrush(RedColor);
    private static readonly IBrush RedShade = new SolidColorBrush(Color.FromUInt32(0xFFA9192C));
    private static readonly IBrush Fur = new SolidColorBrush(FurColor);
    private static readonly IBrush FurShade = new SolidColorBrush(Color.FromUInt32(0xFFDCE3EA));

    private static readonly Point PompomCenter = new(-18, -7);

    private static readonly Geometry Cone = CreateCone();

    // The fold where the tip bends back and hangs down.
    private static readonly Geometry Fold = ClipToCone(new EllipseGeometry(new Rect(-15, -11.5, 9, 9)));

    private static readonly Geometry Brim = new RectangleGeometry(
        new Rect(-BrimWidth / 2, -BrimHeight / 2, BrimWidth, BrimHeight), BrimHeight / 2, BrimHeight / 2);

    private static readonly Geometry BrimShade = new CombinedGeometry(
        GeometryCombineMode.Intersect,
        Brim,
        new RectangleGeometry(new Rect(-BrimWidth / 2, 0.8, BrimWidth, BrimHeight)));

    /// <summary>
    /// Draw the hat.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="placement">Transform from the hat space to the space the animal is drawn in.</param>
    internal static void Draw(DrawingContext context, Matrix placement)
    {
        using (context.PushTransform(placement))
        {
            context.DrawGeometry(Red, AnimalStyle.InkPen, Cone);
            context.DrawGeometry(RedShade, null, Fold);
            context.DrawGeometry(Fur, AnimalStyle.InkPen, Brim);
            context.DrawGeometry(FurShade, null, BrimShade);
            context.DrawEllipse(Fur, AnimalStyle.InkPen, PompomCenter, 3.6, 3.6);
            context.DrawEllipse(FurShade, null, PompomCenter + new Vector(0.8, 1.1), 2, 1.6);
        }
    }

    private static Geometry CreateCone()
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            // Up the front, over the crest and back to the tip, then under the tip and down the back to the brim.
            context.BeginFigure(new Point(10.5, 0), true);
            context.CubicBezierTo(new Point(9, -7.5), new Point(4, -13), new Point(-4, -13));
            context.CubicBezierTo(new Point(-10, -13), new Point(-15, -11), new Point(-18, -7));
            context.CubicBezierTo(new Point(-15, -8.5), new Point(-11.5, -8), new Point(-9.5, -5.5));
            context.LineTo(new Point(-10.5, 0));
            context.EndFigure(true);
        }

        return geometry;
    }

    private static Geometry ClipToCone(Geometry shape) => new CombinedGeometry(GeometryCombineMode.Intersect, Cone, shape);
}
