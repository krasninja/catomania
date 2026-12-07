using Catomania.Abstractions;
using Catomania.Models;
using Catomania.Services;
using Catomania.Simulation;
using Xunit;

namespace Catomania.Tests.Services;

/// <summary>
/// Tests for <see cref="AnimalChaseService" />.
/// </summary>
public class AnimalChaseServiceTests
{
    [Fact]
    public void Tick_CursorIsFarAway_ShouldMoveTheWindowTowardsTheCursor()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));

        // Act.
        for (var i = 0; i < 30; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert.
        Assert.True(host.Center.X > 500, $"the window should follow the cursor, got {host.Center.X}");
        Assert.True(host.SetCenterCalls > 0);
    }

    [Fact]
    public void Tick_CursorOnAnotherScreen_ShouldNotCrossTheScreenBorder()
    {
        // Arrange: two screens side by side, the animal on the left one, the cursor on the right one.
        var host = new FakeAnimalHost
        {
            WorkAreas = [new SimulationRect(0, 0, 1000, 1000), new SimulationRect(1000, 0, 1000, 1000)],
        };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1800, 500)));

        // Act.
        for (var i = 0; i < 300; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert: the animal ran to the border of its screen but stayed on it, whole sprite inside.
        Assert.True(host.Center.X > 500, $"the animal should run towards the border, got {host.Center.X}");
        Assert.True(host.Center.X <= 950, $"the animal should not cross the screen border, got {host.Center.X}");
        Assert.Equal(950, service.Bounds.Right);
    }

    [Fact]
    public void Tick_CursorOnAnotherScreenCrossScreenBordersEnabled_ShouldCrossTheScreenBorder()
    {
        // Arrange: two screens side by side, the animal on the left one, the cursor on the right one.
        var host = new FakeAnimalHost
        {
            WorkAreas = [new SimulationRect(0, 0, 1000, 1000), new SimulationRect(1000, 0, 1000, 1000)],
        };
        var settings = new AppSettings { CrossScreenBorders = true };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1800, 500)), settings);

        // Act.
        for (var i = 0; i < 300; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert: the animal crossed the border and caught up with the cursor on the other screen.
        Assert.True(host.Center.X > 1000, $"the animal should cross the screen border, got {host.Center.X}");
        Assert.Equal(1950, service.Bounds.Right);
    }

    [Fact]
    public void Tick_WhenDragging_ShouldFollowTheWindow()
    {
        // Arrange.
        var host = new FakeAnimalHost { IsDragging = true };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));

        // Act.
        host.Center = new ScreenPoint(900, 700);
        service.Tick(1.0 / 60);

        // Assert.
        Assert.Equal(0, host.SetCenterCalls);
        Assert.Equal(new ScreenPoint(900, 700), service.Simulator.Position);
        Assert.Equal(AnimalAnimationState.Dragged, host.LastRenderState.State);
    }

    [Fact]
    public void Tick_ShouldApplyTheRenderState()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));

        // Act.
        service.Tick(0.5);

        // Assert.
        Assert.Equal(AnimalAnimationState.Run, host.LastRenderState.State);
        Assert.True(host.LastRenderState.FacingRight);
    }

    [Fact]
    public void Tick_CursorPositionIsNotAvailable_ShouldKeepTheWindowInPlace()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var provider = new StubCursorPositionProvider(new ScreenPoint(1500, 500)) { Available = false };
        var service = CreateService(host, provider);

        // Act.
        for (var i = 0; i < 30; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert.
        Assert.Equal(new ScreenPoint(500, 500), host.Center);
        Assert.Equal(AnimalAnimationState.Idle, host.LastRenderState.State);
    }

    [Fact]
    public void StartTrick_Paused_ShouldPlayTheTrickOnTheNextTick()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var settings = new AppSettings { Paused = true };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)), settings);

        // Act.
        service.StartTrick(AnimalTrick.Hop);
        service.Tick(1.0 / 60);

        // Assert.
        Assert.Equal(AnimalTrick.Hop, host.LastRenderState.Trick);
    }

    [Fact]
    public void Tick_Paused_ShouldNotMoveTheWindow()
    {
        // Arrange.
        var settings = new AppSettings { Paused = true };
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)), settings);

        // Act.
        for (var i = 0; i < 30; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert.
        Assert.Equal(new ScreenPoint(500, 500), host.Center);
    }

    [Fact]
    public void Recenter_ShouldPutTheCatNextToTheCursor()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(800, 400)));

        // Act.
        service.Recenter();
        service.Tick(1.0 / 60);

        // Assert.
        Assert.True(host.Center.Y > 400, "the animal should spawn below the cursor");
        Assert.InRange(host.Center.X, 799, 801);
    }

    [Fact]
    public void Tick_CursorOnTheSecondScreen_ShouldUseItsWorkAreaAsBounds()
    {
        // Arrange.
        var host = new FakeAnimalHost
        {
            WorkAreas =
            [
                new SimulationRect(0, 0, 1000, 1000),
                new SimulationRect(1000, 0, 1000, 1000),
            ],
            Center = new ScreenPoint(1500, 500),
        };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1600, 500)));

        // Act.
        service.Tick(1.0 / 60);

        // Assert. The second screen work area deflated by half of the sprite size.
        Assert.Equal(new SimulationRect(1050, 50, 900, 900), service.Bounds);
        Assert.True(host.Center.X >= 1500);
    }

    [Fact]
    public void Tick_CursorMovesToAnotherScreen_ShouldStayOnItsScreen()
    {
        // Arrange.
        var host = new FakeAnimalHost
        {
            WorkAreas =
            [
                new SimulationRect(0, 0, 1000, 1000),
                new SimulationRect(1000, 0, 1000, 1000),
            ],
            Center = new ScreenPoint(200, 500),
        };
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1800, 500)));

        // Act.
        service.Tick(1.0 / 60);

        // Assert. The first screen work area deflated by half of the sprite size.
        Assert.Equal(new SimulationRect(50, 50, 900, 900), service.Bounds);
        Assert.InRange(host.Center.X, 200, 220);

        // Act. The animal reaches the screen edge and stops there.
        for (var i = 0; i < 600; i++)
        {
            service.Tick(1.0 / 60);
        }

        // Assert.
        Assert.InRange(host.Center.X, 200, 950);
    }

    [Fact]
    public void Recenter_BeforeStart_ShouldKeepTheCatInsideTheWorkArea()
    {
        // Arrange. The cursor is at the bottom of the screen, the animal spawns below it.
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(800, 990)));

        // Act.
        service.Recenter();

        // Assert.
        Assert.Equal(950, service.Simulator.Position.Y, 6);
    }

    [Fact]
    public Task Start_ShouldTickOnEveryAnimationFrame()
        => TestHeadlessSession.Instance.Dispatch(() =>
        {
            // Arrange.
            var host = new FakeAnimalHost();
            using var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));

            // Act.
            service.Start();
            host.RenderFrame(FromHz(60, 1));
            host.RenderFrame(FromHz(60, 2));
            host.RenderFrame(FromHz(60, 3));

            // Assert.
            Assert.Equal(3, host.RenderStateCalls);
            Assert.NotNull(host.PendingFrame);
        }, CancellationToken.None);

    [Fact]
    public Task Start_FastDisplay_ShouldSkipFramesTooCloseToTheLastTick()
        => TestHeadlessSession.Instance.Dispatch(() =>
        {
            // Arrange.
            var host = new FakeAnimalHost();
            using var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));
            service.Start();

            // Act. A 144 Hz display.
            for (var frame = 1; frame <= 6; frame++)
            {
                host.RenderFrame(FromHz(144, frame));
            }

            // Assert. Every second frame is a tick, 72 per second.
            Assert.Equal(3, host.RenderStateCalls);
            Assert.NotNull(host.PendingFrame);
        }, CancellationToken.None);

    [Fact]
    public Task Tick_AnimalFallsAsleep_ShouldStopRequestingAnimationFrames()
        => TestHeadlessSession.Instance.Dispatch(() =>
        {
            // Arrange. The cursor stays still next to the animal.
            var host = new FakeAnimalHost();
            var provider = new StubCursorPositionProvider(host.Center);
            var settings = new AppSettings { SleepAfterSeconds = 1 };
            using var service = CreateService(host, provider, settings);
            service.Start();

            // Act.
            FallAsleep(service, host);
            host.RenderFrame(FromHz(60, 1));

            // Assert.
            Assert.Equal(AnimalAnimationState.Sleep, host.LastRenderState.State);
            Assert.Null(host.PendingFrame);
        }, CancellationToken.None);

    [Fact]
    public Task Tick_AnimalWakesUp_ShouldRequestAnimationFramesAgain()
        => TestHeadlessSession.Instance.Dispatch(() =>
        {
            // Arrange.
            var host = new FakeAnimalHost();
            var provider = new StubCursorPositionProvider(host.Center);
            var settings = new AppSettings { SleepAfterSeconds = 1 };
            using var service = CreateService(host, provider, settings);
            service.Start();
            FallAsleep(service, host);
            host.RenderFrame(FromHz(60, 1));

            // Act. The cursor moves away, the timer ticks the sleeping animal.
            provider.Position = new ScreenPoint(1500, 500);
            service.Tick(0.1);

            // Assert.
            Assert.NotEqual(AnimalAnimationState.Sleep, host.LastRenderState.State);
            Assert.NotNull(host.PendingFrame);
        }, CancellationToken.None);

    [Fact]
    public Task Stop_ShouldNotTickOnTheRequestedFrame()
        => TestHeadlessSession.Instance.Dispatch(() =>
        {
            // Arrange.
            var host = new FakeAnimalHost();
            using var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));
            service.Start();

            // Act.
            service.Stop();
            host.RenderFrame(FromHz(60, 1));

            // Assert.
            Assert.Equal(0, host.RenderStateCalls);
            Assert.Null(host.PendingFrame);
        }, CancellationToken.None);

    [Fact]
    public void Tick_NotStarted_ShouldNotRequestAnimationFrames()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var service = CreateService(host, new StubCursorPositionProvider(new ScreenPoint(1500, 500)));

        // Act.
        service.Tick(1.0 / 60);

        // Assert.
        Assert.Null(host.PendingFrame);
    }

    [Fact]
    public void Tick_PausedWithTheParrotPerchTrick_ShouldPerchOnAWindowFromTheWindowsList()
    {
        // Arrange.
        var host = new FakeAnimalHost();
        var windowsList = new StubWindowsList(
            [new WindowInfo(new ScreenPoint(700, 300), new ScreenSize(400, 300), "A window")]);
        var options = new AnimalSimulatorOptions
        {
            Tricks = [AnimalTrick.ParrotPerch],
            TrickMinIntervalSeconds = 0.1,
            TrickMaxIntervalSeconds = 0.1,
        };
        var service = CreateService(
            host,
            new StubCursorPositionProvider(new ScreenPoint(510, 500)),
            new AppSettings { Paused = true },
            options,
            windowsList);

        // Act. The feet (0, 42) land on the closest top frame point (700, 300).
        var perch = new ScreenPoint(700, 258);
        var hasPerched = false;
        for (var i = 0; i < 1200 && !hasPerched; i++)
        {
            service.Tick(1.0 / 60);
            hasPerched |= host.LastRenderState.Trick == AnimalTrick.ParrotPerch
                          && host.LastRenderState.State == AnimalAnimationState.Idle
                          && ScreenPoint.Distance(host.Center, perch) < 1;
        }

        // Assert.
        Assert.True(windowsList.Calls > 0, "the windows list should be read");
        Assert.True(hasPerched, $"the parrot should perch on the window, got {host.Center}");
    }

    [Fact]
    public void Tick_PausedWithTheParrotPerchTrick_ShouldNotPerchOnTheOwnWindows()
    {
        // Arrange. The own animal window around the parrot is much closer than the other window.
        var host = new FakeAnimalHost();
        var windowsList = new StubWindowsList(
        [
            new WindowInfo(new ScreenPoint(460, 540), new ScreenSize(100, 100), "Catomania", Environment.ProcessId),
            new WindowInfo(new ScreenPoint(700, 300), new ScreenSize(400, 300), "A window", Environment.ProcessId + 1),
        ]);
        var options = new AnimalSimulatorOptions
        {
            Tricks = [AnimalTrick.ParrotPerch],
            TrickMinIntervalSeconds = 0.1,
            TrickMaxIntervalSeconds = 0.1,
        };
        var service = CreateService(
            host,
            new StubCursorPositionProvider(new ScreenPoint(510, 500)),
            new AppSettings { Paused = true },
            options,
            windowsList);

        // Act. The feet (0, 42) land on the closest top frame point of the other window (700, 300).
        var perch = new ScreenPoint(700, 258);
        var hasPerched = false;
        for (var i = 0; i < 1200 && !hasPerched; i++)
        {
            service.Tick(1.0 / 60);
            hasPerched |= host.LastRenderState.Trick == AnimalTrick.ParrotPerch
                          && host.LastRenderState.State == AnimalAnimationState.Idle
                          && ScreenPoint.Distance(host.Center, perch) < 1;
        }

        // Assert.
        Assert.True(hasPerched, $"the parrot should perch on the other window, got {host.Center}");
    }

    private static TimeSpan FromHz(double hertz, int frame) => TimeSpan.FromSeconds(frame / hertz);

    private static void FallAsleep(AnimalChaseService service, FakeAnimalHost host)
    {
        for (var i = 0; i < 40 && host.LastRenderState.State != AnimalAnimationState.Sleep; i++)
        {
            service.Tick(0.1);
        }

        Assert.Equal(AnimalAnimationState.Sleep, host.LastRenderState.State);
    }

    /// <summary>
    /// Create the service the same way the application does: the animal starts where the window is.
    /// </summary>
    private static AnimalChaseService CreateService(
        FakeAnimalHost host,
        ICursorPositionProvider cursorPositionProvider,
        AppSettings? settings = null,
        AnimalSimulatorOptions? options = null,
        IWindowsList? windowsList = null)
    {
        var service = new AnimalChaseService(
            host,
            cursorPositionProvider,
            new AnimalSimulator(options, new Random(42)),
            settings ?? new AppSettings(),
            windowsList);
        service.Simulator.Teleport(host.GetCenter());
        return service;
    }

    private sealed class FakeAnimalHost : IAnimalHost
    {
        public double Scaling { get; set; } = 1;

        public bool IsDragging { get; set; }

        public ScreenPoint SpriteSize { get; set; } = new(100, 100);

        public ScreenPoint Center { get; set; } = new(500, 500);

        public IReadOnlyList<SimulationRect> WorkAreas { get; set; } = [new SimulationRect(0, 0, 2000, 1000)];

        public AnimalRenderState LastRenderState { get; private set; }

        public int SetCenterCalls { get; private set; }

        public ScreenPoint GetCenter() => Center;

        public void SetCenter(ScreenPoint center)
        {
            Center = center;
            SetCenterCalls++;
        }

        public IReadOnlyList<SimulationRect> GetWorkAreas() => WorkAreas;

        public void ApplyRenderState(AnimalRenderState state)
        {
            LastRenderState = state;
            RenderStateCalls++;
        }

        public int RenderStateCalls { get; private set; }

        public Action<TimeSpan>? PendingFrame { get; private set; }

        public void RequestAnimationFrame(Action<TimeSpan> action)
        {
            Assert.Null(PendingFrame);
            PendingFrame = action;
        }

        /// <summary>
        /// Render a frame: call the action requested for it.
        /// </summary>
        public void RenderFrame(TimeSpan frameTime)
        {
            var action = PendingFrame;
            Assert.NotNull(action);
            PendingFrame = null;
            action(frameTime);
        }
    }

    private sealed class StubCursorPositionProvider : ICursorPositionProvider
    {
        public StubCursorPositionProvider(ScreenPoint position)
        {
            Position = position;
        }

        public ScreenPoint Position { get; set; }

        public bool Available { get; set; } = true;

        public string Name => "Stub";

        public bool IsAvailable => Available;

        public bool TryGetPosition(out ScreenPoint position)
        {
            position = Position;
            return Available;
        }
    }

    private sealed class StubWindowsList : IWindowsList
    {
        private readonly IReadOnlyList<WindowInfo> _windows;

        public StubWindowsList(IReadOnlyList<WindowInfo> windows)
        {
            _windows = windows;
        }

        public int Calls { get; private set; }

        public string Name => "Stub";

        public bool IsAvailable => true;

        public Task<IReadOnlyList<WindowInfo>> GetWindowsAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(_windows);
        }
    }
}
