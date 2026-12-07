using Catomania.Abstractions;
using Catomania.Simulation;

namespace Catomania.Input;

/// <summary>
/// Creates the windows list service suitable for the current platform.
/// </summary>
public static class WindowsListFactory
{
    /// <summary>
    /// Create the service that uses the platform API. On Wayland the compositor is asked first,
    /// on other compositors the X11 service sees the XWayland windows only.
    /// </summary>
    /// <param name="screenBoundsProvider">Provides the bounds of all screens in physical pixels, used on Wayland.</param>
    /// <returns>Windows list service.</returns>
    public static IWindowsList CreateDefault(Func<SimulationRect>? screenBoundsProvider = null)
    {
        if (OperatingSystem.IsWindows())
        {
            return new Win32WindowsList();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacOsWindowsList();
        }

        if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
        {
            if (LinuxDesktop.IsWaylandSession && LinuxDesktop.IsCurrentDesktop(LinuxDesktop.Kde))
            {
                return new KWinWindowsList(screenBoundsProvider);
            }

            if (LinuxDesktop.IsWaylandSession && LinuxDesktop.IsCurrentDesktop(LinuxDesktop.Gnome))
            {
                return new GnomeShellWindowsList(screenBoundsProvider);
            }

            return new X11WindowsList();
        }

        return new UnsupportedWindowsList();
    }

    /// <summary>
    /// The service used on platforms without an implementation.
    /// </summary>
    private sealed class UnsupportedWindowsList : IWindowsList
    {
        /// <inheritdoc />
        public string Name => "None";

        /// <inheritdoc />
        public bool IsAvailable => false;

        /// <inheritdoc />
        public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WindowInfo>>([]);
    }
}
