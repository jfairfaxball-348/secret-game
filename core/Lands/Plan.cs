using System.Numerics;
using SecretGame.Core.Util;

namespace SecretGame.Core.Lands;

/// <summary>What a land is like as a whole. Whoever has seen one of a form knows the next one of it from afar, and still not what is on it.</summary>
public enum Form
{
    /// <summary>Terraces that go down from one end to the other, and a river that falls over all of them.</summary>
    Stair,
    /// <summary>A crater, broken through on one side, with a lake and an island in it.</summary>
    Bowl,
    /// <summary>A long, narrow ridge that slopes down to both sides.</summary>
    Spine,
    /// <summary>A high back with long arms that reach out over nothing.</summary>
    Comb,
    /// <summary>A low floor full of tall pillars, with fluid winding between them.</summary>
    Needles,
    /// <summary>A ring around a great hole into which its rivers fall.</summary>
    Ring,
    /// <summary>A high back, bent around a bay.</summary>
    Crescent,
    /// <summary>Two lands, one high and one low, held together by narrow bridges.</summary>
    Twins,
    /// <summary>Beds of rock that all lie at a slant, one behind the other, with straight, broken edges.</summary>
    Slab,
    /// <summary>One way that winds up to a summit, with a wall between each turn and the next.</summary>
    Shell,
    /// <summary>Blocks that came apart, with narrow canyons between them.</summary>
    Cracks,
    /// <summary>Waves of loose matter over low rock.</summary>
    Dunes,
    /// <summary>Almost level, almost all of it under a little fluid, with a thousand little islands.</summary>
    Fen,
    // From here on lies Quarter. Files know all of these by their number, so new ones go to the end.
    /// <summary>Walls in circles around something heavy, as if it had been dropped there.</summary>
    Rings,
    /// <summary>Ridges that bend from one hill to the other, as iron lies between two poles.</summary>
    Poles,
    /// <summary>Nothing but craters, large and small, and in each of them lies what made it, or a pool.</summary>
    Pocks,
    /// <summary>A high block with two horns, and a low floor around it.</summary>
    Anvil,
    /// <summary>Two high plains with a cleft between them that gets wider and narrower.</summary>
    Rift,
    /// <summary>Round hills in a shallow sea, held together by low sills.</summary>
    Knolls,
    /// <summary>A valley that winds down into one deep middle.</summary>
    Whorl,
    /// <summary>A round floor with a ditch and a wall about it, and nothing on it. Only for the great one of Quarter.</summary>
    Orbit,
}

/// <summary>
/// A river as a form wants it: from a spring through some places to an edge or into a lake. Its bed becomes at least as deep as it has to be to hold all that flows in it. Otherwise it would run over
/// after a minute, and in two the whole land would be under a thin sheet of fluid.
/// </summary>
/// <param name="Through">Along p and across q. Fluid wells up at the first.</param>
/// <param name="Rate">In m³ a second.</param>
internal sealed record River(Vector2[] Through, float Rate)
{
    /// <summary>How wide its bed is, how far below the ground, and how steep the walls go up beside it, rise over run.</summary>
    public float Wide = 3.6f, Deep = 1.1f, Wall = 1.1f;
    /// <summary>How far it winds to either side of its way.</summary>
    public float Winds = 1.6f;
    /// <summary>How much its bed falls with every metre, at least.</summary>
    public float Falls = 0.02f;
    /// <summary>For one that begins in a lake: how high that is to stand, and how much flows into it. The bed leaves it as far below as it has to for all of that to get away.</summary>
    public (float Level, float Takes)? From;

