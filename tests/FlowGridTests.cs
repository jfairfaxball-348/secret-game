using System.Diagnostics;
using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class FlowConservationTests
{
    [Theory]
    [InlineData(1, 64)]
    [InlineData(2, 64)]
    [InlineData(3, 96)]
    [InlineData(4, 192)]
    public void Closed_box_keeps_every_unit(ulong seed, int size)
    {
        var grid = TestLand.Hill(size, seed, new FlowSettings { Rim = Rim.Wall }).Grid;
        long solid = grid.GroundUnits();
        long fluid = grid.Pour(size * 0.5f, size * 0.5f, size * 0.12f, grid.UnitsOf(900));
        for (int i = 0; i < 900; i++) grid.Step();
        Assert.Equal(fluid, grid.FluidUnits());
        Assert.Equal(solid, grid.GroundUnits() + grid.SiltUnits());
        Assert.Equal(0, grid.SpilledUnits);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    public void Open_rim_accounts_for_what_falls_off(ulong seed)
    {
        var grid = TestLand.Hill(96, seed).Grid;
        long solid = grid.GroundUnits(), fluid = 0;
        var rng = new Rng(seed);
        for (int i = 0; i < 1500; i++)
        {
            if (i % 5 == 0) fluid += grid.Pour(rng.Range(10, 86), rng.Range(10, 86), rng.Range(2, 9), grid.UnitsOf(rng.Range(1, 40)));
            grid.Step();
        }
        Assert.True(grid.SpilledUnits > 0, "the test should make some fluid leave");
        Assert.Equal(fluid, grid.FluidUnits() + grid.SpilledUnits);
        Assert.Equal(solid, grid.GroundUnits() + grid.SiltUnits() + grid.SpilledSiltUnits);
    }
}

public class FlowStabilityTests
{
    [Fact]
    public void Still_fluid_clears_completely()
    {
        var grid = new FlowGrid(64, 64, new FlowSettings { Rim = Rim.Wall });
        grid.SetGround((x, y) => 2f);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                grid.Depth[grid.At(x, y)] = 1f;
                grid.Silt[grid.At(x, y)] = 0.05f - 0.05f % FlowGrid.Unit;
            }
        long solid = grid.GroundUnits() + grid.SiltUnits();
        for (int i = 0; i < 600; i++) grid.Step();
        Assert.Equal(0, grid.SiltUnits());
        Assert.Equal(solid, grid.GroundUnits());
    }

    [Fact]
    public void Extreme_pours_stay_finite_and_never_go_negative()
    {
        var grid = TestLand.Hill(64, 5).Grid;
        var rng = new Rng(5);
        for (int i = 0; i < 1200; i++)
        {
            if (i % 40 == 0) grid.Pour(rng.Range(5, 59), rng.Range(5, 59), 3f, grid.UnitsOf(4000));
            grid.Step();
            if (i % 10 != 0) continue;
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                {
                    int c = grid.At(x, y);
                    Assert.True(grid.Depth[c] >= 0f && grid.Depth[c] < 200f, $"depth {grid.Depth[c]} at step {i}");
                    Assert.True(grid.Silt[c] >= 0f, $"silt {grid.Silt[c]} at step {i}");
                    Assert.True(float.IsFinite(grid.Ground[c]) && float.IsFinite(grid.FlowX[c]) && float.IsFinite(grid.FlowY[c]));
                }
        }
    }

    /// <summary>A sound scheme lets a bump die away. An unsound one lets a checkerboard grow out of it.</summary>
    [Theory]
    [MemberData(nameof(CellsAndDepths))]
    public void Deep_fluid_calms_down(float cell, float depth)
    {
        var grid = new FlowGrid(64, 64, new FlowSettings { CellSize = cell, Rim = Rim.Wall });
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) grid.Depth[grid.At(x, y)] = FlowGrid.Quantise(depth);
        grid.Pour(32, 32, 6, grid.UnitsOf(20f * depth * cell * cell));
        for (int i = 0; i < 600; i++) grid.Step(wear: false);
        for (int y = 1; y < 63; y++)
            for (int x = 1; x < 63; x++)
            {
                float At(int a, int b) => grid.Depth[grid.At(a, b)];
                float odd = At(x, y) - 0.25f * (At(x - 1, y) + At(x + 1, y) + At(x, y - 1) + At(x, y + 1));
                Assert.True(MathF.Abs(odd) < 0.01f, $"{odd} m out of line at {x},{y} in {grid.Parts} part(s)");
            }
    }

    public static TheoryData<float, float> CellsAndDepths()
    {
        var data = new TheoryData<float, float>();
        foreach (float cell in (float[])[100f / 192f, 100f / 256f, 100f / 384f])
            foreach (float depth in (float[])[1f, 5f, 12f, 20f, 45f]) data.Add(cell, depth);
        return data;
    }

    [Fact]
    public void A_still_pool_goes_flat()
    {
        var grid = new FlowGrid(64, 64, new FlowSettings { Rim = Rim.Wall });
        grid.SetGround((x, y) => 2f + 3f * ((x - 32f) * (x - 32f) + (y - 32f) * (y - 32f)) / (32f * 32f));
        grid.Pour(32, 32, 8, grid.UnitsOf(260));
        for (int i = 0; i < 5400; i++) grid.Step(wear: false);
        float low = float.MaxValue, high = float.MinValue;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int c = grid.At(x, y);
                if (grid.Depth[c] < 0.1f) continue;
                low = MathF.Min(low, grid.Ground[c] + grid.Depth[c]);
                high = MathF.Max(high, grid.Ground[c] + grid.Depth[c]);
            }
        Assert.True(high - low < 0.02f, $"surface varies by {high - low} m");
    }

    [Fact]
    public void Equal_seeds_give_equal_worlds_and_different_seeds_do_not()
    {
        ulong Run(ulong seed)
        {
            var grid = TestLand.Hill(96, seed).Grid;
            grid.Pour(48, 48, 9, grid.UnitsOf(700));
            for (int i = 0; i < 600; i++) grid.Step();
            return grid.Fingerprint();
        }
        Assert.Equal(Run(3), Run(3));
        Assert.NotEqual(Run(3), Run(4));
    }
}

