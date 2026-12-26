using System.Globalization;
using System.Reflection;

namespace SecretGame.Core.Flow;

/// <summary>What happens at the outer edge of a grid.</summary>
public enum Rim
{
    /// <summary>Fluid that reaches the edge falls off it, and is counted where it fell.</summary>
    Spill,
    /// <summary>A closed box. Used by tests.</summary>
    Wall,
}

/// <summary>Physical constants of the fluid and of the ground it wears. Lengths in metres, time in seconds.</summary>
public sealed record FlowSettings
{
    public float CellSize { get; init; } = 100f / 256f;
    public float StepSeconds { get; init; } = 1f / 30f;
    public float Gravity { get; init; } = 7f;

    // ---- the fluid -------------------------------------------------------------------------------------

    /// <summary>Kinematic viscosity, m²/s. Water is a millionth; this is thick enough to have a visible front.</summary>
    public float Viscosity { get; init; } = 0.02f;

    /// <summary>How freely the fluid slides over the ground instead of sticking to it. Matters only where it is thin.</summary>
    public float Slip { get; init; } = 0.1f;

    /// <summary>
    /// How strongly neighbouring strands pull each other along, m²/s. Every step each pipe takes on some of the motion of
    /// the four beside it. Without this, moving fronts break up into a jagged comb one cell wide.
    /// </summary>
    public float Cohesion { get; init; } = 0.6f;

    /// <summary>
    /// 0 to 1. How sharply the edge of a stream is kept as it moves. At 0, anything running at a slant to the grid smears into
    /// a sheet while anything along it stays narrow, so that every river ends up following the grid.
    /// </summary>
    public float Sharpness { get; init; } = 1f;

    /// <summary>The skin: how high fluid must stand before it will wet dry, level ground.</summary>
    public float BeadHeight { get; init; } = 0.08f;

    /// <summary>Fluid thinner than this is drawn back into thicker fluid beside it.</summary>
    public float BeadDepth { get; init; } = 0.08f;

    /// <summary>Films thinner than this cling where they are.</summary>
    public float ClingDepth { get; init; } = 0.004f;

    /// <summary>
    /// Drag that grows with the square of speed. On a slope S the fluid settles at the square root of S over this, times the
    /// speed of waves on its own surface. Much below 0.5 it outruns its waves on any hill, and breaks into separate ropes
    /// with dry ground between them.
    /// </summary>
    public float Roughness { get; init; } = 0.35f;

    /// <summary>
    /// How fast motion is carried along by the fluid, as a multiple of the fluid's own speed. Without it a stream on a steep,
    /// even slope breaks into a ladder of separate waves. Swellings in a stream run at one and a half times its speed, so
    /// from there on up they can no longer outrun what feeds them, and it stays whole on any slope.
    /// </summary>
    public float Carry { get; init; } = 1.5f;

    public float MaxSpeed { get; init; } = 12f;

    /// <summary>How strongly drawing calls fluid in: the slope it feels towards the middle, rise over run.</summary>
    public float DrawSlope { get; init; } = 1.5f;

    /// <summary>The part of the reach from which fluid is really taken. From farther out it is only called in.</summary>
    public float DrawMouth { get; init; } = 0.35f;

    /// <summary>How much must have gathered at the mouth before it stops calling, in seconds of drawing. More makes a higher heap there.</summary>
    public float DrawStore { get; init; } = 0.5f;

    // ---- wear ------------------------------------------------------------------------------------------

    /// <summary>The most solid matter the fluid can hold, as a share of its own volume.</summary>
    public float MostSolid { get; init; } = 0.3f;

    /// <summary>Slower than this, fluid wears nothing of hardness 1. The square of it grows with hardness.</summary>
    public float WearSpeed { get; init; } = 0.6f;

    /// <summary>The speed at which the fluid holds half of the most it can.</summary>
    public float FullSpeed { get; init; } = 1.5f;

    /// <summary>How fast ground of hardness 1 goes into the fluid, in m/s of depth cleared.</summary>
    public float PickUp { get; init; } = 0.2f;

    /// <summary>How many times more readily loose matter is picked up than ground of hardness 1.</summary>
    public float LooseEase { get; init; } = 4f;

    /// <summary>How fast solid matter sinks out of slow fluid, in m/s.</summary>
    public float Settle { get; init; } = 0.25f;

    /// <summary>How much of the speed gained in a sheer drop goes into digging where it lands, 0 to 1.</summary>
    public float FallBite { get; init; } = 0.5f;

    /// <summary>Steepest slope (rise over run) that loose matter keeps before it slides.</summary>
    public float LooseSlope { get; init; } = 0.65f;

    /// <summary>Steepest slope that ground of hardness 1 keeps before it topples. Harder ground stands steeper in proportion.</summary>
    public float EarthSlope { get; init; } = 1.3f;

    /// <summary>The steepest face that any ground can hold.</summary>
    public float CliffSlope { get; init; } = 5f;

    public Rim Rim { get; init; } = Rim.Spill;

    /// <summary>A copy with some values changed by name, as in "Viscosity=0.03;Slip=0.1". For experiments.</summary>
    public FlowSettings Changed(string assignments)
    {
        FlowSettings copy = this with { };
        foreach (string part in assignments.Split([';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=');
            PropertyInfo property = typeof(FlowSettings).GetProperty(pair[0], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?? throw new ArgumentException($"There is no setting called {pair[0]}.");
            property.SetValue(copy, float.Parse(pair[1], CultureInfo.InvariantCulture));
        }
        return copy;
    }
}
