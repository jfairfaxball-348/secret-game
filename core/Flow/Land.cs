using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>A place where fluid wells up for ever. Position and radius in metres from the middle of the land.</summary>
public readonly record struct Spring(float X, float Y, float Radius, long UnitsPerStep);

/// <summary>A place where fluid sinks away, as much as there is and up to a rate.</summary>
public readonly record struct Drain(float X, float Y, float Radius, long UnitsPerStep);

/// <summary>
/// One piece of ground with everything that adds to it and takes from it. Positions are in metres from the middle, so
/// nothing outside depends on how fine the grid is. Amounts are whole units (see <see cref="FlowGrid.Unit"/>), and every
/// one of them is on the books: <see cref="Unaccounted"/> is zero, always.
/// </summary>
public sealed class Land
{
    public readonly FlowGrid Grid;
    public readonly List<Spring> Springs = [];
    public readonly List<Drain> Drains = [];
    public readonly List<Remnant> Remains = [];
    /// <summary>What comes down here from other lands. Change it only between two steps.</summary>
    public readonly List<Fall> Falls = [];
    /// <summary>Whatever stands on this land, or hangs over it, and holds weight of its own.</summary>
    public readonly Sinkers Sinkers;
    /// <summary>Fluid that has been thrown and is still in the air.</summary>
    public readonly Flights Flights;

    /// <summary>Totals since the start, in units.</summary>
    public long PouredUnits { get; internal set; }
    public long DrawnUnits { get; internal set; }
    public long SprungUnits { get; internal set; }
    public long DrainedUnits { get; internal set; }
    /// <summary>What has come from above, fluid and solid. The fluid is in the air at first, and poured where it lands.</summary>
    public long RainedUnits { get; internal set; }
    public long RainedSiltUnits { get; internal set; }

    /// <summary>How strongly weight leans towards weight here (see FlowGrid.Lean.cs). 0 above, 1 in the second depth.</summary>
    public float Leans { get => Grid.Leans; set => Grid.Leans = value; }

    /// <summary>Who is here, where, and with how much in them, in m³, during this step only. Nobody asks on a land where nothing leans.</summary>
    public readonly List<(Vector3 At, float Much)> Laden = [];

    public Land(FlowGrid grid)
    {
        Grid = grid;
        Sinkers = new Sinkers(this);
        Flights = new Flights(this);
    }

    public float Wide => Grid.Width * Grid.Settings.CellSize;
    public float Deep => Grid.Height * Grid.Settings.CellSize;

    /// <summary>What has appeared or vanished without a reason, in units.</summary>
    public long Unaccounted => PouredUnits + SprungUnits - DrawnUnits - DrainedUnits - Grid.SpilledUnits - Grid.FluidUnits();

    /// <summary>A position in metres from the middle, as a place in the grid.</summary>
    public float CellX(float metres) => metres / Grid.Settings.CellSize + Grid.Width * 0.5f - 0.5f;
    public float CellY(float metres) => metres / Grid.Settings.CellSize + Grid.Height * 0.5f - 0.5f;
    private float Cells(float metres) => metres / Grid.Settings.CellSize;

    /// <summary>Adds exactly this many units in a soft round patch. Returns 0 if the patch misses the land.</summary>
    public long Pour(float x, float y, float radius, long units)
    {
        long added = Grid.Pour(CellX(x), CellY(y), Cells(radius), units);
        PouredUnits += added;
        return added;
    }

    /// <summary>
    /// Takes up to this many units of what lies near the middle, and calls in more from all around within reach, uphill if
    /// need be. It calls less the more has gathered already, so a lake only sinks while a film on a slope comes running.
    /// Returns what was taken. Call it once a step for as long as it goes on.
    /// </summary>
    public long Draw(float x, float y, float reach, long units)
    {
        FlowSettings s = Grid.Settings;
        float mouth = Cells(reach * s.DrawMouth);
        double enough = units * (s.DrawStore / s.StepSeconds);
        double lacking = 1 - Grid.Within(CellX(x), CellY(y), mouth) / Math.Max(enough, 1);
        if (lacking > 0) Press(x, y, reach, -s.DrawSlope * reach * (float)lacking);
        long taken = Grid.Draw(CellX(x), CellY(y), mouth, units);
        DrawnUnits += taken;
        return taken;
    }

