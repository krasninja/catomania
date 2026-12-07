using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using Catomania.Abstractions;
using Catomania.Simulation;

namespace Catomania.Input;

/// <summary>
/// Lists the shown windows on macOS with <c>CGWindowListCopyWindowInfo</c>: on-screen windows of the
/// normal window layer. The bounds are in points with the origin at the top-left corner of the main
/// display, the same coordinates Avalonia uses. Reading window titles requires the Screen Recording
/// permission; without it the application (owner) name is returned as the title.
/// </summary>
public sealed class MacOsWindowsList : IWindowsList
{
    private const uint OnScreenOnly = 1;
    private const uint ExcludeDesktopElements = 16;
    private const uint Utf8Encoding = 0x08000100;
    private const long SInt32NumberType = 3;

    /// <inheritdoc />
    public string Name => "macOS";

    /// <inheritdoc />
    public bool IsAvailable => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    /// <inheritdoc />
    public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
        }

        var list = IntPtr.Zero;
        var layerKey = IntPtr.Zero;
        var boundsKey = IntPtr.Zero;
        var nameKey = IntPtr.Zero;
        var ownerKey = IntPtr.Zero;
        var processIdKey = IntPtr.Zero;
        try
        {
            list = NativeMethods.CGWindowListCopyWindowInfo(OnScreenOnly | ExcludeDesktopElements, 0);
            if (list == IntPtr.Zero)
            {
                return Task.FromResult<IReadOnlyList<WindowInfo>>([]);
            }

            layerKey = CreateKey("kCGWindowLayer");
            boundsKey = CreateKey("kCGWindowBounds");
            nameKey = CreateKey("kCGWindowName");
            ownerKey = CreateKey("kCGWindowOwnerName");
            processIdKey = CreateKey("kCGWindowOwnerPID");

            var windows = new List<WindowInfo>();
            var count = (long)NativeMethods.CFArrayGetCount(list);
            for (var i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entry = NativeMethods.CFArrayGetValueAtIndex(list, (IntPtr)i);
                if (TryGetWindow(entry, layerKey, boundsKey, nameKey, ownerKey, processIdKey, out var info))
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
            Release(list);
            Release(layerKey);
            Release(boundsKey);
            Release(nameKey);
            Release(ownerKey);
            Release(processIdKey);
        }
    }

    private static bool TryGetWindow(
        IntPtr entry,
        IntPtr layerKey,
        IntPtr boundsKey,
        IntPtr nameKey,
        IntPtr ownerKey,
        IntPtr processIdKey,
        out WindowInfo info)
    {
        info = null!;
        var layerNumber = NativeMethods.CFDictionaryGetValue(entry, layerKey);
        if (layerNumber == IntPtr.Zero
            || !NativeMethods.CFNumberGetValue(layerNumber, SInt32NumberType, out var layer)
            || layer != 0)
        {
            return false;
        }

        var boundsDictionary = NativeMethods.CFDictionaryGetValue(entry, boundsKey);
        if (boundsDictionary == IntPtr.Zero
            || !NativeMethods.CGRectMakeWithDictionaryRepresentation(boundsDictionary, out var rect)
            || rect.Size.Width <= 0
            || rect.Size.Height <= 0)
        {
            return false;
        }

        // The window name is empty without the Screen Recording permission, fall back to the app name.
        var title = ReadString(NativeMethods.CFDictionaryGetValue(entry, nameKey));
        if (title.Length == 0)
        {
            title = ReadString(NativeMethods.CFDictionaryGetValue(entry, ownerKey));
        }

        if (title.Length == 0)
        {
            return false;
        }

        var processIdNumber = NativeMethods.CFDictionaryGetValue(entry, processIdKey);
        if (processIdNumber == IntPtr.Zero
            || !NativeMethods.CFNumberGetValue(processIdNumber, SInt32NumberType, out var processId))
        {
            processId = 0;
        }

        info = new WindowInfo(
            new ScreenPoint(rect.Origin.X, rect.Origin.Y),
            new ScreenSize(rect.Size.Width, rect.Size.Height),
            title,
            processId);
        return true;
    }

    private static string ReadString(IntPtr value)
    {
        if (value == IntPtr.Zero)
        {
            return string.Empty;
        }

        var length = NativeMethods.CFStringGetLength(value);
        if (length <= 0)
        {
            return string.Empty;
        }

        // A UTF-16 code unit takes at most 3 UTF-8 bytes, a surrogate pair (2 units) takes 4.
        var capacity = (length * 3) + 1;
        var buffer = ArrayPool<byte>.Shared.Rent((int)capacity);
        try
        {
            if (!NativeMethods.CFStringGetCString(value, buffer, capacity, Utf8Encoding))
            {
                return string.Empty;
            }

            var end = Array.IndexOf(buffer, (byte)0, 0, (int)capacity);
            return end <= 0 ? string.Empty : Encoding.UTF8.GetString(buffer, 0, end);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static IntPtr CreateKey(string name)
        => NativeMethods.CFStringCreateWithCString(IntPtr.Zero, Encoding.UTF8.GetBytes(name + '\0'), Utf8Encoding);

    private static void Release(IntPtr pointer)
    {
        if (pointer != IntPtr.Zero)
        {
            NativeMethods.CFRelease(pointer);
        }
    }
}
