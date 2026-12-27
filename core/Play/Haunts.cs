using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Who lies where in the ground of the <see cref="ToyLand"/>. The nearest is alone, and of the kind that is easiest to understand. After that each place has one idea, and one that comes
/// later has all of them. Between two places there is enough room that nobody has to do with both at once, and nobody lies where one comes down at the beginning.
/// On a land that was made from a number the same rules decide it. See <see cref="Lands.Lairs"/>.
/// </summary>
public static class Haunts
{
    public readonly record struct Haunt(string Name, (Kind Kind, float X, float Z)[] Who)
    {
        public Vector2 Middle => new(Who.Average(w => w.X), Who.Average(w => w.Z));
    }

    public static readonly Haunt[] All =
    [
        new("the first, by the sand", [(Kind.Ewer, 9f, -23f)]),
        // Whoever is almost not there has to be given something.
        new("above the gorge", [(Kind.Moult, -17f, 0f), (Kind.Moult, -20.5f, 4.5f)]),
        // Whoever is too heavy stands where weight is.
        new("at the pond", [(Kind.Toller, 23f, 14f)]),
        // There is a whole pond to drink from.
        new("behind the pond", [(Kind.Ewer, 1f, 23f), (Kind.Ewer, -4.5f, 19.5f)]),
        new("below the stairs", [(Kind.Toller, 19f, -39f), (Kind.Ewer, 22.5f, -34.5f)]),
        new("beside the spiral", [(Kind.Moult, -44f, 13.5f), (Kind.Moult, -45.5f, 19f), (Kind.Ewer, -41.8f, 17.6f)]),
        new("at the rim", [(Kind.Toller, 21f, 38f), (Kind.Ewer, 16f, 34f), (Kind.Moult, 26f, 42f)]),
    ];

    /// <summary>Puts all of them into the ground, asleep. Each looks to where it is most likely that somebody comes from.</summary>
    public static void Fill(Fray fray)
    {
        foreach (Haunt haunt in All) Fill(fray, haunt, ToyLand.Start);
    }

    /// <param name="from">Where somebody most likely comes from.</param>
    public static void Fill(Fray fray, Haunt haunt, Vector2 from)
    {
        foreach (var (kind, x, z) in haunt.Who) fray.Add(kind, x, z, facing: MathF.Atan2(from.X - x, from.Y - z));
    }
}