    /// <summary>Pushes fluid away (positive metres) or calls it in (negative) for the next step. Takes and gives nothing.</summary>
    public void Press(float x, float y, float radius, float metres) => Grid.Press(CellX(x), CellY(y), Cells(radius), metres);

    /// <summary>
    /// Beats a bowl into the ground and heaps what was in it up around it, as loose matter. "metres" is how deep it gets in soft earth. Returns the units of ground
    /// that were moved. None is lost.
    /// </summary>
    public long Dent(float x, float y, float radius, float metres) => Grid.Dent(CellX(x), CellY(y), Cells(radius), metres);

    /// <summary>Ground is moved by hands that have time, within a square. See <see cref="FlowGrid.Lay"/>.</summary>
    public long Lay(Vector2 from, Vector2 to, Func<Spot, Ask> wants, float firm = 3f, bool over = false) =>
        Grid.Lay(CellX(from.X), CellY(from.Y), CellX(to.X), CellY(to.Y), wants, firm, over);

    /// <summary>
    /// So much fluid has just come down there out of the air, so fast. It wears the ground like any other fall, and throws aside what lies loose, unless the fluid is already
    /// deep there. So whoever pours on sand gets a pool.
    /// </summary>
    public void Strike(float x, float y, float radius, float speed, long units)
    {
        const float digs = 0.08f, usual = 11f, cushion = 0.7f;
        Grid.Strike(CellX(x), CellY(y), Cells(radius), Grid.Settings.FallBite * speed * speed);
        float hard = speed / usual, deep = DepthAt(x, y) / cushion;
        Grid.Dent(CellX(x), CellY(y), Cells(0.75f * radius), digs * (float)Grid.CubicMetresOf(units) * hard * hard / (1f + deep * deep), breaks: false);
    }

    /// <summary>Somebody is there during the next step, with so much in them, in m³. Where weight leans, it leans towards them.</summary>
    public void Weigh(Vector3 at, float much)
    {
        if (Leans <= 0f || much <= 0f) return;
        Laden.Add((at, much));
        Grid.Weigh(CellX(at.X), CellY(at.Z), much);
    }

    /// <summary>Something stands in the fluid there during the next step, and is this high at its top.</summary>
    public void Stand(float x, float y, float radius, float top) => Grid.Stand(CellX(x), CellY(y), Cells(radius), top);

    /// <summary>The height of the ground, of the fluid's surface over it, and how deep that is, at a place between cells.</summary>
    public float GroundAt(float x, float y) => Look(Grid.Ground, x, y);
    public float DepthAt(float x, float y) => Look(Grid.Depth, x, y);

    /// <summary>Beyond the edge everything is as it is at the edge.</summary>
    private float Look(float[] field, float x, float y)
    {
        if (Grid.Brink != null) (x, y) = Grid.Brink.Onto(x, y) is var at ? (at.X, at.Y) : default;
        return LandPicture.Smooth(Grid, field, Math.Clamp(CellX(x), 0f, Grid.Width - 1f), Math.Clamp(CellY(y), 0f, Grid.Height - 1f));
    }

    /// <summary>Whether there is land at a place. If it fills its grid, it ends in the middle of the outermost cells.</summary>
    public bool Has(float x, float y) => Grid.Brink != null ? Grid.Brink.At(x, y) >= 0f : MathF.Abs(x) <= (Grid.Width - 1) * 0.5f * Grid.Settings.CellSize && MathF.Abs(y) <= (Grid.Height - 1) * 0.5f * Grid.Settings.CellSize;

