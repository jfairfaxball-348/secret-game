using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Core.Sound;
using SecretGame.Core.Look;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class SounderTests
{
    [Fact]
    public void Fourth_books_keep_their_own_hill_and_any_flight_already_under_way()
    {
        static byte[] Old(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + "-v4.land"));
        var j = JourneyFile.Read(Old("journey"));
        var v = JourneyFile.ReadPlace(Old("visit"));
        var p = new Playing(v.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        Assert.Equal(j.Here!.Shard.Land.Fingerprint(), v.Shard.Land.Fingerprint());
        j.Here.Restore(p.Fray, true);
        Assert.True(p.Who.Slope.Total > 0);
        Assert.Equal(j.Here.People, Fields.Write(s => p.Fray.Keep(s, layout: Fray.WithSlope)));
        var voyage = new Voyage(j.Seed);
        Assert.True(voyage.Offers(j.Departures, j.From, j.Went));
        foreach (string name in new[] { "free", "caught" })
        {
            var air = JourneyFile.Read(Old(name));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(j.Here.People, air.Player);
            var dive = Dive.Load(air.Air!, p.Exchange);
            Assert.Equal(name == "caught", dive.Caught);
            Assert.Equal(air.Air, dive.Save());
            air = JourneyFile.Read(JourneyFile.Write(air, 19));
            Assert.False(voyage.Offers(air.Departures, air.From, air.Went));
            Assert.True(voyage.Offers(air.Departures + 1, air.From, air.Went));
        }
    }

    [Fact]
    public void The_bowl_keeps_its_place_until_it_opens_and_the_older_bank_keeps_its_light()
    {
        Voyage voyage = new(34);
        ulong bowl = voyage.SoundingSeed;
        Visit first = new(Guid.NewGuid(), 6, Form.Shell, 4, 1);
        Visit middle = new(Guid.NewGuid(), bowl, Form.Bowl, 6, 2);
        Visit lower = new(Guid.NewGuid(), 8, Form.Stair, 9, 1, Depth.Quarter);
        Progress went = new(Next: 5), broken = went.Break(9);
        var page = JourneyFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "free-v4.land")))
            with { Past = [first, middle, lower], Went = broken, Depth = Depth.Quarter };
        var saved = JourneyFile.Read(JourneyFile.Write(page, 31));
        Assert.Equal((broken, Depth.Quarter), (saved.Went, saved.Depth));
        Assert.Equal(page.Past, saved.Past);
        Destinations Options(int d, ulong from, Progress went) => Destinations.Choose(voyage, saved.Past, from, d, went);
        Assert.False(Options(4, 6, went).Sounding);
        Assert.True(Options(5, 6, went).Sounding);
        Assert.False(Options(6, bowl, went).Sounding);
        var trying = Options(7, 8, went);
        Assert.Equal(middle, trying.Earlier(1));
        Assert.Equal(first, trying.Earlier(0));
        var departing = Options(8, bowl, went);
        Assert.Equal(Depth.Half, departing.Depth(1, went));
        Assert.Equal(Depth.Quarter, departing.Depth(1, broken));
        Assert.Equal(Depth.Half, departing.Depth(0, broken));
        Assert.Equal(Depth.Quarter, Options(9, bowl, broken).Depth(0, broken));
        Assert.False(Options(13, 8, broken).Sounding);
        Assert.Equal(Depth.Quarter, Options(13, 8, broken).Depth(2, broken));
        Assert.True(Options(14, 8, broken).Sounding);
        Assert.Null(Options(14, 8, broken).Middle);
    }

    private static Playing On(Shard shard, float z = -6f, float weight = 0.5f)
    {
        var p = new Playing(shard.Land, 0, z, weight: weight, seed: shard.Seed);
        Haunts.Fill(p.Fray, shard.Haunts[0], shard.Start);
        return p;
    }

    [Theory, InlineData(1), InlineData(2), InlineData(5)]
    public void Both_banks_and_the_foot_are_in_reach(int seed)
    {
        Shard s = Sounding.Make((ulong)seed);
        Assert.True(s.Verdict.Wrong == null, s.Verdict.ToString());
        Playing p = On(s);
        float ledge = p.Who.Ground.GroundAt(0, -2.5f) - p.Seen.GroundAt(0, -2.5f);
        Assert.InRange(ledge, 0.35f, Footing.Step);
        Assert.Single(p.Fray.Foes);
        Assert.Equal(default, Find.On(s, 0));
        Assert.True(p.Land.Has(s.Start.X, s.Start.Y));
        Assert.InRange(p.Land.DepthAt(s.Start.X, s.Start.Y), 0, 0.05f);
        Assert.True(p.Land.Has(0, 0));
        Assert.False(p.Land.Has(-13, 21));
        Assert.False(p.Land.Has(13, 21));
    }

    [Fact]
    public void The_point_marks_the_place_before_it_falls_and_empty_clay_stays()
    {
        var p = On(Sounding.Make(18), weight: 0.10f);
        var g = p.Fray.Guardian!;
        long all = p.Everything;
        float ground = p.Land.GroundAt(0, -6);
        int warnings = 0, blows = 0;
        Vector3 mark = default;
        for (int i = 0; i < 390 && !p.Fray.Lost; i++)
        {
            if (g.Mood == Mood.Gathers)
            {
                warnings++;
                mark = g.Aimed;
            }
            p.Let(() =>
            {
                foreach (var t in p.Fray.News)
                    if (t.What == What.Fell)
                    {
                        Assert.Equal(mark, t.At);
                        blows++;
                    }
                // Come back into reach if the light body was thrown clear.
                return p.Who.Body.At.Z < -10 ? new(Vector2.UnitY) : default;
            });
        }
        Assert.True(p.Fray.Lost, $"{g.Strokes} strokes, at {p.Who.Body.At}, {p.Exchange.Content}, {g.Mood}, {g.Phase}");
        Assert.True(warnings > 60 && blows >= 1);
        p.For(0.65f);
        Assert.Single(p.Land.Remains);
        Assert.False(g.Engaged);
        Assert.True(p.Land.GroundAt(0, -6) < ground - 0.12f);
        Assert.Equal(all, p.Everything);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(5)]
    public void The_same_hands_finish_on_both_sides_of_each_quit(int seed)
    {
        var s = Sounding.Make((ulong)seed);
        var a = On(s, s.Start.Y, 0.88f);
        var bot = new SoundingHand(true, Hearing.Practised(), (ulong)seed);
        var g = a.Fray.Guardian!;
        long all = a.Everything;
        float before = s.Land.GroundAt(0, 0);
        Playing? b = null;
        HashSet<Measure> stages = [];
        HashSet<Cut> cuts = [];
        var shape = Guise.Of(g);
        int draws = 0, pours = 0;
        for (int i = 0; i < 1200; i++)
        {
            if (g.Engaged) Assert.False(a.Fray.CanLook);
            if (g.Mood == Mood.Gathers) cuts.Add(g.Cut);
            shape.Step();
            Assert.All(shape.Pose.Joints, point =>
                Assert.True(float.IsFinite(point.Length()) && Vector3.Distance(g.At, point) <= 22f));
            if (a.Who.Drawing > 0 && a.Who.Aim.Out == g.Which) draws++;
            if (a.Who.Pouring > 0 && a.Who.Aim.Onto == g.Which) pours++;
            if (b != null && i % 30 == 0) Same(a, b);
            if ((g.Mood is Mood.Gathers or Mood.Gone) && stages.Add(g.Phase))
            {
                if (b != null) Same(a, b);
                var place = Saved.Take(s, a.Fray, true);
                var feet = FootingTime.Take(a.Seen, 0.01, false, s.Land.Grid.Steps, new());
                Journey page = new(14, 6, s.Seed, s.Form, 1, Passage.Here, a.Seconds, [], [], place, feet, null);
                var j = JourneyFile.Read(JourneyFile.Write(page, i + 1));
                b = new Playing(j.Here!.Shard.Land, 0, 0);
                j.Feet!.Restore(b.Seen);
                j.Here.Restore(b.Fray, true);
                Same(a, b);
            }
            int next = 0;
            Wish[] wishes = new Wish[4];
            a.Let(() => wishes[next++] = bot.Decide(a.Fray));
            next = 0;
            b?.Let(() => wishes[next++]);
            if (stages.Contains(Measure.Still)) break;
        }
        Assert.Equal(4, stages.Count);
        Assert.Equal(3, cuts.Count);
        Assert.True(draws > 0 && pours > 0 && a.Who.Slope.Earned > 0);
        a.For(2f);
        b!.For(2f);
        Same(a, b);
        Assert.Equal(all, a.Everything);
        Assert.True(s.Land.GroundAt(0, 0) < before - 0.7f);
        var visit = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(s, a.Fray, false)));
        var again = new Playing(visit.Shard.Land, 0, -5);
        visit.Restore(again.Fray, false);
        again.For(1);
        Assert.Equal(Measure.Still, again.Fray.Guardian!.Phase);
        Assert.False(again.Fray.Guardian.There);
        Assert.Equal(0, again.Fray.Guardian.Weight);
        Assert.InRange(MathF.Abs(again.Fray.Guardian.At.Y - again.Seen.GroundAt(0, 0)), 0, 0.02f);
    }

    private static void Same(Playing a, Playing b)
    {
        Assert.Equal(a.Everything, b.Everything);
        Assert.Equal(a.Land.Fingerprint(), b.Land.Fingerprint());
        Assert.Equal(Fields.Write(s => a.Fray.Keep(s)), Fields.Write(s => b.Fray.Keep(s)));
    }

    [Theory, InlineData(Measure.Laden), InlineData(Measure.Lifted), InlineData(Measure.Seated)]
    public void Each_stroke_can_be_seen_before_it_casts_somebody_off(Measure until)
    {
        var p = On(Sounding.Make(1), -15.5f, 0.88f);
        var hand = new SoundingHand(true, Hearing.Practised(), 1);
        var g = p.Fray.Guardian!;
        int ticks = 0, stroke = 0, last = -1;
        for (int i = 0; i < 1350 && last < 0; i++)
            p.Let(() =>
            {
                if (g.Strokes != stroke) (stroke, ticks) = (g.Strokes, 0);
                if (g.Mood == Mood.Gathers) ticks++;
                foreach (var t in p.Fray.News)
                    if (t.What == What.CastOff && t.Who == Fray.Player)
                    {
                        Assert.Equal(g.Which, t.By);
                        Assert.Equal(until, g.Phase);
                        Assert.Equal((Cut)until, g.Cut);
                        Assert.Equal(0f, p.Exchange.Weight);
                        var off = t.At - g.Tip;
                        Assert.True(new Vector2(off.X, off.Z).Length() < g.Size + Somebody.Wide);
                        last = ticks;
                    }
                if (g.Phase != until) return hand.Decide(p.Fray);
                var at = p.Who.Body.At;
                Vector2 near = new(at.X, at.Z);
                return near.Length() > 6 ? new(-Vector2.Normalize(near)) : default;
            });
        Assert.True(last >= 60, $"{until}, {last} steps, {g.Mood}, {g.Phase}, at {p.Who.Body.At}");
    }

    [Fact]
    public void The_sound_tightens_in_each_stroke_then_goes_quiet_without_stopping_the_clock()
    {
        var p = On(Sounding.Make(1), -15.5f, 0.88f);
        var g = p.Fray.Guardian!;
        var hand = new SoundingHand(true, Hearing.Practised(), 1);
        var air = new Air(2);
        Span<Vector2> samples = stackalloc Vector2[Air.Block];
        HashSet<Cut> heard = [];
        int quiet = 0;
        bool back = false;
        float peak = 0;
        int blocks = 0;
        for (int i = 1; i <= 30 * 30; i++)
        {
            p.Let(() => hand.Decide(p.Fray));
            air.Listen(g, g.Tip.X);
            for (; blocks < i * Air.Rate / (30 * Air.Block); blocks++)
            {
                double clock = air.Octaves;
                air.Write(samples, 0, 0, 0);
                Assert.True(air.Octaves > clock);
                float power = 0;
                foreach (var v in samples)
                {
                    power += v.LengthSquared();
                    peak = Math.Max(peak, v.Length());
                }
                if (g.Tell > 0.6f && power / Air.Block > 0.001f) heard.Add(g.Cut);
                if (g.There) continue;
                if (power == 0) quiet++;
                else if (quiet > 400) back = true;
            }
            if (back) break;
        }
        Assert.Equal(3, heard.Count);
        Assert.InRange(peak, 0.10f, 1.0f);
        Assert.InRange(quiet, 490, 500);
        Assert.True(back);
    }
}
