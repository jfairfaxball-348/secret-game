using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

/// <summary>
/// What there is to do with each of the small machines on a land that was made, and a bot that does it. It knows what stands where, but it has to find a place to do it from and get there, and
/// do the rest with the same hands and feet as whoever plays. A machine on which this one fails is in a bad place, or out of order.
/// </summary>
public static class Handiwork
{
    /// <param name="Of">What the two numbers count.</param>
    /// <param name="Diary">What it did, for whoever wants to know what went wrong.</param>
    public readonly record struct Result(Work Work, string Did, string Of, double Before, double After, bool Done, float Seconds, IReadOnlyList<string> Diary);

    /// <summary>Tries out one of the machines. The land is not the same afterwards.</summary>
    /// <param name="which">Its number among <see cref="Shard.Works"/>.</param>
    /// <param name="elsewhere">Whether it sets out from anywhere on the land, by the seed, and not from where one begins.</param>
    public static Result Try(Shard shard, int which, ulong seed = 1, bool elsewhere = false)
    {
        Land land = shard.Land;
        Placed work = shard.Works[which];
        Vector2 from = elsewhere ? Somewhere(shard, seed) : shard.Start;
        var play = new Playing(land, from.X, from.Y, weight: 0.5f, facing: shard.Facing, seed: seed);
        var hand = new Hand(new Tinker(play, seed) { Scout = new Scout(land) }, land, work);
        return work.Work switch
        {
            Work.Tank => hand.OpensTheGate(),
            Work.Plug => hand.PullsThePlug(),
            Work.Mesa => hand.ClimbsUp(work.At, work.Size),
            Work.Lifts => hand.ClimbsUp(work.To, 1.5f),
            Work.Scales => hand.LiftsOneOfTwo(),
            Work.Needle => hand.ShakesItDown(),
            Work.Sand => hand.DigsInIt(),
            Work.Stopper => hand.StopsTheRiver(),
            Work.Rafts => hand.GetsOntoIt(),
            Work.Anchor => hand.MakesItLight(),
            Work.Held => hand.LetsThePoolGo(),
            // Something that floats in a narrow place.
            _ => hand.SinksIt(),
        };
    }

    /// <summary>A dry place, away from the edges, that one gets to on foot from where one begins, and back from.</summary>
    private static Vector2 Somewhere(Shard shard, ulong seed)
    {
        var reach = new Reach(shard.Land.Grid, 0.5f);
        int start = reach.Near(shard.Start);
        int[] there = reach.From(start), back = reach.From(start, backwards: true);
        bool Dry(Vector2 at) => shard.Land.Inside(at.X, at.Y) > 3f && shard.Land.DepthAt(at.X, at.Y) < 0.03f;
        int[] places = [.. Enumerable.Range(0, there.Length).Where(i => there[i] >= 0 && back[i] >= 0 && reach.Stands(i) && Dry(reach.Middle(i)))];
        return places.Length > 0 ? reach.Middle(places[Rng.For(seed, "somewhere").Next(places.Length)]) : shard.Start;
    }

    private sealed class Hand(Tinker bot, Land land, Placed work)
    {
        private Body Body => bot.Play.Who.Body;
        private Vector2 At => new(Body.At.X, Body.At.Z);
        private float Weight => bot.Play.Exchange.Weight;
        private Sinker Thing(int number = 0) => land.Sinkers.All[work.First + number];
        private Vector2 Of(int number = 0) => new(Thing(number).At.X, Thing(number).At.Z);

        private Result Told(string did, string of, double before, double after, bool done) => new(work.Work, did, of, before, after, done, bot.Play.Seconds, bot.Diary);

