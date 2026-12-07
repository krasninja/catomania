using System.Runtime.InteropServices;
using System.Text;

namespace Catomania.Input;

/// <summary>
/// Native functions used to read the global cursor position and the list of shown windows.
/// </summary>
internal static partial class NativeMethods
{
    private const string Win32LibraryName = "user32.dll";
    private const string DwmLibraryName = "dwmapi.dll";

    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32Point
    {
        public int X;

        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32Rect
    {
        public int Left;

        public int Top;

        public int Right;

        public int Bottom;
    }

    internal delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [DllImport(Win32LibraryName, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetCursorPos(out Win32Point point);

    [DllImport(Win32LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport(Win32LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(IntPtr window);

    [DllImport(Win32LibraryName, CharSet = CharSet.Unicode)]
    internal static extern int GetWindowTextLengthW(IntPtr window);

    [DllImport(Win32LibraryName, CharSet = CharSet.Unicode)]
    internal static extern int GetWindowTextW(IntPtr window, StringBuilder text, int maxCount);

    [DllImport(Win32LibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetWindowRect(IntPtr window, out Win32Rect rect);

    [DllImport(Win32LibraryName)]
    internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport(DwmLibraryName)]
    internal static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [DllImport(DwmLibraryName)]
    internal static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Win32Rect value, int size);
}
