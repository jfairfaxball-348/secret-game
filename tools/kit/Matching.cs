using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>Compare two real quits at the same play time. Random storage ids, slot
/// numbers and diagnostic clocks outside the simulation have no bearing on the result.</summary>
internal static class Matching
{
    public static int Run(string[] args)
    {
        var left = new Journal(args[0]);
        var right = new Journal(args[1]);
        Journey a = left.Open() ?? throw new InvalidOperationException("No first record.");
        Journey b = right.Open() ?? throw new InvalidOperationException("No second record.");
        bool good = true;
        void Check(string name, bool same)
        {
            Console.WriteLine($"{name}: {(same ? "same" : "DIFFERS")}");
            good &= same;
        }
        void Bytes(string name, ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
        {
            bool same = x.SequenceEqual(y);
            Check(name, same);
            if (same) return;
            int i = 0;
            while (i < Math.Min(x.Length, y.Length) && x[i] == y[i]) i++;
            Console.WriteLine($"  first difference at {i}, lengths {x.Length} and {y.Length}");
        }
        Console.WriteLine($"Times {a.Seconds:R} and {b.Seconds:R}, {a.Phase} and {b.Phase}, departures {a.Departures} and {b.Departures}");
        Check("journey", Math.Abs(a.Seconds - b.Seconds) < 0.000001 &&
            (a.Seed, a.Departures, a.From, a.Form, a.Side, a.Phase) == (b.Seed, b.Departures, b.From, b.Form, b.Side, b.Phase));
        Bytes("player, eye and cord", a.Player, b.Player);
        Check("depth", (a.FirstOffer, a.Opened, a.Below) == (b.FirstOffer, b.Opened, b.Below) &&
            a.Past.Select(p => p.Below).SequenceEqual(b.Past.Select(p => p.Below)));
        Bytes("measures and first fall", a.Origin, b.Origin);
        Bytes("flight", a.Air, b.Air);
        Bytes("strand", Bare(a.Strand), Bare(b.Strand));
        if (a.Here is { } first && b.Here is { } second)
        {
            Bytes("everybody and all pending orders", first.People, second.People);
            Check("land", first.Shard.Land.Fingerprint() == second.Shard.Land.Fingerprint());
            Bytes("complete place", JourneyFile.WritePlace(first), JourneyFile.WritePlace(second));
            FootingTime x = a.Feet!, y = b.Feet!;
            Check("clocks", (x.Clock, x.Blend, x.Pending, x.Step) == (y.Clock, y.Blend, y.Pending, y.Step));
            Bytes("both pictures underfoot", x.History.AsSpan(), y.History.AsSpan());
            var play = new Playing(first.Shard.Land, 0, 0);
            first.Restore(play.Fray, true);
            Console.WriteLine($"At {play.Who.Body.At}, velocity {play.Who.Body.Speed}, carried {play.Exchange.Carried}, others {play.Fray.Carried}, in flight {play.Land.Flights.Units}, unaccounted {play.Land.Unaccounted}.");
        }
        // After the land where the loose thread leads comes the count of all changes, for whoever draws it. One more or less says nothing.
        static byte[]? Bare(Strand? strand)
        {
            byte[]? all = strand?.Save();
            if (all != null) Array.Clear(all, 8, 4);
            return all;
        }
        Check("visits", a.Past.Length == b.Past.Length);
        for (int i = 0; i < Math.Min(a.Past.Length, b.Past.Length); i++)
            Bytes($"visit {i}", JourneyFile.WritePlace(left.Earlier(a.Past[i])), JourneyFile.WritePlace(right.Earlier(b.Past[i])));
        return good ? 0 : 1;
    }
}
