using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Game.World;

/// <summary>
/// Draws what falls past the rim of a land. Fluid that has left the rim only falls, so where it is now follows from when, where
/// and how fast it left (see <see cref="Overflow"/>). That record goes to the graphics chip, a row for each step, and the shader
/// does the rest. Each piece of the rim has a sheet of its own, which is there only while something falls from it.
///
/// The shapes know only the numbers of places on the rim, and find out from a picture where those are. So they serve for every land.
/// </summary>
public sealed partial class RimFalls : Node3D
{
    /// <summary>Rows of corners down a sheet, and how many seconds of falling they cover.</summary>
    private const int Rows = 64;
    /// <summary>From so many metres on a fifth of the corners does. What falls then runs two pixels beside where it should. All of it together cost 2.8 ms wherever one looked, because of its corners alone.</summary>
    private const float Distant = 26f;
    private const int FewRows = 20;
    private const float Seconds = 5.2f;
    /// <summary>Drops to a place on the rim.</summary>
    private const int Drops = 22;

    private readonly byte[] _row;
    private readonly Image _rowImage;
    private readonly Texture2DArray _trail = new();
    private readonly ImageTexture _verges;
    private readonly MeshInstance3D[] _sheets, _distant;
    private readonly bool[] _far;
    private readonly Aabb[] _edges;
    private readonly MultiMeshInstance3D[] _drops;
    private readonly ShaderMaterial[] _materials;
    private FlowGrid _grid;
    private Overflow _overflow;
    private long _sent = -1;
    private bool _rehearsing;

