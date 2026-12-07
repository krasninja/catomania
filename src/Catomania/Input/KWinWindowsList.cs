using System.Runtime.InteropServices;
using Catomania.Abstractions;
using Catomania.Simulation;
using Tmds.DBus.Protocol;

namespace Catomania.Input;

/// <summary>
/// Lists the shown windows on KDE Plasma Wayland. A small KWin script is loaded over D-Bus on demand,
/// it reports the windows of the current desktop and is unloaded right away.
/// </summary>
public sealed class KWinWindowsList : IWindowsList, IDisposable
{
    /// <summary>
    /// Object path the KWin script reports the windows to.
    /// </summary>
    public const string ObjectPath = "/org/catomania/WindowsList";

    /// <summary>
    /// Interface the KWin script reports the windows to.
    /// </summary>
    public const string InterfaceName = "org.catomania.WindowsList";

    /// <summary>
    /// Method the KWin script calls for every shown window.
    /// </summary>
    public const string AddWindowMethod = "AddWindow";

    /// <summary>
    /// Method the KWin script calls after the last window.
    /// </summary>
    public const string SetWindowsDoneMethod = "SetWindowsDone";

    private const string ScriptResourceName = "Catomania.Input.Scripts.kwin-windows.js";
    private const string ServicePlaceholder = "%SERVICE%";
    private const string PluginName = "catomania-windows";
    private const string KWinService = "org.kde.KWin";
    private const string ScriptingPath = "/Scripting";
    private const string ScriptingInterface = "org.kde.kwin.Scripting";

    private static readonly TimeSpan EnumerationTimeout = TimeSpan.FromSeconds(2);

    private readonly Func<SimulationRect> _screenBoundsProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _syncRoot = new();

    private DBusConnection? _connection;
    private List<WindowInfo>? _pendingWindows;
    private TaskCompletionSource<SimulationRect>? _completion;
    private volatile bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="KWinWindowsList" /> class.
    /// </summary>
    /// <param name="screenBoundsProvider">Provides the bounds of all screens in physical pixels.</param>
    public KWinWindowsList(Func<SimulationRect>? screenBoundsProvider = null)
    {
        _screenBoundsProvider = screenBoundsProvider ?? (() => SimulationRect.Empty);
    }

    /// <inheritdoc />
    public string Name => "KWin";

