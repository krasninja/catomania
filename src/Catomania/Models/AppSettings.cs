namespace Catomania.Models;

/// <summary>
/// Application settings, persisted between runs.
/// </summary>
public sealed class AppSettings
{
    /// <summary>
    /// Gets or sets the animal that chases the cursor.
    /// </summary>
    public AnimalKind Animal { get; set; } = AnimalKind.Cat;

    /// <summary>
    /// Gets or sets the chase speed.
    /// </summary>
    public AnimalSpeed Speed { get; set; } = AnimalSpeed.Normal;

    /// <summary>
    /// Gets or sets the cat fur color scheme.
    /// </summary>
    public CatColorScheme ColorScheme { get; set; } = CatColorScheme.Ginger;

    /// <summary>
    /// Gets or sets the dog coat color.
    /// </summary>
    public DogCoat DogCoat { get; set; } = DogCoat.Liver;

    /// <summary>
    /// Gets or sets the snake skin color.
    /// </summary>
    public SnakeSkin SnakeSkin { get; set; } = SnakeSkin.Mint;

    /// <summary>
    /// Gets or sets the fur color of Muchi the Cat.
    /// </summary>
    public MuchiFur MuchiFur { get; set; } = MuchiFur.Orange;

    /// <summary>
    /// Gets or sets the parrot plumage.
    /// </summary>
    public ParrotPlumage ParrotPlumage { get; set; } = ParrotPlumage.Scarlet;

    /// <summary>
    /// Gets or sets the fur color of Nolu.
    /// </summary>
    public NoluFur NoluFur { get; set; } = NoluFur.Brown;

    /// <summary>
    /// Gets or sets the animal size.
    /// </summary>
    public AnimalSize Size { get; set; } = AnimalSize.Medium;

    /// <summary>
    /// Gets or sets a value indicating whether the window is kept on top of other windows.
    /// </summary>
    public bool AlwaysOnTop { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the animal is paused and does not chase the cursor.
    /// </summary>
    public bool Paused { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the animal can cross screen borders while chasing
    /// the cursor. When off, the animal stays on the screen it is on.
    /// </summary>
    public bool CrossScreenBorders { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the animal wears a Christmas hat during the
    /// <see cref="ChristmasSeason" />.
    /// </summary>
    public bool ChristmasHat { get; set; } = true;

    /// <summary>
    /// Gets or sets the number of seconds of cursor inactivity before the animal falls asleep.
    /// </summary>
    public int SleepAfterSeconds { get; set; } = 30;
}