    internal RimFalls(Staged land, ShaderMaterial sheet, ShaderMaterial drop)
    {
        (_grid, _overflow) = (land.Land.Grid, land.Overflow);
        _materials = [sheet, drop];
        _row = new byte[_overflow.Around * 16];
        _rowImage = Image.CreateEmpty(_overflow.Around, 1, false, Image.Format.Rgbaf);
        var empty = new Godot.Collections.Array<Image>();
        for (int k = 0; k < Overflow.Rows; k++) empty.Add(_rowImage);
        _trail.CreateFromImages(empty);
        GC.KeepAlive(empty);
        Tell("trail", _trail);
        Tell("verges", _verges = Handing.Picture(land.Verges));
        Tell("step_seconds", _grid.Settings.StepSeconds);
        Tell("gravity", _grid.Settings.Gravity);
        Tell("falling_seconds", Seconds);
        (_sheets, _distant) = (new MeshInstance3D[_overflow.Pieces], new MeshInstance3D[_overflow.Pieces]);
        (_far, _edges) = (new bool[_overflow.Pieces], new Aabb[_overflow.Pieces]);
        _drops = new MultiMeshInstance3D[_overflow.Pieces];
        for (int p = 0; p < _sheets.Length; p++)
        {
            AddChild(_sheets[p] = new MeshInstance3D { Mesh = Sheet(p, 3, Rows), MaterialOverride = sheet, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_distant[p] = new MeshInstance3D { Mesh = Sheet(p, 2, FewRows), MaterialOverride = sheet, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_drops[p] = new MultiMeshInstance3D { Multimesh = Scatter(p), MaterialOverride = drop, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Bound();
    }

    private void Tell(StringName name, Variant value)
    {
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(name, value);
    }

    /// <summary>Goes on with another land. Its rows are sent by the next calls of <see cref="Send"/>.</summary>
    internal void Take(Staged land)
    {
        (_grid, _overflow, _sent) = (land.Land.Grid, land.Overflow, -1);
        _verges.Update(land.Verges);
        GC.KeepAlive(land);
        Bound();
    }

    /// <summary>Has all of it drawn until the next <see cref="Send"/>, though nothing falls yet. See LandView.</summary>
    public void Rehearse()
    {
        for (int p = 0; p < _sheets.Length; p++) _sheets[p].Visible = _distant[p].Visible = _drops[p].Visible = true;
        // One of each even if the camera looks elsewhere.
        _sheets[0].ExtraCullMargin = _distant[0].ExtraCullMargin = _drops[0].ExtraCullMargin = 1000f;
        _rehearsing = true;
    }

    /// <summary>Call after every step of the land.</summary>
    public void Step() => _overflow.Record();

    /// <summary>Sends what is new to the graphics chip. Call when a picture is about to be drawn.</summary>
    /// <param name="most">No more rows than that, so that it does not take long. What falls is drawn as far as it has been sent.</param>
    /// <returns>Whether all of it has been sent.</returns>
    public bool Send(int most = Overflow.Rows)
    {
        Vector3? eye = IsInsideTree() ? GetViewport().GetCamera3D()?.GlobalPosition : null;
        for (int p = 0; p < _sheets.Length; p++)
        {
            bool falls = _drops[p].Visible = _overflow.Falling(p);
            if (falls && eye is { } from)
            {
                Aabb edge = _edges[p];
                float away = from.DistanceTo(from.Clamp(edge.Position, edge.End));
                _far[p] = away > (_far[p] ? Distant - 3f : Distant);
            }
            (_sheets[p].Visible, _distant[p].Visible) = (falls && !_far[p], falls && _far[p]);
        }
        if (_rehearsing) _sheets[0].ExtraCullMargin = _distant[0].ExtraCullMargin = _drops[0].ExtraCullMargin = 0f;
        _rehearsing = false;
        if (!_overflow.Any) return true;
        // Rows that were missed while nothing fell, or nothing was drawn, are caught up with now.
        long first = Math.Max(_sent + 1, _grid.Watched - Overflow.Rows + 1), last = Math.Min(_grid.Watched, first + most - 1);
        for (long step = first; step <= last; step++)
        {
            if (step < 0) continue;
            MemoryMarshal.AsBytes(_overflow.Row(step)).CopyTo(_row);
            _rowImage.SetData(_overflow.Around, 1, false, Image.Format.Rgbaf, _row);
            _trail.UpdateLayer(_rowImage, (int)(step % Overflow.Rows));
        }
        _sent = last;
        Tell(Latest, (int)(last % Overflow.Rows));
        return last == _grid.Watched;
    }

    /// <summary>Where the pattern of the sheets has got to by now, in seconds of the land's clock. It repeats after a whole number of turns.</summary>
    public void Move(double now)
    {
        const double turn = 8.0;
        Tell(Turned, (float)(now / turn - Math.Floor(now / turn)));
        Tell(Now, (float)(now % (Seconds * 64.0)));
    }

    // Names made once: every text handed to the engine is a new object for it.
    private static readonly StringName Turned = "turned", Now = "now", Latest = "latest";

    /// <summary>The drops of one piece of rim: for each, twelve plain numbers in place of a matrix, which never change.</summary>
    private static MultiMesh Scatter(int piece)
    {
        var many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            InstanceCount = Overflow.PieceCells * Drops,
        };
        Rng rng = Rng.For((ulong)piece, "rim drops");
        for (int i = 0; i < many.InstanceCount; i++)
            many.SetInstanceTransform(i, new Transform3D(
                new Basis(new Vector3(piece * Overflow.PieceCells + i / Drops, rng.NextFloat(), rng.NextFloat() * Seconds), new Vector3(rng.NextFloat(), rng.NextFloat(), rng.NextFloat()), Vector3.Zero), Vector3.Zero));
        return many;
    }

    /// <summary>Tells the engine how far what falls from each piece can get.</summary>
    private void Bound()
    {
        for (int p = 0; p < _sheets.Length; p++)
        {
            Verge first = _grid.Verges[p * Overflow.PieceCells];
            var all = new Aabb(new Vector3(first.At.X, 0, first.At.Y), Vector3.Zero);
            _edges[p] = new Aabb(new Vector3(first.At.X, 2, first.At.Y), new Vector3(0, 16, 0));
            for (int k = p * Overflow.PieceCells; k < (p + 1) * Overflow.PieceCells; k++) _edges[p] = _edges[p].Expand(new Vector3(_grid.Verges[k].At.X, 10, _grid.Verges[k].At.Y));
            // The last sheet of a piece reaches to the next place, which may be the first on the line.
            for (int k = p * Overflow.PieceCells; k < (p + 1) * Overflow.PieceCells; k++)
                foreach (Verge v in (ReadOnlySpan<Verge>)[_grid.Verges[k], _grid.Verges[_grid.Verges[k].Along(k, 1)]])
                    all = all.Expand(new Vector3(v.At.X, 0, v.At.Y)).Expand(new Vector3(v.At.X + 34f * v.Out.X, 0, v.At.Y + 34f * v.Out.Y));
            all = all.Grow(2f);
            _sheets[p].CustomAabb = _distant[p].CustomAabb = _drops[p].CustomAabb = new Aabb(new Vector3(all.Position.X, -120, all.Position.Z), new Vector3(all.Size.X, 180, all.Size.Z));
        }
    }

    /// <summary>The outer and the inner side of what falls from one piece of rim. Its corners are no places, but plain numbers: see falls.gdshader.</summary>
    private static ArrayMesh Sheet(int piece, int across, int rows)
    {
        var corners = new Vector3[Overflow.PieceCells * across * (rows + 1) * 2];
        var side = new Vector2[corners.Length];
        var indices = new int[Overflow.PieceCells * (across - 1) * rows * 12];
        int v = 0, t = 0;
        for (int inner = 0; inner < 2; inner++)
            for (int k = 0; k < Overflow.PieceCells; k++)
                for (int c = 0; c < across; c++)
                    for (int r = 0; r <= rows; r++, v++)
                    {
                        corners[v] = new Vector3(piece * Overflow.PieceCells + k, c / (across - 1f), r / (float)rows);
                        side[v] = new Vector2(inner, 0);
                        if (c == across - 1 || r == rows) continue;
                        int a = v, b = v + 1, d = v + rows + 1, e = d + 1;
                        // Seen from outside for the outer side, from the land for the inner one.
                        foreach (int i in inner == 0 ? (ReadOnlySpan<int>)[a, b, d, d, b, e] : [a, d, b, b, d, e]) indices[t++] = i;
                    }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners;
        arrays[(int)Mesh.ArrayType.TexUV] = side;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        return new ArrayMesh().Take(arrays);
    }
}
