using System.Runtime.InteropServices;

namespace Catomania.Input;

/// <summary>
/// Native functions used to read the global cursor position and the list of shown windows.
/// </summary>
internal static partial class NativeMethods
{
    private const string X11LibraryName = "libX11.so.6";

    [StructLayout(LayoutKind.Sequential)]
    internal struct XWindowAttributes
    {
        public int X;

        public int Y;

        public int Width;

        public int Height;

        public int BorderWidth;

        public int Depth;

        public IntPtr Visual;

        public IntPtr Root;

        public int Class;

        public int BitGravity;

        public int WinGravity;

        public int BackingStore;

        public UIntPtr BackingPlanes;

        public UIntPtr BackingPixel;

        public int SaveUnder;

        public IntPtr Colormap;

        public int MapInstalled;

        public int MapState;

        public IntPtr AllEventMasks;

        public IntPtr YourEventMask;

        public IntPtr DoNotPropagateMask;

        public int OverrideRedirect;

        public IntPtr Screen;
    }

    [DllImport(X11LibraryName)]
    internal static extern IntPtr XOpenDisplay(IntPtr displayName);

    [DllImport(X11LibraryName)]
    internal static extern int XCloseDisplay(IntPtr display);

    [DllImport(X11LibraryName)]
    internal static extern IntPtr XDefaultRootWindow(IntPtr display);

    [DllImport(X11LibraryName)]
    internal static extern int XQueryPointer(
        IntPtr display,
        IntPtr window,
        out IntPtr rootReturn,
        out IntPtr childReturn,
        out int rootX,
        out int rootY,
        out int windowX,
        out int windowY,
        out uint maskReturn);

    [DllImport(X11LibraryName)]
    internal static extern IntPtr XInternAtom(IntPtr display, byte[] atomName, [MarshalAs(UnmanagedType.Bool)] bool onlyIfExists);

    [DllImport(X11LibraryName)]
    internal static extern int XGetWindowProperty(
        IntPtr display,
        IntPtr window,
        IntPtr property,
        IntPtr longOffset,
        IntPtr longLength,
        [MarshalAs(UnmanagedType.Bool)] bool delete,
        IntPtr reqType,
        out IntPtr actualType,
        out int actualFormat,
        out IntPtr itemCount,
        out IntPtr bytesAfter,
        out IntPtr propertyReturn);

    [DllImport(X11LibraryName)]
    internal static extern int XFree(IntPtr data);

    [DllImport(X11LibraryName)]
    internal static extern int XGetWindowAttributes(IntPtr display, IntPtr window, out XWindowAttributes attributes);

    [DllImport(X11LibraryName)]
    internal static extern int XGetGeometry(
        IntPtr display,
        IntPtr drawable,
        out IntPtr rootReturn,
        out int x,
        out int y,
        out uint width,
        out uint height,
        out uint borderWidth,
        out uint depth);

    [DllImport(X11LibraryName)]
    internal static extern int XTranslateCoordinates(
        IntPtr display,
        IntPtr sourceWindow,
        IntPtr destinationWindow,
        int sourceX,
        int sourceY,
        out int destinationX,
        out int destinationY,
        out IntPtr childReturn);

    [DllImport(X11LibraryName)]
    internal static extern int XFetchName(IntPtr display, IntPtr window, out IntPtr nameReturn);
}
