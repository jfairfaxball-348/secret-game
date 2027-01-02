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

public class JourneyTests
{
    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));

    private static Journey Take(Shard shard, Playing p, int tick)
    {
        var here = Saved.Take(shard, p.Fray, true);
        var feet = FootingTime.Take(p.Seen, 0.019, false, p.Land.Grid.Steps, new MemoryStream());
        return new(73, 16, shard.Seed, shard.Form, 2, Passage.Here, tick / 30.0, [], [], here, feet, null);
    }

    private static Playing Open(Journey j)
    {
        Shard shard = j.Here!.Shard;
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y);
        j.Feet!.Restore(p.Seen);
        j.Here.Restore(p.Fray, true);
        return p;
    }

    private static void Same(Playing a, Playing b)
    {
        Assert.Equal(a.Who.Body.At, b.Who.Body.At);
        Assert.Equal(a.Who.Body.Speed, b.Who.Body.Speed);
        Assert.Equal(a.Land.Fingerprint(), b.Land.Fingerprint());
        Assert.Equal(a.Everything, b.Everything);
        Assert.Equal(State(a), State(b));
    }

    [Theory, InlineData(1), InlineData(6), InlineData(17)]
    public void A_fight_continues_to_the_bit_including_queued_orders_and_their_recipients(int seed)
    {
        var land = TestLand.HillAndHollow(96, (ulong)seed);
        Shard shard = new(land, (ulong)seed, Form.Spine, 1);
        Playing live = new(land, 0f, 0f, weight: 0.72f);
        for (int k = 0; k < 6; k++) live.Fray.Add((Kind)(k % 3), (k - 2.5f) * 2, 4 - k, awake: true);
        Playing? other = null;
        var rng = new Rng((ulong)seed);
        for (int i = 0; i < 430; i++)
        {
            if (i % 53 == 11)
            {
                Journey j = Take(shard, live, i);
                byte[] data = JourneyFile.Write(j, 23);
                Assert.Equal(23, JourneyFile.Serial(data));
                Journey saved = JourneyFile.Read(data);
                other = Open(saved);
                Same(live, other);
                Assert.Equal(saved.Seconds, j.Seconds);
                Assert.Equal(0.019, saved.Feet!.Clock);
            }
            var pressed = i % 11 == 0 ? (Deeds)(1 << rng.Next(5)) : Deeds.None;
            var wish = new Wish(new Vector2(rng.Range(-1, 1), rng.Range(-1, 1)), pressed, pressed,
                Pour: i % 75 < 37 ? 0.85f : 0f, Draw: i % 75 >= 37 ? 1f : 0f);
            live.Step(wish);
            if (other == null) continue;
            other.Step(wish);
            if (i % 8 == 0 || i == 429) Same(live, other);
            if (live.Fray.Lost && live.Who.Body.Since > 0.4f)
                foreach (var p in new[] { live, other }) p.Who.Begin(new(0, 15, 0));
        }
    }

    /// <summary>The same for those further down, each of whom keeps more of its own than the ones above: rings, lines, something in the air, something between two stones.</summary>
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void A_fight_further_down_continues_to_the_bit_as_well(int seed)
    {
        Playing live = BelowTests.Brawl((ulong)seed);
        Shard shard = new(live.Land, (ulong)seed, Form.Rings, 1);
        Playing? other = null;
        Rng rng = Rng.For((ulong)seed, "further down");
        var had = new HashSet<string>();
        for (int i = 0; i < 700; i++)
        {
            if (i % 47 == 23)
            {
                other = Open(JourneyFile.Read(JourneyFile.Write(Take(shard, live, i), 23)));
                Assert.Equal(1f, other.Land.Leans);
                foreach (Foe foe in live.Fray.Foes) had.Add($"{foe.Kind} {foe.Mood}");
                Same(live, other);
            }
            Wish wish = i % 9 == 0 ? BelowTests.Anything(rng) : default;
            live.Step(wish);
            if (other == null) continue;
            other.Step(wish);
            if (i % 8 == 0 || i == 699) Same(live, other);
            if (live.Fray.Lost && live.Who.Body.Since > 0.4f)
                foreach (Playing p in new[] { live, other }) p.Who.Begin(new(0, 15, 0));
        }
        Assert.True(had.Count > 9, string.Join(", ", had));
    }

    /// <summary>And for the great one of Quarter with everything that goes round it, whoever has that just now.</summary>
    [Theory, InlineData(1, 0.72f), InlineData(2, 0.34f), InlineData(3, 0.45f)]
    public void A_fight_in_the_middle_of_moons_continues_to_the_bit(int seed, float full)
    {
        Shard shard = Moons.Make((ulong)seed);
        Playing live = new(shard.Land, 0f, -7f, 0.01f, 0.8f, seed: (ulong)seed);
        Haunts.Fill(live.Fray, shard.Haunts[0], shard.Start);
        var great = (Orrery)live.Fray.Great!;
        great.Exchange.Carry(full);
        Playing? other = null;
        Rng rng = Rng.For((ulong)seed, "moons");
        var had = new HashSet<string>();
        for (int i = 0; i < 800; i++)
        {
            if (i % 41 == 23)
            {
                other = Open(JourneyFile.Read(JourneyFile.Write(Take(shard, live, i), 23)));
                had.Add($"{great.Mood} {great.Round}");
                Same(live, other);
                Assert.Equal(great.Moons.ToArray(), ((Orrery)other.Fray.Great!).Moons.ToArray());
            }
            Vector2 to = new(great.At.X - live.Who.Body.At.X, great.At.Z - live.Who.Body.At.Z);
            to /= MathF.Max(to.Length(), 0.1f);
            Wish wish = i % 9 == 0 ? BelowTests.Anything(rng) : new Wish(to * 0.4f, Draw: i % 90 < 40 ? 1f : 0f);
            live.Step(wish);
            if (other == null) continue;
            other.Step(wish);
            if (i % 8 == 0 || i == 799) Same(live, other);
            if (live.Fray.Lost && live.Who.Body.Since > 0.4f)
                foreach (Playing p in new[] { live, other }) p.Who.Begin(new(0, 15, -8f));
        }
        Assert.True(had.Count > 4, string.Join(", ", had));
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void The_first_two_invitations_work_from_where_you_land_even_after_a_quit(int seed)
    {
        var (number, form) = new Voyage((ulong)seed)[0];
        Shard shard = LandMaker.Make(number, form);
        Playing live = new(shard.Land, shard.Start.X, shard.Start.Y, facing: shard.Facing);
        live.For(1.6f);
        long all = live.Everything;
        var copy = Open(JourneyFile.Read(JourneyFile.Write(Take(shard, live, 48), 1)));
        foreach (Playing p in new[] { live, copy })
        {
            Somebody who = p.Who;
            Assert.Equal(Invitation.Fill, who.Aim.Invites(who, p.Fray.Nearest, false, false));
            p.For(0.2f, new Wish(default, Pour: 1f));
            int pot = who.Aim.Into;
            Assert.True(pot >= 0);
            long began = p.Land.Sinkers.All[pot].Held;
            p.For(0.94f, new Wish(default, Pour: 1f));
            p.For(0.5f);
            long filled = p.Land.Sinkers.All[pot].Held;
            Assert.True(filled > began);
            Assert.Equal(Invitation.Lift, who.Aim.Invites(who, p.Fray.Nearest, true, false));
            p.For(0.1f, new Wish(default, Draw: 1f));
            Assert.Equal(pot, who.Aim.Of);
            p.For(0.3f, new Wish(default, Draw: 1f));
            Assert.True(p.Land.Sinkers.All[pot].Held < filled);
            Assert.Equal(all, p.Everything);
        }
        Same(live, copy);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void A_bot_can_catch_the_bell_and_strike_on_a_bank_even_across_both_quits(int seed)
    {
        var (number, form) = new Voyage((ulong)seed)[0];
        Shard shard = LandMaker.Make(number, form);
        var start = shard.Start;
        Playing live = new(shard.Land, start.X, start.Y, weight: 0.33f);
        live.For(0.3f);
        Foe foe = live.Fray.Add(Kind.Toller, start.X, start.Y + 3.2f, awake: true, facing: MathF.PI);
        long all = live.Everything;
        for (int i = 0; i < 60 && foe.Tell < 0.55f; i++) live.Step(default);
        Assert.Equal(Mood.Gathers, foe.Mood);
        Playing Reload() => Open(JourneyFile.Read(JourneyFile.Write(Take(shard, live, (int)live.Land.Grid.Steps), 1)));
        var copy = Reload();
        bool opened = false, struck = false;
        for (int i = 0; i < 54; i++)
        {
            Deeds press = i == 15 ? Deeds.Heavy : Deeds.None;
            var wish = new Wish(default, press, press, Draw: i < 14 ? 1f : 0f);
            var input = wish;
            live.Let(() =>
            {
                struck |= live.Fray.News.Any(t => t.Who == foe.Which && t.What == What.Struck);
                Wish send = input;
                input = input.Again;
                return send;
            });
            copy.Step(wish);
            if (!opened && foe.Mood == Mood.Open)
            {
                Same(live, copy);
                copy = Reload(); // the direct transfer has been ordered, but has not yet run
                opened = true;
            }
        }
        Assert.True(opened);
        Assert.True(struck);
        Assert.Equal(all, live.Everything);
        Same(live, copy);
    }

    [Fact]
    public void The_blow_right_before_a_quit_is_not_given_twice()
    {
        Exchange vessel = new(new Land(new FlowGrid(32, 32)));
        vessel.Carry(0.75f);
        for (ulong seed = 1; seed <= 40; seed++)
        {
            Dive dive = new(seed, 1200f, vessel);
            while (!dive.Done && dive.Blows == 0) dive.Step(default);
            if (dive.Blows == 0) continue;
            Assert.True(dive.Lost > 0 && dive.Broken >= 0);
            Dive resumed = Dive.Load(dive.Save(), vessel);
            Assert.Equal(dive.Save(), resumed.Save());
            for (int step = 0; step < 18000 && !dive.Done; step++)
            {
                var wish = new Wish(Vector2.UnitX, Pour: step < 40 ? 1 : 0, Draw: step is > 50 and < 70 ? 1 : 0);
                dive.Step(wish);
                resumed.Step(wish);
                if (step < 20 || step % 120 == 0) Assert.Equal(dive.Save(), resumed.Save());
            }
            Assert.True(dive.Done);
            Assert.Equal(dive.Save(), resumed.Save());
            return;
        }
        Assert.Fail("No blow to replay.");
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public void Save_in_the_air_on_both_sides_of_the_catch_then_past_contact(int side)
    {
        Voyage v = new(77);
        var (number, form) = v.Below(4, side);
        Shard shard = LandMaker.Make(number, form);
        Vector2 start = shard.Start;
        Playing a = new(shard.Land, start.X, start.Y, weight: 0.61f);
        foreach (var haunt in shard.Haunts) Haunts.Fill(a.Fray, haunt, start);
        var b = Open(JourneyFile.Read(JourneyFile.Write(Take(shard, a, 0), 1)));
        Dive fly = new(Voyage.Air(v[0].Seed), 1200f, a.Exchange);
        Dive? again = null;
        int stops = 0;
        for (int i = 0; i < 18000 && !fly.Done; i++)
        {
            var wish = Diver.Decide(fly, side) with { Pour = i < 75 || fly.Left < 30f ? 0.85f : 0f, Draw = i is > 80 and < 112 ? 1f : 0f };
            fly.Step(wish);
            again?.Step(wish);
            if (i == 49 || i == 237 || stops == 2 && fly.Caught || stops == 3 && fly.Left < 1f)
            {
                if (again != null) Assert.Equal(fly.Save(), again.Save());
                again = Dive.Load(fly.Save(), b.Exchange);
                stops++;
            }
        }
        Assert.Equal(4, stops);
        Assert.True(fly.Done && fly.Caught && fly.Thread > 0);
        Assert.Equal(side, fly.Near);
        Assert.Equal(fly.Save(), again!.Save());
        long total = a.Everything;
        foreach (var (p, d) in new[] { (a, fly), (b, again) })
        {
            Vector3 above = new(start.X, p.Land.GroundAt(start.X, start.Y) + Voyage.High, start.Y);
            d.Arrive(p.Exchange, p.Land, above, new(MathF.Sin(shard.Facing), MathF.Cos(shard.Facing)));
            p.Who.Begin(above, new(0, -d.Speed, 0), shard.Facing);
            Assert.Equal(0, d.Thread);
            Assert.Equal(total - d.Lost, p.Everything);
        }
        b = Open(JourneyFile.Read(JourneyFile.Write(Take(shard.With(b.Land), b, 0), 2)));
        bool contact = false;
        for (int i = 0; i < 170; i++)
        {
            var wish = new Wish(new(0.1f, 0), Draw: i > 120 ? 0.7f : 0);
            a.Step(wish);
            b.Step(wish);
            contact |= a.Who.Body.OnGround;
        }
        Assert.True(contact);
        Same(a, b);
        Assert.Equal(0, b.Land.Unaccounted);
    }

    [Fact]
    public void Four_generations_survive_interrupted_writes_and_damage_in_reverse_order()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "trial-" + Guid.NewGuid().ToString("N"));
        try
        {
            var journal = new Journal(dir);
            Assert.Null(journal.Open());
            for (int i = 1; i <= 9; i++)
                journal.Save(new(8, i, 7, Form.Spine, 2, Passage.Approaching, i, [], [1, 2], null, null, [3, 4]));
            Assert.Equal(4, Directory.GetFiles(dir).Length);
            File.WriteAllBytes(Path.Combine(dir, "2.dat.new"), [0, 1, 2]);
            for (int i = 9; i >= 6; i--)
            {
                var loaded = new Journal(dir).Open()!;
                Assert.Equal(i, loaded.Departures);
                string name = Path.Combine(dir, $"{i % 4}.dat");
                byte[] data = File.ReadAllBytes(name);
                data[i] ^= 1;
                File.WriteAllBytes(name, data);
            }
            Assert.Throws<InvalidDataException>(() => new Journal(dir).Open());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void On_quit_even_the_two_pictures_before_a_pending_step_come_back()
    {
        var land = TestLand.HillAndHollow(96, 17);
        var p = new Playing(land, 0, 0);
        p.For(1.3f, new Wish(Vector2.UnitX, Pour: 1));
        p.Seen.Blend = 0.71f;
        var t = FootingTime.Take(p.Seen, 0.014, true, land.Grid.Steps, new MemoryStream());
        p.Fray.HandOver();
        p.Fray.Act();
        p.Land.Step();
        Shard shard = new(land, 17, Form.Fen, 1);
        var saved = JourneyFile.Read(JourneyFile.Write(Take(shard, p, 39) with { Feet = t }, 1));
        Playing b = Open(saved);
        Assert.True(saved.Feet!.Pending);
        Assert.Equal(land.Grid.Steps - 1, saved.Feet.Step);
        Assert.Equal(p.Seen.Previous, b.Seen.Previous);
        Assert.Equal(p.Seen.Now, b.Seen.Now);
        Assert.Equal(p.Seen.Blend, b.Seen.Blend);
        Same(p, b);
    }
}
