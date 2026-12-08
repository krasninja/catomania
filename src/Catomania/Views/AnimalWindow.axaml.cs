using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Catomania.Abstractions;
using Catomania.Animals;
using Catomania.Controls;
using Catomania.Input;
using Catomania.Localization;
using Catomania.MessageBox;
using Catomania.Models;
using Catomania.Services;
using Catomania.Simulation;

namespace Catomania.Views;

/// <summary>
/// A small transparent window the animal lives in. It is moved by <see cref="AnimalChaseService" />
/// and can be dragged around with the mouse.
/// </summary>
public sealed partial class AnimalWindow : Window, IAnimalHost, IAnimalCommands, IAppCommands, IDisposable
{
    /// <summary>
    /// The project website.
    /// </summary>
    public const string WebsiteUrl = "https://github.com/krasninja/catomania";

    /// <summary>
    /// Delay before the first automatic update check, so it does not slow down the start.
    /// </summary>
    public static readonly TimeSpan FirstUpdateCheckDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Interval between the automatic update checks.
    /// </summary>
    public static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(6);

    /// <summary>
    /// Interval between the checks whether the Christmas season has started or ended, so the hat is put on and taken
    /// off around midnight, also after the computer wakes up from sleep.
    /// </summary>
    public static readonly TimeSpan ChristmasSeasonCheckInterval = TimeSpan.FromMinutes(1);

    private static readonly string[] Emotes = ["?", "!", "♥", "♪", "…"];

    private readonly AppSettings _settings;
    private readonly AnimalView _animalView;
    private readonly ContextMenu _contextMenu;
    private readonly MenuItem _pauseMenuItem;
    private readonly MenuItem _furMenuItem;
    private readonly MenuItem _topmostMenuItem;
    private readonly MenuItem _crossScreenBordersMenuItem;
    private readonly MenuItem _christmasHatMenuItem;
    private readonly MenuItem _launchAtStartupMenuItem;
    private readonly ISystemAutostart? _systemAutostart;
    private readonly FallbackCursorPositionProvider _fallbackCursorPositionProvider = new();
    private readonly CompositeCursorPositionProvider _cursorPositionProvider;
    private readonly AnimalSimulator _simulator;
    private readonly AnimalChaseService _chaseService;
    private readonly DispatcherTimer _updateCheckTimer;
    private readonly DispatcherTimer _speechBubbleTimer;
    private readonly DispatcherTimer _christmasSeasonTimer;
    private readonly TimeProvider _timeProvider;
    private readonly Popup _speechBubble;
    private readonly TextBlock _speechText;

