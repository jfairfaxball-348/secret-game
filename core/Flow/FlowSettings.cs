namespace SecretGame.Core.Flow;

/// <summary>What happens at the outer edge of a grid.</summary>
public enum Rim
{
    /// <summary>Fluid that reaches the edge falls off it, and is counted in <see cref="FlowGrid.SpilledUnits"/>.</summary>
    Spill,
    /// <summary>A closed box. Used by tests.</summary>
    Wall,
}

/// <summary>Physical constants of the fluid. Lengths in metres, time in seconds.</summary>
public sealed record FlowSettings
{
    public float CellSize { get; init; } = 100f / 192f;
    public float StepSeconds { get; init; } = 1f / 30f;
    public float Gravity { get; init; } = 7f;

    /// <summary>Kinematic viscosity, m²/s. Water is a millionth; this is thick enough to have a visible front.</summary>
    public float Viscosity { get; init; } = 0.02f;

    /// <summary>
    /// How much each pipe takes on the motion of the four beside it every step, 0 to 1. This is viscosity between
    /// neighbouring strands. Without it, moving fronts break up into a jagged comb one cell wide.
    /// </summary>
    public float Cohesion { get; init; } = 0.3f;

    /// <summary>Films thinner than this cling where they are.</summary>
    public float ClingDepth { get; init; } = 0.004f;

    public float MaxSpeed { get; init; } = 12f;

    /// <summary>Solid matter that a metre of fluid at one metre a second can hold, in metres.</summary>
    public float CarryCapacity { get; init; } = 0.035f;
    public float PickUpRate { get; init; } = 0.6f;
    public float SettleRate { get; init; } = 0.9f;

    /// <summary>Steepest slope (rise over run) loose ground keeps before it slides.</summary>
    public float ReposeSlope { get; init; } = 1.1f;

    public Rim Rim { get; init; } = Rim.Spill;
}
