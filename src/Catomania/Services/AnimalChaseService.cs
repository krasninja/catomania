using System.Diagnostics;
using Avalonia.Threading;
using Catomania.Abstractions;
using Catomania.Models;
using Catomania.Simulation;

namespace Catomania.Services;

/// <summary>
/// Runs the chase loop: reads the cursor position, advances <see cref="AnimalSimulator" /> and moves the window.
/// While the animal is awake the loop ticks on the animation frames of the window, in step with the display
/// refresh. While it sleeps, the loop ticks on a timer at a low rate, so the process wakes up rarely.
/// </summary>
public sealed class AnimalChaseService : IDisposable
{
    /// <summary>
    /// Shortest interval between ticks on animation frames. Every frame is a tick on displays up to 100 Hz, on
    /// faster displays every second or third frame is, so the animal is not simulated and drawn more often than
    /// the eye can tell.
    /// </summary>
    public static readonly TimeSpan MinFrameTickInterval = TimeSpan.FromMilliseconds(9.5);

    /// <summary>
    /// Interval between ticks while the animal sleeps and is drawn at a low frame rate.
    /// </summary>
    public static readonly TimeSpan SleepTickInterval = TimeSpan.FromSeconds(SleepRenderRefreshSeconds);

    private const double CursorPositionRefreshSeconds = 1.0 / 15;
    private const double WorkAreasRefreshSeconds = 1;
    private const double WindowsRefreshSeconds = 2;
    private const double SleepRenderRefreshSeconds = 1.0 / 15;
    private const double SpawnOffsetY = 90;

    // How long the awake animal waits for an animation frame before the timer ticks it instead.
    private static readonly TimeSpan FrameStallTimeout = TimeSpan.FromMilliseconds(250);

    private readonly IAnimalHost _host;
    private readonly ICursorPositionProvider _cursorPositionProvider;
    private readonly IWindowsList? _windowsList;
    private readonly AnimalSimulator _simulator;
    private readonly AppSettings _settings;
    private readonly Action<TimeSpan> _onAnimationFrame;

    private DispatcherTimer? _timer;
    private bool _isRunning;
    private bool _isFrameRequested;
    private bool _isSleeping;
    private TimeSpan? _lastTickFrameTime;

    private IReadOnlyList<SimulationRect> _workAreas = [];
    private IReadOnlyList<SimulationRect> _windows = [];
    private SimulationRect _bounds;
    private ScreenPoint _lastCursorPosition;
    private bool _hasCursorPosition;
    private long _lastTickTimestamp;
    private double _cursorPositionRefreshTime = CursorPositionRefreshSeconds;
    private double _workAreasRefreshTime = WorkAreasRefreshSeconds;
    private double _windowsRefreshTime = WindowsRefreshSeconds;
    private int _isWindowsRequestInFlight;
    private double _renderRefreshTime;
    private AnimalRenderState _lastRenderState;
    private bool _hasLastRenderState;
    private AnimalTrick _pendingTrick;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnimalChaseService" /> class.
    /// </summary>
    /// <param name="host">Window the animal lives in.</param>
    /// <param name="cursorPositionProvider">Cursor position provider.</param>
    /// <param name="simulator">Animal simulator.</param>
    /// <param name="settings">Application settings.</param>
    /// <param name="windowsList">Shown windows provider, used by the tricks that fly to a window.</param>
    public AnimalChaseService(
        IAnimalHost host,
        ICursorPositionProvider cursorPositionProvider,
        AnimalSimulator simulator,
        AppSettings settings,
        IWindowsList? windowsList = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _cursorPositionProvider = cursorPositionProvider ?? throw new ArgumentNullException(nameof(cursorPositionProvider));
        _simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _windowsList = windowsList;
        _onAnimationFrame = OnAnimationFrame;
        ApplySettings();
    }

    /// <summary>
    /// Gets the animal simulator.
    /// </summary>
    public AnimalSimulator Simulator => _simulator;

    /// <summary>
    /// Gets the area the animal is allowed to walk in.
    /// </summary>
    public SimulationRect Bounds => _bounds;

    /// <summary>
    /// Start the loop.
    /// </summary>
    public void Start()
    {
        _workAreas = _host.GetWorkAreas();
        var center = _host.GetCenter();
        _bounds = ComputeBounds(center);
        _lastTickTimestamp = Stopwatch.GetTimestamp();
        _lastTickFrameTime = null;
        _isRunning = true;

        // The timer is created lazily, so the service can be used without a running dispatcher.
        if (_timer == null)
        {
            _timer = new DispatcherTimer { Interval = SleepTickInterval };
            _timer.Tick += OnTimerTick;
        }

        _timer.Start();
        RequestFrame();
    }