public class FlowOracleTests
{
    /// <summary>Rows where nothing can move are skipped. That must be a pure saving: same state, bit for bit, at every moment.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Skipping_what_cannot_move_changes_nothing(ulong seed)
    {
        Land quick = TestLand.HillAndHollow(64, seed), full = TestLand.HillAndHollow(64, seed);
        full.Grid.NothingSleeps = true;
        var rng = new Rng(seed);
        for (int i = 0; i < 1500; i++)
        {
            // Bursts at random places, some on the rim and some very deep, with quiet between, so that rows wake and fall asleep.
            float x = rng.Range(-50, 50), y = rng.Range(-50, 50), radius = rng.Range(2, 9), amount = rng.Range(1, 400);
            bool pour = rng.Chance(0.02f), draw = rng.Chance(0.05f), dryUp = rng.Chance(0.006f);
            foreach (Land land in (Land[])[quick, full])
            {
                if (i == 700) land.Springs.Clear();
                if (pour) land.Pour(x, y, radius, land.Grid.UnitsOf(amount));
                if (draw) land.Draw(y, x, radius, land.Grid.UnitsOf(amount));
                // Everything on one side gone at once: whole rows fall asleep while their old flows are still in memory.
                if (dryUp) for (int n = 0; n < 8; n++) land.Draw(x, y, 70f, long.MaxValue / 4);
                land.Step();
            }
            if (i % 5 == 0) Assert.Equal(full.Fingerprint(), quick.Fingerprint());
        }
        Assert.Equal(full.Fingerprint(), quick.Fingerprint());
        Assert.Equal(0, quick.Unaccounted);
    }

    /// <summary>
    /// The same step written as plainly as possible, one cell at a time. The fast version must match it
    /// to the last bit, which also proves the result does not depend on vector width.
    /// </summary>
    [Fact]
    public void Fast_version_matches_the_plain_one_exactly()
    {
        var fast = TestLand.Hill(64, 21).Grid;
        var plain = new PlainFlow(fast);
        fast.Pour(32, 30, 7, fast.UnitsOf(420));
        plain.CopyDepth(fast);
        for (int i = 0; i < 400; i++)
        {
            fast.Step(wear: false);
            Assert.Equal(1, fast.Parts);
            plain.Step();
        }
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                Assert.Equal(plain.Depth[x, y], fast.Depth[fast.At(x, y)]);
    }

    private sealed class PlainFlow
    {
        private readonly int _n;
        private readonly FlowSettings _s;
        private readonly float[,] _ground;
        public readonly float[,] Depth;
        private float[,] _x, _y;

        public PlainFlow(FlowGrid source)
        {
            _n = source.Width;
            _s = source.Settings;
            _ground = new float[_n, _n];
            Depth = new float[_n, _n];
            _x = new float[_n + 1, _n];
            _y = new float[_n, _n + 1];
            for (int y = 0; y < _n; y++)
                for (int x = 0; x < _n; x++) _ground[x, y] = source.Ground[source.At(x, y)];
        }

