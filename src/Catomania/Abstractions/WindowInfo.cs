using Catomania.Simulation;

namespace Catomania.Abstractions;

/// <summary>
/// A window shown on the screen.
/// </summary>
/// <param name="Position">Top-left corner of the window in physical screen pixels.</param>
/// <param name="Size">Window size in physical screen pixels.</param>
/// <param name="Title">Window title.</param>
public sealed record WindowInfo(ScreenPoint Position, ScreenSize Size, string Title);
