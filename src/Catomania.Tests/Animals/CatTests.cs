using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Catomania.Animals;
using Catomania.Controls;
using Catomania.Models;
using Catomania.Simulation;
using Xunit;

namespace Catomania.Tests.Animals;

/// <summary>
/// Tests for <see cref="Cat" /> drawn by <see cref="AnimalView" />. The cat is rendered by the headless platform
/// and the pixels are checked.
/// </summary>
public sealed class CatTests
{
    private static readonly HeadlessUnitTestSession _session = TestHeadlessSession.Instance;

    [Fact]
    public Task Render_EveryAnimationState_DrawsFur()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                foreach (var state in Enum.GetValues<AnimalAnimationState>())
                {
                    catView.Update(new AnimalRenderState(state, true, 1.1, false));
                    var pixels = AnimalPixels.Capture(window);
                    var furPixels = AnimalPixels.CountColor(pixels, catView.Animal.BodyColor, 12);
                    Assert.True(furPixels > 40, $"{state} draws too few fur pixels: {furPixels}");
                }
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_FacingLeft_MirrorsTheCat()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                var eyeColor = catView.Animal.EyeColor;

                catView.Update(new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, false));
                var facingRight = AnimalPixels.GetColorCentroidX(AnimalPixels.Capture(window), eyeColor, 40);

                catView.Update(new AnimalRenderState(AnimalAnimationState.Idle, false, 1.1, false));
                var facingLeft = AnimalPixels.GetColorCentroidX(AnimalPixels.Capture(window), eyeColor, 40);

                Assert.True(facingRight > AnimalPixels.WindowSize / 2, $"eyes should be in the right half, got {facingRight}");
                Assert.True(facingLeft < AnimalPixels.WindowSize / 2, $"eyes should be in the left half, got {facingLeft}");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_BlackScheme_DrawsBlackFur()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                catView.Animal = new Cat(CatColorScheme.Black);
                catView.Update(new AnimalRenderState(AnimalAnimationState.Walk, true, 2.2, false));
                var pixels = AnimalPixels.Capture(window);

                Assert.True(AnimalPixels.CountColor(pixels, CatPalette.FromScheme(CatColorScheme.Black).FurColor, 12) > 40);
                Assert.Equal(0, AnimalPixels.CountColor(pixels, CatPalette.FromScheme(CatColorScheme.Ginger).FurColor, 12));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_Blinking_HidesTheEyes()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                var eyeColor = catView.Animal.EyeColor;

                catView.Update(new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, false));
                var eyesOpen = AnimalPixels.CountColor(AnimalPixels.Capture(window), eyeColor, 40);

                catView.Update(new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, true));
                var eyesClosed = AnimalPixels.CountColor(AnimalPixels.Capture(window), eyeColor, 40);

                Assert.True(eyesOpen > 0, "the eyes should be visible");
                Assert.Equal(0, eyesClosed);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Create_DefaultSettings_CreatesGingerCat()
        => _session.Dispatch(() =>
        {
            var animal = Animal.Create(new AppSettings());

            var cat = Assert.IsType<Cat>(animal);
            Assert.Equal(AnimalKind.Cat, cat.Kind);
            Assert.Equal(CatColorScheme.Ginger, cat.ColorScheme);
        }, CancellationToken.None);

    [Fact]
    public Task Create_ColorSchemeInSettings_UsesTheScheme()
        => _session.Dispatch(() =>
        {
            var animal = Animal.Create(new AppSettings { ColorScheme = CatColorScheme.Cream });

            Assert.Equal(CatPalette.FromScheme(CatColorScheme.Cream).FurColor, animal.BodyColor);
        }, CancellationToken.None);

    [Fact]
    public Task FromScheme_EveryScheme_ReturnsAPalette()
        => _session.Dispatch(() =>
        {
            foreach (var scheme in Enum.GetValues<CatColorScheme>())
            {
                var palette = CatPalette.FromScheme(scheme);
                Assert.NotEqual(default, palette.FurColor);
                Assert.Same(palette, CatPalette.FromScheme(scheme));
            }
        }, CancellationToken.None);

    [Fact]
    public void CreateSimulatorOptions_Tricks_ShouldIncludeTheLickAndTheHuntAfterTheCommonTricks()
    {
        // Arrange & act.
        var options = new Cat().CreateSimulatorOptions();

        // Assert.
        Assert.Equal([.. new AnimalSimulatorOptions().Tricks, AnimalTrick.CatLick, AnimalTrick.CatHunt], options.Tricks);
        Assert.True(options.TrickDurations[AnimalTrick.CatHunt] > 0);
    }

    [Fact]
    public void CreateSimulatorOptions_Pounce_ShouldHuntOneChaseInFourAndLeapDuringTheHunt()
    {
        // Arrange & act.
        var pounce = new Cat().CreateSimulatorOptions().Pounce;

        // Assert.
        Assert.NotNull(pounce);
        Assert.Equal(AnimalTrick.CatHunt, pounce.Trick);
        Assert.Equal(0.25, pounce.Chance);
        Assert.InRange(pounce.TakeoffProgress, 0.01, pounce.LandingProgress - 0.01);
        Assert.InRange(pounce.LandingProgress, 0, 1);
    }

    [Fact]
    public Task Render_HuntTrick_CrouchesLowThenPouncesUp()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                var fur = catView.Animal.BodyColor;
                var standingTop = GetTopRow(Render(catView, window, AnimalTrick.None, 0), fur);
                var stalkingTop = GetTopRow(Render(catView, window, AnimalTrick.CatHunt, 0.3), fur);
                var pouncingTop = GetTopRow(Render(catView, window, AnimalTrick.CatHunt, 0.75), fur);

                Assert.True(stalkingTop > standingTop + 10, $"the cat should crouch low: {stalkingTop} vs {standingTop}");
                Assert.True(pouncingTop < stalkingTop - 10, $"the cat should be in the air: {pouncingTop} vs {stalkingTop}");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_HuntTrick_DoesNotBlinkUntilThePreyIsCaught()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                var eyeColor = catView.Animal.EyeColor;
                var stalkingEyes = AnimalPixels.CountColor(
                    Render(catView, window, AnimalTrick.CatHunt, 0.3, isBlinking: true), eyeColor, 40);
                var caughtEyes = AnimalPixels.CountColor(
                    Render(catView, window, AnimalTrick.CatHunt, 0.88, isBlinking: true), eyeColor, 40);

                Assert.True(stalkingEyes > 0, "the stalking cat should keep the eyes open");
                Assert.Equal(0, caughtEyes);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_HuntTrick_SmilesWithTheCaughtPrey()
        => _session.Dispatch(() =>
        {
            var (catView, window) = CreateCatWindow();
            try
            {
                var tongue = Color.FromUInt32(0xFFE5737E);
                var stalkingTongue = AnimalPixels.CountColor(Render(catView, window, AnimalTrick.CatHunt, 0.3), tongue, 10);
                var caughtTongue = AnimalPixels.CountColor(Render(catView, window, AnimalTrick.CatHunt, 0.88), tongue, 10);

                Assert.Equal(0, stalkingTongue);
                Assert.True(caughtTongue > 0, "the cat should open the mouth happily with the prey caught");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    private static (AnimalView CatView, Window Window) CreateCatWindow() => AnimalPixels.CreateWindow(new Cat());

    private static Color[] Render(
        AnimalView view,
        Window window,
        AnimalTrick trick,
        double progress,
        bool isBlinking = false)
    {
        view.Update(new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, isBlinking, trick, progress));
        return AnimalPixels.Capture(window);
    }

    // The highest row with the fur color, the top of the ears.
    private static int GetTopRow(Color[] pixels, Color color)
    {
        var size = (int)AnimalPixels.WindowSize;
        for (var i = 0; i < pixels.Length; i++)
        {
            if (AnimalPixels.IsSameColor(pixels[i], color, 12))
            {
                return i / size;
            }
        }

        return size;
    }
}
