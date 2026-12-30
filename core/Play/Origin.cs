using SecretGame.Core.Figure;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;

namespace SecretGame.Core.Play;

/// <summary>The first air belongs to the traveller, not the sequence of destinations.
/// A blank origin is an old or staged traveller. Never infer it from a departure count.</summary>
public sealed partial class Origin
{
    public const int Row = 720, Catch = 565, End = Row * Imprint.Parts + 300;
    private ulong _seed;
    private int _together;
    public int Tick { get; private set; } = End;
    public bool Aloft => Tick < End;
    public bool Again { get; private set; }
    public float Across { get; private set; }
    public float Lean { get; private set; }
    public int Part => Tick / Row;
    public int Within => Tick % Row;
    public int Nearest => Across < -0.5f ? -1 : Across > 0.5f ? 1 : 0;
    public Imprint Now { get; private set; }
    public Imprint Original { get; private set; }
    public Imprint? FirstLoss { get; private set; }
    public Imprint Echo => FirstLoss ?? Original;

    public void Begin(ulong seed)
    {
        _seed = Rng.For(seed, "fired").State;
        Tick = 0;
    }

    // All three choices occur, in a different order on each pass.
    public Imprint Offer(int side)
    {
        if (Part >= Imprint.Parts) return Now;
        var rng = new Rng(_seed + (ulong)Part);
        int middle = rng.Next(3);
        int offset = rng.Chance(0.5f) ? side : -side;
        return Now.With(Part, 1 + (middle + offset + 3) % 3);
    }

    public void Fall(in Wish wish, Bearing bearing)
    {
        if (!Aloft) return;
        if (Again && (wish.Pour < 0.4f || wish.Draw < 0.4f))
        {
            (Tick, Again, _together) = (End, false, 0);
            return;
        }
        float steering = Within < Catch && Part < Imprint.Parts ? wish.Move.X : 0f;
        Lean += (steering - Lean) * 0.08f;
        if (Within < Catch - 38 && Part < Imprint.Parts)
            Across = Math.Clamp(Across + 1.62f * Lean * Body.StepSeconds, -1f, 1f);
        else Across += (Nearest - Across) * 0.12f;
        if (Within == Catch && Part < Imprint.Parts)
        {
            Now = Offer(Nearest);
            bearing.Fit(Now);
            if (!Again && Part == Imprint.Parts - 1) Original = Now;
        }
        if (++Tick == End) Again = false;
    }

    // In a quiet place hold both hands open. Letting go keeps only what has reached us.
    public Wish Hands(in Wish wish, Body body, float nearest)
    {
        if (wish.Pour < 0.85f || wish.Draw < 0.85f || !body.OnGround || body.Losing ||
            wish.Move.LengthSquared() > 0.01f || nearest < 20f || wish.Held != Deeds.None)
        {
            _together = 0;
            return wish;
        }
        // After a complete second pass wait for release before offering a third.
        if (_together == 180) return default;
        if (++_together == 180)
        {
            _seed = Rng.Mix(_seed);
            (Tick, Across, Lean, Again) = (0, 0, 0, true);
        }
        return default;
    }

    internal void Lost() => FirstLoss ??= Now;

    public byte[] Save() => Fields.Write(Keep);
    public void Restore(byte[]? data, Bearing bearing, bool hadClay = false)
    {
        if (data != null) Fields.Read(data, Keep);
        else if (hadClay) FirstLoss = default(Imprint);
        bearing.Fit(Now);
    }

    private void Keep(Fields s)
    {
        _seed = s.Value(_seed);
        Tick = s.Count(Tick, End);
        Again = s.Value(Again);
        _together = s.Count(_together, 180);
        Across = s.Value(Across);
        Lean = s.Value(Lean);
        Now = new(s.Value(Now.Code));
        Original = new(s.Value(Original.Code));
        FirstLoss = s.Value(FirstLoss != null) ? new Imprint(s.Value(FirstLoss.GetValueOrDefault().Code)) : null;
        if (!s.Reading || s.Reader.BaseStream.Position < s.Reader.BaseStream.Length) KeepRain(s);
        if (!float.IsFinite(Across) || Math.Abs(Across) > 1f || !float.IsFinite(Lean) || Math.Abs(Lean) > 1.01f)
            throw new InvalidDataException("Bad course.");
    }
}