    /// <summary>
    /// Stop the loop.
    /// </summary>
    public void Stop()
    {
        _isRunning = false;
        _timer?.Stop();
    }

    /// <summary>
    /// Apply the settings that affect the simulation.
    /// </summary>
    public void ApplySettings() => _simulator.Options.SleepAfterSeconds = Math.Max(1, _settings.SleepAfterSeconds);

    /// <summary>
    /// Put the animal next to the cursor. When the cursor position is not available the animal stays
    /// where the window is.
    /// </summary>
    public void Recenter()
    {
        TryGetCursorPosition(out var cursorPosition);
        var position = _hasCursorPosition
            ? new ScreenPoint(cursorPosition.X, cursorPosition.Y + SpawnOffsetY)
            : _host.GetCenter();

        // Recenter is called before the loop starts, when the work areas are not read yet.
        _workAreas = _host.GetWorkAreas();
        _bounds = ComputeBounds(cursorPosition);
        _simulator.Teleport(_bounds.Clamp(position));
    }

    /// <summary>
    /// Start the trick on the next tick. Tricks are played only while chasing is paused.
    /// </summary>
    /// <param name="trick">Trick to play.</param>
    public void StartTrick(AnimalTrick trick) => _pendingTrick = trick;

    /// <summary>
    /// Advance the simulation and move the window.
    /// </summary>
    /// <param name="deltaSeconds">Time elapsed since the previous tick in seconds.</param>
    public void Tick(double deltaSeconds)
    {
        RefreshWorkAreas(deltaSeconds);
        RefreshWindows(deltaSeconds);
        _cursorPositionRefreshTime += deltaSeconds;
        if (_cursorPositionRefreshTime >= CursorPositionRefreshSeconds || _host.IsDragging)
        {
            _cursorPositionRefreshTime = 0;
            TryGetCursorPosition(out _);
        }

        var cursorPosition = _hasCursorPosition ? _lastCursorPosition : _host.GetCenter();

        if (_host.IsDragging)
        {
            _simulator.Teleport(_host.GetCenter());
        }

        // Computed every tick, so the bounds follow the animal dragged to another screen and the sprite size changes at once.
        _bounds = ComputeBounds(_simulator.Position);

        var input = new AnimalInput(
            cursorPosition,
            _bounds,
            _settings.Speed.ToMultiplier(),
            _host.IsDragging,
            _settings.Paused,
            Math.Min(_host.SpriteSize.X, _host.SpriteSize.Y),
            _windows);
        if (_pendingTrick != AnimalTrick.None)
        {
            _simulator.StartTrick(_pendingTrick, input);
            _pendingTrick = AnimalTrick.None;
        }

        _simulator.Update(deltaSeconds, input);

        if (!_host.IsDragging)
        {
            _host.SetCenter(_simulator.Position);
        }

        var renderState = _simulator.CreateRenderState() with
        {
            CursorDirection = (cursorPosition - _simulator.Position).Normalized(),
        };
        if (ShouldApplyRenderState(renderState, deltaSeconds))
        {
            _host.ApplyRenderState(renderState);
        }

        // The sleeping animal is ticked by the timer only, the frames resume when it wakes up.
        _isSleeping = renderState.State == AnimalAnimationState.Sleep;
        RequestFrame();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _isRunning = false;
        if (_timer != null)
        {
            _timer.Stop();
            _timer.Tick -= OnTimerTick;
            _timer = null;
        }

        (_cursorPositionProvider as IDisposable)?.Dispose();
        (_windowsList as IDisposable)?.Dispose();
    }

