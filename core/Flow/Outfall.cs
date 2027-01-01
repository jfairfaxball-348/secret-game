using SecretGame.Core.Saving;

namespace SecretGame.Core.Flow;

/// <summary>What one stretch of a rim lets go of in <see cref="Fall.Turn"/> steps. Metres from the middle of its own land.</summary>
public readonly record struct Spill(float X, float Y, long Units, long Silt, bool Sings);

/// <summary>Counts what goes over the rim of a land, for so many steps at a time.</summary>
public sealed class Outfall
{
    /// <summary>Less than this is not worth a fall, in units: a small bucket in ten seconds.</summary>
    public const long Least = 4000;
    private long[] _fluid = [], _silt = [];
    private long _since = -1;
    /// <summary>What went over in the last whole turn. It is another array each time.</summary>
    public Spill[] Last { get; private set; } = [];

    /// <summary>Between two steps of the land, after every one of them.</summary>
    public void Look(Land land)
    {
        FlowGrid g = land.Grid;
        if (_since >= 0 && g.Steps - _since < Fall.Turn) return;
        if (_since >= 0) Last = Since(land, _fluid, _silt);
        Begin(land);
    }

    public void Begin(Land land)
    {
        if (_fluid.Length != land.Grid.RimUnits.Length) (_fluid, _silt) = (new long[land.Grid.RimUnits.Length], new long[land.Grid.RimUnits.Length]);
        land.Grid.RimUnits.CopyTo(_fluid, 0);
        land.Grid.RimSiltUnits.CopyTo(_silt, 0);
        _since = land.Grid.Steps;
    }

    public void Forget() => (_since, Last) = (-1, []);

    public static Spill[] Since(Land land, long[] fluid, long[] silt)
    {
        FlowGrid g = land.Grid;
        List<Spill> all = [];
        for (int k = 0; k < fluid.Length; k++)
            if (g.RimUnits[k] - fluid[k] is >= Least and var units)
            {
                var at = Middle(g, k);
                all.Add(new Spill(at.X, at.Y, units, g.RimSiltUnits[k] - silt[k], false));
            }
        return [.. all];
    }

    public static System.Numerics.Vector2 Middle(FlowGrid g, int stretch) => g.Verges[stretch * FlowGrid.StretchCells + FlowGrid.StretchCells / 2].At;

    internal static Spill Keep(Fields s, Spill a) => new(s.Value(a.X), s.Value(a.Y), s.Value(a.Units), s.Value(a.Silt), s.Value(a.Sings));

    internal void Keep(Fields s)
    {
        _since = s.Value(_since);
        if (_since >= 0)
        {
            int n = s.Count(_fluid.Length, 1024);
            if (s.Reading) (_fluid, _silt) = (new long[n], new long[n]);
            for (int k = 0; k < n; k++) (_fluid[k], _silt[k]) = (s.Value(_fluid[k]), s.Value(_silt[k]));
        }
        List<Spill> last = [.. Last];
        s.List(last, a => Keep(s, a));
        Last = [.. last];
    }
}
