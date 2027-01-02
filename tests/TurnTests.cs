using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

/// <summary>The way through Quarter, and what lies below the last of it.</summary>
public class TurnTests
{
    private static readonly Form[] Easy = [Form.Rings, Form.Whorl, Form.Pocks];

    [Fact]
    public void Whoever_always_falls_to_the_same_side_sees_something_else_each_time()
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            Voyage voyage = new(seed), again = new(seed);
            (ulong Seed, Form Form)[] lands = [.. Enumerable.Range(0, 42).Select(voyage.Lower)];
            Assert.Equal(lands[31], again.Lower(31));
            Assert.Equal(lands[3], again.Lower(3));
            Assert.Equal(lands.Length, lands.Select(l => l.Seed).Distinct().Count());
            Assert.All(lands, l => Assert.Equal(Depth.Quarter, LandMaker.DepthOf(l.Form)));
            // What one comes to without doing anything is easy to read at first.
            Assert.Contains(lands[1].Form, Easy);
            for (int k = 0; k + 3 < lands.Length; k += 3)
            {
                Form[] three = [.. lands[k..(k + 3)].Select(l => l.Form)], next = [.. lands[(k + 3)..(k + 6)].Select(l => l.Form)];
                Assert.Equal(3, three.Distinct().Count());
                Assert.Empty(three.Intersect(next));
            }
            for (int side = 0; side < 3; side++)
                for (int k = side; k + 6 < lands.Length; k += 3) Assert.NotEqual(lands[k].Form, lands[k + 6].Form);
            // So many lie between the two great ones, and every one of them is another.
            for (int side = 0; side < 3; side++)
                Assert.True(Enumerable.Range(0, Progress.Lower).Select(k => lands[3 * k + side].Form).Distinct().Count() >= Progress.Lower - 1, $"{seed}: side {side}");
        }
    }

    private static Visit Been(ulong seed, int left, int sites = 0, Depth depth = Depth.Half, Form form = Form.Shell) => new(Guid.NewGuid(), seed, form, left, sites, depth);

    [Fact]
    public void The_land_where_one_woke_lies_in_the_middle_once_and_then_it_goes_on()
    {
        Voyage voyage = new(34);
        ulong first = voyage[0].Seed, moons = voyage.MoonsSeed;
        Visit woke = Been(first, 0), tied = Been(5, 3), lost = Been(6, 4, 3), once = Been(7, 2, 1), low = Been(8, 9, 2, Depth.Quarter), here = Been(moons, 11, 0, Depth.Quarter, Form.Orbit);
        Visit[] past = [low, lost, once, here, woke, tied];
        Progress went = new Progress().Break(6).Break(12);
        Assert.True(went.Turns);
        Destinations three = Destinations.Choose(voyage, past, moons, 12, went, 5);
        Assert.Equal((true, false, tied, woke, lost), (three.Turns, three.Sounding, three.Left, three.Middle, three.Right));
        for (int side = 0; side < 3; side++) Assert.Equal(Depth.Half, three.Depth(side, went));
        // Without a thread of their own it is where most of somebody has been left.
        Assert.Equal((lost, woke, once), Destinations.Choose(voyage, past, moons, 12, went) is var free ? (free.Left, free.Middle, free.Right) : default);
        // Whoever has seen hardly any comes to others of that time.
        Destinations few = Destinations.Choose(voyage, [woke], moons, 12, went);
        Assert.Equal((null, woke, null), (few.Left, few.Middle, few.Right));
        Assert.Equal(Depth.Half, few.Depth(0, went));
        // And it is only once like that.
        Progress after = went with { Peopled = true };
        Destinations on = Destinations.Choose(voyage, past, first, 13, after);
        Assert.Equal((false, false, null, null), (on.Turns, on.Sounding, on.Middle, on.Right));
        Assert.Equal(Depth.Quarter, on.Depth(1, after));
        for (int k = 13; k < 40; k++) Assert.False(voyage.Offers(k, first, after));
    }

    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));

    private static Playing Again(Playing p)
    {
        var feet = FootingTime.Take(p.Seen, 0.007, false, p.Land.Grid.Steps, new());
        var place = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, true)));
        var q = new Playing(place.Shard.Land, 0, 0);
        feet.Restore(q.Seen);
        place.Restore(q.Fray, true);
        Assert.Equal(State(p), State(q));
        return q;
    }

    /// <summary>Plays for a moment on the first land of a voyage, leaves it, and comes back when somebody lives there.</summary>
    [Theory, InlineData(101), InlineData(113), InlineData(112)]
    public void They_look_up_and_show_what_was_once_done_there(int seed)
    {
        var (number, form) = new Voyage((ulong)seed)[0];
        Shard shard = LandMaker.Make(number, form);
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, seed: number, facing: shard.Facing);
        foreach (Haunts.Haunt haunt in shard.Haunts) Haunts.Fill(p.Fray, haunt, shard.Start);
        for (int i = 0; i < 400; i++) p.Step(new Wish(default, Pour: i is > 30 and < 60 ? 1f : 0f));
        Assert.Empty(p.Fray.Silts.Banks);
        p.Fray.Depart();
        FlowGrid g = shard.Land.Grid;
        long ground = g.GroundUnits() + g.SiltUnits() + g.SpilledSiltUnits;
        Saved left = new(shard, Fields.Write(s => p.Fray.Keep(s, false)));
        Assert.Null(Tide.Wake(JourneyFile.ReadPlace(JourneyFile.WritePlace(left)), Away.Ages, () => true));
        Saved place = Tide.Wake(left, Away.Ages)!;
        Assert.Equal(ground, g.GroundUnits() + g.SiltUnits() + g.SpilledSiltUnits);
        Assert.Equal(0, shard.Land.Unaccounted);

        var q = new Playing(shard.Land, shard.Start.X, shard.Start.Y, seed: number);
        shard.FindFoot(q.Seen);
        shard.FaceMost(q.Seen, place.Hearths());
        place.Restore(q.Fray, false);
        q.Fray.Silts.Wake();
        q.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
        var all = q.Fray.Silts.Banks;
        Assert.True(all.Count > 2);
        Assert.All(all, b => Assert.True(Vector2.Distance(b.Home, shard.Start) > 2.5f));
        Assert.Contains(all, b => Vector2.Distance(b.Home, shard.Start) < 24f && b.Built > 4 && b.Count > 16);
        // Nobody who would fight lies near.
        Assert.All(q.Fray.Foes, f => Assert.True(f.Mood == Mood.Gone || Vector2.Distance(new(f.At.X, f.At.Z), shard.Start) > 20f));
        while (!q.Who.Body.OnGround)
        {
            Assert.False(q.Fray.Silts.Gaze);
            q.Step(default);
        }
        q.For(2f);
        House near = all.MinBy(b => Vector2.Distance(b.Home, shard.Start))!;
        Assert.True(near.Gazes);
        int looks = 0;
        foreach (Silt s in near.People) if (MathF.Cos(s.Facing - MathF.Atan2(q.Who.Body.At.X - s.At.X, q.Who.Body.At.Z - s.At.Y)) > 0.97f) looks++;
        Assert.True(looks > near.Count / 2, $"{looks} of {near.Count}");
        // Whoever closes the book now misses nothing.
        Playing r = Again(q);
        var shows = new HashSet<Gesture>();
        for (int i = 0; i < 150; i++)
        {
            q.Step(default);
            r.Step(default);
            if (!near.Gazes) shows.Add(near.Copying);
        }
        Assert.Equal(State(q), State(r));
        Assert.False(near.Gazes);
        Assert.Contains(Gesture.Pour, shows);
        // They have seen them now, and go about their own lives.
        q.For(6f);
        Assert.False(q.Fray.Silts.Gaze);
        Assert.Contains(near.People.ToArray(), s => s.At != s.Was);
    }
}
