using System.Runtime.InteropServices;

namespace Catomania.Input;

/// <summary>
/// Native functions used to read the global cursor position and the list of shown windows.
/// </summary>
internal static partial class NativeMethods
{
    private const string CoreFoundationLibraryName = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CoreGraphicsLibraryName = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [StructLayout(LayoutKind.Sequential)]
    internal struct CGPoint
    {
        public double X;

        public double Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CGSize
    {
        public double Width;

        public double Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CGRect
    {
        public CGPoint Origin;

        public CGSize Size;
    }

    [DllImport(CoreGraphicsLibraryName)]
    internal static extern IntPtr CGEventCreate(IntPtr source);

    [DllImport(CoreGraphicsLibraryName)]
    internal static extern CGPoint CGEventGetLocation(IntPtr pointer);

    [DllImport(CoreGraphicsLibraryName)]
    internal static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeToWindow);

    [DllImport(CoreGraphicsLibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CGRectMakeWithDictionaryRepresentation(IntPtr dictionary, out CGRect rect);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern void CFRelease(IntPtr pointer);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern IntPtr CFArrayGetCount(IntPtr array);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, IntPtr index);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern IntPtr CFStringCreateWithCString(IntPtr allocator, byte[] value, uint encoding);

    [DllImport(CoreFoundationLibraryName)]
    internal static extern long CFStringGetLength(IntPtr value);

    [DllImport(CoreFoundationLibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CFStringGetCString(IntPtr value, byte[] buffer, long bufferSize, uint encoding);

    [DllImport(CoreFoundationLibraryName)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CFNumberGetValue(IntPtr number, long type, out int value);
}
