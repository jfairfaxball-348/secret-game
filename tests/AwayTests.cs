using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class AwayTests
{
    private static byte[] Data(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + "-v7.land"));
    private static Saved Again(Saved place) => JourneyFile.ReadPlace(JourneyFile.WritePlace(place));

    [Fact]
    public void Much_grows_at_first_and_hardly_anything_at_the_end()
    {
        float night = Away.Ripen(0f, 9), day = Away.Ripen(0f, 24), three = Away.Ripen(0f, 72), weeks = Away.Ripen(0f, 21 * 24), year = Away.Ripen(0f, Away.Most);
        Assert.InRange(night, 0.2f, 0.4f);
        Assert.InRange(day, 0.5f, 0.7f);
        Assert.InRange(three, 0.9f, 0.96f);
        Assert.InRange(weeks - three, 0f, 0.1f);
        Assert.InRange(year, weeks, 1f);
        // In how many parts the time comes makes no difference.
        float parts = 0f;
        for (int i = 0; i < 48; i++) parts = Away.Ripen(parts, 0.5);
        Assert.Equal(day, parts, 1e-4f);
        Assert.Equal(0.3f, Away.Ripen(0.3f, 0));
        Assert.Equal(0.3f, Away.Ripen(0.3f, -5));
    }

    [Fact]
    public void A_clock_that_is_wrong_does_no_harm()
    {
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(0, Away.Between(default, now));
        Assert.Equal(0, Away.Between(now, now));
        Assert.Equal(0, Away.Between(now, now.AddYears(-40)));
        Assert.Equal(0, Away.Between(now, DateTime.MinValue));
        Assert.Equal(Away.Most, Away.Between(now, now.AddYears(400)));
        Assert.Equal(Away.Most, Away.Between(now, DateTime.MaxValue));
        Assert.Equal(24, Away.Between(now, now.AddDays(1)), 6);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Ground_is_moved_and_never_made(int seed)
    {
        Land land = StrandTests.Hill();
        for (int i = 0; i < 400; i++) land.Step();
        FlowGrid g = land.Grid;
        var rng = Rng.For((ulong)seed, "laying");
        long Ground() => g.GroundUnits() + g.SiltUnits() + g.SpilledSiltUnits;
        long all = Ground(), fluid = g.FluidUnits(), moved = 0;
        for (int round = 0; round < 60; round++)
        {
            Vector2 at = new(rng.Range(-17f, 17f), rng.Range(-17f, 17f)), half = new(rng.Range(0.1f, 6f), rng.Range(0.1f, 6f));
            float level = rng.Range(6f, 15f);
            int which = round;
            long units = land.Lay(at - half, at + half, s => (Math.Abs((int)(3f * s.X) + 2 * (int)(5f * s.Z) + which) % 5) switch
            {
                0 => s.As,
                1 => Ask.To(level),
                2 => new(s.Ground, s.Ground - 1.5f, s.Ground),
                3 => new(s.Ground, s.Ground, s.Ground + 0.7f),
                _ => Ask.To(level - 30f, s.X)
            }, over: round % 3 == 0);
            moved += units;
            Assert.Equal(all, Ground());
            Assert.Equal(fluid, g.FluidUnits());
            Assert.Equal(0, land.Unaccounted);
        }
        Assert.True(moved > 1_000_000);
        Assert.Equal(land.Fingerprint(), LandFile.Read(LandFile.Write(land)).Fingerprint());
        for (int i = 0; i < 300; i++) land.Step();
        Assert.Equal(0, land.Unaccounted);
    }

    [Fact]
    public void If_there_is_too_little_the_first_gets_all_of_it()
    {
        var g = new FlowGrid(48, 48);
        g.SetGround((_, _) => 10f);
        var land = new Land(g);
        // One piece to be dug, and two to be filled, each as big as the first.
        land.Lay(new(-9f, -2f), new(9f, 2f), s => MathF.Abs(s.Z) > 1.01f ? s.As : MathF.Abs(s.X + 6f) < 1.01f ? Ask.To(9f) :
            MathF.Abs(s.X) < 1.01f ? Ask.To(11f, 2f) : MathF.Abs(s.X - 6f) < 1.01f ? Ask.To(11f, 1f) : s.As);
        Assert.Equal(9f, land.GroundAt(-6f, 0f), 0.01f);
        Assert.Equal(10f, land.GroundAt(0f, 0f), 0.01f);
        Assert.Equal(11f, land.GroundAt(6f, 0f), 0.01f);
        Assert.Equal(0, land.Unaccounted);
    }

    /// <summary>The same hollow, in which somebody has settled who lives in this way.</summary>
    private static Saved Settled(HabitAtWater how)
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 1);
        p.Fray.Silts.Wake();
        var hand = new BankHand(how);
        for (int i = 0; i < 41 * 30; i++) p.Let(hand.Decide);
        return Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, false);
    }

    private static Playing Open(Saved place)
    {
        var p = new Playing(place.Shard.Land, 0f, 0f, weight: 0f);
        place.Restore(p.Fray, false);
        return p;
    }

    [Theory]
    [InlineData(HabitAtWater.Fill, Shape.Basin)]
    [InlineData(HabitAtWater.Skim, Shape.Beds)]
    [InlineData(HabitAtWater.Empty, Shape.Hill)]
    public void Each_makes_something_else_of_its_ground_and_lives_on_as_before(HabitAtWater how, Shape shape)
    {
        Saved was = Settled(how);
        House before = Assert.Single(Open(Again(was)).Fray.Silts.Banks);
        Assert.Null(before.Works);
        float Above(House h, Land land) => land.GroundAt(h.Home.X, h.Home.Y) - before.Ground;
        long fluid = was.Shard.Land.Grid.FluidUnits();
        float last = 0f;
        foreach (double hours in (ReadOnlySpan<double>)[5.0 / 60, 24, 72, 21 * 24, Away.Most])
        {
            Saved now = Tide.Age(Again(was), hours)!;
            Assert.Equal(0, now.Shard.Land.Unaccounted);
            var p = Open(Again(now));
            Assert.Equal(now.People, Fields.Write(s => p.Fray.Keep(s, false)));
            // Somebody else may have come since. The first are still there.
            House h = p.Fray.Silts.Banks[0];
            Assert.True(h.Life == before.Life, $"{how} after {hours} h: {h.Life}, {h.Works?.Kind} {h.Works?.Laid} {h.Works?.Spread} {h.Works?.Tills}, deep {h.Deep}, over {now.Shard.Land.DepthAt(h.Pool.X, h.Pool.Y)}");
            Assert.Equal((before.Home, before.Life, House.Courses), (h.Home, h.Life, h.Built));
            Assert.True(h.Works is { } works && works.Kind == shape && (works.Laid > last || hours > 1000), $"{how} after {hours} h: {h.Works?.Kind} {h.Works?.Laid}");
            Assert.InRange(h.Works!.Laid, last, h.Ripe);
            last = h.Works.Laid;
            // Beds in a hand's depth of fluid give hardly any ground.
            if (hours >= 24) Assert.True(Above(h, now.Shard.Land) > (shape == Shape.Beds ? 0.15f : 0.5f), $"{how} after {hours} h: {Above(h, now.Shard.Land)} m");
            Assert.True(now.Shard.Land.DepthAt(h.Home.X, h.Home.Y) < 0.1f);
            Assert.False(h.Sings);
        }
        Assert.True(last > 0.8f);
        Assert.Equal(fluid, was.Shard.Land.Grid.FluidUnits());
    }

    [Fact]
    public void Nothing_heaped_up_stays_where_much_comes_down()
    {
        Saved dry = Tide.Age(Settled(HabitAtWater.Fill), 72)!;
        House before = Open(Again(dry)).Fray.Silts.Banks[0];
        float high = dry.Shard.Land.GroundAt(before.Home.X, before.Home.Y);
        Assert.InRange(before.Works!.Heaped, 0.7f, 1f);
        Assert.True(before.Works.Tills && before.Works.Spread > 0.5f);
        // Right at the edge, so that hardly any of it gets to where they live.
        Saved soaked = Again(dry);
        soaked.Shard.Land.Falls.Add(new Fall(15f, 0f, 0.9f, 6L * 429497 * 10));
        Saved later = Tide.Age(soaked, 72)!;
        Land land = later.Shard.Land;
        House now = Open(Again(later)).Fray.Silts.Banks[0];
        Assert.Equal((before.Home, false), (now.Home, now.Sings));
        Assert.InRange(now.Works!.Heaped, 0f, 0.1f);
        Assert.InRange(land.GroundAt(now.Home.X, now.Home.Y), high - 3f, high - 0.3f);
        Assert.Equal(0, land.Unaccounted);
    }

    /// <summary>A slope with low hills on it. What comes down at the top runs off over the lower edge, and stays hardly anywhere.</summary>
    private static Land Slope()
    {
        var g = new FlowGrid(128, 128);
        float cell = g.Settings.CellSize;
        g.SetGround((i, j) => (i - 63.5f) * cell is var x && (j - 63.5f) * cell is var z ? 16f - 0.13f * z + 1.6f * MathF.Cos(0.35f * x) * MathF.Cos(0.3f * z) : 0f);
        return new Land(g);
    }

    [Fact]
    public void Where_it_all_runs_through_they_go_down_and_stay_dry()
    {
        var p = new Playing(Slope(), 0f, 0f, weight: 0f);
        p.Land.Falls.Add(new Fall(0f, -18f, 1.2f, 9L * 429497 * 10));
        p.Fray.Silts.Wake();
        // First they settle there.
        Saved was = Tide.Age(Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, false), 0.1)!;
        Assert.True(Soil.Of(was.Shard.Land).Runs);
        IReadOnlyList<House> before = Open(Again(was)).Fray.Silts.Banks;
        Saved now = Tide.Age(Again(was), 72)!;
        Playing q = Open(Again(now));
        Assert.Equal(now.People, Fields.Write(s => q.Fray.Keep(s, false)));
        float[] then = [.. before.Select(h => now.Shard.Land.GroundAt(h.Home.X, h.Home.Y))], down = [.. before.Select((h, i) => was.Shard.Land.GroundAt(h.Home.X, h.Home.Y) - then[i])];
        Assert.True(down.Count(d => d > 0.4f) >= 3 && down.Max() > 2f, string.Join(" ", down));
        foreach (House h in before)
        {
            Assert.Equal(Shape.Hollow, q.Fray.Silts.Banks.Single(b => b.Home == h.Home).Works!.Kind);
            Assert.True(now.Shard.Land.DepthAt(h.Home.X, h.Home.Y) < 0.2f);
        }
        Assert.Equal(0, now.Shard.Land.Unaccounted);
        // Once hardly anything comes down any more, nobody stays down there, and nobody moves away either.
        now.Shard.Land.Falls.Clear();
        Saved dry = Tide.Age(now, 72)!;
        IReadOnlyList<House> after = Open(dry).Fray.Silts.Banks;
        Assert.DoesNotContain(after, h => h.Works is { Kind: Shape.Hollow });
        for (int i = 0; i < before.Count; i++)
        {
            Assert.Contains(after, h => h.Home == before[i].Home);
            Assert.True(dry.Shard.Land.GroundAt(before[i].Home.X, before[i].Home.Y) > then[i] + 0.5f);
        }
        Assert.Equal(0, dry.Shard.Land.Unaccounted);
    }

    [Theory, InlineData(1.0), InlineData(6.0)]
    public void The_many_have_no_mound_and_make_room_for_what_there_is(double falls)
    {
        Saved was = JourneyFile.ReadPlace(Data("visit"));
        was.Shard.Land.Falls.Clear();
        was.Shard.Land.Falls.Add(new Fall(0f, 0f, 0.9f, (long)(falls * 4294970)));
        // First it has to run full.
        Saved now = Tide.Age(Tide.Age(was, 0.1)!, 72)!;
        House many = Open(Again(now)).Fray.Silts.Banks[0];
        Assert.True(many.Sings);
        TestContext.Current.TestOutputHelper!.WriteLine($"{Soil.Of(now.Shard.Land)}");
        Assert.Equal(falls < 3 ? Shape.Basin : Shape.Mirror, many.Works!.Kind);
        Assert.Equal((0f, 0f), (many.Works.Rise, many.Works.Heaped));
        Assert.True(many.Works.Laid > 0.7f);
        Assert.Equal(0, now.Shard.Land.Unaccounted);
    }

    [Fact]
    public void Nothing_moves_under_the_feet_of_a_guest()
    {
        var p = Open(Settled(HabitAtWater.Fill));
        House h = p.Fray.Silts.Banks[0];
        p.Fray.Silts.Ripen(72);
        Vector2 feet = h.Home + new Vector2(0.8f, 0.3f);
        float ground = p.Land.GroundAt(feet.X, feet.Y);
        for (int i = 0; i < 12; i++) p.Fray.Silts.Lay(p.Land, 1f / (12 - i), new Spare(feet, ground, 1.5f));
        Assert.True(h.Works!.Laid > 0.85f);
        Assert.Equal(ground, p.Land.GroundAt(feet.X, feet.Y), 0.1f);
        // And nobody is put on a pillar by it, either.
        for (int k = 0; k < 16; k++)
        {
            var (s, c) = MathF.SinCos(k * MathF.Tau / 16f);
            Assert.InRange(p.Land.GroundAt(feet.X + 2f * s, feet.Y + 2f * c) - ground, -1f, 1f);
        }
        Assert.Equal(0, p.Land.Unaccounted);
    }

    [Fact]
    public void Seventh_books_open_with_all_that_is_in_them_and_have_lost_no_time()
    {
        Saved visit = JourneyFile.ReadPlace(Data("visit"));
        var p = Open(visit);
        Assert.Equal(2, p.Fray.Silts.Banks.Count);
        House one = p.Fray.Silts.Banks[0], other = p.Fray.Silts.Banks[1];
        Assert.Equal((23, 7, 4222, 32, true), (one.Loads, one.Built, one.Age, one.Count, one.Sings));
        Assert.Equal((22, 7, 3979, 17, false), (other.Loads, other.Built, other.Age, other.Count, other.Sings));
        Assert.All(p.Fray.Silts.Banks, b => Assert.True(b.Works == null && b.Ripe == 0f));
        Assert.Equal(visit.People, Fields.Write(s => p.Fray.Keep(s, false, Fray.WithChoir)));

        Journey j = JourneyFile.Read(Data("journey"));
        Assert.Equal((1717UL, 8, 9UL, Form.Bowl, 4321.25), (j.Seed, j.Departures, j.From, j.Form, j.Seconds));
        Assert.Equal((0.0, default), (j.Hour, j.Written));
        Assert.Equal([3, 4, 6], j.Past.Select(v => v.Left));
        Assert.All(j.Past, v => Assert.Equal(0.0, v.Hour));
        Assert.Equal((3, 2UL, 8), (j.Strand!.All.Count, j.Strand.Way, j.Strand.Changes));
        j.Here!.Restore(p.Fray, true);
        House bank = Assert.Single(p.Fray.Silts.Banks);
        Assert.Equal((Life.Wells, 128, House.Courses, false), (bank.Life, bank.Loads, bank.Built, bank.Sings));
        foreach (string key in new[] { "free", "caught" })
        {
            Journey air = JourneyFile.Read(Data(key));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(air.Air, Dive.Load(air.Air!, p.Exchange).Save());
        }
        Assert.Equal(j.Past.Select(x => x.Id).Order(), JourneyFile.Names(Data("journey")).Order());

        var written = new DateTime(2027, 1, 1, 3, 4, 5, DateTimeKind.Utc);
        Journey now = JourneyFile.Read(JourneyFile.Write(j with { Hour = 123.5, Written = written, Past = [.. j.Past.Select((v, i) => v with { Hour = 10 * i })] }, 4));
        Assert.Equal((123.5, written), (now.Hour, now.Written));
        Assert.Equal([0.0, 10.0, 20.0], now.Past.Select(v => v.Hour));
        Assert.Equal(j.Past.Select(x => x.Id).Order(), JourneyFile.Names(JourneyFile.Write(now, 5)).Order());
    }

    // ---- whoever comes back -------------------------------------------------------------------------------------

    private static readonly Vector3 Sun = Vector3.Normalize(new(0.5f, 0.6f, -0.4f));

    /// <summary>Somebody closes the book here and now.</summary>
    private static Journey Close(Playing p, Strand? strand = null)
    {
        var here = Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, true);
        var j = new Journey(1, 7, 22, Form.Fen, 0, Passage.Here, p.Seconds, [], [], here, FootingTime.Take(p.Seen, 0.021, false, p.Land.Grid.Steps, new()), null, p.Fray.Origin.Save(),
            Went: new(1, Peopled: true), Depth: Depth.Quarter, Strand: strand);
        return JourneyFile.Read(JourneyFile.Write(j, 18));
    }

    private static Playing Court(HabitAtWater how)
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 1);
        p.Fray.Silts.Wake();
        var hand = new BankHand(how);
        for (int i = 0; i < 41 * 30; i++) p.Let(hand.Decide);
        return p;
    }

    /// <summary>As the game does: whoever has something to look at is there when they have seen it. What they see ends as it has been worked out, to the last bit.</summary>
    private static Playing Resume(Homecoming home)
    {
        while (home.Lapse is { Over: false } lapse) lapse.Step();
        if (home.Lapse is { } seen)
        {
            Assert.Equal(home.Ends, home.Journey.Here!.Shard.Land.Fingerprint());
            var w = new Playing(JourneyFile.ReadPlace(JourneyFile.WritePlace(home.Journey.Here)).Shard.Land, 0, 0);
            home.Journey.Here.Restore(w.Fray, true);
            Assert.Equal(seen.Silts.Banks.Select(b => (b.Home, b.Life, b.Sings, b.Loads, b.Age, b.Ripe, b.Works?.Laid, b.Works?.Heaped, b.Works?.Spread)),
                w.Fray.Silts.Banks.Select(b => (b.Home, b.Life, b.Sings, b.Loads, b.Age, b.Ripe, b.Works?.Laid, b.Works?.Heaped, b.Works?.Spread)));
        }
        var q = new Playing(home.Journey.Here!.Shard.Land, 0, 0);
        home.Journey.Here.Restore(q.Fray, true);
        return q;
    }

    [Theory]
    [InlineData(HabitAtWater.Fill, 24)]
    [InlineData(HabitAtWater.Skim, 72)]
    [InlineData(HabitAtWater.Empty, 21 * 24)]
    [InlineData(HabitAtWater.Fill, Away.Most)]
    public void Whoever_comes_back_has_all_they_had_and_sees_something_new(HabitAtWater how, double hours)
    {
        Playing p = Court(how);
        Foe foe = p.Fray.Add(Kind.Toller, 5f, -9f, 0.7f, awake: true);
        p.For(0.4f);
        House was = p.Fray.Silts.Banks[0];
        long carried = p.Exchange.Carried;
        // Some minutes are nothing, and neither is a clock that runs backwards.
        foreach (double none in (ReadOnlySpan<double>)[0, -500, 5.0 / 60]) Assert.Null(Homecoming.Of(Close(p), none, Sun));
        Journey j = Close(p);
        Homecoming home = Homecoming.Of(j, hours, Sun)!;
        Assert.Equal((j.Seconds, j.Departures, j.Seed), (home.Journey.Seconds, home.Journey.Departures, home.Journey.Seed));
        Playing q = Resume(home);
        Assert.Equal(carried, q.Exchange.Carried);
        Assert.Equal(0, q.Land.Unaccounted);
        Assert.Equal(p.Who.Body.At.X, q.Who.Body.At.X, 1e-3f);
        Assert.Equal(p.Who.Body.At.Z, q.Who.Body.At.Z, 1e-3f);
        Assert.InRange(q.Who.Body.At.Y - p.Who.Body.At.Y, -0.4f, 0.4f);
        Assert.Equal(p.Who.Body.Facing, q.Who.Body.Facing);
        House now = q.Fray.Silts.Banks.Single(b => b.Home == was.Home);
        Assert.Equal((was.Life, false), (now.Life, now.Sings));
        Assert.True(now.Built >= was.Built - 1 && now.Works!.Laid > 0.4f);
        // Nobody stands over them when they open their eyes.
        Foe other = Assert.Single(q.Fray.Foes);
        Assert.Equal((foe.Kind, Mood.Sleeps), (other.Kind, other.Mood));
        Assert.True(Vector3.Distance(other.At, q.Who.Body.At) > 10f);

        // One of the things that have changed is shown, and then they are where they were, in less than ten seconds.
        Assert.NotEmpty(home.Sights);
        Greeting greeting = home.Greeting!;
        Assert.Contains(greeting.Sight, home.Sights);
        Vector3 head = q.Who.Body.At + new Vector3(0f, 1.3f, 0f), eye = head + new Vector3(0f, 6f, -14f);
        int steps = 0;
        float last = float.MaxValue, rushes = 0f;
        for (Vector3 before = default; !greeting.Over; steps++)
        {
            // As fast as it is to be heard is as fast as it goes by.
            float gone = greeting.Gone, rush = greeting.Rush;
            rushes = MathF.Max(rushes, rush);
            var (from, to, wide) = greeting.Look(q.Seen, eye, head, 50f, 0f);
            Assert.True(!q.Seen.Has(from.X, from.Z) || from.Y > q.Seen.GroundAt(from.X, from.Z) + 0.9f);
            Assert.InRange(wide, 20f, 50.1f);
            if (steps > 0) Assert.True(Vector3.Distance(from, before) < 0.6f, $"{steps}: {Vector3.Distance(from, before)} m in one step");
            (before, last) = (from, Vector3.Distance(from, eye) + Vector3.Distance(to, head));
            greeting.Step(default, default);
            Assert.Equal(greeting.Gone - gone, rush * 1.5f / (2.7f * 120f), 2e-4f);
            Assert.True(steps < 1200);
        }
        Assert.True(rushes > 0.99f && greeting.Rush == 0f && greeting.Gone == 1f);
        Assert.InRange(steps / 120f, 4f, 8f);
        Assert.True(last < 0.05f, $"{last} m from where it goes on");
        // Whoever cannot wait is there at once.
        greeting = Homecoming.Of(Close(p), hours, Sun)!.Greeting!;
        for (steps = 0; !greeting.Over; steps++) greeting.Step(steps > 30 ? new Wish(new Vector2(0f, 1f)) : default, default);
        Assert.InRange(steps, 31, 100);
        // If everything has taken long until now, they see it for a shorter time, but never so short that nobody knows what it was. And all of it has gone by before they look away.
        foreach (var (within, takes) in (ReadOnlySpan<(float, float)>)[(60f, Greeting.Looks + Greeting.Comes), (4f, 4f), (-3f, Greeting.Glances + Greeting.Comes)])
        {
            greeting = Homecoming.Of(Close(p), hours, Sun)!.Greeting!;
            greeting.Within(within);
            float seen = 0f;
            for (steps = 0; !greeting.Over; steps++)
            {
                greeting.Step(default, default);
                if (greeting.Back == 0f) seen = greeting.Gone;
            }
            Assert.Equal(takes, steps / 120f, 0.03f);
            Assert.Equal(1f, seen);
        }
        // And it goes on from there as from any other place.
        q.For(3f);
        Playing copy = Resume(new Homecoming(Close(q), [], null));
        Assert.Equal(q.Land.Fingerprint(), copy.Land.Fingerprint());
        Assert.Equal(0, q.Land.Unaccounted);
    }

    [Theory, InlineData(5), InlineData(24), InlineData(21 * 24)]
    public void What_they_have_planted_stands_on_their_beds_and_there_is_more_of_it_later(double hours)
    {
        Playing p = Open(Tide.Age(Settled(HabitAtWater.Skim), hours)!);
        House h = Assert.Single(p.Fray.Silts.Banks);
        Groundwork works = h.Works!;
        Assert.Equal(Shape.Beds, works.Kind);
        var places = new Vector3[Groundwork.Grown];
        int many = works.Grows(places), dry = 0;
        Assert.InRange(many, hours < 24 ? 0 : hours < 72 ? 12 : 40, Groundwork.Grown);
        for (int i = 0; i < many; i++)
        {
            Assert.InRange(places[i].Y, 0.25f, 1f);
            Assert.True(Vector2.Distance(works.At, new(places[i].X, places[i].Z)) <= works.Sown);
            if (works.Bears(p.Land.GroundAt(places[i].X, places[i].Z), p.Land.DepthAt(places[i].X, places[i].Z))) dry++;
        }
        Assert.True(2 * dry >= many, $"{dry} of {many}");
    }

    [Fact]
    public void Somebody_who_has_not_come_down_yet_has_missed_nothing()
    {
        Playing p = Court(HabitAtWater.Skim);
        p.Fray.Origin.Begin(3);
        Assert.Null(Homecoming.Of(Close(p), 24, Sun));
    }

    [Fact]
    public void Seventh_books_have_gone_on_as_well()
    {
        Journey j = JourneyFile.Read(Data("journey")), twin = JourneyFile.Read(Data("journey"));
        var p = new Playing(twin.Here!.Shard.Land, 0f, 0f);
        twin.Here.Restore(p.Fray, true);
        Homecoming home = Homecoming.Of(j, 72, Sun)!;
        Playing q = Resume(home);
        Assert.Equal(p.Exchange.Carried, q.Exchange.Carried);
        Assert.Equal(p.Who.Slope.Total, q.Who.Slope.Total);
        Assert.Equal(j.Strand!.Save(), home.Journey.Strand!.Save());
        Assert.Equal(j.Past.Select(v => v.Id), home.Journey.Past.Select(v => v.Id));
        Assert.Contains(q.Fray.Silts.Banks, b => b.Home == p.Fray.Silts.Banks[0].Home);
        Assert.Equal(0, q.Land.Unaccounted);
    }

    [Fact]
    public void What_is_left_to_do_is_done_under_ones_eyes()
    {
        Saved was = Tide.Age(Settled(HabitAtWater.Fill), 72)!;
        Playing p = Open(was), twin = Open(Again(was));
        House h = p.Fray.Silts.Banks[0];
        float begun = h.Works!.Laid;
        Assert.InRange(begun, 0.5f * h.Ripe, 0.95f * h.Ripe);
        Playing? copy = null;
        for (int i = 0; i < 30 * 30; i++)
        {
            p.Step(default);
            if (i == 75) copy = Open(Again(Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, false)));
            else copy?.Step(default);
        }
        Assert.Equal(h.Ripe, h.Works.Laid, 1e-3f);
        Assert.Equal(h.Ripe, copy!.Fray.Silts.Banks[0].Works!.Laid, 1e-3f);
        Assert.Equal(0, p.Land.Unaccounted);
        Assert.Equal(0, copy.Land.Unaccounted);
        // Nothing more comes of it while somebody is there, and whoever is there is not buried or dropped.
        float ripe = h.Ripe;
        p.For(5f);
        Assert.Equal(ripe, h.Ripe);
        Assert.True(twin.Fray.Silts.Banks[0].Works!.Laid < h.Works.Laid);
    }

    [Fact]
    public void After_days_they_go_about_it_gently_until_it_has_come_back()
    {
        Playing p = Court(HabitAtWater.Fill);
        p.Fray.Welcome(71);
        Assert.Equal(0f, p.Fray.Ease);
        p.Fray.Welcome(Away.Long);
        Assert.Equal(1f, p.Fray.Ease);
        // Walking about does not wear it off.
        p.For(4f);
        Assert.Equal(1f, p.Fray.Ease);
        Foe foe = p.Fray.Add(Kind.Toller, 0f, 3f, 0.7f, awake: true);
        p.For(5f);
        Assert.InRange(p.Fray.Ease, 0.8f, 0.99f);
        Playing q = Resume(new Homecoming(Close(p), [], null));
        Assert.Equal(p.Fray.Ease, q.Fray.Ease);
        Assert.Equal(foe.Mood, q.Fray.Foes[0].Mood);
    }

    [Fact]
    public void They_are_asked_again_only_what_they_do_not_do_by_themselves()
    {
        var known = new Preferences(new Bindings(new Dictionary<Act, Source[]>()));
        foreach (Act act in Hinting.Told) known.Known.Add(act);
        var hints = new Hinting(known);
        var stands = new Doings(Stands: true, Moves: false, Wet: false, Weight: 0.5f);
        for (int i = 0; i < 60 * 120; i++) { hints.Step(1f / 120f, stands); Assert.Null(hints.Now); }
        hints.Remind();
        Assert.Equal(Hinting.Told.Length, known.Known.Count);
        // They walk off at once, so nobody tells them how. Jumping they have forgotten.
        Assert.True(hints.Learn(Act.Up));
        Assert.False(hints.Learn(Act.Up));
        Act? shown = null;
        for (int i = 0; i < 20 * 120 && shown == null; i++) { hints.Step(1f / 120f, stands with { Moves = true }); shown = hints.Now; }
        Assert.Equal(Act.Jump, shown);
        Assert.True(hints.Learn(Act.Jump));
        Assert.Null(hints.Now);
    }

    [Fact]
    public void Where_nothing_can_be_seen_nothing_is_shown()
    {
        // A house at the bottom of a shaft.
        var g = new FlowGrid(96, 96);
        float cell = g.Settings.CellSize;
        g.SetGround((i, j) => MathF.Abs(i - 48) * cell < 2f && MathF.Abs(j - 48) * cell < 2f ? 5f : 30f);
        SeenLand seen = SeenLand.Of(new Land(g));
        Assert.Null(Greeting.Of(seen, seen, [new Sight(0, new(0f, 5f, 0f), 4f, 1f)], new(10f, 30f, 10f), 0f, Sun));
        Assert.NotNull(Greeting.Of(seen, seen, [new Sight(0, new(0f, 5f, 0f), 4f, 1f), new Sight(1, new(-9f, 30f, 3f), 4f, 0.3f)], new(10f, 30f, 10f), 0f, Sun));
        Assert.Null(Greeting.Of(seen, seen, [new Sight(1, new(-9f, 30f, 3f), 4f, 0.05f)], new(10f, 30f, 10f), 0f, Sun));
    }
}
