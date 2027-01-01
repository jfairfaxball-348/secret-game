using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
using SecretGame.Core.Lands;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;

namespace SecretGame.Game.Play;

/// <summary>
/// The strand with everything that hangs on it. The eye goes back from whoever is played until the land underfoot is one of many, in the same light and in the same measure. What is
/// drawn there is what is so: every thread of fluid leaves a rim where it does on that land, and ends where it comes down. What has got to the thread itself runs down along it.
/// </summary>
public sealed partial class StrandView : Node3D
{
    /// <summary>How far one hangs below the other, and how high above a land its knot is, in metres.</summary>
    private const float Apart = 96f, Hangs = 33f;
    private const int Room = 1320, Corners = 4;
    private const float Thread = 0f, Fluid = 1f, Bead = 2f, Mist = 3f;
    /// <summary>What a piece is besides: something in which the many live, or a light.</summary>
    private const float Sung = 1f, Lit = -1f;

    /// <summary>A row of the strand as it is drawn, on its way to where it belongs.</summary>
    private sealed class Hung(ulong seed)
    {
        public readonly ulong Seed = seed;
        public float Row, Slide, Aside, Taut;
        public int Target;
        public Isle? Isle;
        public Vista? Known;
        public readonly Vector3[] Hooks = new Vector3[Corners];
        public Vector3 At;
    }

    private readonly record struct Falls(int From, Vector3 Leaves, Vector3 Out, int To, Num2 Lands, float Flow, bool Sings);

    private readonly LandView _view;
    private readonly Fray _fray;
    private readonly Controls _controls;
    private readonly Camera3D _camera;
    private readonly bool _buttons;
    private readonly Isle[] _isles = new Isle[Strand.Most];
    private readonly MultiMesh _many;
    private readonly float[] _numbers = new float[Room * 16];
    private readonly List<Hung> _rows = [];
    private readonly List<Falls> _falls = [];
    /// <summary>What runs down along the thread to each row, and where on that land it comes down.</summary>
    private readonly List<(int Row, Num2 Foot, float Flow)> _runs = [];
    private readonly CanvasLayer _before = new() { Layer = 6, Visible = false };
    private readonly Sheet _sheet;
    private int _n, _first = 4, _changes = -1, _guest = -1, _chosen;
    private float _open, _age, _beat, _middle, _at, _eyed, _far = 300f;
    private bool _flat, _away;
    private Mooring? _mine;
    private (int Tied, int Loosened, int Swapped) _heard;

    public Vistas? Vistas { get; set; }
    /// <summary>Whether anything of it is to be seen, be it only on the way back.</summary>
    public bool Shows => _open > 0f;

    public StrandView(LandView view, Heavens heavens, Fray fray, Controls controls, Camera3D camera, bool buttons)
    {
        (_view, _fray, _controls, _camera, _buttons) = (view, fray, controls, camera, buttons);
        Mesh top = Isle.TopMesh(), sides = view.Sides;
        for (int i = 0; i < _isles.Length; i++) AddChild(_isles[i] = new Isle(heavens, top, sides, view.Columns));
        var look = new ShaderMaterial { Shader = Shaders.Load("res://shaders/strand.gdshader") };
        heavens.Dress(look);
        _many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Ribbon(28), InstanceCount = Room, VisibleInstanceCount = 4,
            CustomAabb = new Aabb(-900f, -1900f, -900f, 1800f, 3800f, 1800f)
        };
        AddChild(new MultiMeshInstance3D { Multimesh = _many, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(_before);
        _before.AddChild(_sheet = new Sheet(Signs_));
    }

    private static ArrayMesh Ribbon(int parts)
    {
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i <= parts; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                made.SetUV(new Vector2(side, i / (float)parts));
                made.AddVertex(new Vector3(side, i, 0f));
            }
        return made.Commit();
    }

    // ---- what hangs where --------------------------------------------------------------------------------------

    private void Put(float kind, Vector3 a, Vector3 b, float wide, float bright, float clearA = 1f, float clearB = 1f, float bends = 0f, Vector3 leaves = default, float own = 0f, float lives = 0f)
    {
        if (_n >= Room) return;
        Span<float> to = _numbers.AsSpan(16 * _n++, 16);
        (to[0], to[1], to[2], to[3]) = (a.X, b.X, leaves.X, own);
        (to[4], to[5], to[6], to[7]) = (a.Y, b.Y, leaves.Z, kind);
        (to[8], to[9], to[10], to[11]) = (a.Z, b.Z, wide, bright);
        (to[12], to[13], to[14], to[15]) = (clearA, clearB, bends, lives);
    }