        public void CopyDepth(FlowGrid source)
        {
            for (int y = 0; y < _n; y++)
                for (int x = 0; x < _n; x++) Depth[x, y] = source.Depth[source.At(x, y)];
        }

        private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < _n && y < _n;
        private float GroundAt(int x, int y) => Inside(x, y) ? _ground[x, y] : _ground[Math.Clamp(x, 0, _n - 1), Math.Clamp(y, 0, _n - 1)] - _s.CellSize;
        private float DepthAt(int x, int y) => Inside(x, y) ? Depth[x, y] : 0f;

        private float Pipe(float flow, int ax, int ay, int bx, int by)
        {
            float ga = GroundAt(ax, ay), gb = GroundAt(bx, by), a = ga + DepthAt(ax, ay), b = gb + DepthAt(bx, by);
            float film = MathF.Max(a, b) - MathF.Max(ga, gb);
            float push = _s.Gravity * _s.StepSeconds / _s.CellSize, drag = 3f * _s.Viscosity * _s.StepSeconds;
            float Skin(float depth) => _s.BeadHeight * MathF.Max(0f, 1f - depth * (1f / _s.BeadDepth));
            float da = DepthAt(ax, ay), db = DepthAt(bx, by), head = (a + Skin(da)) - (b + Skin(db));
            float from = head > 0f ? da : db, behind = from - (head > 0f ? DepthAt(2 * ax - bx, 2 * ay - by) : DepthAt(2 * bx - ax, 2 * by - ay)), ahead = (head > 0f ? db : da) - from;
            float gentler = behind > 0f && ahead > 0f ? MathF.Min(behind, ahead) : behind < 0f && ahead < 0f ? MathF.Max(behind, ahead) : 0f;
            film *= 1f + 0.5f * _s.Sharpness * gentler / (from + 1e-6f);
            if (!(film > _s.ClingDepth)) return 0f;
            float resist = drag / (film * (film + _s.Slip) + 1e-6f)
                + _s.Roughness * _s.StepSeconds * MathF.Max(SpeedAt(ax, ay), SpeedAt(bx, by)) / MathF.Max(film, _s.ClingDepth);
            float next = (flow + push * film * head) / (1f + resist);
            float limit = film * _s.MaxSpeed;
            return MathF.Min(MathF.Max(next, -limit), limit);
        }

        private float AlongX(int x, int y) => Inside(x, y) ? (_x[x, y] + _x[x + 1, y]) * 0.5f / MathF.Max(Depth[x, y], 0.03f) : 0f;
        private float AlongY(int x, int y) => Inside(x, y) ? (_y[x, y] + _y[x, y + 1]) * 0.5f / MathF.Max(Depth[x, y], 0.03f) : 0f;
        private float SpeedAt(int x, int y) => MathF.Sqrt(AlongX(x, y) * AlongX(x, y) + AlongY(x, y) * AlongY(x, y));

        /// <summary>The flow of one pipe after its neighbours have shared theirs. The pipe lies between cells (x - dx, y - dy) and (x, y).</summary>
        private float Blend(float[,] flow, int x, int y, int dx, int dy)
        {
            float Near(int i, int j) => flow[Math.Clamp(i, 0, flow.GetLength(0) - 1), Math.Clamp(j, 0, flow.GetLength(1) - 1)];
            float c = FlowGrid.Cohesion(_s, _s.StepSeconds), own = 1f - c, others = c * 0.25f, carry = 0.5f * _s.Carry * _s.StepSeconds / _s.CellSize;
            float alongX = carry * (AlongX(x - dx, y - dy) + AlongX(x, y)), alongY = carry * (AlongY(x - dx, y - dy) + AlongY(x, y));
            float left = MathF.Max(alongX, 0f), right = MathF.Max(-alongX, 0f), above = MathF.Max(alongY, 0f), below = MathF.Max(-alongY, 0f);
            float total = (left + right) + (above + below), part = MathF.Min(1f, own / (total + 1e-6f));
            return (own - total * part) * flow[x, y]
                + (((others + left * part) * Near(x - 1, y) + (others + right * part) * Near(x + 1, y))
                + ((others + above * part) * Near(x, y - 1) + (others + below * part) * Near(x, y + 1)));
        }

