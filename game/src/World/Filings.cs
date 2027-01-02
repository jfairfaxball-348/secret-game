using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Game.World;

/// <summary>
/// Iron dust that lies on the lands where weight leans towards weight, and points to whatever is heavy: a vessel, a lake, one of the others, or whoever is played if they carry much. Nobody is ever
/// told that rule, but it can be read off the ground everywhere. Above, where nothing leans, there is none.
///
/// All of it is one shape with a number for every sliver. The shader does the rest, so it costs the processor two small pictures.
/// </summary>
public sealed partial class Filings : Node3D
{
    /// <summary>So many near whoever looks, and so many more all over the land.</summary>
    private const int Near = 52000, All = 34000;
    /// <summary>So many heavy things can draw them at once. Those that draw hardest where one looks come first.</summary>
    private const int Most = 16;

    private readonly LandView _view;
    /// <summary>Two halves of each sort, so that half of them can be left out.</summary>
    private readonly MeshInstance3D[] _slivers = new MeshInstance3D[4];
    private readonly Rid _handle;
    private readonly Image _heavyImage, _lakesImage;
    private readonly ImageTexture _heavy, _lakes;
    private readonly byte[] _heavyBytes = new byte[Most * 16];
    private readonly Lodes _alone = new();
    private readonly (float Draws, Vector4 Lode)[] _best = new (float, Vector4)[Most];
    private float[]? _sent;
    private readonly int _blocks;
    private int _rehearses = 8;

    /// <summary>All that is heavy there, if anybody is there who keeps count of it. Otherwise only what stands about counts.</summary>
    public Lodes? Lodes { get; set; }
    /// <summary>Only every other one is drawn.</summary>
    public bool Sparse { get; set; }

    public Filings(LandView view, Heavens heavens)
    {
        _view = view;
        var material = new ShaderMaterial { Shader = Shaders.Load("res://shaders/filings.gdshader") };
        heavens.Dress(material);
        view.Dress(material);
        _heavyImage = Image.CreateEmpty(Most, 1, false, Image.Format.Rgbaf);
        _blocks = view.Seen.Width / FlowGrid.Side;
        _lakesImage = Image.CreateEmpty(_blocks, _blocks, false, Image.Format.Rf);
        (_heavy, _lakes) = (Handing.Picture(_heavyImage), Handing.Picture(_lakesImage));
        material.SetShaderParameter("heavy", _heavy);
        material.SetShaderParameter("lakes", _lakes);
        material.SetShaderParameter("thick", (float)Near);
        _handle = material.GetRid();
        for (int k = 0; k < 4; k++)
        {
            int half = (k < 2 ? Near : All) / 2, first = (k < 2 ? 0 : Near) + k % 2 * half;
            AddChild(_slivers[k] = new MeshInstance3D { Mesh = Slivers(first, half), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    private static ArrayMesh Slivers(int first, int many)
    {
        var corners = new Vector3[3 * many];
        for (int n = 0; n < many; n++)
        {
            corners[3 * n] = new Vector3(-1f, 0f, first + n);
            corners[3 * n + 1] = new Vector3(1f, 0f, first + n);
            corners[3 * n + 2] = new Vector3(0f, 1f, first + n);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners;
        return new ArrayMesh { CustomAabb = new Aabb(-60, -80, -60, 120, 160, 120) }.Take(arrays);
    }

    private static readonly StringName ManyName = "many";

    public override void _Process(double delta)
    {
        // In the first pictures it is drawn on any land, so that the graphics driver knows it.
        bool leans = _view.Seen.Leans > 0f;
        if (_rehearses > 0) _rehearses--;
        for (int k = 0; k < 4; k++) _slivers[k].Visible = (leans || _rehearses > 0) && !(Sparse && k % 2 == 1);
        if (!leans) return;
        float[] lakes = _view.Seen.Lakes;
        if (lakes != _sent)
        {
            _sent = lakes;
            _lakesImage.SetData(_blocks, _blocks, false, Image.Format.Rf, _bytes = Bytes(lakes));
            _lakes.Update(_lakesImage);
        }
        Lodes all = Lodes is { Any: true } known ? known : _alone;
        if (all == _alone) _alone.Find(_view.Seen);
        Camera3D? camera = GetViewport().GetCamera3D();
        Vector3 eye = camera != null ? camera.GlobalPosition - 15f * camera.GlobalBasis.Z : default;
        int many = 0;
        foreach (ref readonly Lode lode in all.All)
        {
            Vector3 at = lode.At.Out();
            float draws = lode.Much / (new Vector2(at.X - eye.X, at.Z - eye.Z).LengthSquared() + 20f);
            int place = many;
            while (place > 0 && _best[place - 1].Draws < draws) place--;
            if (place >= Most) continue;
            many = Math.Min(many + 1, Most);
            for (int k = many - 1; k > place; k--) _best[k] = _best[k - 1];
            _best[place] = (draws, new Vector4(at.X, at.Y, at.Z, lode.Much));
        }
        Span<Vector4> into = MemoryMarshal.Cast<byte, Vector4>(_heavyBytes.AsSpan());
        for (int k = 0; k < Most; k++) into[k] = k < many ? _best[k].Lode : default;
        _heavyImage.SetData(Most, 1, false, Image.Format.Rgbaf, _heavyBytes);
        _heavy.Update(_heavyImage);
        RenderingServer.MaterialSetParam(_handle, ManyName, many);
    }

    private byte[] _bytes = [];

    private byte[] Bytes(float[] lakes)
    {
        if (_bytes.Length != lakes.Length * 4) _bytes = new byte[lakes.Length * 4];
        MemoryMarshal.AsBytes(lakes.AsSpan()).CopyTo(_bytes);
        return _bytes;
    }
}