    private bool _isDragging;
    private bool _isCheckingUpdates;
    private bool _disposed;
    private AnimalTrick _trick;
    private string? _trickSpeech;
    private PixelPoint _dragWindowPosition;
    private PixelPoint _dragPointerPosition;
    private string? _dragCursorProviderName;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnimalWindow" /> class with the default settings.
    /// Used by the XAML designer.
    /// </summary>
    public AnimalWindow()
        : this(new AppSettings(), null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AnimalWindow" /> class.
    /// </summary>
    /// <param name="settings">Application settings.</param>
    /// <param name="systemAutostart">System autostart service, or <c>null</c> if not available.</param>
    /// <param name="timeProvider">Time provider for the Christmas season, the system time is used when not set.</param>
    public AnimalWindow(AppSettings settings, ISystemAutostart? systemAutostart = null, TimeProvider? timeProvider = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _systemAutostart = systemAutostart;
        _timeProvider = timeProvider ?? TimeProvider.System;

        InitializeComponent();

        _animalView = this.GetControl<AnimalView>("AnimalView");
        _contextMenu = this.GetControl<ContextMenu>("AnimalContextMenu");
        _pauseMenuItem = this.GetControl<MenuItem>("PauseMenuItem");
        _furMenuItem = this.GetControl<MenuItem>("FurMenuItem");
        _topmostMenuItem = this.GetControl<MenuItem>("TopmostMenuItem");
        _crossScreenBordersMenuItem = this.GetControl<MenuItem>("CrossScreenBordersMenuItem");
        _christmasHatMenuItem = this.GetControl<MenuItem>("ChristmasHatMenuItem");
        _launchAtStartupMenuItem = this.GetControl<MenuItem>("LaunchAtStartupMenuItem");
        _speechBubble = this.GetControl<Popup>("SpeechBubble");
        _speechText = this.GetControl<TextBlock>("SpeechText");

        _cursorPositionProvider = CursorPositionProviderFactory.CreateDefault(
            _fallbackCursorPositionProvider,
            GetScreenBounds);
        _animalView.Animal = Animal.Create(_settings);
        _simulator = new AnimalSimulator(_animalView.Animal.CreateSimulatorOptions());
        _chaseService = new AnimalChaseService(
            this, _cursorPositionProvider, _simulator, _settings, WindowsListFactory.CreateDefault(GetScreenBounds));

        _updateCheckTimer = new DispatcherTimer { Interval = FirstUpdateCheckDelay };
        _updateCheckTimer.Tick += OnUpdateCheckTimerTick;

        _speechBubbleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _speechBubbleTimer.Tick += OnSpeechBubbleTimerTick;

        _christmasSeasonTimer = new DispatcherTimer { Interval = ChristmasSeasonCheckInterval };
        _christmasSeasonTimer.Tick += (_, _) => UpdateChristmasHat();

        ApplySettings();
        SyncMenu();

#if DEBUG
        AddTricksMenu();
#endif

        _contextMenu.Opening += (_, _) => SyncMenu();
        Opened += OnOpened;
        Closed += OnClosed;
    }

    /// <summary>
    /// Occurs when the user changes the settings.
    /// </summary>
    public event EventHandler? SettingsChanged;

    /// <inheritdoc />
    public void TogglePause()
    {
        _settings.Paused = !_settings.Paused;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetAnimal(AnimalKind kind)
    {
        _settings.Animal = kind;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetSpeed(AnimalSpeed speed)
    {
        _settings.Speed = speed;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetFur(CatColorScheme colorScheme)
    {
        _settings.ColorScheme = colorScheme;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetDogCoat(DogCoat coat)
    {
        _settings.DogCoat = coat;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetSnakeSkin(SnakeSkin skin)
    {
        _settings.SnakeSkin = skin;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetMuchiFur(MuchiFur fur)
    {
        _settings.MuchiFur = fur;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetParrotPlumage(ParrotPlumage plumage)
    {
        _settings.ParrotPlumage = plumage;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetNoluFur(NoluFur fur)
    {
        _settings.NoluFur = fur;
        CommitSettings();
    }

    /// <inheritdoc />
    public void SetSize(AnimalSize size)
    {
        _settings.Size = size;
        CommitSettings();
    }

    /// <inheritdoc />
    public void ToggleAlwaysOnTop()
    {
        _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
        CommitSettings();
    }

    /// <inheritdoc />
    public void ToggleCrossScreenBorders()
    {
        _settings.CrossScreenBorders = !_settings.CrossScreenBorders;
        CommitSettings();
    }

    /// <inheritdoc />
    public void ToggleChristmasHat()
    {
        _settings.ChristmasHat = !_settings.ChristmasHat;
        CommitSettings();
    }

    /// <inheritdoc />
    public async Task ToggleLaunchAtStartupAsync()
    {
        if (_systemAutostart == null)
        {
            return;
        }

        var enabled = await _systemAutostart.IsLaunchAtStartupEnabledAsync();
        if (enabled)
        {
            await _systemAutostart.DisableLaunchAtStartupAsync();
        }
        else
        {
            await _systemAutostart.EnableLaunchAtStartupAsync();
        }

        SyncMenu();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public void Recenter() => _chaseService.Recenter();

    /// <inheritdoc />
    public void Say() => ShowSpeechBubble(_animalView.Animal.Sound);

    /// <inheritdoc />
    public Task CheckForUpdatesAsync() => CheckForUpdatesAsync(silent: false);

    /// <inheritdoc />
    public Task OpenWebsiteAsync() => Launcher.LaunchUriAsync(new Uri(WebsiteUrl));

    /// <inheritdoc />
    public void ShowAbout()
    {
        var dialog = new MessageBoxWindow(new MessageBoxViewModel(GetAboutMessage(), Strings.AboutCatomania));
        _ = dialog.ShowDialog(this);
    }

    /// <summary>
    /// Build the "About" message: the application name, platform and version.
    /// </summary>
    /// <returns>About message text.</returns>
    public static string GetAboutMessage()
        => string.Join(
            Environment.NewLine,
            "Catomania",
            Strings.Format(Strings.Version, AppUpdateService.GetAssemblyVersion()),
            Strings.Format(Strings.Platform, RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture));

    /// <inheritdoc />
    public void Quit()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
        else
        {
            Close();
        }
    }

    /// <summary>
    /// Gets the scaling between the window logical size and the screen coordinates the window is positioned in.
    /// It is the desktop scaling rather than the render scaling: on macOS windows are positioned in points,
    /// so it is 1 even on Retina displays, while on Windows and X11 it equals the render scaling.
    /// </summary>
    public double Scaling => DesktopScaling > 0 ? DesktopScaling : 1;

    /// <inheritdoc />
    double IAnimalHost.Scaling => Scaling;

    /// <inheritdoc />
    bool IAnimalHost.IsDragging => _isDragging;

    /// <inheritdoc />
    ScreenPoint IAnimalHost.SpriteSize
    {
        get
        {
            var size = GetSpriteLogicalSize();
            return new ScreenPoint(size.Width * Scaling, size.Height * Scaling);
        }
    }

    /// <inheritdoc />
    ScreenPoint IAnimalHost.GetCenter() => GetCenter();

    /// <inheritdoc />
    void IAnimalHost.SetCenter(ScreenPoint center) => SetCenter(center);

    /// <inheritdoc />
    IReadOnlyList<SimulationRect> IAnimalHost.GetWorkAreas()
    {
        var workAreas = new List<SimulationRect>();
        var screens = Screens?.All;
        if (screens == null)
        {
            return workAreas;
        }

        foreach (var screen in screens)
        {
            var workingArea = screen.WorkingArea;
            workAreas.Add(new SimulationRect(workingArea.X, workingArea.Y, workingArea.Width, workingArea.Height));
        }

        return workAreas;
    }

    /// <inheritdoc />
    void IAnimalHost.ApplyRenderState(AnimalRenderState state)
    {
        if (state.Trick != _trick)
        {
            if (state.Trick == AnimalTrick.Speak)
            {
                Say();
            }
            else if (state.Trick == AnimalTrick.Emote)
            {
                ShowSpeechBubble(Emotes[Random.Shared.Next(Emotes.Length)]);
            }

            _trickSpeech = null;
        }

        var speech = _animalView.Animal.GetTrickSpeech(state);
        if (speech != null && speech != _trickSpeech)
        {
            _trickSpeech = speech;
            ShowSpeechBubble(speech);
        }

        _trick = state.Trick;
        _animalView.Update(state);
    }

    /// <inheritdoc />
    void IAnimalHost.RequestAnimationFrame(Action<TimeSpan> action) => RequestAnimationFrame(action);

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        ReportCursorPosition(e);
        if (e.ClickCount == 2)
        {
            _settings.Paused = !_settings.Paused;
            CommitSettings();
            return;
        }

        Say();
        _dragCursorProviderName = null;
        if (TryGetGlobalCursorPosition(out var globalPosition))
        {
            _dragCursorProviderName = _cursorPositionProvider.ActiveProviderName;
            _dragPointerPosition = globalPosition;
        }
        else
        {
            _dragPointerPosition = this.PointToScreen(e.GetPosition(this));
        }

        _isDragging = true;
        _dragWindowPosition = Position;
        e.Pointer.Capture(this);
    }

    /// <inheritdoc />
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        ReportCursorPosition(e);
        if (!_isDragging)
        {
            return;
        }

        MoveDraggedWindow(e);
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_isDragging)
        {
            return;
        }

        MoveDraggedWindow(e);
        e.Pointer.Capture(null);
        EndDrag();
    }

    /// <inheritdoc />
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);

        // The capture can be taken away without a release, for example by a window switch,
        // the animal would stay dragged forever otherwise.
        EndDrag();
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Delta.Y == 0)
        {
            return;
        }

        var sizes = Enum.GetValues<AnimalSize>();
        var index = Array.IndexOf(sizes, _settings.Size);
        var size = sizes[Math.Clamp(index + (e.Delta.Y > 0 ? 1 : -1), 0, sizes.Length - 1)];
        if (size == _settings.Size)
        {
            return;
        }

        _settings.Size = size;
        CommitSettings();
    }

    private void MoveDraggedWindow(PointerEventArgs e)
    {
        PixelPoint pointerPosition;
        if (_dragCursorProviderName == null)
        {
            pointerPosition = this.PointToScreen(e.GetPosition(this));
        }
        else if (!TryGetGlobalCursorPosition(out pointerPosition)
                 || _cursorPositionProvider.ActiveProviderName != _dragCursorProviderName)
        {
            // Positions from different providers can be slightly off from each other, skip the event
            // instead of making the window jump.
            return;
        }

        Position = new PixelPoint(
            _dragWindowPosition.X + (pointerPosition.X - _dragPointerPosition.X),
            _dragWindowPosition.Y + (pointerPosition.Y - _dragPointerPosition.Y));
    }

    /// <summary>
    /// Get the cursor position from the platform API. The drag relies on it rather than on <c>PointToScreen</c>,
    /// because the latter adds the window position Avalonia knows, which lags behind while the window is being moved
    /// (on X11 it is updated only by the <c>ConfigureNotify</c> that follows the move). The dragged window would
    /// fall behind the cursor and lose it then.
    /// </summary>
    private bool TryGetGlobalCursorPosition(out PixelPoint position)
    {
        if (_cursorPositionProvider.TryGetPosition(out var screenPosition)
            && _cursorPositionProvider.ActiveProviderName != _fallbackCursorPositionProvider.Name)
        {
            position = new PixelPoint((int)Math.Round(screenPosition.X), (int)Math.Round(screenPosition.Y));
            return true;
        }

        position = default;
        return false;
    }

    private void EndDrag()
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        _simulator.Teleport(GetCenter());
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _chaseService.Recenter();
        SetCenter(_simulator.Position);
        _chaseService.Start();
        _updateCheckTimer.Start();
        _christmasSeasonTimer.Start();
    }

    private void OnClosed(object? sender, EventArgs e) => DisposeResources();

    private void DisposeResources()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _updateCheckTimer.Stop();
        _speechBubbleTimer.Stop();
        _christmasSeasonTimer.Stop();
        _speechBubble.IsOpen = false;
        _chaseService.Dispose();
        _cursorPositionProvider.Dispose();
    }

    private void OnPauseClick(object? sender, RoutedEventArgs e) => TogglePause();

#if DEBUG
    // Debug only: plays a trick at once instead of waiting minutes for a random one.
    private void AddTricksMenu()
    {
        var tricksMenuItem = new MenuItem { Header = Strings.Tricks };

        // Rebuilt on every opening, the animal and so its tricks can be switched at runtime.
        // Tricks are played only while chasing is paused.
        _contextMenu.Opening += (_, _) =>
        {
            tricksMenuItem.Items.Clear();
            foreach (var trick in _simulator.Options.Tricks)
            {
                var trickMenuItem = new MenuItem { Header = GetTrickName(trick) };
                trickMenuItem.Click += (_, _) => _chaseService.StartTrick(trick);
                tricksMenuItem.Items.Add(trickMenuItem);
            }

            tricksMenuItem.IsEnabled = _settings.Paused;
        };

        // Placed after the settings submenus, before the separator of the Recenter command.
        var commandsSeparator = _contextMenu.Items.OfType<Separator>().ElementAt(1);
        _contextMenu.Items.Insert(_contextMenu.Items.IndexOf(commandsSeparator), tricksMenuItem);
    }

    private static string GetTrickName(AnimalTrick trick) => trick switch
    {
        AnimalTrick.Walk => Strings.Walk,
        AnimalTrick.LookAround => Strings.LookAround,
        AnimalTrick.Hop => Strings.Hop,
        AnimalTrick.Speak => Strings.Speak,
        AnimalTrick.Emote => Strings.Emote,
        AnimalTrick.Wiggle => Strings.Wiggle,
        AnimalTrick.Shake => Strings.Shake,
        AnimalTrick.BunnyHops => Strings.BunnyHops,
        AnimalTrick.Spin => Strings.Spin,
        AnimalTrick.Zoomies => Strings.Zoomies,
        AnimalTrick.CapybaraSong => Strings.CapybaraSong,
        AnimalTrick.Happy => Strings.Happy,
        AnimalTrick.MuchiHunt or AnimalTrick.CatHunt => Strings.Hunt,
        AnimalTrick.CatLick => Strings.CatLick,
        AnimalTrick.ParrotPerch => Strings.ParrotPerch,
        _ => trick.ToString(),
    };
#endif

    private void OnAnimalClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: AnimalKind kind })
        {
            SetAnimal(kind);
        }
    }

    private void OnSpeedClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: AnimalSpeed speed })
        {
            SetSpeed(speed);
        }
    }

    private void OnColorSchemeClick(object? sender, RoutedEventArgs e)
    {
        switch ((sender as MenuItem)?.Tag)
        {
            case CatColorScheme colorScheme:
                SetFur(colorScheme);
                break;
            case DogCoat coat:
                SetDogCoat(coat);
                break;
            case SnakeSkin skin:
                SetSnakeSkin(skin);
                break;
            case MuchiFur fur:
                SetMuchiFur(fur);
                break;
            case ParrotPlumage plumage:
                SetParrotPlumage(plumage);
                break;
            case NoluFur fur:
                SetNoluFur(fur);
                break;
        }
    }

    private void OnSizeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: AnimalSize size })
        {
            SetSize(size);
        }
    }

    private void OnTopmostClick(object? sender, RoutedEventArgs e) => ToggleAlwaysOnTop();

    private void OnCrossScreenBordersClick(object? sender, RoutedEventArgs e) => ToggleCrossScreenBorders();

    private void OnChristmasHatClick(object? sender, RoutedEventArgs e) => ToggleChristmasHat();

    private async void OnLaunchAtStartupClick(object? sender, RoutedEventArgs e) => await ToggleLaunchAtStartupAsync();

    private void OnRecenterClick(object? sender, RoutedEventArgs e) => Recenter();

    private async void OnCheckUpdatesClick(object? sender, RoutedEventArgs e) => await CheckForUpdatesAsync();

    private async void OnWebsiteClick(object? sender, RoutedEventArgs e) => await OpenWebsiteAsync();

    private void OnAboutClick(object? sender, RoutedEventArgs e) => ShowAbout();

    private async void OnUpdateCheckTimerTick(object? sender, EventArgs e)
    {
        _updateCheckTimer.Interval = UpdateCheckInterval;
        await CheckForUpdatesAsync(silent: true);
    }

    private void ShowSpeechBubble(string text)
    {
        _speechText.Text = text;
        _speechBubble.Topmost = Topmost;
        _speechBubble.IsOpen = true;
        _speechBubbleTimer.Stop();
        _speechBubbleTimer.Start();
    }

    private void OnSpeechBubbleTimerTick(object? sender, EventArgs e)
    {
        _speechBubbleTimer.Stop();
        _speechBubble.IsOpen = false;
    }

    /// <summary>
    /// Check the release feed and apply a newer version, restarting the application.
    /// </summary>
    /// <param name="silent">
    /// Whether the check runs in the background: it is skipped for the builds that cannot update
    /// themselves, and no report is shown, failures are only logged.
    /// </param>
    private async Task CheckForUpdatesAsync(bool silent)
    {
        // A second call should not start a parallel update.
        if (_isCheckingUpdates)
        {
            return;
        }

        _isCheckingUpdates = true;
        try
        {
            var updateService = new AppUpdateService();
            if (silent && !updateService.IsInstalled)
            {
                return;
            }

            var report = await updateService.CheckAndUpdateAsync(restartAfterUpdate: true);
            if (silent)
            {
                if (report.Kind == UpdateReportKind.Error)
                {
                    Console.Error.WriteLine($"Catomania: {report.Message}");
                }
            }
            else if (report.Kind != UpdateReportKind.Updating)
            {
                ShowUpdateReport(report.Message);
            }
        }
        catch (Exception exception)
        {
            if (silent)
            {
                Console.Error.WriteLine($"Catomania: failed to check updates: {exception.Message}");
            }
            else
            {
                ShowUpdateReport(Strings.Format(Strings.FailedToCheckUpdates, exception.Message));
            }
        }
        finally
        {
            _isCheckingUpdates = false;
        }
    }

    private void ShowUpdateReport(string message)
    {
        var dialog = new MessageBoxWindow(new MessageBoxViewModel(message, Strings.CatomaniaUpdates));
        _ = dialog.ShowDialog(this);
    }

    private void OnQuitClick(object? sender, RoutedEventArgs e) => Quit();

    private void ApplySettings()
    {
        var size = _settings.Size.ToLogicalSize();
        Width = size;
        Height = size;
        Topmost = _settings.AlwaysOnTop;
        _animalView.Animal = Animal.Create(_settings);
        UpdateChristmasHat();

        // Animals take strides of different length, the gait would slide after a switch otherwise.
        // They also have their own tricks, like the capybara song.
        var options = _animalView.Animal.CreateSimulatorOptions();
        _simulator.Options.WalkStrideLength = options.WalkStrideLength;
        _simulator.Options.RunStrideLength = options.RunStrideLength;
        _simulator.Options.Tricks = options.Tricks;
        _simulator.Options.TrickDurations = options.TrickDurations;
        _simulator.Options.Pounce = options.Pounce;
        _chaseService.ApplySettings();
    }

    // The hat is worn when it is enabled and today is in the season, checked again every minute.
    private void UpdateChristmasHat()
    {
        var animal = _animalView.Animal;
        var wearsHat = _settings.ChristmasHat && IsChristmasSeason();
        if (animal.WearsChristmasHat != wearsHat)
        {
            animal.WearsChristmasHat = wearsHat;
            _animalView.InvalidateVisual();
        }
    }

