using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Game.World;
using Num3 = System.Numerics.Vector3;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.Play;

/// <summary>Where the things that somebody swings have just been, for a sixth of a second: so one sees the way of a blow, also of one that was too quick to be seen.</summary>
public sealed partial class Wakes : Node3D
{
    private const int Points = 24;
    private readonly Num4[] _points;
    private readonly bool[] _on;
    private readonly byte[] _bytes;
    private readonly Image _image;
    private readonly ImageTexture _picture;
    private readonly MeshInstance3D[] _parts;
    private int _rehearses = 4;

    public Wakes(int many, Heavens heavens)
    {
        (_points, _on, _bytes, _parts) = (new Num4[many * Points], new bool[many], new byte[many * Points * 16], new MeshInstance3D[many]);
        _picture = ImageTexture.CreateFromImage(_image = Image.CreateEmpty(Points, many, false, Image.Format.Rgbaf));
        var look = new ShaderMaterial { Shader = Shaders.Load("res://shaders/wake.gdshader"), RenderPriority = 2 };
        heavens.Dress(look);
        look.SetShaderParameter("points", _picture);
        ArrayMesh ribbon = Ribbon();
        for (int k = 0; k < many; k++)
        {
            AddChild(_parts[k] = new MeshInstance3D { Mesh = ribbon, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f) });
            _parts[k].SetInstanceShaderParameter("row", k);
        }
    }

    /// <summary>Call for each of them after every step.</summary>
    /// <param name="wide">Half as wide as it is, or 0 while it is not swung.</param>
    public void Step(int which, Num3 at, float wide)
    {
        Span<Num4> all = _points.AsSpan(which * Points, Points);
        all[..^1].CopyTo(all[1..]);
        all[0] = new Num4(at, wide);
        if (wide > 0f) _on[which] = true;
    }

    /// <summary>Nobody has swung anything yet.</summary>
    public void Forget() => Array.Clear(_points);

    /// <summary>Call once a frame.</summary>
    /// <param name="share">How far it is from the step before the last to the last, 0 to 1. What is swung is drawn there too.</param>
    public void Send(float share)
    {
        bool any = false;
        for (int k = 0; k < _parts.Length; k++)
        {
            if (_on[k])
            {
                bool left = false;
                foreach (Num4 p in _points.AsSpan(k * Points, Points)) left |= p.W > 0f;
                _on[k] = left;
                any = true;
            }
            bool shows = _on[k] || _rehearses > 0;
            if (_parts[k].Visible != shows) _parts[k].Visible = shows;
        }
        if (_rehearses > 0) _rehearses--;
        if (!any) return;
        Span<Num4> drawn = MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan());
        for (int i = 0; i < _points.Length; i++)
        {
            Num4 now = _points[i], before = i % Points == Points - 1 ? now : _points[i + 1];
            drawn[i] = before.W > 0f ? Num4.Lerp(before, now, share) : now;
        }
        _image.SetData(Points, _parts.Length, false, Image.Format.Rgbaf, _bytes);
        _picture.Update(_image);
    }

    private static ArrayMesh Ribbon()
    {
        const int pieces = 46;
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= pieces; i++)
            for (int side = -1; side <= 1; side++)
            {
                made.SetUV(new Vector2(i / (float)pieces, side));
                made.AddVertex(new Vector3(i, side, 0f));
            }
        for (int i = 0; i < pieces; i++)
            for (int side = 0; side < 2; side++)
            {
                int a = 3 * i + side;
                foreach (int k in (ReadOnlySpan<int>)[a, a + 1, a + 3, a + 1, a + 4, a + 3]) made.AddIndex(k);
            }
        return made.Commit();
    }
}
