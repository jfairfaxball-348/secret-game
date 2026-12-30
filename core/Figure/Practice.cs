using System.Numerics;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Figure;

public enum Use { Run, Jump, Fall, Land, Slip, Pour, Draw, Strike, Withstand, Still }
public enum Slot { Hand, Back, Line }
public enum Piece { None, Fork, Spout, Wick, Auger, Sail, Keel, Spring, Yoke, Fan, Well, Hook, Knot }

/// <summary>What shows on one body, also after it has become clay. Two bits per sign,
/// then a piece and its two stages of opening in each of the three places.</summary>
public readonly record struct Patina(ulong Code)
{
    public int Sign(Use use) => (int)(Code >> (2 * (int)use)) & 3;
    public Piece Worn(Slot slot) => (Piece)(Code >> (20 + 6 * (int)slot) & 15);
    public int Stage(Slot slot) => (int)(Code >> (24 + 6 * (int)slot)) & 3;
    public static Slot Place(Piece piece) => (Slot)(((int)piece - 1) / 4);
    public static Patina Read(ulong bits)
    {
        Patina p = new(bits);
        if (bits >> 38 != 0) throw new InvalidDataException("Bad marks.");
        for (Slot slot = 0; slot <= Slot.Line; slot++)
        {
            Piece item = p.Worn(slot);
            if (p.Stage(slot) > 2 || (item == Piece.None ? p.Stage(slot) != 0 : Place(item) != slot))
                throw new InvalidDataException("Bad fitting.");
        }
        return p;
    }
}

/// <summary>The learner carries the result. The ground remembers the opportunities used up.
/// Neither how long a key was held nor the number of pictures drawn enters the account.</summary>
public sealed class Practice(ulong seed = 1)
{
    public Slope Slope { get; } = new(seed);
    private readonly float[] _work = new float[10], _wear = new float[12];
    private readonly Piece[] _wearing = new Piece[3];
    private readonly Dictionary<int, float> _spent = [];
    public const float PerPlace = 4f;
    public double Total { get; private set; }
    public Patina? FirstLoss { get; private set; }
    public float Done(Use use) => _work[(int)use];
    public float Done(Piece piece) => piece == Piece.None ? 0 : _wear[(int)piece - 1];
    public Piece Hand => _wearing[0];
    public Piece Back => _wearing[1];
    public Piece Line => _wearing[2];
    public int Stage(Piece piece) => Done(piece) switch { >= 40 => 2, >= 8 => 1, _ => 0 };

    /// <summary>Staged close-ups only. Does not alter capacity or the records of the land.</summary>
    public void TryOn(IEnumerable<Piece> pieces, int stage)
    {
        if (stage is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(stage));
        foreach (Piece p in pieces)
        {
            if (p == Piece.None) continue;
            Take(p, false);
            _wear[(int)p - 1] = stage == 2 ? 40 : stage * 8;
        }
    }
    public float Capacity => Vessel.Most + (Total switch { >= 48000 => 8, >= 16000 => 6, >= 4000 => 4, >= 500 => 2, _ => 0 });

    // A short trial on a single bank still has the original feel. No accumulation
    // makes a step more than a small fraction better than the very first one.
    public float Ease(Use use)
    {
        float n = Math.Max(0f, Done(use) - 12f);
        return n / (n + 900f);
    }

    public Patina Look
    {
        get
        {
            ulong bits = 0;
            for (int i = 0; i < _work.Length; i++)
                bits |= (_work[i] switch { >= 600f => 3UL, >= 100f => 2UL, >= 12f => 1UL, _ => 0UL }) << (2 * i);
            for (int i = 0; i < 3; i++)
                bits |= ((ulong)_wearing[i] | (ulong)(uint)Stage(_wearing[i]) << 4) << (20 + 6 * i);
            return new(bits);
        }
    }

    private float Earn(Vector3 feet, int kind, float amount)
    {
        if (amount <= 0f) return 0;
        static int Cell(float x) => Math.Clamp((int)MathF.Floor(x / 10 + 5.5f), 0, 10);
        int key = kind * 121 + Cell(feet.X) + 11 * Cell(feet.Z);
        float before = _spent.GetValueOrDefault(key);
        if (before >= PerPlace) return 0;
        float after = Math.Min(before + amount, PerPlace);
        _spent[key] = after;
        return after - before;
    }

    internal float Learn(Vector3 at, Use use, float amount)
    {
        float gain = Earn(at, (int)use, amount);
        _work[(int)use] += gain;
        Total += gain;
        return gain;
    }

    internal void Open(Vector3 at, Piece piece, float amount)
    {
        if (piece == Piece.None || _wearing[(int)Patina.Place(piece)] != piece) return;
        _wear[(int)piece - 1] += Earn(at, 9 + (int)piece, amount);
    }

    internal void Take(Piece piece, bool absorb)
    {
        int i = (int)Patina.Place(piece);
        if (!absorb) { _wearing[i] = piece; return; }
        // Work it into the old fitting. Even an empty slot gives something to the body.
        if (_wearing[i] != Piece.None) _wear[(int)_wearing[i] - 1] += 4;
        Use way = i switch { 0 => Use.Draw, 1 => Use.Withstand, _ => Use.Fall };
        _work[(int)way] += 8;
        Total += 8;
    }

    internal void Lost(bool earlier) => FirstLoss ??= earlier ? default(Patina) : Look;
    internal void Leave() => _spent.Clear();

    internal void Keep(Fields s, bool traveller)
    {
        static float Check(float value, float limit = float.MaxValue) =>
            value >= 0 && value <= limit ? value : throw new InvalidDataException("Bad practice.");
        int n = s.Count(_spent.Count, 22 * 121);
        if (s.Reading)
        {
            _spent.Clear();
            for (int i = 0; i < n; i++)
                _spent.Add(s.Count(0, 22 * 121 - 1), Check(s.Value(0f), PerPlace));
        }
        else foreach (var (key, used) in _spent) { s.Value(key); s.Value(used); }
        if (!traveller) return;
        Total = s.Value(Total);
        if (Total < 0 || !double.IsFinite(Total)) throw new InvalidDataException("Bad practice sum.");
        for (int i = 0; i < _work.Length; i++) _work[i] = Check(s.Value(_work[i]));
        for (int i = 0; i < _wear.Length; i++) _wear[i] = Check(s.Value(_wear[i]));
        for (int i = 0; i < 3; i++)
        {
            Piece p = _wearing[i] = s.Value(_wearing[i]);
            if (p != Piece.None && (!Enum.IsDefined(p) || (int)Patina.Place(p) != i))
                throw new InvalidDataException("Wrong slot.");
        }
        FirstLoss = s.Value(FirstLoss != null) ? Patina.Read(s.Value(FirstLoss.GetValueOrDefault().Code)) : null;
    }
}
