using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Figure;

/// <summary>What an exchange leaves inside the traveller. One unit here is
/// a unit of the small grid. Nothing can be spent back into the world.</summary>
public sealed class Slope(ulong seed)
{
    public const int Deluge = 156;
    private const int Settle = 1200;
    private const long PerMetre = 16 * 65536;
    private double _earned;
    private int _phase, _settle, _dams;
    private bool _released = true, _back;
    public Watershed? Hill { get; private set; }
    public bool Inside { get; private set; }
    public int Way { get; private set; }
    public int Rain { get; private set; }
    public int Awake { get; private set; }
    public bool Has(Gift gift) => (Awake & (1 << (int)gift)) != 0;
    public static string Label(Gift gift) => gift switch
    {
        Gift.Leap => "LEAP HIGHER", Gift.Float => "HANG LONGER", Gift.Hoist => "RISE AS YOU POUR",
        Gift.Slip => "SLIP FARTHER", Gift.Glide => "GLIDE FARTHER", Gift.Decoy => "DECOY LINGERS",
        Gift.Plunge => "PLUNGE FASTER", Gift.Quarry => "SLAMS DIG DEEPER", Gift.Shock => "SLAMS HIT WIDER",
        Gift.Pour => "POUR FASTER", Gift.Recoil => "AIR POUR KICKS BACK", Gift.Drench => "PUSH SOAKED FOES",
        Gift.Draw => "DRAW FASTER", Gift.Tow => "PULL POTS CLOSER", Gift.Siphon => "DRAIN FOES FASTER",
        Gift.Strike => "HIT HARDER", Gift.Lift => "TOSS FOES HIGHER", Gift.Split => "CRACK GROUND AHEAD",
        Gift.Root => "LESS KNOCKBACK", Gift.Shell => "SPILL LESS WHEN HIT", Gift.Recover => "RECOVER SOONER",
        Gift.Run => "RUN FASTER", Gift.Wade => "WADE FASTER", Gift.Vault => "HIGHER SLIP LEAPS",
        _ => throw new ArgumentOutOfRangeException(nameof(gift))
    };
    public long Spent { get; private set; }
    public double Earned => _earned;
    public long Total => (long)(PerMetre * (32.0 * _earned / (110.0 + _earned)));
    public long Ready => Total - Spent;
    public float Water => (float)Ready / PerMetre;
    public int Blocked(int way) => (_dams & (1 << way)) == 0 ? -1 : 1;
    public static float Need(Gift gift) => (int)gift % 3 == 0 ? 1 : 2.4f;
    public float Fill(Gift gift) => (Hill?.Held(gift) ?? 0) / (PerMetre * Need(gift));

    // Credit is the increase in the actual local account, after the cap.
    internal void Earn(float credit) => _earned += credit;
    public void Earlier(ulong journey) => seed = journey;

    public void Open(int original)
    {
        if (Hill == null)
        {
            seed ^= (ulong)(uint)original << 32;
            Hill = new Watershed(seed);
            _dams = Hill.OriginalDams;
        }
        Inside = true;
    }

    internal void Close(in Wish wish)
    {
        Inside = false;
        Rain = 0;
        _released = true;
        _back = Held(wish);
    }

    private static bool Held(in Wish wish) =>
        wish.Pour > 0 || wish.Draw > 0 || (wish.Held & (Deeds.Strike | Deeds.Heavy)) != 0;

    public bool Returning => _back;
    internal Wish Outside(in Wish wish)
    {
        if (!_back) return wish;
        _back = Held(wish);
        return _back ? wish with { Pour = 0, Draw = 0, Pressed = wish.Pressed & ~(Deeds.Heavy | Deeds.Strike) } : wish;
    }

    /// <summary>One body tick. In here the directions are those of the page,
    /// positive Y up. Water still on its way keeps running when we close.</summary>
    public void Step(in Wish wish)
    {
        if (Hill is not { } hill || (!Inside && _settle <= 0)) return;
        if (Inside)
        {
            if (wish.Move.LengthSquared() > 0.12f)
                Way = Watershed.Direction(new Vector2(wish.Move.X, -wish.Move.Y));
            if ((wish.Held & Deeds.Heavy) == 0) (Rain, _released) = (0, true);
            else if (_released && ++Rain >= Deluge)
            {
                _released = false;
                hill.Wash();
                (Spent, Awake, _dams, _settle, _phase) = (0, 0, hill.OriginalDams, 0, 0);
            }
            if (Rain == 0 && (wish.Pressed & Deeds.Strike) != 0)
            {
                _dams ^= 1 << Way;
                hill.ShapeDams(_dams);
                _settle = Settle;
            }
        }
        if (++_phase != 4) return;
        _phase = 0;
        FlowGrid g = hill.Grid;
        if (Inside && Rain == 0)
        {
            if (wish.Draw > 0 && Spent > 0)
            {
                long back = hill.Recall(Way, g.UnitsOf(4.8f * g.Settings.StepSeconds * wish.Draw));
                Spent -= back;
                if (back > 0) _settle = Settle;
            }
            else if (wish.Pour > 0 && Ready > 0)
            {
                Vector2 at = hill.Rivers[Way].At(13);
                long give = Math.Min(Ready, g.UnitsOf(2.2f * g.Settings.StepSeconds * wish.Pour));
                Spent += g.Pour(at.X, at.Y, 2.35f, give);
                _settle = Settle;
            }
        }
        if (_settle <= 0) return;
        _settle -= 4;
        g.Step(wear: false);
        Awake = hill.Measure(true, Awake);
    }

    internal void Keep(Fields s)
    {
        seed = s.Value(seed);
        _earned = s.Value(_earned);
        if (!(_earned >= 0 && double.IsFinite(_earned))) throw new InvalidDataException("Bad earnings.");
        if (!s.Value(Hill != null))
        {
            if (s.Reading)
            {
                Hill = null;
                Inside = _back = false;
                (Awake, Spent, Rain, Way, _phase, _settle) = (0, 0, 0, 0, 0, 0);
            }
            return;
        }
        if (s.Reading) Hill = new Watershed(seed);
        Inside = s.Value(Inside);
        Way = s.Count(Way, Watershed.Ways - 1);
        Rain = s.Count(Rain, Deluge);
        _released = s.Value(_released);
        _back = s.Value(_back);
        _dams = s.Count(_dams, 255);
        _phase = s.Count(_phase, 3);
        _settle = s.Count(_settle, Settle);
        Awake = s.Count(Awake, 0xffffff);
        Spent = s.Value(Spent);
        Hill!.Keep(s, _dams);
        if (s.Reading && (Spent < 0 || Spent > Total || Spent != Hill.Grid.FluidUnits() || Hill.Measure(false, Awake) != Awake))
            throw new InvalidDataException("Bad pool.");
    }
}
