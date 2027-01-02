using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Lands;

/// <summary>
/// Somebody closes the book in the middle of a land, and opens it again hours or months later. Whoever is only away for a moment finds everything exactly as it was. Anybody else comes back to the same
/// place with everything they had, but the land has gone on without them: whatever was in the air has come down, those who were after them have given up and gone home, and people have had their time.
///
/// It is the same as leaving the land and coming back to it, without the fall in between, and goes the same way.
/// </summary>
/// <param name="Sights">Everything that has changed, the best of it first.</param>
/// <param name="Greeting">What is to be seen of it before anything else, if anything.</param>
/// <param name="Lapse">And how it came about, as long as that is being looked at. Then the land in the journey is still the one that they left, and gets there by this.</param>
/// <param name="Ends">The print of what the land is at the end of that.</param>
public sealed record Homecoming(Journey Journey, Sight[] Sights, Greeting? Greeting, Lapse? Lapse = null, ulong Ends = 0)
{
    /// <summary>Nobody who sleeps in the ground lies as near as this to whoever comes back, in metres.</summary>
    private const float Apart = 14f;
    /// <summary>So much ground around their feet stays as it is.</summary>
    public const float Stands = 2.5f;

    /// <summary>Whether everything stays exactly as it was. Nobody misses the beginning, or is taken out of a fight that only ends one way, or out of a fall that leads away from there.</summary>
    private static bool Waits(Fray fray) => fray.Origin.Aloft || fray.Origin.Alone || fray.Guardian?.Engaged == true || fray.Lost || fray.Who.Body.Lost > 0f;

    /// <summary>Whether somebody can stand there who has stood there before. That need not be a place where anybody would want to come down.</summary>
    private static bool Holds(Land land, Vector2 p)
    {
        if (!land.Has(p.X, p.Y) || land.DepthAt(p.X, p.Y) > 0.5f) return false;
        float x = land.GroundAt(p.X + 0.5f, p.Y) - land.GroundAt(p.X - 0.5f, p.Y), z = land.GroundAt(p.X, p.Y + 0.5f) - land.GroundAt(p.X, p.Y - 0.5f);
        if (x * x + z * z > 1f) return false;
        foreach (Fall f in land.Falls) if (Vector2.Distance(p, new(f.X, f.Y)) < f.Radius + 1f) return false;
        foreach (Sinker s in land.Sinkers.All) if (!s.Gone && Vector2.Distance(p, new(s.At.X, s.At.Z)) < s.Radius + 0.6f) return false;
        return true;
    }

    /// <summary>The same journey so many hours later, or null if it goes on exactly where it was. The land in it is used up.</summary>
    /// <param name="sun">Towards the light.</param>
    /// <param name="breathe">Called often. Returns whether to give up.</param>
    public static Homecoming? Of(Journey j, double hours, Vector3 sun, Func<bool>? breathe = null)
    {
        if (j.Here is not { } here || hours <= Away.Brief) return null;
        Shard shard = here.Shard;
        Land land = shard.Land;
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        void Look() { seen.Take(land, picture); seen.Turn(); }
        for (int i = 0; i < 2; i++) Look();
        var who = new Somebody(seen, new Exchange(land));
        var fray = new Fray(land, seen, who, seed: shard.Seed);
        fray.Take(j.Strand?.Copy() ?? new());
        here.Restore(fray, true);
        if (BitConverter.ToInt32(here.People) > Fray.WithSlope) who.Slope.Earlier(j.Seed);
        fray.Origin.Restore(j.Origin, who.Bearing);
        if (Waits(fray)) return null;
        Strand strand = fray.Strand;
        // Whatever was under way comes to its end first, as it would have. What somebody was about to get, they get.
        if (who.Slope.Inside) who.Slope.Close(default);
        if (fray.Tackle.Open) fray.Tackle.Close(strand, shard.Seed, default);
        fray.HandOver();
        fray.Act();
        land.Step();
        fray.Depart();

        Vector2 feet = new(who.Body.At.X, who.Body.At.Z);
        float facing = who.Body.Facing;
        // In the middle of a jump they come down where they are, and over an edge where they last stood.
        if (!land.Has(feet.X, feet.Y)) feet = shard.Start;
        // Once they have been seen anywhere, they may come here as well.
        if (j.Went.Peopled) fray.Silts.Wake();
        var before = fray.Silts.Banks.Select(b => new Was(b.Home, b.Life, b.Sings, b.Built, b.Works?.Sown ?? 0f)).ToArray();
        float[] ground = [.. land.Grid.Ground], depth = [.. land.Grid.Depth];
        var place = new Place(shard, Fields.Write(s => fray.Keep(s, false)));
        Place left = place with { Shard = shard.With(LandFile.Copy(land)) };
        var guest = new Spare(feet, land.GroundAt(feet.X, feet.Y), Stands);
        if (Tide.Age(place, hours, breathe, guest) is not { } grown) return null;
        ulong ends = land.Fingerprint();

        for (int i = 0; i < 2; i++) Look();
        fray.Enter(land, shard.Seed);
        grown.Restore(fray, false);
        if (!Holds(land, feet)) feet = shard.Foot(seen, feet) ?? feet;
        foreach (Foe foe in fray.Foes) foe.Rest(feet, Apart);
        who.Begin(new Vector3(feet.X, seen.GroundAt(feet.X, feet.Y) + seen.DepthAt(feet.X, feet.Y) + 0.01f, feet.Y), default, facing);
        who.Alight();
        Sight[] sights = [.. New(land, ground, depth, before, fray.Silts).OrderByDescending(s => s.Worth)];
        Greeting? greeting = Greeting.Of(SeenLand.Of(left.Shard.Land), seen, sights, who.Body.At, facing, sun);
        var now = new Place(greeting == null ? shard : left.Shard, Fields.Write(s => fray.Keep(s, true)));
        return new(j with { Here = now, Feet = null, Strand = strand }, sights, greeting, greeting == null ? null : new Lapse(left, hours, guest), ends);
    }