#if DEBUG
    // Debug only: the "Christmas hat" option works all year, so the hat can be checked without waiting for December.
    private bool IsChristmasSeason() => true;
#else
    private bool IsChristmasSeason() => ChristmasSeason.IsNow(_timeProvider);
#endif

    private void CommitSettings()
    {
        ApplySettings();
        SyncMenu();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SyncMenu()
    {
        _pauseMenuItem.IsChecked = _settings.Paused;
        _topmostMenuItem.IsChecked = _settings.AlwaysOnTop;
        _crossScreenBordersMenuItem.IsChecked = _settings.CrossScreenBorders;
        _christmasHatMenuItem.IsChecked = _settings.ChristmasHat;
        _furMenuItem.IsEnabled = _settings.Animal.HasFurColors();
        _furMenuItem.Header = _settings.Animal.GetFurMenuHeader();
        if (_systemAutostart != null)
        {
            _launchAtStartupMenuItem.IsChecked = _systemAutostart.IsLaunchAtStartupEnabledAsync().GetAwaiter().GetResult();
        }

        foreach (var item in GetMenuItems())
        {
            if (item.Tag is CatColorScheme or DogCoat or SnakeSkin or MuchiFur or ParrotPlumage or NoluFur)
            {
                item.IsVisible = _settings.Animal.HasFurOption(item.Tag);
            }

            item.IsChecked = item.Tag switch
            {
                AnimalKind kind => kind == _settings.Animal,
                AnimalSpeed speed => speed == _settings.Speed,
                CatColorScheme colorScheme => colorScheme == _settings.ColorScheme,
                DogCoat coat => coat == _settings.DogCoat,
                SnakeSkin skin => skin == _settings.SnakeSkin,
                MuchiFur fur => fur == _settings.MuchiFur,
                ParrotPlumage plumage => plumage == _settings.ParrotPlumage,
                NoluFur fur => fur == _settings.NoluFur,
                AnimalSize size => size == _settings.Size,
                _ => item.IsChecked,
            };
        }
    }

    private IEnumerable<MenuItem> GetMenuItems()
    {
        foreach (var item in _contextMenu.Items.OfType<MenuItem>())
        {
            yield return item;
            foreach (var child in item.Items.OfType<MenuItem>())
            {
                yield return child;
            }
        }
    }

    private SimulationRect GetScreenBounds()
    {
        // Called by the cursor providers from the UI thread, as part of the chase loop tick.
        var bounds = SimulationRect.Empty;
        foreach (var screen in Screens?.All ?? [])
        {
            var screenBounds = screen.Bounds;
            bounds = SimulationRect.Union(
                bounds,
                new SimulationRect(screenBounds.X, screenBounds.Y, screenBounds.Width, screenBounds.Height));
        }

        return bounds;
    }

    private Size GetSpriteLogicalSize()
    {
        var size = ClientSize;
        if (size.Width > 0 && size.Height > 0)
        {
            return size;
        }

        return new Size(
            double.IsNaN(Width) ? _settings.Size.ToLogicalSize() : Width,
            double.IsNaN(Height) ? _settings.Size.ToLogicalSize() : Height);
    }

    private ScreenPoint GetCenter()
    {
        var size = ((IAnimalHost)this).SpriteSize;
        return new ScreenPoint(Position.X + (size.X / 2), Position.Y + (size.Y / 2));
    }

    private void SetCenter(ScreenPoint center)
    {
        var size = ((IAnimalHost)this).SpriteSize;
        var position = new PixelPoint(
            (int)Math.Round(center.X - (size.X / 2)),
            (int)Math.Round(center.Y - (size.Y / 2)));

        // Moving a window goes through the window manager or the compositor, the animal stands still most of the time.
        if (position != Position)
        {
            Position = position;
        }
    }

    private void ReportCursorPosition(PointerEventArgs e)
    {
        var screenPosition = this.PointToScreen(e.GetPosition(this));
        _fallbackCursorPositionProvider.Report(new ScreenPoint(screenPosition.X, screenPosition.Y));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeResources();
        GC.SuppressFinalize(this);
    }
}
