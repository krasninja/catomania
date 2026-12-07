using System.Runtime.InteropServices;
using System.Text;
using Catomania.Abstractions;
using Catomania.Simulation;

namespace Catomania.Input;

/// <summary>
/// Lists the shown windows on X11 (Linux and BSD) from the <c>_NET_CLIENT_LIST</c> root window property.
/// It works through XWayland as well, but on a Wayland session it sees the X11 windows only.
/// Only viewable windows with a title are returned, desktop and dock windows are skipped.
/// </summary>
public sealed class X11WindowsList : IWindowsList
{
    private const int IsViewable = 2;

    /// <inheritdoc />
    public string Name => "X11";

    /// <inheritdoc />
    public bool IsAvailable => RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                               || RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD);

    /// <inheritdoc />
    public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
        }

        var display = IntPtr.Zero;
        try
        {
            display = NativeMethods.XOpenDisplay(IntPtr.Zero);
            if (display == IntPtr.Zero)
            {
                return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
            }

            var root = NativeMethods.XDefaultRootWindow(display);
            var windows = new List<WindowInfo>();
            foreach (var window in ReadClientList(display, root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (TryGetWindow(display, root, window, out var info))
                {
                    windows.Add(info);
                }
            }

            return Task.FromResult<IReadOnlyList<WindowInfo>>(windows);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
        }
        finally
        {
            if (display != IntPtr.Zero)
            {
                NativeMethods.XCloseDisplay(display);
            }
        }
    }

    private static IntPtr InternAtom(IntPtr display, string name)
        => NativeMethods.XInternAtom(display, Encoding.ASCII.GetBytes(name + '\0'), true);

    private static List<IntPtr> ReadClientList(IntPtr display, IntPtr root)
    {
        var clientList = InternAtom(display, "_NET_CLIENT_LIST");
        var windows = new List<IntPtr>();
        if (clientList == IntPtr.Zero
            || NativeMethods.XGetWindowProperty(
                display, root, clientList, IntPtr.Zero, new IntPtr(4096), false, IntPtr.Zero,
                out _, out var format, out var count, out _, out var data) != 0
            || data == IntPtr.Zero)
        {
            return windows;
        }

        try
        {
            // Format 32 items are native longs, not 32 bit integers.
            if (format == 32)
            {
                for (var i = 0; i < (long)count; i++)
                {
                    windows.Add(Marshal.ReadIntPtr(data, i * IntPtr.Size));
                }
            }
        }
        finally
        {
            NativeMethods.XFree(data);
        }

        return windows;
    }

    private static bool TryGetWindow(IntPtr display, IntPtr root, IntPtr window, out WindowInfo info)
    {
        info = null!;
        if (NativeMethods.XGetWindowAttributes(display, window, out var attributes) == 0
            || attributes.MapState != IsViewable
            || attributes.OverrideRedirect != 0
            || IsDesktopOrDock(display, window))
        {
            return false;
        }

        var title = ReadTitle(display, window);
        if (title.Length == 0
            || NativeMethods.XGetGeometry(display, window, out _, out _, out _, out var width, out var height, out _, out _) == 0
            || width == 0
            || height == 0
            || NativeMethods.XTranslateCoordinates(display, window, root, 0, 0, out var x, out var y, out _) == 0)
        {
            return false;
        }

        info = new WindowInfo(new ScreenPoint(x, y), new ScreenSize(width, height), title, ReadProcessId(display, window));
        return true;
    }

    // The _NET_WM_PID set by the client, 0 when it is not set.
    private static int ReadProcessId(IntPtr display, IntPtr window)
    {
        var netWmPid = InternAtom(display, "_NET_WM_PID");
        if (netWmPid == IntPtr.Zero
            || NativeMethods.XGetWindowProperty(
                display, window, netWmPid, IntPtr.Zero, new IntPtr(1), false, IntPtr.Zero,
                out _, out var format, out var count, out _, out var data) != 0
            || data == IntPtr.Zero)
        {
            return 0;
        }

        try
        {
            // Format 32 items are native longs, not 32 bit integers.
            return format == 32 && (long)count > 0 ? (int)Marshal.ReadIntPtr(data) : 0;
        }
        finally
        {
            NativeMethods.XFree(data);
        }
    }

    private static bool IsDesktopOrDock(IntPtr display, IntPtr window)
    {
        var windowType = InternAtom(display, "_NET_WM_WINDOW_TYPE");
        if (windowType == IntPtr.Zero
            || NativeMethods.XGetWindowProperty(
                display, window, windowType, IntPtr.Zero, new IntPtr(16), false, IntPtr.Zero,
                out _, out var format, out var count, out _, out var data) != 0
            || data == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            if (format != 32)
            {
                return false;
            }

            var desktop = InternAtom(display, "_NET_WM_WINDOW_TYPE_DESKTOP");
            var dock = InternAtom(display, "_NET_WM_WINDOW_TYPE_DOCK");
            for (var i = 0; i < (long)count; i++)
            {
                var type = Marshal.ReadIntPtr(data, i * IntPtr.Size);
                if (type == desktop || type == dock)
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            NativeMethods.XFree(data);
        }
    }

    private static string ReadTitle(IntPtr display, IntPtr window)
    {
        // Modern applications set the UTF-8 _NET_WM_NAME, WM_NAME is the legacy fallback.
        var netWmName = InternAtom(display, "_NET_WM_NAME");
        if (netWmName != IntPtr.Zero
            && NativeMethods.XGetWindowProperty(
                display, window, netWmName, IntPtr.Zero, new IntPtr(4096), false, IntPtr.Zero,
                out _, out var format, out var count, out _, out var data) == 0
            && data != IntPtr.Zero)
        {
            try
            {
                if (format == 8 && (long)count > 0)
                {
                    var bytes = new byte[(long)count];
                    Marshal.Copy(data, bytes, 0, bytes.Length);
                    return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
                }
            }
            finally
            {
                NativeMethods.XFree(data);
            }
        }

        if (NativeMethods.XFetchName(display, window, out var name) != 0 && name != IntPtr.Zero)
        {
            try
            {
                return Marshal.PtrToStringAnsi(name) ?? string.Empty;
            }
            finally
            {
                NativeMethods.XFree(name);
            }
        }

        return string.Empty;
    }
}