    /// <summary>How deep the fluid is in it when as much leaves as comes: on a slope it runs as fast as <see cref="Flow.FlowSettings.Roughness"/> lets it, and over a sill no faster than its own waves.</summary>
    public float Stands
    {
        get
        {
            var settings = new Flow.FlowSettings();
            float each = (Rate + (From?.Takes ?? 0f)) / (Wide + 0.8f), runs = MathF.Pow(each / MathF.Sqrt(Falls / settings.Roughness * settings.Gravity), 2f / 3f);
            return From == null ? runs : MathF.Max(runs, 1.5f * MathF.Cbrt(each * each / settings.Gravity));
        }
    }
}

/// <summary>A lake as a form wants it. Everything lower than its level within reach is filled.</summary>
internal readonly record struct Pool(Vector2 At, float Reach, float Level);

/// <summary>What a form decides about a land before any of it is made. All places are along p and across q, in metres from the middle.</summary>
internal sealed class Plan
{
    /// <summary>Above zero where there is land, and the height of the ground. They are asked for tens of thousands of places.</summary>
    public required Func<float, float, float> Inside, High;
    /// <summary>How much of the ground lies loose on top, if any does.</summary>
    public Func<float, float, float>? Loose;
    public Rock Rock = new();
    public readonly List<River> Rivers = [];
    public readonly List<Pool> Pools = [];
    /// <summary>Where fluid is to well up at the lowest place about there, and how much. It finds its own way out.</summary>
    public readonly List<(Vector2 At, float Rate)> Wells = [];
    /// <summary>Large vessels that stand there, how much each holds in m³ and how full it is. In Quarter everything that is lighter leans towards them.</summary>
    public readonly List<(Vector2 At, float Holds, float Full)> Anchors = [];
    /// <summary>Where fluid is let out through the ground, and how much at most, in m³ a second.</summary>
    public readonly List<(Vector2 At, float Radius, float Rate)> Drains = [];
    /// <summary>What nobody has to be able to reach on foot, such as the top of a pillar.</summary>
    public readonly List<(Vector2 At, float Radius)> Aloft = [];
    /// <summary>The thing one sees from anywhere on it, and how far around it that reaches.</summary>
    public (Vector2 At, float Radius) Landmark;
    /// <summary>How uneven the ground is in small, in metres.</summary>
    public float Fine = 0.4f;
    /// <summary>How little of its own shape it can hold up. 0 keeps every cliff as it was made, 1 lets everything come down that is too steep for it.</summary>
    public float Crumbles;
    /// <summary>What can be put on it, the likely ones more than once.</summary>
    public Work[] Fits = [Work.Tank, Work.Plug, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Winding, Work.Basins, Work.Stopper, Work.Lifts];
    /// <summary>The most of the land that may be under fluid.</summary>
    public float Wet = 0.3f;
    /// <summary>Where one had best come down, if the form knows a place.</summary>
    public Vector2? Start;
}

/// <summary>A small machine of ground, fluid and things that hold weight. See <see cref="Works"/>.</summary>
public enum Work
{
    /// <summary>A high lake behind a gate.</summary>
    Tank,
    /// <summary>A pond with a drain, somebody who stands on it, and rafts.</summary>
    Plug,
    /// <summary>A block that is too high to climb, and what hangs beside it.</summary>
    Mesa,
    /// <summary>Two on one line.</summary>
    Scales,
    /// <summary>One on a pillar.</summary>
    Needle,
    /// <summary>Loose matter, with things half buried in it.</summary>
    Sand,
    /// <summary>A channel that winds down into a drain.</summary>
    Winding,
    /// <summary>Basins, each of which runs over into the next.</summary>
    Basins,
    /// <summary>A narrow place in a river, and something to stop it with.</summary>
    Stopper,
    /// <summary>Things that float in a lake that was there already.</summary>
    Rafts,
    /// <summary>What hangs before a wall that was there already, one higher than the other, so that one gets up it.</summary>
    Lifts,
    /// <summary>Only in Quarter: a large one that is full, and that everything about it leans to.</summary>
    Anchor,
    /// <summary>Only in Quarter: a pool on a slope. Nothing keeps it there but a full vessel above it.</summary>
    Held,
}
