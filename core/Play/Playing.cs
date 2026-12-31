using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

namespace SecretGame.Core.Play;

/// <summary>
/// A land with somebody on it, and others if they are put there, and nobody who draws it: for bots, tests, and whoever wants to know what would happen. The land takes thirty steps a second and
/// whoever is on it 120, by the same rules and in the same order as in play, and as there they see the land a little late.
/// </summary>
public sealed class Playing
{
    private const int Between = 4;
    private LandPicture _picture;

    public Land Land { get; private set; }
    public SeenLand Seen { get; }
    public Exchange Exchange { get; }
    public Somebody Who { get; }
    /// <summary>Whoever is there, all together. There are no others until somebody adds them.</summary>
    public Fray Fray { get; }
    public float Seconds { get; private set; }

    public Playing(Land land, float x, float z, float above = 0.01f, float weight = 0.5f, float facing = 0f, FightTuning? fight = null, ulong seed = 1)
    {
        Land = land;
        _picture = new LandPicture(land.Grid);
        Seen = new SeenLand(land.Grid);
        for (int i = 0; i < 2; i++) Show();
        Exchange = new Exchange(land);
        Exchange.Carry(weight);
        Who = new Somebody(Seen, Exchange, fight, seed);
        Fray = new Fray(land, Seen, Who, fight, seed);
        Who.Begin(new Vector3(x, Seen.GroundAt(x, z) + Seen.DepthAt(x, z) + above, z), facing: facing);
    }

    /// <summary>They go on to another land, with all that they carry.</summary>
    public void Enter(Land land, float x, float z, float above = 0.01f, float facing = 0f, ulong seed = 1)
    {
        Land = land;
        _picture = new LandPicture(land.Grid);
        Seen.Become(new SeenLand(land.Grid));
        for (int i = 0; i < 2; i++) Show();
        Fray.Enter(land, seed);
        Who.Begin(new Vector3(x, Seen.GroundAt(x, z) + Seen.DepthAt(x, z) + above, z), facing: facing);
    }

    /// <summary>They come down on it as in a voyage: from high up, and fast.</summary>
    public void Arrive(float x, float z, float facing) =>
        Who.Begin(new Vector3(x, Seen.GroundAt(x, z) + Seen.DepthAt(x, z) + Voyage.High, z), new Vector3(0f, -Who.Body.Tuning.Fastest.At(Who.Exchange.Weight), 0f), facing);

    private void Show()
    {
        Seen.Take(Land, _picture);
        Seen.Turn();
    }

    /// <summary>A thirtieth of a second.</summary>
    public void Step(Wish wish)
    {
        if (Who.Slope.Inside || (wish.Pressed & Deeds.Depths) != 0 && Fray.CanLook)
        {
            // Opening and closing both own the whole input frame. No order,
            // interpolation or extra body steps sneak through on release.
            for (int i = 0; i < Between; i++, wish = wish.Again)
            {
                Fray.Inward(wish);
                if (!Who.Slope.Inside) break;
            }
            return;
        }
        Before();
        for (int i = 0; i < Between; i++, wish = wish.Again)
        {
            Seen.Blend = (i + 1f) / Between;
            Fray.Step(wish);
        }
    }

    /// <summary>The same for a bot, which is asked in every step of the body.</summary>
    public void Let(Func<Wish> decide)
    {
        Before();
        for (int i = 0; i < Between; i++)
        {
            bool inside = Who.Slope.Inside;
            if (!inside) Seen.Blend = (i + 1f) / Between;
            Fray.Step(decide());
            if (inside && !Who.Slope.Inside) break;
        }
    }

    private void Before()
    {
        if (Who.Slope.Inside) return;
        Fray.HandOver();
        Fray.Act();
        Land.Step();
        Show();
        Seconds += Land.Grid.Settings.StepSeconds;
    }

    public void For(float seconds, Wish wish = default)
    {
        for (float t = 0f; t < seconds - 1e-3f; t += Land.Grid.Settings.StepSeconds, wish = wish.Again) Step(wish);
    }

    /// <summary>All fluid there is, in units: on the land, in the air, in sinkers and in whoever is there. Only springs, drains and rims change it.</summary>
    public long Everything
    {
        get
        {
            long sum = Exchange.Carried + Fray.Carried + Land.Grid.FluidUnits() + Land.Flights.Units + Land.Flights.LostUnits + Land.Sinkers.LostUnits + Land.Grid.SpilledUnits + Land.DrainedUnits - Land.SprungUnits;
            foreach (Sinker s in Land.Sinkers.All) sum += s.Held;
            return sum;
        }
    }
}
