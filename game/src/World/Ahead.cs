using System.Linq;
using System.Threading.Tasks;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using SecretGame.Core.Play;

namespace SecretGame.Game.World;

/// <summary>
/// What takes long to make while loading and needs nothing of the engine. All of it is begun at once and side by side, before the scene is built. Whoever needs one of these asks
/// for its Result, and waits only if it is not ready.
/// </summary>
internal static class Ahead
{
    public const int Patterns = 1024;

    public static readonly Task<byte[]> Silk = Task.Run(() => Swatch.Silk(Patterns)), Matter = Task.Run(() => Swatch.Matter(Patterns));
    public static readonly Task<Solid.Mesh>[] Lumps = [.. Enumerable.Range(0, LoomWeight.Kinds).Select(kind => Task.Run(() => LoomWeight.Shape(kind).Triangles(LoomWeight.Cell)))];
    public static readonly Task<Solid.Mesh> Figure = Task.Run(() => Trimmings.Sew(Idol.Shape(Build.Default).Triangles(Idol.Cell)));
    /// <summary>One for each kind of the others.</summary>
    public static readonly Task<Solid.Mesh>[] Others = [.. Enumerable.Range(0, Mould.Kinds).Select(kind => Task.Run(() => Mould.Of((Kind)kind).Shape()))];
    /// <summary>
    /// Code is slow the first time, for it is compiled then, and again better once it has run thirty times. This gets both over with, on a small land that nobody sees. Otherwise
    /// the first step would hold up the second or third picture for 40 ms.
    /// </summary>
    public static readonly Task Practice = Task.Run(Practise);

    /// <summary>Any use of this class begins all of it.</summary>
    public static void Begin() { }

    private static void Practise()
    {
        var land = new Land(new FlowGrid(32, 32, new FlowSettings()));
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) land.Grid.Ground[land.Grid.At(x, y)] = x < 16 ? 6f : 0.2f * y;
        var drift = new Drift(land.Grid);
        var spray = new Spray(land);
        var overflow = new Overflow(land.Grid);
        var around = new Surroundings(land.Grid);
        for (int n = 0; n < 40; n++)
        {
            land.Pour(-0.05f * land.Wide, 0f, 0.2f * land.Wide, land.PerStep(20));
            land.Step();
            drift.Step();
            drift.Churned(16, 16, 2, 0.5f);
            spray.Step();
            overflow.Record();
            around.Follow(0.25f);
        }
    }
}
