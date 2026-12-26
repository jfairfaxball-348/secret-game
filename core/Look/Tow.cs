using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Look;

/// <summary>
/// What is left of the line that a <see cref="Sinker"/> hung from. A loop goes through its hole and over the edges of its top to a knot, and from there it goes on to where it
/// was cut. With little weight in the lump it stands up, as if somebody held it. With much it falls over the side and lies there. Only for the eye.
/// </summary>
public sealed class Tow
{
    /// <summary>As many as the cord of a figure has, for both are drawn the same way.</summary>
    public const int Points = Cord.Points;
    /// <summary>The first two are fast to the lump: at the hole and on the edge above it. This one is the knot.</summary>
    private const int Fast = 2, Knot = 9;
    /// <summary>How far apart they are, as a share of the lump's radius: in the loop, and after the knot.</summary>
    private const float InLoop = 0.175f, After = 0.20f;

    private readonly Vector3[] _speed = new Vector3[Points], _speedB = new Vector3[Knot], _was = new Vector3[Points], _wasB = new Vector3[Knot];
    private readonly float _own;
    private float _time;
    private bool _begun;

    /// <summary>From one side of the hole over the knot to the cut end.</summary>
    public Vector3[] Long { get; } = new Vector3[Points];
    /// <summary>From the other side of the hole to the knot, where it stays.</summary>
    public Vector3[] Short { get; } = new Vector3[Points];

    /// <param name="own">Any number, so that no two of them move alike.</param>
    public Tow(int own) => _own = own * 1.7f;

    /// <param name="turned">How the lump is turned and leans.</param>
    /// <param name="far">If it is one of two on one line: the place high above where that runs over something.</param>
    public void Step(float dt, in SeenSinker s, Quaternion turned, IGround ground, Vector3? far)
    {
        SeenSinker sinker = s;
        float r = s.Radius;
        Vector3 up = Vector3.Transform(Vector3.UnitY, turned), side = Vector3.Transform(Vector3.UnitX, turned);
        float high = LoomWeight.Hole * s.Tall, there = s.WideAt(high) + 0.02f * r, edge = Sinker.Narrow * r * 0.99f;
        (Long[0], Long[1]) = (s.At + up * high + side * there, s.At + up * (s.Tall - 0.01f * r) + side * edge);
        (Short[0], Short[1]) = (s.At + up * high - side * there, s.At + up * (s.Tall - 0.01f * r) - side * edge);
        Vector3 top = s.At + up * s.Tall;
        if (!_begun)
        {
            _begun = true;
            Begin(s, top);
            // It has had time to come to rest.
            if (far == null) for (int i = 0; i < 45; i++) Step(1f / 25f, s with { Speed = default }, turned, ground, null);
        }
        _time += dt;
        if (far is Vector3 over) { Pulled(s, top, over); return; }

        float stands = Math.Clamp((0.40f - s.Full) / 0.15f, 0f, 1f);
        stands *= stands * (3f - 2f * stands);
        float rises = -17f + 30f * stands, holds = 1f - MathF.Exp(-dt * (1.1f + 3f * stands));
        for (int i = Fast; i < Points; i++) Go(ref Long[i], ref _speed[i], ref _was[i], i);
        for (int i = Fast; i < Knot; i++) Go(ref Short[i], ref _speedB[i], ref _wasB[i], i);

        void Go(ref Vector3 p, ref Vector3 v, ref Vector3 was, int i)
        {
            float along = i / (Points - 1f);
            var stir = new Vector3(MathF.Sin(_time * 0.9f + along * 4.2f + _own) + 0.5f * MathF.Sin(_time * 2.3f - along * 7f + _own), 0f, MathF.Cos(_time * 0.7f + along * 3.6f + _own) + 0.5f * MathF.Sin(_time * 1.9f + along * 6f));
            v += (stir * 0.7f * stands - v) * holds;
            v += new Vector3((top.X - p.X) * 9f * stands, rises, (top.Z - p.Z) * 9f * stands) * dt;
            float fast = v.Length();
            if (fast > 60f) v *= 60f / fast;
            was = p;
            p += v * dt;
        }

        for (int turn = 0; turn < 10; turn++)
        {
            for (int i = Fast; i < Points; i++) Keep(ref Long[i - 1], ref Long[i], i > Fast, r * (i <= Knot ? InLoop : After));
            for (int i = Fast; i < Knot; i++) Keep(ref Short[i - 1], ref Short[i], i > Fast, r * InLoop);
            Keep(ref Short[Knot - 1], ref Long[Knot], true, r * InLoop);
        }
        for (int i = Fast; i < Points; i++) Outside(ref Long[i], ref _speed[i], _was[i], i);
        for (int i = Fast; i < Knot; i++) Outside(ref Short[i], ref _speedB[i], _wasB[i], i);
        for (int i = Knot; i < Points; i++) Short[i] = Long[Knot];

        void Outside(ref Vector3 p, ref Vector3 v, Vector3 was, int i)
        {
            float thick = 0.045f * r;
            bool lies = false;
            // Not into the lump itself.
            Vector3 off = p - sinker.At;
            float above = Vector3.Dot(off, up);
            Vector3 aside = off - up * above;
            float away = aside.Length(), wide = sinker.WideAt(above) + thick;
            if (above > 0f && above < sinker.Tall + thick && away < wide)
            {
                // Out by the shortest way.
                if (sinker.Tall + thick - above < wide - away) p += up * (sinker.Tall + thick - above);
                else p += aside / MathF.Max(away, 1e-3f) * (wide - away);
                lies = true;
            }
            if (p.Y < sinker.At.Y + sinker.Tall && ground.Has(p.X, p.Z))
            {
                float floor = ground.GroundAt(p.X, p.Z) + ground.DepthAt(p.X, p.Z) + thick * 0.7f;
                if (p.Y < floor) { p.Y = floor; lies = true; }
            }
            v = (p - was) / dt;
            if (lies) v -= (v - sinker.Speed) * MathF.Min(9f * dt, 1f);
        }
    }

    private void Begin(in SeenSinker s, Vector3 top)
    {
        float r = s.Radius;
        Vector3 knot = top + new Vector3(0f, InLoop * r * (Knot - 1) * 0.82f, 0f);
        for (int i = Fast; i < Points; i++)
        {
            Long[i] = i <= Knot ? Vector3.Lerp(Long[1], knot, (i - 1f) / (Knot - 1)) : knot + new Vector3(0f, After * r * (i - Knot), 0f);
            Short[i] = i <= Knot ? Vector3.Lerp(Short[1], knot, (i - 1f) / (Knot - 1)) : knot;
        }
    }

    /// <summary>Something hangs from it, and so it is straight.</summary>
    private void Pulled(in SeenSinker s, Vector3 top, Vector3 over)
    {
        Vector3 to = over - top, way = Vector3.Normalize(to), knot = top + way * (InLoop * s.Radius * (Knot - 1) * 0.95f);
        for (int i = Fast; i < Points; i++)
        {
            Long[i] = i <= Knot ? Vector3.Lerp(Long[1], knot, (i - 1f) / (Knot - 1)) : knot + way * ((i - Knot) * 4.5f);
            Short[i] = i <= Knot ? Vector3.Lerp(Short[1], knot, (i - 1f) / (Knot - 1)) : knot;
        }
    }

    private static void Keep(ref Vector3 a, ref Vector3 b, bool gives, float apart)
    {
        Vector3 to = b - a;
        float far = MathF.Max(to.Length(), 1e-4f);
        Vector3 off = to * ((far - apart) / far);
        if (gives) { a += off * 0.42f; b -= off * 0.58f; }
        else b -= off;
    }
}
