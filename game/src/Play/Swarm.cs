using System;
using Godot;

namespace SecretGame.Game.Play;

/// <summary>
/// Many small things of one kind that need nothing once they have begun: a shader works out from twelve numbers and the time where each is and how it looks.
/// The engine makes a matrix of the numbers, three rows of four. The oldest make room for new ones.
/// </summary>
public abstract partial class Swarm : MultiMeshInstance3D
{
    protected const int Stride = 12;
    private readonly float[] _numbers;
    private readonly int _most, _when;
    private int _next;
    private bool _new;

    /// <param name="when">Which of the twelve numbers is the time at which it began.</param>
    protected Swarm(int most, Mesh mesh, ShaderMaterial look, int when)
    {
        (_most, _when) = (most, when);
        _numbers = new float[most * Stride];
        Forget();
        MaterialOverride = look;
        CastShadow = ShadowCastingSetting.Off;
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = most,
            CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f),
        };
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _numbers);
    }

    protected void Add(ReadOnlySpan<float> twelve)
    {
        twelve.CopyTo(_numbers.AsSpan(_next * Stride, Stride));
        _next = (_next + 1) % _most;
        _new = true;
    }

    /// <summary>All of them are over, for they were on another land.</summary>
    public void Forget()
    {
        for (int i = 0; i < _most; i++) _numbers[i * Stride + _when] = -1e6f;
        _new = true;
    }

    /// <summary>Call once a frame.</summary>
    public void Send()
    {
        if (!_new) return;
        _new = false;
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _numbers);
    }
}