    private readonly record struct Was(Vector2 Home, Life Life, bool Sings, int Built, float Sown);

    /// <summary>How much of a change is seen from a little way off at one place, in metres. Ground with next to nothing on it looks bare. The surface goes up and down by itself, and hides what has been dug below it.</summary>
    private static float Shows(float ground, float depth, float before, float had)
    {
        const float Bare = 0.06f;
        float much = MathF.Abs(ground + depth - before - had);
        return depth > Bare != had > Bare ? 0.4f + much : depth > Bare ? 0.5f * MathF.Max(0f, much - 0.35f) : MathF.Max(0f, much - 0.1f);
    }

    /// <summary>What is new with each of them: whether they are, what has become of them, and how much about their ground looks another.</summary>
    private static IEnumerable<Sight> New(Land land, float[] ground, float[] depth, Was[] before, Silts silts)
    {
        FlowGrid g = land.Grid;
        float cell = g.Settings.CellSize;
        for (int i = 0; i < silts.Banks.Count; i++)
        {
            House b = silts.Banks[i];
            int k = Array.FindIndex(before, w => w.Home == b.Home);
            float worth = k < 0 ? 1f : (b.Sings != before[k].Sings ? 0.35f : 0f) + (b.Life != before[k].Life ? 0.35f : 0f) + 0.06f * (b.Built - before[k].Built);
            Vector2 middle = b.Home;
            float wide = 4f;
            if (b.Works is { } works)
            {
                float reach = MathF.Min(works.Reach, 12f), moved = 0f;
                Vector2 about = default;
                for (float z = -reach; z <= reach; z += cell)
                    for (float x = -reach; x <= reach; x += cell)
                    {
                        Vector2 p = works.At + new Vector2(x, z);
                        if (!land.Has(p.X, p.Y)) continue;
                        int c = g.At((int)MathF.Round(land.CellX(p.X)), (int)MathF.Round(land.CellY(p.Y)));
                        float much = Shows(g.Ground[c], g.Depth[c], ground[c], depth[c]);
                        moved += much;
                        about += much * p;
                    }
                if (moved > 1f)
                {
                    // Their home is always in the middle of it, more or less.
                    middle = Vector2.Lerp(b.Home, about / moved, 0.5f);
                    wide = MathF.Max(wide, MathF.Min(reach, 9f));
                    moved *= cell * cell;
                    worth += 1.5f * moved / (moved + 60f);
                }
                if (!b.Sings) worth += 0.05f * MathF.Max(0f, works.Sown - (k < 0 ? 0f : before[k].Sown));
            }
            if (worth > 0f && land.Has(middle.X, middle.Y)) yield return new(i, new Vector3(middle.X, land.GroundAt(middle.X, middle.Y), middle.Y), wide, worth);
        }
    }
}