        public void Step()
        {
            var nextX = new float[_n + 1, _n];
            var nextY = new float[_n, _n + 1];
            for (int y = 0; y < _n; y++) for (int x = 0; x <= _n; x++) nextX[x, y] = Pipe(Blend(_x, x, y, 1, 0), x - 1, y, x, y);
            for (int y = 0; y <= _n; y++) for (int x = 0; x < _n; x++) nextY[x, y] = Pipe(Blend(_y, x, y, 0, 1), x, y - 1, x, y);
            _x = nextX;
            _y = nextY;
            var share = new float[_n, _n];
            for (int y = 0; y < _n; y++)
                for (int x = 0; x < _n; x++)
                {
                    float leaving = MathF.Max(_x[x + 1, y], 0f) - MathF.Min(_x[x, y], 0f) + MathF.Max(_y[x, y + 1], 0f) - MathF.Min(_y[x, y], 0f);
                    share[x, y] = MathF.Min(1f, 0.999f * Depth[x, y] / (leaving * (_s.StepSeconds / _s.CellSize) + 1e-9f));
                }
            float Share(int x, int y) => Inside(x, y) ? share[x, y] : 0f;
            static float Whole(float flow) => MathF.Truncate(flow * 65536f) / 65536f;
            float perStep = _s.StepSeconds / _s.CellSize * 65536f;
            var mx = new float[_n + 1, _n];
            var my = new float[_n, _n + 1];
            for (int y = 0; y < _n; y++)
                for (int x = 0; x <= _n; x++)
                {
                    _x[x, y] = Whole(_x[x, y] * (_x[x, y] > 0f ? Share(x - 1, y) : Share(x, y)));
                    mx[x, y] = MathF.Truncate(_x[x, y] * perStep) * FlowGrid.Unit;
                }
            for (int y = 0; y <= _n; y++)
                for (int x = 0; x < _n; x++)
                {
                    _y[x, y] = Whole(_y[x, y] * (_y[x, y] > 0f ? Share(x, y - 1) : Share(x, y)));
                    my[x, y] = MathF.Truncate(_y[x, y] * perStep) * FlowGrid.Unit;
                }
            for (int y = 0; y < _n; y++)
                for (int x = 0; x < _n; x++)
                    Depth[x, y] += (mx[x, y] - mx[x + 1, y]) + (my[x, y] - my[x, y + 1]);
        }
    }
}

/// <summary>
/// The same land must come out of any processor, however many numbers it handles at once. So this runs everything, wear and
/// picture included, a second time in a program of its own that is told to handle half as many.
/// </summary>
public class FlowWidthTests
{
    private const string FileVariable = "SECRET_GAME_WIDTH_FILE";

    [Fact]
    public void Results_do_not_depend_on_the_width_of_vectors()
    {
        if (Environment.GetEnvironmentVariable(FileVariable) is { Length: > 0 } asked)
        {
            File.WriteAllLines(asked, Results());
            return;
        }
        string file = Path.Combine(Path.GetTempPath(), $"secret-game-{Guid.NewGuid():N}.txt");
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!, ["-noLogo", "-method", $"*{nameof(FlowWidthTests)}*"]) { CreateNoWindow = true, RedirectStandardOutput = true };
            start.Environment[FileVariable] = file;
            start.Environment["DOTNET_EnableAVX2"] = "0";
            using Process narrow = Process.Start(start)!;
            string[] here = Results();
            narrow.StandardOutput.ReadToEnd();
            Assert.True(narrow.WaitForExit(60_000));
            string[] there = File.ReadAllLines(file);
            Assert.NotEqual(here[0], there[0]);
            Assert.Equal(here[1..], there[1..]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static string[] Results()
    {
        var lines = new List<string> { $"{Vector<float>.Count} at once" };
        for (ulong seed = 1; seed <= 3; seed++)
        {
            Land land = TestLand.HillAndHollow(96, seed);
            // The last one as further down, where weight leans.
            land.Leans = seed == 3 ? 1f : 0f;
            for (int i = 0; i < 1200; i++)
            {
                if (seed == 3) land.Weigh(new Vector3(0.01f * i - 6f, 0f, 2f), 35f);
                if (i % 60 < 30) land.Draw(20f, 20f, 8f, land.PerStep(8));
                if (i % 200 < 40) land.Pour(-10f, 5f, 3f, land.PerStep(30));
                land.Step();
            }
            var picture = new float[96 * 96 * 4];
            new LandPicture(land.Grid).Write(picture);
            ulong seen = 17;
            foreach (float f in picture) seen = seen * 31 + BitConverter.SingleToUInt32Bits(f);
            lines.Add($"{land.Fingerprint():X16} {seen:X16}");
        }
        return [.. lines];
    }
}
