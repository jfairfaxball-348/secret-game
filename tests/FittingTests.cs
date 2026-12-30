using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class FittingTests
{
    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));
    private static Playing Quit(Playing p)
    {
        var here = Saved.Take(new Shard(p.Land, 1, Form.Shell, 1), p.Fray, true);
        var feet = FootingTime.Take(p.Seen, 0, false, p.Land.Grid.Steps, new MemoryStream());
        var j = JourneyFile.Read(JourneyFile.Write(new(1, 0, 1, Form.Shell, 0, Passage.Here, p.Seconds,
            [], [], here, feet, null, p.Fray.Origin.Save()), 1));
        var copy = new Playing(j.Here!.Shard.Land, 0, 0);
        j.Feet!.Restore(copy.Seen);
        j.Here.Restore(copy.Fray, true);
        copy.Fray.Origin.Restore(j.Origin, copy.Who.Bearing);
        Same(p, copy);
        return copy;
    }

    private static void Same(Playing a, Playing b)
    {
        Assert.Equal(a.Land.Fingerprint(), b.Land.Fingerprint());
        Assert.Equal(a.Everything, b.Everything);
        Assert.Equal(State(a), State(b));
    }

    private static readonly Wish Fit = new(default, Deeds.Gear, Pour: 1);
    private static readonly Wish Absorb = new(default, Deeds.Gear, Draw: 1);

    [Theory, InlineData(1), InlineData(2), InlineData(5)]
    public void Walk_to_the_first_find_and_choose_once_even_across_a_quit(int seed)
    {
        var (key, form) = new Voyage((ulong)seed)[0];
        Shard shard = LandMaker.Make(key, form);
        var find = Find.On(shard, 0);
        Assert.True(Vector2.Distance(shard.Start, find.At) >= 10);
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, facing: shard.Facing);
        p.Who.Find = find;
        var walk = new Crosser(key);
        walk.Begin(find.At, new Scout(p.Land).To(find.At, 0.5f));
        for (int i = 0; i < 1350 && !p.Who.Nearby; i++) p.Let(() => walk.Decide(p.Who.Body, p.Who.Ground));
        p.For(0.5f);
        Assert.True(p.Who.Nearby);
        p.For(0.2f, Fit);
        Assert.Equal(24, p.Who.Choice);
        var copy = Quit(p);
        var other = Quit(p);
        p.For(0.5f, Fit);
        copy.For(0.5f, Fit);
        Same(p, copy);
        Assert.Equal(Piece.Fork, p.Who.Practice.Hand);
        other.For(0.5f, Absorb);
        Assert.Equal(Piece.None, other.Who.Practice.Hand);
        Assert.True(other.Who.Absorbed && other.Who.Practice.Done(Use.Draw) >= 8);
        Assert.Equal(Piece.None, other.Who.Find.Piece);
        var old = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(shard, p.Fray, false)));
        other.Enter(old.Shard.Land, shard.Start.X, shard.Start.Y);
        old.Restore(other.Fray, false);
        Assert.Equal(Piece.None, other.Who.Find.Piece);
        Assert.Equal(Piece.None, other.Who.Practice.Hand);
        Assert.True(other.Who.Practice.Done(Use.Draw) >= 8);
    }

    [Fact]
    public void A_reflection_uses_the_same_two_paths_or_the_same_drop_as_the_land()
    {
        var order = new Order { Hand = Piece.Fork, Stage = 2, Speed = new(0, 5, 8) };
        var (speed, split) = order.Streams();
        var image = new Vector4[Outline.Parts * 2];
        Vector3 from = new(0, 1, 0);
        Outline.WritePour(from, speed, Flights.Pull, 0, 0.1f, image, split);
        Assert.Equal(6f, split.X);
        Assert.True(image[^(Outline.OfPour + 1)].X > 2);
        Assert.Equal(-image[^(Outline.OfPour + 1)].X, image[^1].X);
        Assert.InRange(image[^1].Y, -1e-5f, 1e-5f);
        order.Hand = Piece.Spout;
        (speed, split) = order.Streams();
        Outline.WritePour(from, speed, Flights.Pull, 0, 0.1f, image, split);
        Assert.Equal(new Vector3(0, -17, 0), speed);
        Assert.Equal(0f, image[^1].X);
        Assert.Equal(0f, image[^1].Z);
        Assert.InRange(image[^1].Y, -1e-5f, 1e-5f);
    }

    [Fact]
    public void All_twelve_come_up_and_only_the_replaced_slot_changes()
    {
        var p = Bank(0, Piece.None);
        var w = p.Who.Practice;
        var pieces = Enumerable.Range(0, 12).Select(Find.Next).ToArray();
        Assert.Equal(12, pieces.Distinct().Count());
        foreach (var piece in pieces)
        {
            var before = w.Look;
            p.Who.Find = new(piece, Vector2.UnitY);
            p.For(0.5f, Fit);
            p.For(0.1f);
            foreach (Slot slot in Enum.GetValues<Slot>())
                Assert.Equal(slot == Patina.Place(piece) ? piece : before.Worn(slot), w.Look.Worn(slot));
        }
        p = Quit(p);
        Assert.Equal(w.Look, p.Who.Practice.Look);
    }

    private static Land Ground(int slope, Piece piece)
    {
        var land = Grounds.Of(80, (x, z) => 10f + 0.012f * x * slope, new FlowSettings { Rim = Rim.Wall });
        if (piece == Piece.Wick) land.Pour(0, -5, 1.6f, land.Grid.UnitsOf(21));
        if (piece == Piece.Auger) land.Pour(0, 4, 2, land.Grid.UnitsOf(27));
        if (piece == Piece.Hook) land.Sinkers.Add(0, 7, 1.3f, 2, 20, 0.6f);
        return land;
    }

    private static Playing Bank(int slope, Piece piece)
    {
        var p = new Playing(Ground(slope, piece), 0, 0, weight: 0.55f);
        p.For(0.3f);
        return p;
    }

    private static Wish Action(Piece piece, int tick)
    {
        const Deeds g = Deeds.Gear, j = Deeds.Jump;
        return piece switch
        {
            Piece.Fork or Piece.Spout => Fit,
            Piece.Wick or Piece.Auger => Absorb,
            Piece.Sail => new(default, j, tick == 0 ? j : 0, Pour: tick >= 16 ? 1 : 0),
            Piece.Keel => new(Vector2.UnitY, Pressed: tick == 0 ? Deeds.Slip : 0),
            Piece.Spring => new(default, j, tick == 0 ? j : tick == 13 ? Deeds.Heavy : 0),
            Piece.Yoke => new(default, Draw: 1),
            Piece.Knot => new(tick is > 3 and < 32 ? Vector2.UnitY : default, Pressed: tick is 0 or 36 ? g : 0),
            _ => new(default, Pressed: tick == 0 ? g : 0),
        };
    }

    public static TheoryData<Piece, int> Cases()
    {
        var cases = new TheoryData<Piece, int>();
        foreach (Piece piece in Enum.GetValues<Piece>().Skip(1))
            for (int i = -1; i <= 1; i++) cases.Add(piece, i);
        return cases;
    }

    [Theory, MemberData(nameof(Cases))]
    public void The_same_hands_make_a_different_change_and_keep_it_after_loading(Piece piece, int slope)
    {
        Playing p = Bank(slope, piece);
        var plain = Bank(slope, piece);
        p.Who.Find = new(piece, Vector2.UnitY);
        p.For(0.5f, Fit);
        plain.For(0.5f);
        p.For(0.1f);
        plain.For(0.1f);
        Assert.Equal(piece, p.Who.Last);
        if (piece == Piece.Yoke)
            foreach (var v in new[] { p, plain }) v.Fray.Add(Kind.Toller, 0, 4.6f, 0.75f, true, MathF.PI);
        long all = p.Everything;
        var b = Quit(p);
        float measure = 0;
        for (int i = 0; i < 62; i++)
        {
            Wish wish = Action(piece, i);
            p.Step(wish);
            plain.Step(wish);
            b.Step(wish);
            if (i == 12) { Same(p, b); b = Quit(p); }
            float difference = piece switch
            {
                Piece.Fork => p.Land.Flights.All.Count - plain.Land.Flights.All.Count,
                Piece.Spout => p.Land.DepthAt(0, 0.7f) - plain.Land.DepthAt(0, 0.7f),
                Piece.Wick => p.Exchange.Content - plain.Exchange.Content,
                Piece.Auger => Dig(plain, p, 3, 6),
                Piece.Sail => p.Who.Body.At.Z - plain.Who.Body.At.Z,
                Piece.Keel => Dig(plain, p, 1, 4),
                Piece.Spring => i > 25 ? p.Who.Body.At.Y - plain.Who.Body.At.Y : 0,
                Piece.Yoke => plain.Fray.Foes[0].At.Z - p.Fray.Foes[0].At.Z,
                Piece.Fan => p.Land.Flights.All.Count,
                Piece.Well => Dig(plain, p, 4, 4),
                Piece.Hook => p.Who.Body.At.Z - plain.Who.Body.At.Z,
                Piece.Knot => plain.Who.Body.At.Z - p.Who.Body.At.Z,
                _ => 0
            };
            measure = Math.Max(measure, difference);
        }
        Same(p, b);
        Assert.Equal(all, p.Everything);
        Assert.True(p.Who.Practice.Done(piece) > 0, $"Unused {piece}");
        float minimum = piece switch
        {
            Piece.Wick or Piece.Fork or Piece.Hook or Piece.Knot => 2,
            Piece.Fan => 7,
            Piece.Spring => 1,
            Piece.Sail => 0.35f,
            Piece.Yoke => 0.12f,
            _ => 0.04f
        };
        Assert.True(measure > minimum, $"{piece} only {measure}");
    }

    public static TheoryData<Piece> Pieces() => new(Enum.GetValues<Piece>().Skip(1));

    [Theory, MemberData(nameof(Pieces))]
    public void Actual_use_opens_both_stages_and_both_survive_a_quit(Piece piece)
    {
        Playing p = Bank(0, piece);
        p.Who.Find = new(piece, Vector2.UnitY);
        p.For(0.5f, Fit);
        p.For(0.1f);
        Slot slot = Patina.Place(piece);
        Assert.Equal(0, p.Who.Practice.Look.Stage(slot));
        int stage = 0;
        for (int visit = 0; visit < 120 && stage < 2; visit++)
        {
            if (visit > 0)
            {
                p.Enter(Ground(visit % 3 - 1, piece), 0, 0);
                p.Exchange.Carry(0.55f);
                p.For(0.9f);
            }
            if (piece == Piece.Yoke) p.Fray.Add(Kind.Toller, 0, 4.6f, 0.75f, true, MathF.PI);
            long all = p.Everything;
            for (int i = 0; i < 62; i++) p.Step(Action(piece, i));
            Assert.Equal(all, p.Everything);
            if (p.Who.Practice.Look.Stage(slot) == stage) continue;
            var marks = p.Who.Practice.Look;
            p = Quit(p);
            Assert.Equal(marks, p.Who.Practice.Look);
            Assert.Equal(piece, marks.Worn(slot));
            Assert.Equal(++stage, marks.Stage(slot));
            Assert.True(p.Who.Practice.Done(piece) >= (stage == 1 ? 8 : 40));
        }
        Assert.True(stage == 2, $"{piece} stopped at {p.Who.Practice.Done(piece)}");
    }

    private static float Dig(Playing a, Playing b, int first, int last)
    {
        float most = 0;
        for (float z = first; z <= last; z += 0.25f)
            most = Math.Max(most, a.Land.GroundAt(0, z) - b.Land.GroundAt(0, z));
        return most;
    }
}
