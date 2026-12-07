using System.Runtime.InteropServices;
using Catomania.Abstractions;
using Catomania.Simulation;
using Tmds.DBus.Protocol;

namespace Catomania.Input;

/// <summary>
/// Lists the shown windows on GNOME Wayland from the same GNOME Shell extension that shares the
/// cursor position: it reports the windows showing on the current workspace over D-Bus.
/// The extension is installed and enabled on the first use, see <see cref="GnomeShellCursorPositionProvider" />.
/// </summary>
public sealed class GnomeShellWindowsList : IWindowsList, IDisposable
{
    private const string TrackerService = "org.catomania.CursorTracker";
    private const string TrackerPath = "/org/catomania/CursorTracker";
    private const string TrackerInterface = "org.catomania.CursorTracker";

    private readonly Func<SimulationRect> _screenBoundsProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private DBusConnection? _connection;
    private volatile bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GnomeShellWindowsList" /> class.
    /// </summary>
    /// <param name="screenBoundsProvider">Provides the bounds of all screens in physical pixels.</param>
    public GnomeShellWindowsList(Func<SimulationRect>? screenBoundsProvider = null)
    {
        _screenBoundsProvider = screenBoundsProvider ?? (() => SimulationRect.Empty);
    }

    /// <inheritdoc />
    public string Name => "GNOME Shell";

    /// <inheritdoc />
    public bool IsAvailable => !_disposed
                               && (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                                   || RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD));

    /// <inheritdoc />
    public async Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return [];
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await EnsureConnectionAsync().ConfigureAwait(false);
            var (windows, logicalBounds) = await connection.CallMethodAsync(
                    CompositorCursorPositionProvider.CreateMethodCall(
                        connection, TrackerService, TrackerPath, TrackerInterface, "GetWindows"),
                    (message, _) => ReadWindows(message))
                .ConfigureAwait(false);

            var screenBounds = _screenBoundsProvider();
            return windows
                .Select(window => MapToScreen(window, logicalBounds, screenBounds))
                .ToArray();
        }
        catch (Exception e) when (e is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException or InvalidOperationException)
        {
            // The extension is not active yet or the session bus is not available.
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Read the <c>GetWindows</c> reply: the shown windows with the owner process ids and the logical stage size.
    /// An extension installed by an older version reports no process ids until GNOME Shell reloads it.
    /// </summary>
    /// <param name="message">Reply message.</param>
    /// <returns>Windows in logical coordinates and the logical stage bounds.</returns>
    internal static (List<WindowInfo> Windows, SimulationRect Bounds) ReadWindows(Message message)
    {
        var hasProcessId = message.SignatureAsString.StartsWith("a(iiisi)", StringComparison.Ordinal);
        var reader = message.GetBodyReader();
        var windows = new List<WindowInfo>();
        var arrayEnd = reader.ReadArrayStart(DBusType.Struct);
        while (reader.HasNext(arrayEnd))
        {
            reader.AlignStruct();
            var x = reader.ReadInt32();
            var y = reader.ReadInt32();
            var width = reader.ReadInt32();
            var height = reader.ReadInt32();
            var title = reader.ReadString();
            var processId = hasProcessId ? reader.ReadInt32() : 0;
            if (width > 0 && height > 0)
            {
                windows.Add(new WindowInfo(new ScreenPoint(x, y), new ScreenSize(width, height), title, processId));
            }
        }

        var stageWidth = reader.ReadInt32();
        var stageHeight = reader.ReadInt32();
        return (windows, new SimulationRect(0, 0, stageWidth, stageHeight));
    }

    private static WindowInfo MapToScreen(WindowInfo window, SimulationRect logicalBounds, SimulationRect screenBounds)
    {
        var rect = CompositorCursorPositionProvider.MapToScreen(
            new SimulationRect(window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height),
            logicalBounds,
            screenBounds);
        return window with
        {
            Position = new ScreenPoint(rect.X, rect.Y),
            Size = new ScreenSize(rect.Width, rect.Height),
        };
    }

    private async Task<DBusConnection> EnsureConnectionAsync()
    {
        if (_connection is { } connection)
        {
            return connection;
        }

        var address = DBusAddress.Session
                      ?? throw new InvalidOperationException("The session bus address is not set.");
        connection = new DBusConnection(address);
        try
        {
            await connection.ConnectAsync().ConfigureAwait(false);
            await GnomeShellCursorPositionProvider.InstallAndEnableExtensionAsync(connection).ConfigureAwait(false);
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        _connection = connection;
        return connection;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _connection?.Dispose();
        _connection = null;
        _gate.Dispose();
    }
}
