using System.Runtime.InteropServices;
using System.Text;
using Catomania.Abstractions;
using Catomania.Simulation;

namespace Catomania.Input;

/// <summary>
/// Lists the shown windows on Windows with <c>EnumWindows</c>. Skips invisible and cloaked windows
/// (cloaked windows are reported visible but are not on the screen, for example suspended UWP apps)
/// and windows without a title. The bounds exclude the invisible resize borders when the DWM reports them.
/// </summary>
public sealed class Win32WindowsList : IWindowsList
{
    private const int DwmwaExtendedFrameBounds = 9;
    private const int DwmwaCloaked = 14;

    /// <inheritdoc />
    public string Name => "Win32";

    /// <inheritdoc />
    public bool IsAvailable => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <inheritdoc />
    public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
        }

        var windows = new List<WindowInfo>();
        try
        {
            NativeMethods.EnumWindows(
                (window, _) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (IsShown(window) && TryGetBounds(window, out var bounds))
                    {
                        var title = ReadTitle(window);
                        if (title.Length > 0)
                        {
                            NativeMethods.GetWindowThreadProcessId(window, out var processId);
                            windows.Add(new WindowInfo(
                                new ScreenPoint(bounds.Left, bounds.Top),
                                new ScreenSize(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top),
                                title,
                                (int)processId));
                        }
                    }

                    return true;
                },
                IntPtr.Zero);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
        }

        return Task.FromResult<IReadOnlyList<WindowInfo>>(windows);
    }

    private static bool IsShown(IntPtr window)
    {
        if (!NativeMethods.IsWindowVisible(window))
        {
            return false;
        }

        return NativeMethods.DwmGetWindowAttribute(window, DwmwaCloaked, out int cloaked, sizeof(int)) != 0
               || cloaked == 0;
    }

    private static bool TryGetBounds(IntPtr window, out NativeMethods.Win32Rect bounds)
    {
        // GetWindowRect includes the invisible resize borders, the DWM frame bounds do not.
        if (NativeMethods.DwmGetWindowAttribute(
                window, DwmwaExtendedFrameBounds, out bounds, Marshal.SizeOf<NativeMethods.Win32Rect>()) == 0
            && bounds.Right > bounds.Left
            && bounds.Bottom > bounds.Top)
        {
            return true;
        }

        return NativeMethods.GetWindowRect(window, out bounds)
               && bounds.Right > bounds.Left
               && bounds.Bottom > bounds.Top;
    }

    private static string ReadTitle(IntPtr window)
    {
        var length = NativeMethods.GetWindowTextLengthW(window);
        if (length <= 0)
        {
            return string.Empty;
        }

        var text = new StringBuilder(length + 1);
        return NativeMethods.GetWindowTextW(window, text, text.Capacity) > 0 ? text.ToString() : string.Empty;
    }
}
