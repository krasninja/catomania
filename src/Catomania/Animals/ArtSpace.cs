using Avalonia;
using Avalonia.Media;

namespace Catomania.Animals;

/// <summary>
/// Coordinates of the SVG artwork an animal is drawn from. The artwork is much larger than the design space, the
/// shapes and the pens are scaled down to it once, when they are created, and the transforms, the ellipses and the
/// rectangles written in the art coordinates are converted when drawn. The animal code stays in the art coordinates
/// of its artwork. Drawing the large artwork shapes under a scaling transform that changes every frame makes Skia on
/// the GPU keep allocating memory, see https://github.com/krasninja/catomania/issues/3.
/// </summary>
internal sealed class ArtSpace
{
    private readonly Matrix _artToScaled;
    private readonly Matrix _scaledToArt;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArtSpace" /> class.
    /// </summary>
    /// <param name="scale">Scale from the art coordinates to the design space.</param>
    public ArtSpace(double scale)
    {
        Scale = scale;
        _artToScaled = Matrix.CreateScale(scale, scale);
        _scaledToArt = Matrix.CreateScale(1 / scale, 1 / scale);
    }

    /// <summary>
    /// Gets the scale from the art coordinates to the design space.
    /// </summary>
    public double Scale { get; }

    /// <summary>
    /// Parse the path data in the art coordinates into a scaled geometry.
    /// </summary>
    /// <param name="pathData">SVG path data.</param>
    /// <returns>Geometry.</returns>
    public Geometry Parse(string pathData)
    {
        var geometry = StreamGeometry.Parse(pathData);

        // The transform of a geometry is applied once, when the shape is built for the renderer.
        geometry.Transform = new MatrixTransform(_artToScaled);
        return geometry;
    }

    /// <summary>
    /// Create a pen for the scaled shapes.
    /// </summary>
    /// <param name="brush">Brush of the stroke.</param>
    /// <param name="width">Width of the stroke in the art coordinates.</param>
    /// <param name="lineCap">Line cap.</param>
    /// <param name="lineJoin">Line join.</param>
    /// <returns>Pen.</returns>
    public IPen CreatePen(
        IBrush brush, double width, PenLineCap lineCap = PenLineCap.Flat, PenLineJoin lineJoin = PenLineJoin.Miter)
        => new Pen(brush, width * Scale, null, lineCap, lineJoin);

    /// <summary>
    /// Push the transform that puts a pose of the artwork into the design space.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="artToDesign">Transform from the art coordinates to the design space.</param>
    /// <returns>State to dispose to pop the transform.</returns>
    public DrawingContext.PushedState PushPose(DrawingContext context, Matrix artToDesign)
        => context.PushTransform(_scaledToArt * artToDesign);

    /// <summary>
    /// Push a transform written in the art coordinates, inside of a pose.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="transform">Transform in the art coordinates.</param>
    /// <returns>State to dispose to pop the transform.</returns>
    public DrawingContext.PushedState Push(DrawingContext context, Matrix transform)
        => context.PushTransform(_scaledToArt * transform * _artToScaled);

    /// <summary>
    /// Draw an ellipse given in the art coordinates, inside of a pose.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="brush">Fill brush.</param>
    /// <param name="pen">Pen created by <see cref="CreatePen" />.</param>
    /// <param name="center">Center.</param>
    /// <param name="radiusX">Horizontal radius.</param>
    /// <param name="radiusY">Vertical radius.</param>
    public void DrawEllipse(
        DrawingContext context, IBrush? brush, IPen? pen, Point center, double radiusX, double radiusY)
        => context.DrawEllipse(brush, pen, center * Scale, radiusX * Scale, radiusY * Scale);

    /// <summary>
    /// Draw a rectangle given in the art coordinates, inside of a pose.
    /// </summary>
    /// <param name="context">Drawing context.</param>
    /// <param name="brush">Fill brush.</param>
    /// <param name="pen">Pen created by <see cref="CreatePen" />.</param>
    /// <param name="rect">Rectangle.</param>
    /// <param name="radiusX">Horizontal radius of the corners.</param>
    /// <param name="radiusY">Vertical radius of the corners.</param>
    public void DrawRectangle(
        DrawingContext context, IBrush? brush, IPen? pen, Rect rect, double radiusX = 0, double radiusY = 0)
        => context.DrawRectangle(brush, pen, rect * Scale, radiusX * Scale, radiusY * Scale);
}