    private float Ground(Hung one, float x, float z) => one.Seed == _fray.Here || one.Known == null ? _view.Seen.GroundAt(x, z) : one.Known.GroundAt(x, z);

    /// <summary>Four places near the rim, one on each side, from which a land hangs.</summary>
    private void Hooks(Hung one, Mooring m)
    {
        for (int k = 0; k < Corners; k++)
        {
            float turn = Mathf.Tau * (k + 0.5f) / Corners;
            Num2 way = new(MathF.Cos(turn), MathF.Sin(turn));
            float far = 0.68f * m.Wide;
            while (far > 2f && !m.Under(way * far)) far -= 1.5f;
            far = MathF.Max(far - 1f, 0f);
            one.Hooks[k] = new Vector3(way.X * far, Ground(one, way.X * far, way.Y * far) + 0.4f, way.Y * far);
        }
    }

    private void Hang(float delta, bool begins)
    {
        Strand strand = _fray.Strand;
        Tackle tackle = _fray.Tackle;
        ulong here = _fray.Here;
        int guest = tackle.Guest(strand, here);
        if (begins)
        {
            _middle = Middle();
            _mine = null;
            _changes = -1;
        }
        if (_mine == null && _view.CanCopy) _mine = Mooring.Of(_view.Land, here, 0) with { Steady = _fray.Spills };
        Mooring? Of(int row) => tackle.Which(strand, here, row) is var i && i >= 0 ? strand.All[i] : _mine is { } mine ? mine with { Slide = tackle.Slide } : null;
        int many = tackle.Rows(strand, here);
        for (int r = 0; r < many; r++)
        {
            if (Of(r) is not { } m) continue;
            Hung? one = _rows.Find(h => h.Seed == m.Seed);
            if (one == null) _rows.Add(one = new Hung(m.Seed) { Row = r, Slide = m.Slide, Taut = guest == r ? 0f : 1f });
            one.Target = r;
            Vista? now = m.Seed == here ? null : Vistas?.Of(m.Seed);
            if (one.Known != now || begins || one.Hooks[0] == default)
            {
                one.Known = now;
                Hooks(one, m);
                _changes = -1;
            }
            one.Isle = m.Seed == here ? null : Array.Find(_isles, i => i.Vista != null && i.Vista == now);
            float soon = begins ? 1f : 1f - MathF.Exp(-delta * 9f), off = r - one.Row;
            one.Row += off * soon;
            one.Slide += (m.Slide - one.Slide) * soon;
            // Two that change places go round each other, and not through.
            one.Aside = MathF.Sin(Mathf.Pi * Math.Clamp(MathF.Abs(off), 0f, 1f)) * 30f * MathF.Sign(off);
            one.Taut = begins ? one.Taut : Mathf.MoveToward(one.Taut, guest == r ? 0f : 1f, delta * 3.2f);
        }
        _rows.RemoveAll(h => !Exists(h.Seed));
        bool Exists(ulong seed) => seed == here || strand.Find(seed) >= 0;
        Hung? mine_ = _rows.Find(h => h.Seed == here);
        foreach (Hung one in _rows)
        {
            bool same = one == mine_;
            one.At = same || mine_ == null ? Vector3.Zero : new Vector3(one.Slide - mine_.Slide,
                _middle - (one.Known?.Middle ?? _middle) - (one.Row - mine_.Row) * Apart, one.Aside - mine_.Aside);
        }
        _chosen = Math.Clamp(tackle.At, 0, Math.Max(many - 1, 0));
        if (_changes == strand.Changes && _guest == guest * 1000 + (int)(tackle.Slide * 4f)) return;
        if (_mine == null) return;
        (_changes, _guest) = (strand.Changes, guest * 1000 + (int)(tackle.Slide * 4f));
        // As it would be if the guest were tied already.
        Strand all = strand.Copy();
        if (guest >= 0) all.Tie(_mine with { Slide = tackle.Slide }, guest - 1);
        _falls.Clear();
        _runs.Clear();
        for (int i = 0; i < all.All.Count; i++)
        {
            Mooring m = all.All[i];
            Hung? from = _rows.Find(h => h.Seed == m.Seed);
            if (from == null) continue;
            Spill[] spills = m.Seed == here ? _mine.Steady : m.Steady;
            if (i + 1 < all.All.Count && all.All[i + 1] is var next && next.Knotted is { } foot && _rows.FindIndex(h => h.Seed == next.Seed) is var below && below >= 0)
            {
                float runs = 0f;
                foreach (Spill s in spills) runs += s.Units / Strand.Clings / 429497f / 10f;
                if (runs > 0f) _runs.Add((below, foot, runs));
            }
            if (spills.Length > 26) spills = [.. System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(spills, s => s.Units), 26)];
            foreach (Spill s in spills)
            {
                var (to, at) = all.Below(i, new(s.X, s.Y));
                Num2 level = Num2.Normalize(new Num2(s.X, s.Y) + new Num2(0.01f, 0f));
                _falls.Add(new Falls(_rows.IndexOf(from), new Vector3(s.X, Ground(from, s.X, s.Y), s.Y), new Vector3(level.X, 0f, level.Y),
                    to < 0 ? -1 : _rows.FindIndex(h => h.Seed == all.All[to].Seed), at, s.Units / 429497f / 10f, s.Sings));
            }
        }
    }

    /// <summary>How high the land underfoot lies on the whole.</summary>
    private float Middle()
    {
        float sum = 0f;
        int n = 0;
        for (float z = -45f; z <= 45f; z += 6f)
            for (float x = -45f; x <= 45f; x += 6f)
                if (_view.Seen.Has(x, z)) (sum, n) = (sum + _view.Seen.GroundAt(x, z), n + 1);
        return n > 0 ? sum / n : 10f;
    }

    private void Lines(float clear)
    {
        _n = 0;
        Hung? mine = _rows.Find(h => h.Seed == _fray.Here);
        if (mine == null) return;
        Tackle tackle = _fray.Tackle;
        float line = -mine.Slide, aside = -mine.Aside, share = tackle.Holds / (float)Tackle.Ties;
        float Level(float row) => _middle - (row - mine.Row) * Apart;
        Vector3 On(float row, float up) => new(line, Level(row) + up, aside);
        // One line from far above to far below, and at its end the weight that keeps it straight.
        float last = _rows.Count - 1;
        Vector3 end = On(last, -74f);
        Put(Thread, On(0f, 560f), On(0f, Hangs), 0.16f, 0.62f, 0f, clear);
        Put(Thread, On(0f, Hangs), end, 0.16f, 0.62f, clear, clear);
        Put(Bead, end, end, 2.1f, 1f, clear, clear);
        foreach (Hung one in _rows)
        {
            bool here = one == mine, chosen = one.Target == _chosen;
            float taut = one.Taut;
            if (chosen && share > 0f) taut = Math.Max(taut, share);
            if (chosen && share < 0f) taut = Math.Min(taut, 1f + share);
            Vector3 knot = On(one.Row, Hangs) + new Vector3(0f, 0f, one.Aside);
            float bright = chosen ? 2f : 0.5f;
            for (int k = 0; k < Corners; k++)
            {
                Vector3 hook = one.At + one.Hooks[k];
                // Loose, a thread only floats above its corner.
                float reach = Mathf.Lerp(0.34f, 1f, taut * taut * (3f - 2f * taut));
                Put(Thread, hook, hook.Lerp(knot, reach), chosen ? 0.38f : 0.1f, bright, clear, clear * Mathf.Lerp(0.0f, 1f, taut), (1f - taut) * 3.5f, default, (int)(one.Seed % 31) + k);
            }
            if (taut > 0.02f) Put(Bead, knot, knot, 1.9f * MathF.Cbrt(taut), chosen ? 1.5f : 0.8f, clear, clear);
            // What is further off in the row is further off in the haze.
            float seen = clear * Haze(one.Row);
            if (here) foreach (House b in _fray.Silts.Banks) Lives(one, new Hearth(b.Home, b.Pool, b.Built, b.Sings), seen);
            else if (one.Known != null) foreach (Hearth b in one.Known.Hearths) Lives(one, b, seen);
            if (one.Isle != null || here) continue;
            // Not painted yet. Its outline has to do.
            for (int k = 0; k < Corners; k++) Put(Thread, one.At + one.Hooks[k], one.At + one.Hooks[(k + 1) % Corners], 0.12f, 0.5f, clear, clear);
        }
        // Whoever looks at all this stands somewhere in it.
        Vector3 head = _fray.Who.Body.At.Out() + Vector3.Up * 2.2f, high = head + Vector3.Up * (11f + 0.8f * MathF.Sin(_beat * 2.1f));
        Put(Thread, high, head, 0.3f, 1.9f, clear, 0.35f * clear);
        Put(Bead, high, high, 2.1f + 0.25f * MathF.Sin(_beat * 2.1f), 1f, clear, clear, lives: Lit);
        // The loose thread, from whoever holds it to the land where it leads.
        Vector3 hand = _fray.Who.Body.At.Out() + Vector3.Up * 1.4f;
        if (_rows.Find(h => h.Target == _chosen) is { } to && to != mine)
            Put(Thread, hand, to.At + to.Hooks[0], 0.12f, 1.25f, clear, clear, 9f);
        if (share > 0f && mine.Target == _chosen)
            Put(Fluid, hand.Lerp(On(mine.Row, Hangs), share), hand, 0.5f, 1.2f, clear, clear, 0f);
        float own = 0f;
        foreach (var (row, foot, flow) in _runs)
        {
            own += 0.381966f;
            if (row >= _rows.Count) continue;
            Hung on = _rows[row];
            float wide = Math.Clamp(0.4f + 0.7f * MathF.Sqrt(flow), 0.4f, 1.4f), pale = on.Taut < 0.5f ? 0.3f : 1f;
            Vector3 knot = On(on.Row, Hangs) + new Vector3(0f, 0f, on.Aside);
            Put(Fluid, knot + Vector3.Up * (Apart - Hangs), knot, wide, pale, 0.2f * clear * pale, clear * pale, 0f, default, own);
            Put(Fluid, knot, on.At + new Vector3(foot.X, Ground(on, foot.X, foot.Y), foot.Y), wide, pale, clear * pale, clear * pale, 0f, default, own + 0.5f);
        }
        foreach (Falls f in _falls)
        {
            own += 0.381966f;
            if (f.From < 0 || f.From >= _rows.Count) continue;
            Hung from = _rows[f.From];
            float wide = Math.Clamp(0.55f + 0.62f * MathF.Sqrt(f.Flow), 0.5f, 3.2f), pale = from.Taut < 0.5f ? 0.6f : 1f;
            Vector3 a = from.At + f.Leaves;
            if (f.To >= 0 && f.To < _rows.Count)
            {
                Hung on = _rows[f.To];
                Vector3 b = on.At + new Vector3(f.Lands.X, Ground(on, f.Lands.X, f.Lands.Y), f.Lands.Y);
                if (on.Taut < 0.5f) pale *= 0.55f;
                Put(Fluid, a, b, wide, pale, 0.9f * clear * pale, clear * pale, 5f, f.Out, own, f.Sings ? Sung : 0f);
                Put(Mist, b + Vector3.Up * (0.8f + 0.9f * wide), b, 2.6f + 2.5f * wide, 1f, 0.62f * clear * pale, 0.62f * clear * pale, 0f, default, own);
            }
            else Put(Fluid, a, a + f.Out * 7f + Vector3.Down * 150f, wide, 0.9f * pale, 0.8f * clear * pale, 0f, 5f, f.Out, own, f.Sings ? Sung : 0f);
        }
    }

    private float Haze(float row) => Math.Clamp(1f - 0.24f * MathF.Abs(row - _eyed), 0.14f, 1f);

    /// <summary>Everybody has a light on their tower. Those who are one have an eye above their pool instead, and threads to it.</summary>
    private void Lives(Hung one, Hearth b, float clear)
    {
        Vector3 On(Num2 p) => one.At + new Vector3(p.X, Ground(one, p.X, p.Y), p.Y);
        Vector3 foot = On(b.Home);
        if (!b.Sings)
        {
            Vector3 top = foot + Vector3.Up * (2.6f + 0.5f * b.Built);
            Put(Thread, foot, top, 0.24f, 0.28f, clear, clear);
            Put(Bead, top, top, 0.95f + 0.04f * b.Built, 1f, clear, clear, lives: Lit);
            return;
        }
        Vector3 pool = On(b.Pool), eye = foot.Lerp(pool, 0.5f) with { Y = MathF.Max(foot.Y, pool.Y) + 6.5f + 0.35f * MathF.Sin(_beat * 4.83f) };
        Put(Bead, eye, eye, 1.5f, 1f, clear, clear, lives: Sung);
        Vector3 aside = (pool - foot).Cross(Vector3.Up).Normalized() * 2.2f;
        Put(Thread, eye, foot, 0.09f, 0.9f, clear, 0.5f * clear);
        Put(Thread, eye, pool + aside, 0.09f, 0.9f, clear, 0.5f * clear);
        Put(Thread, eye, pool - aside, 0.09f, 0.9f, clear, 0.5f * clear);
    }

    // ---- the eye ------------------------------------------------------------------------------------------------

    private static float Ramp(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    /// <summary>Pictures of lands that have been painted in the meantime go to the graphics chip, one in a frame, whether anybody looks or not.</summary>
    private void Fetch()
    {
        if (Vistas == null) return;
        foreach (Mooring m in _fray.Strand.All)
        {
            if (Vistas.Of(m.Seed) is not { } vista || Array.Exists(_isles, i => i.Vista == vista)) continue;
            Isle? free = Array.Find(_isles, i => i.Vista?.Seed == m.Seed) ?? Array.Find(_isles, i => i.Vista == null)
                ?? Array.Find(_isles, i => _fray.Strand.Find(i.Vista!.Seed) < 0);
            free?.Take(vista);
            return;
        }
    }

    public override void _Process(double delta)
    {
        if (_first > 0)
        {
            // One of everything in the first pictures, behind the haze.
            if (--_first > 0) return;
            foreach (Isle one in _isles) one.Visible = false;
        }
        Fetch();
        bool open = _fray.Tackle.Open;
        float seconds = (float)delta;
        bool begins = open && _open == 0f;
        // From inside one does not come back to the land first.
        if (begins && GetViewport().Disable3D) _open = 1f;
        _open = !open && _fray.Who.Slope.Inside ? 0f : Mathf.MoveToward(_open, open ? 1f : 0f, seconds / (open ? 0.95f : 0.42f));
        if (_open <= 0f)
        {
            if (Visible) (Visible, _before.Visible) = (false, false);
            if (_away) _view.Distant = _away = false;
            _rows.Clear();
            _age = 0f;
            return;
        }
        if (!Visible) Visible = true;
        _age += seconds;
        _beat += seconds;
        if (open) Hang(seconds, begins);
        float share = Ramp(_open), clear = Ramp((_open - 0.25f) / 0.55f);
        if (_away != _open > 0.5f) _view.Distant = _away = _open > 0.5f;
        foreach (Isle one in _isles)
        {
            Hung? of = one.Vista == null ? null : _rows.Find(h => h.Isle == one);
            one.Visible = of != null && clear > 0.01f;
            if (!one.Visible) continue;
            one.Position = of!.At;
            one.Clear(clear * Haze(of.Row));
        }
        Lines(clear);
        _many.VisibleInstanceCount = _n;
        RenderingServer.MultimeshSetBuffer(_many.GetRid(), _numbers);
        Look(share, seconds, begins);
        Sounds();
        if (_before.Visible != open) _before.Visible = open;
        if (open) _sheet.QueueRedraw();
    }

    private void Look(float share, float seconds, bool begins)
    {
        Hung? mine = _rows.Find(h => h.Seed == _fray.Here), chosen = _rows.Find(h => h.Target == _chosen) ?? mine;
        if (mine == null || chosen == null) return;
        // There is nothing above the first and below the last. Whoever is there looks more towards the others.
        float last = Math.Max(_rows.Count - 1, 1), ends = _rows.Count > 1 ? 2f * Math.Clamp(chosen.Row / last, 0f, 1f) - 1f : 0f;
        float soon = begins ? 1f : 1f - MathF.Exp(-seconds * 6.5f), level = _middle - (chosen.Row - mine.Row) * Apart + 0.34f * Apart * ends * MathF.Abs(ends);
        _at += (level - _at) * soon;
        _eyed += (chosen.Row - _eyed) * soon;
        float far = 268f + 24f * Math.Min(_rows.Count - 1, 4);
        _far += (far - _far) * soon;
        // From the side of the light. To the right of the picture is where x goes down.
        float yaw = 0.16f * MathF.Sin(_beat * 0.11f) + 0.10f, pitch = Mathf.DegToRad(25f) + 0.02f * MathF.Sin(_beat * 0.17f);
        Vector3 back = new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch));
        Vector3 middle = new(-mine.Slide, _at - 4f, 0f), eye = middle + back * _far;
        Vector3 right = Vector3.Up.Cross(back).Normalized();
        Transform3D there = new Transform3D(Basis.Identity, eye).LookingAt(middle - right * (_buttons ? 0.085f * _far : 0f), Vector3.Up), here = _camera.GlobalTransform;
        if (share >= 1f) _camera.GlobalTransform = there;
        else
        {
            // So that it seems to go at the same speed all the time, near and far.
            Vector3 body = _fray.Who.Body.At.Out();
            float near = Math.Max((here.Origin - body).Length(), 1f), to = (there.Origin - body).Length(), now = near * MathF.Pow(to / near, share);
            float way = (now - near) / Math.Max(to - near, 1f);
            _camera.GlobalTransform = new Transform3D(new Basis(here.Basis.GetRotationQuaternion().Slerp(there.Basis.GetRotationQuaternion(), share)), here.Origin.Lerp(there.Origin, way));
        }
        _camera.Fov = Mathf.Lerp(_camera.Fov, 40f, share);
    }

    private void Sounds()
    {
        var t = (_fray.Tackle.Tied, _fray.Tackle.Loosened, _fray.Tackle.Swapped);
        if (t.Tied > _heard.Tied) _controls.Rumble(0.25f, 0.62f, 0.2f);
        else if (t.Loosened > _heard.Loosened) _controls.Rumble(0.3f, 0.2f, 0.24f);
        else if (t.Swapped > _heard.Swapped) _controls.Rumble(0.22f, 0.1f, 0.1f);
        _heard = t;
    }

    // ---- what can be done ---------------------------------------------------------------------------------------

    private static readonly Act[] Actions = [Act.Up, Act.Pour, Act.Draw, Act.Strike, Act.Jump, Act.Depths];

    private void Signs_(Sheet sheet)
    {
        if (sheet.Rehearses || !_fray.Tackle.Open) return;
        float scale = sheet.Room.Y / 1080f, show = Math.Min(1f, Math.Max(0f, _age - 0.35f) * 4f);
        if (show <= 0f) return;
        Tackle tackle = _fray.Tackle;
        Strand strand = _fray.Strand;
        bool guest = tackle.Which(strand, _fray.Here, _chosen) < 0;
        foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
        {
            var pen = new Pen(sheet.Ink, edge, show * scale);
            if (tackle.Holds != 0 && _rows.Find(h => h.Target == _chosen) is { } at && _rows.Find(h => h.Seed == _fray.Here) is { } mine)
            {
                Vector3 knot = new(-mine.Slide, _middle - (at.Row - mine.Row) * Apart + Hangs, 0f);
                if (!_camera.IsPositionBehind(knot)) Round(pen, _camera.UnprojectPosition(knot), 31f * scale, Math.Abs(tackle.Holds) / (float)Tackle.Ties);
            }
            if (!_buttons) continue;
            Device device = _controls.Hands.Last;
            Make make = Signs.MakeOf(_controls.PadName);
            var bindings = _controls.Preferences.Bindings;
            Vector2 left = new(sheet.Room.X * 0.5f - 0.80f * sheet.Room.Y, sheet.Room.Y * 0.5f);
            bool deep = _fray.Who.Slope.Total > 0;
            int row = 0, rows = deep ? Actions.Length : Actions.Length - 1;
            foreach (Act act in Actions)
            {
                if (act == Act.Jump && !deep) continue;
                bool can = act switch
                {
                    Act.Pour => guest && strand.All.Count < Strand.Most && _fray.Who.Exchange.Content >= Tackle.Weighs,
                    Act.Draw => !guest, Act.Strike => tackle.Rows(strand, _fray.Here) > 1, _ => true
                };
                bool down = can && _controls.Hands.Down(act);
                Pen ink = !can ? pen.In(Pen.Dim) : pen;
                Vector2 where = left + Vector2.Down * ((row++ - 0.5f * (rows - 1)) * 104f * scale);
                if (act == Act.Up) Signs.DrawFour(ink, bindings, device, [Act.Up, Act.Left, Act.Down, Act.Right], make, where, 32f * scale, _beat);
                else if (bindings.Shown(act, device) is { } source)
                    Signs.Draw(ink, source, make, where, Math.Min(46f, 96f / Signs.Wide(source, make, 1f)) * scale, down ? 1f : 0f);
                Meaning(ink, act, where + Vector2.Right * (112f * scale), scale, down);
            }
        }
    }

    private static void Round(Pen pen, Vector2 at, float radius, float share)
    {
        Vector2 a = at + Vector2.Up * radius;
        for (int i = 1; i <= 30; i++)
        {
            Vector2 b = at + Vector2.Up.Rotated(i * Mathf.Tau * share / 30f) * radius;
            pen.Line(a, b, 5f);
            a = b;
        }
    }

    /// <summary>What an act does here, as a little drawing. A slab is a land, and the line through it the strand.</summary>
    private void Meaning(Pen pen, Act act, Vector2 at, float s, bool down)
    {
        float wide = down ? 3.6f : 2.5f, beat = 0.5f - 0.5f * MathF.Cos(_beat * 2.4f);
        void Slab(Vector2 p, float half, float w)
        {
            pen.Path([p + new Vector2(-half, 0f) * s, p + new Vector2(half, 0f) * s, p + new Vector2(half * 0.45f, 9f) * s, p + new Vector2(-half * 0.45f, 9f) * s], w, true);
        }
        void Head(Vector2 tip, Vector2 way, float w)
        {
            Vector2 side = new(-way.Y, way.X);
            pen.Path([tip - (way * 8f + side * 6f) * s, tip, tip - (way * 8f - side * 6f) * s], w);
        }
        switch (act)
        {
            case Act.Up:
                for (int i = -1; i <= 1; i++) Slab(at + new Vector2(0f, i * 25f - 4f) * s, i == 0 ? 23f : 14f, i == 0 ? 3.4f : 1.8f);
                Head(at + new Vector2(42f, -4f) * s, Vector2.Right, wide);
                Head(at + new Vector2(-42f, -4f) * s, Vector2.Left, wide);
                break;
            case Act.Pour or Act.Draw:
                bool ties = act == Act.Pour;
                float reach = ties ? 0.45f + 0.55f * beat : 1f - 0.62f * beat;
                Vector2 knot = at + new Vector2(0f, -26f) * s;
                pen.Line(at + new Vector2(0f, -40f) * s, knot, 1.8f);
                foreach (float x in (ReadOnlySpan<float>)[-22f, 0f, 22f])
                {
                    Vector2 hook = at + new Vector2(x, 12f) * s;
                    pen.Line(hook, hook.Lerp(knot, reach), wide);
                }
                Slab(at + new Vector2(0f, 12f) * s, 24f, wide);
                pen.Dot(knot, (ties ? 5.5f * beat : 5.5f * (1f - beat)) * s + 0.5f);
                break;
            case Act.Strike:
                Slab(at + new Vector2(-8f, -18f) * s, 18f, wide);
                Slab(at + new Vector2(-8f, 16f) * s, 18f, wide);
                pen.Path([at + new Vector2(19f, -14f) * s, at + new Vector2(29f, -5f) * s, at + new Vector2(29f, 11f) * s, at + new Vector2(19f, 20f) * s], wide);
                Head(at + new Vector2(16f, 20f) * s, Vector2.Left, wide);
                Head(at + new Vector2(16f, -14f) * s, Vector2.Left, wide);
                break;
            case Act.Jump:
                // The three cups of the hill within.
                pen.Path([at + new Vector2(0f, -24f) * s, at + new Vector2(0f, -4f) * s], wide);
                foreach (float x in (ReadOnlySpan<float>)[-20f, 0f, 20f])
                {
                    pen.Line(at + new Vector2(0f, -6f) * s, at + new Vector2(x, 7f) * s, 1.8f);
                    pen.Ring(at + new Vector2(x, 15f) * s, 7.5f * s, wide);
                }
                break;
            case Act.Depths:
                Slab(at + new Vector2(0f, 17f) * s, 26f, wide);
                pen.Ring(at + new Vector2(0f, -17f) * s, 5.5f * s, wide);
                pen.Path([at + new Vector2(0f, -11f) * s, at + new Vector2(0f, 4f) * s, at + new Vector2(-7f, 16f) * s], wide);
                pen.Path([at + new Vector2(0f, 4f) * s, at + new Vector2(7f, 16f) * s], wide);
                pen.Path([at + new Vector2(-9f, 1f) * s, at + new Vector2(0f, -7f) * s, at + new Vector2(9f, 1f) * s], wide);
                break;
        }
    }
}