        /// <summary>Goes to a place from which it is about so far to another, if it can be on that side of it.</summary>
        private bool Near(Vector2 to, float far, Vector2? side = null, float patience = 60f, bool jump = false)
        {
            Scout scout = bot.Scout!;
            Reach reach = scout.For(Weight);
            float[] ways = reach.Ways(reach.Near(At, 6f), false, out _);
            int best = -1;
            float least = float.MaxValue, high = MathF.Min(land.GroundAt(to.X, to.Y), Thing().Under);
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] > 1e6f || !reach.Stands(i)) continue;
                Vector2 place = reach.Middle(i), off = place - to;
                float away = off.Length(), miss = MathF.Abs(away - far);
                if (miss > 2.5f || land.Inside(place.X, place.Y) < 1.2f) continue;
                // Rather from above than from below.
                float ground = land.GroundAt(place.X, place.Y);
                float cost = 3f * miss + 0.03f * ways[i] + 1.5f * MathF.Max(high - ground - 0.5f, 0f) + (side is { } way ? 3f * (1f - Vector2.Dot(off, way) / MathF.Max(away, 0.1f)) : 0f);
                // Two sides of a hanging step can be a whole jump apart on a terraced land.
                if (jump) cost += 12f * MathF.Max(0f, Thing().Top - Body.Tuning.Jump.At(Weight) - ground);
                if (cost < least) (least, best) = (cost, i);
            }
            return best >= 0 && bot.Go(reach.Middle(best), 0.9f, patience);
        }

        /// <summary>Goes to the nearest fluid and takes as much as it can carry.</summary>
        private void Drink()
        {
            if (Weight > 0.95f) return;
            if (bot.Scout!.Well(At, Weight, alone: 9f) is not { } well) return;
            bot.Go(well, 1.2f);
            bot.Draw(well, 1f, 6f);
        }

        /// <summary>Lets go of all it carries, away from everything.</summary>
        private void Empty(Vector2 from) => bot.Pour(At + (At - from), 4f);

        public Result OpensTheGate()
        {
            Vector2 way = Vector2.Normalize(work.To - work.At);
            double before = Tinker.Fluid(land, work.At, work.Size + 1f);
            // What comes out may take somebody along who stands there, before the gate is as light as it should be.
            for (int tries = 0; tries < 3 && Thing().Full > Sinker.Hangs; tries++)
            {
                Empty(work.At);
                if (!Near(work.To, 5.2f, way)) break;
                bot.Draw(work.To, 1f, 5f);
                bot.Look(work.First);
            }
            bot.Wait(20f);
            double after = Tinker.Fluid(land, work.At, work.Size + 1f);
            return Told("lets the lake out", "m3 in the lake", before, after, after < 0.6 * before);
        }

        public Result PullsThePlug()
        {
            Empty(work.At);
            double before = land.Grid.CubicMetresOf(land.DrainedUnits);
            if (Near(work.At, 3f)) bot.Draw(work.At, 1f, 5f);
            bot.Look(work.First);
            // Whoever is full now must not stay on top of it.
            Near(work.At, work.Size + 1f, null, 8f);
            bot.Wait(10f);
            double after = land.Grid.CubicMetresOf(land.DrainedUnits);
            return Told("pulls the plug", "m3 drained", before, after, after > before + 50);
        }

        /// <summary>By way of two that hang there, onto something that is too high to jump.</summary>
        public Result ClimbsUp(Vector2 top, float wide)
        {
            Empty(Of());
            double before = Body.At.Y, wanted = land.GroundAt(top.X, top.Y);
            bool up = false;
            for (int tries = 0; tries < 3 && !up; tries++)
            {
                if (!Near(Of(), 3.2f, jump: true)) break;
                bot.Look(work.First);
                if (!bot.Leap(Of(), work.First)) continue;
                bot.Look(work.First + 1);
                if (!bot.Leap(Of(1), work.First + 1)) continue;
                // Aim well past the lip. The rounded edge can be several metres below the top.
                bot.Leap(top);
                up = Body.At.Y > wanted - 2 && Vector2.Distance(At, top) < wide + 2.5f;
            }
            return Told("climbs up", "m high", before, Body.At.Y, up);
        }

        public Result LiftsOneOfTwo()
        {
            Empty(work.To);
            int low = Thing().At.Y < Thing(1).At.Y ? 0 : 1;
            double before = Thing(low).At.Y;
            if (Near(Of(low), 5f, Vector2.Normalize(Of(low) - Of(1 - low)))) bot.Draw(Of(low), 1f, 1.5f);
            bot.Look(work.First + low);
            bot.Wait(6f);
            return Told("lifts one of two", "m high", before, Thing(low).At.Y, Thing(low).At.Y > before + 2);
        }

        public Result ShakesItDown()
        {
            Drink();
            double before = Thing().At.Y;
            for (int tries = 0; tries < 3 && Thing().At.Y > before - 2; tries++)
            {
                // Not right at its foot: whoever jumps there comes down on the slope of it, and not hard.
                if (!Near(work.At, work.Size + 1.6f, Vector2.Normalize(At - work.At))) break;
                bot.Slam(3);
                bot.Look(work.First);
                bot.Wait(2f);
            }
            return Told("shakes it down", "m high", before, Thing().At.Y, Thing().At.Y < before - 2);
        }

        public Result DigsInIt()
        {
            Drink();
            if (!Near(work.At, 0.5f)) Near(work.At, 0.35f * work.Size);
            Vector2 at = At;
            var before = Around(at);
            bot.Slam(3);
            bot.Wait(2f);
            double moved = 0.5 * Around(at).Zip(before, (a, b) => MathF.Abs(a - b)).Sum();
            return Told("digs in it", "m3 moved", 0, moved, moved > 1.5);
        }

        /// <summary>How much ground there is in each cell about a place, in m³.</summary>
        private float[] Around(Vector2 at)
        {
            FlowGrid grid = land.Grid;
            float cell = grid.Settings.CellSize;
            int half = (int)(4f / cell), cx = (int)land.CellX(at.X), cy = (int)land.CellY(at.Y);
            return [.. from y in Enumerable.Range(cy - half, 2 * half) from x in Enumerable.Range(cx - half, 2 * half) select grid.Is(x, y) ? grid.Ground[grid.At(x, y)] * cell * cell : 0f];
        }

        public Result StopsTheRiver()
        {
            Vector2 cut = Vector2.Distance(Of(), work.At) > Vector2.Distance(Of(), work.To) ? work.At : work.To;
            double before = Vector2.Distance(Of(), cut);
            Drink();
            for (int tries = 0; tries < 4 && Vector2.Distance(Of(), cut) > 2f; tries++)
            {
                if (!Near(Of(), 3.2f, Vector2.Normalize(Of() - cut))) break;
                Shove(cut, 6f);
                bot.Look(work.First);
            }
            bot.Wait(3f);
            double after = Vector2.Distance(Of(), cut);
            return Told("stops the river", "m from the cut", before, after, after < 2.2);
        }

        /// <summary>Pushes it to a place: gets behind it, and walks against it from there.</summary>
        private void Shove(Vector2 to, float seconds)
        {
            float wide = Thing().Radius + 0.35f;
            for (float t = 0f; t < seconds && Vector2.Distance(Of(), to) > 1f; t += land.Grid.Settings.StepSeconds)
            {
                Vector2 it = Of(), way = Vector2.Normalize(to - it), off = At - it, side = new(-way.Y, way.X);
                float behind = -Vector2.Dot(off, way), aside = Vector2.Dot(off, side);
                // Round it as long as one is not behind it.
                Vector2 walks = behind > 0.5f * wide && MathF.Abs(aside) < 0.45f * wide ? way - 0.9f * aside * side
                    : behind > 0.6f * wide ? -aside * side - 0.4f * way
                    : -way + (off.Length() < wide + 0.8f ? 0.7f : 0f) * MathF.CopySign(1f, aside) * side;
                bot.Play.Step(new Wish(Vector2.Normalize(walks)));
            }
        }

        public Result GetsOntoIt()
        {
            Empty(Of());
            bool on = false;
            // In a wide lake some of them are too far out. To get onto one of them is enough.
            for (int k = 0; k < work.Count && !on; k++)
                for (int tries = 0; tries < 4 && !on; tries++)
                {
                    if (!Near(Of(k), 3f)) break;
                    bot.Look(work.First + k);
                    on = bot.Leap(Of(k), work.First + k);
                }
            return Told("gets onto it", "on it", 0, on ? 1 : 0, on);
        }

        /// <summary>Takes out of the heaviest thing there what makes everything go to it.</summary>
        public Result MakesItLight()
        {
            Empty(work.At);
            double before = Thing().Full;
            for (int tries = 0; tries < 3 && Thing().Full > before - 0.25; tries++)
            {
                if (!Near(Of(), work.Size + 2.6f)) break;
                bot.Draw(Of(), 1f, 4f);
                bot.Look(work.First);
            }
            return Told("makes it light", "full", before, Thing().Full, Thing().Full < before - 0.25);
        }

        /// <summary>A lake that only stays where it is because something heavy stands above it. Without that it runs off, unless whoever took it stays there instead.</summary>
        public Result LetsThePoolGo()
        {
            Empty(work.At);
            double before = Tinker.Fluid(land, work.At, work.Size + 1f);
            Vector2 down = Vector2.Normalize(work.At - work.To);
            for (int tries = 0; tries < 4 && Thing().Full > 0.12f; tries++)
            {
                if (!Near(Of(), 5.4f, -down)) break;
                bot.Draw(Of(), 1f, 4f);
                bot.Look(work.First);
                if (Thing().Full > 0.12f) bot.Pour(At - 6f * down, 4f);
            }
            // With all of that in them, they are what everything goes to. So far off it does not matter.
            Near(work.At, 19f, down, 14f);
            bot.Wait(16f);
            double after = Tinker.Fluid(land, work.At, work.Size + 1f);
            return Told("lets the pool go", "m3 in the pool", before, after, after < 0.6 * before);
        }

        public Result SinksIt()
        {
            double before = Thing().Full;
            for (int tries = 0; tries < 3 && Thing().Full < Sinker.Floats; tries++)
            {
                Drink();
                if (!Near(Of(), 4.5f)) break;
                bot.Pour(Of(), 1.2f);
                bot.Look(work.First);
            }
            bot.Wait(2f);
            return Told("sinks it", "full", before, Thing().Full, Thing().Full >= Sinker.Floats);
        }
    }
}
