using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class StrandTests
{
    private static byte[] Data(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + ".land"));

    private static float Rise(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>A round hill with a spring on top, and a wall around it that lets go on one side only.</summary>
    internal static Land Hill(float rate = 3f)
    {
        var g = new FlowGrid(96, 96);
        float cell = g.Settings.CellSize;
        g.SetGround((i, j) =>
        {
            float x = (i - 47.5f) * cell, z = (j - 47.5f) * cell, far = MathF.Max(MathF.Abs(x), MathF.Abs(z));
            float inner = 12f - 0.006f * (x * x + z * z), open = z > 0f ? MathF.Exp(-(x * x) / 9f) : 0f;
            return inner + (13f - 2.6f * open - inner) * Rise(12f, 14f, far) * Rise(17.5f, 15.5f, far);
        });
        var land = new Land(g);
        land.Springs.Add(new Spring(0f, 0f, 1.5f, land.PerStep(rate)));
        return land;
    }

    /// <summary>A tilted field, on which water runs straight on from wherever it comes down.</summary>
    private static Land Field()
    {
        var g = new FlowGrid(96, 96);
        g.SetGround((i, j) => 12f - 0.035f * j + 0.12f * MathF.Sin(0.9f * i));
        return new Land(g);
    }

    private static Saved Of(Land land, ulong seed)
    {
        var p = new Playing(land, 0f, 0f, weight: 0f);
        return Saved.Take(new Shard(land, seed, Form.Bowl, 1), p.Fray, false);
    }

    private static Saved Again(Saved place) => JourneyFile.ReadPlace(JourneyFile.WritePlace(place));

    [Fact]
    public void What_comes_from_above_is_counted_to_the_unit_and_goes_on_after_a_quit()
    {
        Land land = TestLand.HillAndHollow(96, 5);
        var p = new Playing(land, 3f, -2f, weight: 0.4f);
        land.Falls.Add(new Fall(4f, 5f, 1.3f, land.Grid.UnitsOf(31.7), land.Grid.UnitsOf(2.3), true));
        land.Falls.Add(new Fall(-6f, 1f, 0.9f, 1234567));
        long all = p.Everything, solid = land.Grid.GroundUnits() + land.Grid.SiltUnits() + land.Grid.SpilledSiltUnits;
        Land? copy = null;
        for (int i = 0; i < 2 * Fall.Turn; i++)
        {
            if (i == 217) copy = LandFile.Read(LandFile.Write(land));
            land.Step();
            copy?.Step();
            Assert.Equal(all, p.Everything);
        }
        Assert.Equal(2 * (land.Falls[0].Units + land.Falls[1].Units), land.RainedUnits);
        Assert.Equal(2 * land.Falls[0].Silt, land.RainedSiltUnits);
        Assert.Equal(solid + land.RainedSiltUnits, land.Grid.GroundUnits() + land.Grid.SiltUnits() + land.Grid.SpilledSiltUnits);
        Assert.True(land.Flights.Units > 0);
        Assert.Equal(0, land.Unaccounted);
        Assert.Equal(land.Fingerprint(), copy!.Fingerprint());
        Assert.Equal(land.Fingerprint(), LandFile.Copy(land).Fingerprint());
    }

    [Fact]
    public void Whoever_stands_under_it_gets_it()
    {
        Land land = BankHand.Court(2);
        var p = new Playing(land, 0f, -6f, weight: 0.2f);
        Sinker pot = land.Sinkers.Add(3f, 6f, 1.2f, 1.8f, 12f, 0.5f);
        land.Falls.Add(new Fall(0f, -6f, 1f, land.Grid.UnitsOf(40)));
        land.Falls.Add(new Fall(3f, 6f, 0.9f, land.Grid.UnitsOf(40)));
        long all = p.Everything, held = pot.Held;
        float weight = p.Exchange.Weight;
        // Whoever draws opens up, and takes what comes instead of being pushed about by it.
        p.For(5f, new Wish(default, Draw: 1f));
        Assert.Equal(all, p.Everything);
        Assert.True(p.Exchange.Weight > weight + 0.05f);
        Assert.True(pot.Held > held);
    }

    [Fact]
    public void Nothing_that_leaves_a_rim_is_lost_or_counted_twice_on_the_way_down()
    {
        var strand = new Strand();
        for (ulong n = 1; n <= 5; n++) Assert.True(strand.Tie(Mooring.Of(Hill(), n, 100), strand.All.Count - 1));
        Assert.False(strand.Tie(Mooring.Of(Hill(), 3, 1), 0));
        strand.Push(1, 12f);
        strand.Push(2, -9f);
        strand.Push(4, 99f);
        Assert.Equal(Strand.Far, strand.All[4].Slide);
        for (int i = 0; i < 5; i++)
            strand.Measured(i, strand.All[i] with { Steady = [.. Enumerable.Range(0, 40).Select(k => new Spill(18f * MathF.Sin(k * 0.157f), 18f * MathF.Cos(k * 0.157f), 5000 + 77 * k * (i + 1), k, k == 9))] });
        long let = strand.All.Sum(m => m.Steady.Sum(s => s.Units)), met = 0, missed = 0;
        for (int i = 0; i < 5; i++)
        {
            List<Fall> falls = strand.On(i);
            Assert.True(falls.Count <= Strand.MostFalls);
            Assert.All(falls, f => Assert.True(strand.All[i].Under(new(f.X, f.Y))));
            met += falls.Sum(f => f.Units);
            // Of what meets no other land, a little still runs down along the thread to the next.
            missed += strand.All[i].Steady.Where(s => strand.Below(i, new(s.X, s.Y)).Which < 0).Sum(s => s.Units - (i < 4 ? s.Units / Strand.Clings : 0));
            if (i > 0) Assert.True(falls.Sum(f => f.Units) >= strand.All[i - 1].Steady.Sum(s => s.Units / Strand.Clings));
        }
        Assert.Equal(let, met + missed);
        Assert.True(met > 0 && missed > 0);
        Strand copy = Strand.Load(strand.Save());
        Assert.Equal(strand.Save(), copy.Save());
        for (int i = 0; i < 5; i++) Assert.Equal(strand.On(i), copy.On(i));
        // Changing places changes what comes down, and everything from there on has to be looked at again.
        for (int i = 0; i < 5; i++) strand.Measured(i, strand.All[i] with { Due = false });
        var before = strand.On(3);
        Assert.True(strand.Swap(2));
        Assert.Equal(2, strand.FirstDue);
        Assert.NotEqual(before, strand.On(3));
        Assert.Equal(100, strand.Loosen(0));
        Assert.Equal(4, strand.All.Count);
        Assert.Empty(strand.On(0));
    }

    internal static (Strand Strand, Dictionary<ulong, Saved> Lands) Three(Action<Land>? change = null)
    {
        var lands = new Dictionary<ulong, Saved> { [1] = Of(Hill(rate: 12f), 1), [2] = Of(Field(), 2), [3] = Of(Field(), 3) };
        var strand = new Strand();
        for (ulong n = 1; n <= 3; n++) strand.Tie(Mooring.Of(lands[n].Shard.Land, n, 10), strand.All.Count - 1);
        void Turn() => strand.Renew(Tide.Run(strand, strand.FirstDue, _ => 0, m => Again(lands[m.Seed]), (m, place) => lands[m.Seed] = Again(place))!);
        Turn();
        if (change != null)
        {
            change(lands[1].Shard.Land);
            strand.Left(1);
        }
        else strand.Left(1);
        Turn();
        Assert.Equal(-1, strand.FirstDue);
        return (strand, lands);
    }

    [Fact]
    public void A_gap_in_an_upper_rim_moves_the_water_on_the_lands_below()
    {
        var (same, still) = Three();
        var (again, twice) = Three();
        Assert.Equal(same.Save(), again.Save());
        for (ulong n = 1; n <= 3; n++) Assert.Equal(still[n].Shard.Land.Fingerprint(), twice[n].Shard.Land.Fingerprint());
        // Somebody breaks through the wall on the other side.
        var (other, changed) = Three(land => { for (int i = 0; i < 9; i++) for (int k = 0; k < 5; k++) land.Dent(12.5f + k, 0f, 1.7f, 0.5f); });
        Assert.True(same.On(1).Sum(f => f.Units) > 1000000);
        Fall was = same.On(1)[0], now = other.On(1).MaxBy(f => f.X);
        Assert.True(now.X > was.X + 3f, $"{was} {now}");
        Land a = still[2].Shard.Land, b = changed[2].Shard.Land;
        int differ = 0;
        for (int y = 0; y < a.Grid.Height; y++)
            for (int x = 0; x < a.Grid.Width; x++)
            {
                int i = a.Grid.At(x, y);
                if (a.Grid.Depth[i] > 0.05f != b.Grid.Depth[i] > 0.05f) differ++;
            }
        Assert.True(differ > 150, $"{differ} cells");
        Assert.NotEqual(still[3].Shard.Land.Fingerprint(), changed[3].Shard.Land.Fingerprint());
        Assert.All(changed.Values, v => Assert.Equal(0, v.Shard.Land.Unaccounted));
    }

    [Fact]
    public void A_pot_and_a_bucket_thrown_over_the_rim_arrive_below_once()
    {
        long poured = 0;
        var (strand, lands) = Three(land =>
        {
            Sinker pot = land.Sinkers.Add(0f, 14f, 1.1f, 1.6f, 9f, 0.7f);
            pot.At = new Vector3(0f, pot.At.Y + 2f, 19.5f);
            poured = land.Pour(15.2f, 0f, 1f, land.Grid.UnitsOf(30));
        });
        Sinker there = Assert.Single(lands[2].Shard.Land.Sinkers.All);
        Assert.True(lands[1].Shard.Land.Sinkers.All[0].Gone);
        Assert.False(there.Gone);
        Assert.Equal(lands[1].Shard.Land.Sinkers.All[0].Most, there.Most);
        Assert.True(poured > 0);
        strand.Left(1);
        strand.Renew(Tide.Run(strand, 0, _ => 0, m => Again(lands[m.Seed]), (m, place) => lands[m.Seed] = Again(place))!);
        Assert.Single(lands[2].Shard.Land.Sinkers.All);
    }

    /// <summary>It may have to stop on its way down because somebody is about to land. A pot that is falling has to arrive first, and what has been poured over the rim arrives later.</summary>
    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void Whoever_stops_halfway_down_and_goes_on_later_finds_the_same(bool pot, int parts)
    {
        (Strand Strand, Dictionary<ulong, Saved> Lands, int Parts) Down(bool stops)
        {
            var (strand, lands) = Three();
            lands[1] = Again(lands[1]);
            Land top = lands[1].Shard.Land;
            top.Pour(15.2f, 0f, 1f, top.Grid.UnitsOf(30));
            if (pot) top.Sinkers.Add(0f, 14f, 1.1f, 1.6f, 9f, 0.7f).At = new Vector3(0f, top.GroundAt(0f, 14f) + 2f, 19.5f);
            strand.Left(1);
            Tide.Burst[] wave = [];
            int many = 0;
            while (strand.FirstDue is >= 0 and var from)
            {
                List<(ulong Seed, Saved Place)> fresh = [], kept = [];
                Strand? there = null;
                Tide.Run(strand, from, _ => 0, m => Again(lands[m.Seed]), (m, place) => fresh.Add((m.Seed, Again(place))), () => stops && there != null,
                    (now, rest) => (there, wave, kept) = (now, rest, [.. fresh]), wave);
                foreach (var (seed, place) in kept) lands[seed] = place;
                strand.Renew(there!, [.. kept.Select(k => k.Seed)]);
                many++;
            }
            return (strand, lands, many);
        }
        var (all, whole, once) = Down(false);
        var (again, bits, often) = Down(true);
        Assert.Equal((1, parts), (once, often));
        for (ulong n = 1; n <= 3; n++) Assert.Equal(whole[n].Shard.Land.Fingerprint(), bits[n].Shard.Land.Fingerprint());
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(all.All[i].Steady, again.All[i].Steady);
            Assert.Equal(all.All[i].Counted, again.All[i].Counted);
        }
        // And what was poured did get there.
        Assert.NotEqual(Three().Lands[2].Shard.Land.Fingerprint(), whole[2].Shard.Land.Fingerprint());
        if (pot) Assert.Single(bits[2].Shard.Land.Sinkers.All);
    }

    [Fact]
    public void Sixth_books_open_without_a_strand_and_keep_their_people()
    {
        Journey j = JourneyFile.Read(Data("journey-v6"));
        Assert.Null(j.Strand?.All.FirstOrDefault());
        Assert.Equal(2, j.Past.Length);
        Assert.Equal(812.5, j.Seconds);
        var v = JourneyFile.ReadPlace(Data("visit-v6"));
        Assert.Empty(v.Shard.Land.Falls);
        var p = new Playing(v.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        House bank = Assert.Single(p.Fray.Silts.Banks);
        Assert.Equal(Life.Reeds, bank.Life);
        Assert.Equal(House.Courses, bank.Built);
        j.Here!.Restore(p.Fray, true);
        Assert.Single(p.Fray.Silts.Banks);
        foreach (string key in new[] { "free", "caught" })
        {
            Journey air = JourneyFile.Read(Data(key + "-v6"));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(air.Air, Dive.Load(air.Air!, p.Exchange).Save());
        }
        Journey now = JourneyFile.Read(JourneyFile.Write(j with { Strand = Three().Strand }, 4));
        Assert.Equal(3, now.Strand!.All.Count);
        Assert.Equal(j.Past, now.Past);
        Assert.Equal(j.Past.Select(x => x.Id).Order(), JourneyFile.Names(JourneyFile.Write(now, 5)).Order());
        Assert.Equal(j.Past.Select(x => x.Id).Order(), JourneyFile.Names(Data("journey-v6")).Order());
    }

    [Fact]
    public void Only_what_none_of_the_four_generations_needs_is_swept_away()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trial-" + Guid.NewGuid().ToString("N"));
        try
        {
            var journal = new Journal(dir);
            Saved place = Of(BankHand.Court(1), 7);
            Visit[] all = [.. Enumerable.Range(0, 7).Select(i => new Visit(Guid.NewGuid(), 7, Form.Bowl, i, 0))];
            bool There(int i) => File.Exists(Path.Combine(dir, $"{all[i].Id:N}.dat"));
            void Save(int i) => journal.Save(new(8, i, 7, Form.Bowl, 2, Passage.Approaching, i, [all[i]], [1], null, null, [3]));
            for (int i = 0; i < 6; i++)
            {
                journal.Store(all[i], place);
                Save(i);
            }
            journal.Store(all[6], place);
            File.WriteAllBytes(Path.Combine(dir, Guid.NewGuid().ToString("N") + ".dat.new"), [1, 2]);
            Assert.Equal(3, journal.Sweep([all[5]]));
            Assert.Equal([false, false, true, true, true, true, true], Enumerable.Range(0, 7).Select(There));
            Assert.Equal(5, new Journal(dir).Open()!.Departures);
            // One that cannot be read may have needed anything.
            File.WriteAllBytes(Path.Combine(dir, "2.dat"), [0, 1, 2]);
            var other = new Journal(dir);
            Assert.Equal(4, other.Open()!.Departures);
            Assert.Equal(0, other.Sweep([all[4]]));
            Assert.True(There(2));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
