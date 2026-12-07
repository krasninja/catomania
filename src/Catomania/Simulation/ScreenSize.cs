namespace Catomania.Simulation;

/// <summary>
/// A size in physical screen coordinates (pixels).
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public readonly record struct ScreenSize(double Width, double Height)
{
    /// <summary>
    /// Gets an empty size.
    /// </summary>
    public static ScreenSize Empty => new(0, 0);

    /// <summary>
    /// Gets a value indicating whether the size has no area.
    /// </summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;
}
