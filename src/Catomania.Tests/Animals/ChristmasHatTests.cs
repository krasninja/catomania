using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Catomania.Animals;
using Catomania.Controls;
using Catomania.Models;
using Xunit;

namespace Catomania.Tests.Animals;

/// <summary>
/// Tests for the Christmas hat every animal puts on with <see cref="Animal.WearsChristmasHat" />.
/// </summary>
public sealed class ChristmasHatTests
{
    // The hat red is close to the plumage of the scarlet parrot, so the hat is found by the red pixels it adds.
    private const int MinHatPixels = 20;

    private const int ColorTolerance = 10;

    private static readonly HeadlessUnitTestSession _session = TestHeadlessSession.Instance;

    [Fact]
    public Task Render_EveryAnimalAndStateWearingTheHat_DrawsTheHat()
        => _session.Dispatch(() =>
        {
            foreach (var kind in Enum.GetValues<AnimalKind>())
            {
                var (view, window) = AnimalPixels.CreateWindow(Animal.Create(new AppSettings { Animal = kind }));
                try
                {
                    foreach (var state in GetStates())
                    {
                        var hatPixels = CountHatPixels(view, window, state, wearsHat: true)
                            - CountHatPixels(view, window, state, wearsHat: false);
                        Assert.True(
                            hatPixels > MinHatPixels,
                            $"{kind} {state.State} {state.Trick} at {state.TrickProgress} sleep {state.SleepAnimation} draws too few hat pixels: {hatPixels}");
                    }
                }
                finally
                {
                    window.Close();
                }
            }
        }, CancellationToken.None);

    [Fact]
    public Task Render_NotWearingTheHat_DrawsNoHat()
        => _session.Dispatch(() =>
        {
            var (view, window) = AnimalPixels.CreateWindow(new Cat());
            try
            {
                var state = new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, false);
                Assert.Equal(0, CountHatPixels(view, window, state, wearsHat: false));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    [Theory]
    [InlineData(AnimalTrick.Hop, 0.5)]
    [InlineData(AnimalTrick.Spin, 0.5)]
    [InlineData(AnimalTrick.Happy, 0.125)]
    public Task Render_HatAtTheTopOfTheJump_StaysInTheWindow(AnimalTrick trick, double progress)
        => _session.Dispatch(() =>
        {
            foreach (var kind in Enum.GetValues<AnimalKind>())
            {
                var (view, window) = AnimalPixels.CreateWindow(Animal.Create(new AppSettings { Animal = kind }));
                try
                {
                    // The ears of some animals come close to the top at the peak, only the hat must stay below it.
                    var state = new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, false, trick, progress);
                    var withoutHat = GetTopRow(Capture(view, window, state, wearsHat: false));
                    var withHat = GetTopRow(Capture(view, window, state, wearsHat: true));
                    var cut = withHat.Where((pixel, x) => !AnimalPixels.IsSameColor(pixel, withoutHat[x], ColorTolerance)).Count();
                    Assert.True(cut == 0, $"The hat of the {kind} is cut at the top of the window: {cut} pixels in the top row");
                }
                finally
                {
                    window.Close();
                }
            }
        }, CancellationToken.None);

    private static Color[] GetTopRow(Color[] pixels) => pixels.Take((int)AnimalPixels.WindowSize).ToArray();

    private static IEnumerable<AnimalRenderState> GetStates()
    {
        foreach (var state in Enum.GetValues<AnimalAnimationState>())
        {
            yield return new AnimalRenderState(state, true, 1.1, false);
        }

        // Muchi has a second sleeping animation, the others fall back to the first one.
        yield return new AnimalRenderState(AnimalAnimationState.Sleep, true, 1.1, false, SleepAnimation: 1);
        // Avoids the middle of the turns of the spin, the animal is seen edge-on and the hat is too thin then.
        foreach (var trick in Enum.GetValues<AnimalTrick>())
        {
            foreach (var progress in new[] { 0.5, 0.9 })
            {
                yield return new AnimalRenderState(AnimalAnimationState.Idle, true, 1.1, false, trick, progress);
            }
        }
    }

    private static int CountHatPixels(AnimalView view, Window window, AnimalRenderState state, bool wearsHat)
        => AnimalPixels.CountColor(Capture(view, window, state, wearsHat), ChristmasHat.RedColor, ColorTolerance);

    private static Color[] Capture(AnimalView view, Window window, AnimalRenderState state, bool wearsHat)
    {
        view.Animal.WearsChristmasHat = wearsHat;
        view.Update(state);
        view.InvalidateVisual();
        return AnimalPixels.Capture(window);
    }
}
