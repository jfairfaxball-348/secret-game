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
/// </summary>
public sealed partial class RimFalls : Node3D
{
    /// <summary>Rows of corners down a sheet, and how many seconds of falling they cover.</summary>
    private const int Rows = 64;
    private const float Seconds = 5.2f;
    /// <summary>Drops to a cell of rim.</summary>
    private const int Drops = 22;

    private readonly FlowGrid _grid;
    private readonly Overflow _overflow;
    private readonly byte[] _row;
    private readonly Image _rowImage;
    private readonly Texture2DArray _trail = new();
    private readonly MeshInstance3D[] _sheets;
    private readonly MultiMeshInstance3D[] _drops;
    private readonly ShaderMaterial[] _materials;
    private long _sent = -1;
    private bool _rehearsing;

    public RimFalls(Land land, ShaderMaterial sheet, ShaderMaterial drop)
    {
        _grid = land.Grid;
        _materials = [sheet, drop];
        _overflow = new Overflow(_grid);
        _row = new byte[_overflow.Around * 16];
        _rowImage = Image.CreateEmpty(_overflow.Around, 1, false, Image.Format.Rgbaf);
        var empty = new Godot.Collections.Array<Image>();
        for (int k = 0; k < Overflow.Rows; k++) empty.Add(_rowImage);
        _trail.CreateFromImages(empty);
        Tell("trail", _trail);
        Tell("step_seconds", _grid.Settings.StepSeconds);
        Tell("gravity", _grid.Settings.Gravity);
        Tell("falling_seconds", Seconds);
        _sheets = new MeshInstance3D[_overflow.Pieces];
        _drops = new MultiMeshInstance3D[_overflow.Pieces];
        for (int p = 0; p < _sheets.Length; p++)
        {
            AddChild(_sheets[p] = new MeshInstance3D { Mesh = Sheet(p, land.Wide), MaterialOverride = sheet, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_drops[p] = new MultiMeshInstance3D { Multimesh = Scatter(p, land.Wide), MaterialOverride = drop, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    private void Tell(StringName name, Variant value)
    {
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(name, value);
    }

    /// <summary>Has all of it drawn until the next <see cref="Send"/>, though nothing falls yet. See LandView.</summary>
    public void Rehearse()
    {
        for (int p = 0; p < _sheets.Length; p++) _sheets[p].Visible = _drops[p].Visible = true;
        // One of each even if the camera looks elsewhere.
        _sheets[0].ExtraCullMargin = _drops[0].ExtraCullMargin = 1000f;
        _rehearsing = true;
    }

    /// <summary>Call after every step of the land.</summary>
    public void Step() => _overflow.Record();

    /// <summary>Sends what is new to the graphics chip. Call when a picture is about to be drawn.</summary>
    public void Send()
    {
        for (int p = 0; p < _sheets.Length; p++) _sheets[p].Visible = _drops[p].Visible = _overflow.Falling(p);
        if (_rehearsing) _sheets[0].ExtraCullMargin = _drops[0].ExtraCullMargin = 0f;
        _rehearsing = false;
        if (!_overflow.Any) return;
        // Rows that were missed while nothing fell, or nothing was drawn, are caught up with now.
        for (long step = Math.Max(_sent + 1, _grid.Steps - Overflow.Rows + 1); step <= _grid.Steps; step++)
        {
            if (step < 1) continue;
            MemoryMarshal.AsBytes(_overflow.Row(step)).CopyTo(_row);
            _rowImage.SetData(_overflow.Around, 1, false, Image.Format.Rgbaf, _row);
            _trail.UpdateLayer(_rowImage, (int)(step % Overflow.Rows));
        }
        _sent = _grid.Steps;
        Tell(Latest, (int)(_grid.Steps % Overflow.Rows));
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

    /// <summary>Where a place on the rim lies, 0 to 1 across the land, and the way along the rim there, clockwise. Place in cells.</summary>
    private (Vector2 At, Vector2 Along) RimAt(float k)
    {
        int whole = Math.Min((int)k, _overflow.Around - 1);
        var (x, y) = _grid.RimCell(whole);
        Vector2 along = (whole / _grid.Width) switch { 0 => new(1, 0), 1 => new(0, 1), 2 => new(-1, 0), _ => new(0, -1) };
        return ((new Vector2(x, y) + along * (k - whole)) / (_grid.Width - 1), along);
    }

    /// <summary>The drops of one piece of rim: for each, twelve plain numbers in place of a matrix, which never change.</summary>
    private MultiMesh Scatter(int piece, float wide)
    {
        int cells = Overflow.PieceCells - 1;
        var many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            InstanceCount = cells * Drops,
            CustomAabb = Bounds(piece, wide),
        };
        Rng rng = Rng.For((ulong)piece, "rim drops");
        for (int i = 0; i < many.InstanceCount; i++)
        {
            float k = piece * Overflow.PieceCells + rng.NextFloat() * cells;
            var (at, along) = RimAt(k);
            many.SetInstanceTransform(i, new Transform3D(
                new Basis(new Vector3(along.Y, 0, -along.X), new Vector3((k + 0.5f) / _overflow.Around, k * _grid.Settings.CellSize, rng.NextFloat() * Seconds), new Vector3(rng.NextFloat(), rng.NextFloat(), rng.NextFloat())),
                new Vector3((at.X - 0.5f) * wide, 0, (at.Y - 0.5f) * wide)));
        }
        return many;
    }

    private Aabb Bounds(int piece, float wide)
    {
        float first = piece * Overflow.PieceCells;
        var (from, along) = RimAt(first);
        Vector2 to = RimAt(first + Overflow.PieceCells - 1).At;
        var outwards = new Vector3(along.Y, 0, -along.X) * 34f;
        Vector3 a = new((from.X - 0.5f) * wide, 0, (from.Y - 0.5f) * wide), b = new((to.X - 0.5f) * wide, 0, (to.Y - 0.5f) * wide);
        Aabb all = new Aabb(a, Vector3.Zero).Expand(b).Expand(a + outwards).Expand(b + outwards).Grow(2f);
        return new Aabb(new Vector3(all.Position.X, -120, all.Position.Z), new Vector3(all.Size.X, 180, all.Size.Z));
    }

    /// <summary>The outer and the inner side of what falls from one piece of rim, all of its corners still lying on the rim.</summary>
    private ArrayMesh Sheet(int piece, float wide)
    {
        int first = piece * Overflow.PieceCells, last = first + Overflow.PieceCells;
        // The end of a side of the land is the middle of its last cell, and the next side begins there anew.
        bool ends = last % _grid.Width == 0;
        int columns = 2 * (Overflow.PieceCells - (ends ? 1 : 0));
        var corners = new Vector3[(columns + 1) * (Rows + 1) * 2];
        var normals = new Vector3[corners.Length];
        var uv = new Vector2[corners.Length];
        var side = new Vector2[corners.Length];
        var indices = new int[columns * Rows * 12];
        int v = 0, t = 0;
        for (int inner = 0; inner < 2; inner++)
            for (int c = 0; c <= columns; c++)
            {
                float k = first + 0.5f * c;
                // The last corner is in the first cell of the next piece, but still on this side of the land.
                var (at, along) = RimAt(Math.Min(k, last - 1));
                at += along * ((k - Math.Min(k, last - 1)) / (_grid.Width - 1)) - new Vector2(0.5f, 0.5f);
                for (int r = 0; r <= Rows; r++, v++)
                {
                    corners[v] = new Vector3(at.X * wide, 0, at.Y * wide);
                    normals[v] = new Vector3(along.Y, 0, -along.X);
                    uv[v] = new Vector2((k + 0.5f) / _overflow.Around, r / (float)Rows);
                    side[v] = new Vector2(inner, k * _grid.Settings.CellSize);
                    if (c == columns || r == Rows) continue;
                    int a = v, b = v + 1, d = v + Rows + 1, e = d + 1;
                    // Seen from outside for the outer side, from the land for the inner one.
                    foreach (int i in inner == 0 ? (ReadOnlySpan<int>)[a, b, d, d, b, e] : [a, d, b, b, d, e]) indices[t++] = i;
                }
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.TexUV2] = side;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh { CustomAabb = Bounds(piece, wide) };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