    private void RequestFrame()
    {
        if (!_isRunning || _isFrameRequested || _isSleeping)
        {
            return;
        }

        _isFrameRequested = true;
        _host.RequestAnimationFrame(_onAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan frameTime)
    {
        _isFrameRequested = false;
        if (!_isRunning)
        {
            return;
        }

        var sinceLastTick = frameTime - _lastTickFrameTime;
        if (sinceLastTick is { } elapsed && elapsed >= TimeSpan.Zero && elapsed < MinFrameTickInterval)
        {
            // A fast display, skip the frame.
            RequestFrame();
            return;
        }

        _lastTickFrameTime = frameTime;
        TickNow();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        // Ticks the sleeping animal. While the animal is awake the animation frames tick it, and the timer steps in
        // only when they stop coming, so it does not tick right before a late frame.
        var timeout = _isSleeping ? SleepTickInterval / 2 : FrameStallTimeout;
        if (Stopwatch.GetElapsedTime(_lastTickTimestamp) >= timeout)
        {
            TickNow();
        }
    }

    private void TickNow()
    {
        // Stopwatch rather than Environment.TickCount64, which advances in steps of 15.6 ms on Windows
        // and would make the animation stutter.
        var timestamp = Stopwatch.GetTimestamp();
        var deltaSeconds = Stopwatch.GetElapsedTime(_lastTickTimestamp, timestamp).TotalSeconds;
        _lastTickTimestamp = timestamp;
        Tick(deltaSeconds);
    }

    private bool TryGetCursorPosition(out ScreenPoint cursorPosition)
    {
        if (_cursorPositionProvider.TryGetPosition(out var position))
        {
            _lastCursorPosition = position;
            _hasCursorPosition = true;
            cursorPosition = position;
            return true;
        }

        // Keep the last known position, or stay where the animal is when it has never been read.
        cursorPosition = _hasCursorPosition ? _lastCursorPosition : _host.GetCenter();
        return false;
    }

    private bool ShouldApplyRenderState(AnimalRenderState state, double deltaSeconds)
    {
        _renderRefreshTime += Math.Max(0, deltaSeconds);
        var refreshSeconds = state.State == AnimalAnimationState.Sleep ? SleepRenderRefreshSeconds : 0;
        var visualStateChanged = !_hasLastRenderState
                                 || state.State != _lastRenderState.State
                                 || state.FacingRight != _lastRenderState.FacingRight
                                 || state.IsBlinking != _lastRenderState.IsBlinking
                                 || state.Trick != _lastRenderState.Trick
                                 || state.SleepAnimation != _lastRenderState.SleepAnimation;
        if (!visualStateChanged && _renderRefreshTime < refreshSeconds)
        {
            return false;
        }

        _renderRefreshTime = 0;
        _lastRenderState = state;
        _hasLastRenderState = true;
        return true;
    }

    private void RefreshWorkAreas(double deltaSeconds)
    {
        _workAreasRefreshTime += deltaSeconds;
        if (_workAreasRefreshTime < WorkAreasRefreshSeconds && _workAreas.Count > 0)
        {
            return;
        }

        _workAreasRefreshTime = 0;
        _workAreas = _host.GetWorkAreas();
    }

    // The windows are needed only by the perch trick, which plays while chasing is paused and the animal is awake.
    private void RefreshWindows(double deltaSeconds)
    {
        if (_windowsList == null
            || !_settings.Paused
            || _isSleeping
            || !_simulator.Options.Tricks.Contains(AnimalTrick.ParrotPerch))
        {
            return;
        }

        _windowsRefreshTime += deltaSeconds;
        if (_windowsRefreshTime < WindowsRefreshSeconds
            || Interlocked.Exchange(ref _isWindowsRequestInFlight, 1) == 1)
        {
            return;
        }

        _windowsRefreshTime = 0;
        _ = RefreshWindowsAsync();
    }

    private async Task RefreshWindowsAsync()
    {
        try
        {
            // One request at a time, the latest list is used until the next one arrives.
            // The own windows are skipped: the animal window is always the nearest one.
            var windows = await _windowsList!.GetWindowsAsync();
            _windows = [.. windows
                .Where(window => window.ProcessId != Environment.ProcessId)
                .Select(window => new SimulationRect(
                    window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height))];
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Catomania: cannot list the shown windows: {e.Message}");
        }
        finally
        {
            Volatile.Write(ref _isWindowsRequestInFlight, 0);
        }
    }

    private SimulationRect ComputeBounds(ScreenPoint position)
    {
        if (_workAreas.Count == 0)
        {
            return SimulationRect.Empty;
        }

        // Unless crossing screen borders is allowed, the animal stays on the screen it is on and does
        // not follow the cursor to another screen, it can be moved there by dragging or recentering.
        // Fall back to all screens combined.
        var area = _settings.CrossScreenBorders ? SimulationRect.Empty : FindWorkArea(position);
        if (area.IsEmpty)
        {
            foreach (var workArea in _workAreas)
            {
                area = SimulationRect.Union(area, workArea);
            }
        }

        // Keep the whole animal inside the area.
        var margin = Math.Max(_host.SpriteSize.X, _host.SpriteSize.Y) / 2;
        return area.Deflate(margin);
    }

    private SimulationRect FindWorkArea(ScreenPoint point)
    {
        foreach (var workArea in _workAreas)
        {
            if (workArea.Contains(point))
            {
                return workArea;
            }
        }

        return SimulationRect.Empty;
    }
}