    /// <summary>How far it is from a place to the nearest edge, in metres, below zero beyond it. Far from any edge only roughly.</summary>
    public float Inside(float x, float y) => Grid.Brink != null ? Grid.Brink.At(x, y) : MathF.Min((Grid.Width - 1) * 0.5f * Grid.Settings.CellSize - MathF.Abs(x), (Grid.Height - 1) * 0.5f * Grid.Settings.CellSize - MathF.Abs(y));

    /// <summary>The way inwards from a place, away from the nearest edge or back to it from outside.</summary>
    public Vector2 Inwards(float x, float y) => Grid.Brink?.Inwards(x, y) ?? IGround.ToTheMiddle(x, y);

    /// <summary>Advances by one fixed step.</summary>
    public void Step()
    {
        foreach (Spring s in Springs) SprungUnits += Grid.Pour(CellX(s.X), CellY(s.Y), Cells(s.Radius), s.UnitsPerStep);
        foreach (Drain d in Drains)
            if (!Sinkers.Stop(d)) DrainedUnits += Grid.Draw(CellX(d.X), CellY(d.Y), Cells(d.Radius), d.UnitsPerStep);
        foreach (Remnant site in Remains) site.Step(this);
        foreach (Fall f in Falls)
        {
            long units = Fall.Part(f.Units, Grid.Steps), silt = Fall.Part(f.Silt, Grid.Steps);
            if (units > 0) Rain(f.X, f.Y, f.Radius, units);
            if (silt > 0) RainedSiltUnits += Grid.Sow(CellX(f.X), CellY(f.Y), Cells(f.Radius), silt);
        }
        Flights.Step();
        Sinkers.Block();
        Grid.Step();
        Sinkers.Step();
        Laden.Clear();
    }

    /// <summary>So much begins to come down there from far above. Whatever is in the way gets it.</summary>
    public void Rain(float x, float y, float radius, long units)
    {
        float top = GroundAt(x, y) + DepthAt(x, y) + Fall.High;
        RainedUnits += Flights.Throw(new Vector3(x, top, y), new Vector3(0f, -Fall.Fast, 0f), radius, units, Fall.Fast);
    }

    /// <summary>A rate in cubic metres a second, as units a step.</summary>
    public long PerStep(double cubicMetresPerSecond) => Grid.UnitsOf(cubicMetresPerSecond * Grid.Settings.StepSeconds);

    /// <summary>A fingerprint of everything that decides what happens next.</summary>
    public ulong Fingerprint()
    {
        ulong h = Grid.Fingerprint();
        void Mix(ulong v) => h = (h ^ v) * 0x100000001B3UL;
        foreach (Spring s in Springs) Mix((ulong)s.UnitsPerStep);
        foreach (Drain d in Drains) Mix((ulong)d.UnitsPerStep);
        foreach (long total in (long[])[PouredUnits, DrawnUnits, SprungUnits, DrainedUnits]) Mix((ulong)total);
        foreach (Remnant site in Remains)
        {
            Mix((ulong)site.Began);
            foreach (float v in (ReadOnlySpan<float>)[site.At.X, site.At.Y, site.At.Z, site.Ahead.X, site.Ahead.Y]) Mix(BitConverter.SingleToUInt32Bits(v));
        }
        Sinkers.Mix(Mix);
        Flights.Mix(Mix);
        if (Falls.Count > 0 || RainedUnits != 0)
        {
            foreach (Fall f in Falls)
            {
                foreach (float v in (ReadOnlySpan<float>)[f.X, f.Y, f.Radius, f.Sings ? 1f : 0f]) Mix(BitConverter.SingleToUInt32Bits(v));
                Mix((ulong)f.Units);
                Mix((ulong)f.Silt);
            }
            Mix((ulong)RainedUnits);
            Mix((ulong)RainedSiltUnits);
        }
        if (Leans > 0f) Mix(BitConverter.SingleToUInt32Bits(Leans));
        return h;
    }
}