    /// <inheritdoc />
    public bool IsAvailable => !_disposed
                               && (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                                   || RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD));

    /// <summary>
    /// Create the KWin script that reports the shown windows to the D-Bus service.
    /// </summary>
    /// <param name="service">D-Bus name of the application connection.</param>
    /// <returns>Script source.</returns>
    public static string CreateScript(string service)
    {
        using var stream = typeof(KWinWindowsList).Assembly.GetManifestResourceStream(ScriptResourceName)
                           ?? throw new InvalidOperationException($"Resource {ScriptResourceName} is not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace(ServicePlaceholder, service, StringComparison.Ordinal);
    }

    /// <summary>
    /// Read the <see cref="AddWindowMethod" /> arguments: the window frame geometry, title and owner process id.
    /// KWin sends every whole number as an integer and every fractional one as a double, so the
    /// geometry signature mixes <c>i</c> and <c>d</c> freely.
    /// </summary>
    /// <param name="message">Method call message.</param>
    /// <param name="window">Window in logical coordinates.</param>
    /// <returns><c>true</c> if the message has the expected signature.</returns>
    internal static bool TryReadWindow(Message message, out WindowInfo window)
    {
        window = null!;
        var signature = message.SignatureAsString;
        if (signature.Length != 6
            || signature[4] != 's'
            || signature[5] is not ('i' or 'd')
            || !IsNumberSignature(signature))
        {
            return false;
        }

        var reader = message.GetBodyReader();
        var values = new double[4];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = signature[i] == 'i' ? reader.ReadInt32() : reader.ReadDouble();
        }

        var title = reader.ReadString();
        var processId = signature[5] == 'i' ? reader.ReadInt32() : (int)reader.ReadDouble();
        window = new WindowInfo(
            new ScreenPoint(values[0], values[1]), new ScreenSize(values[2], values[3]), title, processId);
        return true;
    }

    /// <summary>
    /// Read the <see cref="SetWindowsDoneMethod" /> arguments: the virtual screen geometry.
    /// </summary>
    /// <param name="message">Method call message.</param>
    /// <param name="bounds">Virtual screen geometry in logical coordinates.</param>
    /// <returns><c>true</c> if the message has the expected signature.</returns>
    internal static bool TryReadBounds(Message message, out SimulationRect bounds)
    {
        bounds = SimulationRect.Empty;
        var signature = message.SignatureAsString;
        if (signature.Length != 4 || !IsNumberSignature(signature))
        {
            return false;
        }

        var reader = message.GetBodyReader();
        var values = new double[4];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = signature[i] == 'i' ? reader.ReadInt32() : reader.ReadDouble();
        }

        bounds = new SimulationRect(values[0], values[1], values[2], values[3]);
        return true;
    }

    // The first four arguments are numbers, each an integer or a double independently of the others.
    private static bool IsNumberSignature(string signature)
    {
        for (var i = 0; i < 4; i++)
        {
            if (signature[i] is not ('i' or 'd'))
            {
                return false;
            }
        }

        return true;
    }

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
            return await EnumerateAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException or InvalidOperationException or IOException)
        {
            return [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The script did not report back in time.
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _connection?.Dispose();
        _connection = null;
        _gate.Dispose();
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

    private static Task UnloadScriptAsync(DBusConnection connection)
        => connection.CallMethodAsync(
            CompositorCursorPositionProvider.CreateMethodCall(
                connection, KWinService, ScriptingPath, ScriptingInterface, "unloadScript", PluginName));

    private async Task<IReadOnlyList<WindowInfo>> EnumerateAsync(DBusConnection connection, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<SimulationRect>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_syncRoot)
        {
            _pendingWindows = [];
            _completion = completion;
        }

        string? scriptPath = null;
        try
        {
            // KWin loads scripts from files only.
            var directory = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            scriptPath = Path.Combine(
                string.IsNullOrEmpty(directory) ? Path.GetTempPath() : directory,
                $"catomania-{Environment.ProcessId}-kwin-windows.js");
            await File.WriteAllTextAsync(scriptPath, CreateScript(connection.UniqueName!), cancellationToken).ConfigureAwait(false);

            // A script left by a crashed instance would prevent loading by the same name.
            await UnloadScriptAsync(connection).ConfigureAwait(false);
            var scriptId = await connection.CallMethodAsync(
                    CompositorCursorPositionProvider.CreateMethodCall(
                        connection, KWinService, ScriptingPath, ScriptingInterface, "loadScript", scriptPath, PluginName),
                    (message, _) => message.GetBodyReader().ReadInt32())
                .ConfigureAwait(false);
            if (scriptId < 0)
            {
                throw new InvalidOperationException("KWin has refused to load the windows listing script.");
            }

            await connection.CallMethodAsync(
                    CompositorCursorPositionProvider.CreateMethodCall(
                        connection, KWinService, ScriptingPath, ScriptingInterface, "start"))
                .ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(EnumerationTimeout);
            var logicalBounds = await completion.Task.WaitAsync(timeout.Token).ConfigureAwait(false);

            List<WindowInfo> windows;
            lock (_syncRoot)
            {
                windows = _pendingWindows ?? [];
            }

            var screenBounds = _screenBoundsProvider();
            return windows
                .Where(window => !window.Size.IsEmpty)
                .Select(window => MapToScreen(window, logicalBounds, screenBounds))
                .ToArray();
        }
        finally
        {
            lock (_syncRoot)
            {
                _pendingWindows = null;
                _completion = null;
            }

            try
            {
                await UnloadScriptAsync(connection).ConfigureAwait(false);
            }
            catch (Exception e) when (e is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException)
            {
                // The script is gone with the connection anyway.
            }

            if (scriptPath != null)
            {
                File.Delete(scriptPath);
            }
        }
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
            connection.AddMethodHandler(new WindowsHandler(this));
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        _connection = connection;
        return connection;
    }

    /// <summary>
    /// Receives the windows from the KWin script.
    /// </summary>
    private sealed class WindowsHandler : IPathMethodHandler
    {
        private readonly KWinWindowsList _owner;

        public WindowsHandler(KWinWindowsList owner)
        {
            _owner = owner;
        }

        /// <inheritdoc />
        public string Path => ObjectPath;

        /// <inheritdoc />
        public bool HandlesChildPaths => false;

        /// <inheritdoc />
        public ValueTask HandleMethodAsync(MethodContext context)
        {
            var request = context.Request;
            if (request.InterfaceAsString == InterfaceName
                && request.MemberAsString == AddWindowMethod
                && TryReadWindow(request, out var window))
            {
                lock (_owner._syncRoot)
                {
                    _owner._pendingWindows?.Add(window);
                }
            }
            else if (request.InterfaceAsString == InterfaceName
                     && request.MemberAsString == SetWindowsDoneMethod
                     && TryReadBounds(request, out var bounds))
            {
                lock (_owner._syncRoot)
                {
                    _owner._completion?.TrySetResult(bounds);
                }
            }
            else
            {
                context.ReplyUnknownMethodError();
                return ValueTask.CompletedTask;
            }

            // KWin waits for a reply, pending calls would pile up without it.
            if (!context.NoReplyExpected)
            {
                using var writer = context.CreateReplyWriter(null!);
                context.Reply(writer.CreateMessage());
            }

            return ValueTask.CompletedTask;
        }
    }
}
