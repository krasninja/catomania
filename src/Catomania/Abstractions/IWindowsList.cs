namespace Catomania.Abstractions;

/// <summary>
/// Lists the windows shown on the screen.
/// </summary>
public interface IWindowsList
{
    /// <summary>
    /// Gets the implementation name, used for diagnostics.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets a value indicating whether the service can be used on the current platform.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Get all windows shown on the screen: their position, size and title.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Shown windows, empty when the list cannot be read.</returns>
    Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default);
}
