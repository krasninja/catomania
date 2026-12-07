using Catomania.Models;

namespace Catomania.Simulation;

/// <summary>
/// Options of the pounce chase: now and then, instead of a plain chase, the animal runs towards the cursor, slows down
/// to a sneak, stops, hunts it with the <see cref="Trick" /> animation and jumps on it. Distances are fractions of
/// the sprite size, speeds are in physical pixels per second.
/// </summary>
public sealed class PounceOptions
{
    /// <summary>
    /// Gets or sets the trick whose animation is played while the animal hunts the cursor and pounces on it, such as
    /// <see cref="AnimalTrick.CatHunt" />. Its duration comes from <see cref="AnimalSimulatorOptions.TrickDurations" />.
    /// </summary>
    public AnimalTrick Trick { get; set; }

    /// <summary>
    /// Gets or sets the chance from 0 to 1 that a chase becomes a pounce chase.
    /// </summary>
    public double Chance { get; set; } = 0.25;

    /// <summary>
    /// Gets or sets the progress of the <see cref="Trick" /> at which the animal leaves the ground.
    /// </summary>
    public double TakeoffProgress { get; set; }

    /// <summary>
    /// Gets or sets the progress of the <see cref="Trick" /> at which the animal lands on the cursor.
    /// </summary>
    public double LandingProgress { get; set; } = 1;

    /// <summary>
    /// Gets or sets the distance of the leap: the animal stops this far from the landing point to hunt.
    /// </summary>
    public double LeapDistance { get; set; } = 1.2;

    /// <summary>
    /// Gets or sets the distance from the landing point at which the animal slows down to a sneak. When the cursor
    /// gets further away while the animal is hunting, the animal gets up and chases it again.
    /// </summary>
    public double SneakDistance { get; set; } = 2.5;

    /// <summary>
    /// Gets or sets the sneaking speed.
    /// </summary>
    public double SneakSpeed { get; set; } = 70;

    /// <summary>
    /// Gets or sets the offset from the animal center to its front paws when it lands, for the animal facing right.
    /// The animal lands with the front paws on the cursor.
    /// </summary>
    public ScreenPoint PawOffset { get; set; } = new(0.27, 0.42);
}
