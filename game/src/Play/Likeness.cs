using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Figure;
using Num3 = System.Numerics.Vector3;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.Play;

/// <summary>What the fluid knows of whoever is played, as one small picture that likeness.gdshaderinc reads: their limbs, what they pour, and where they last trod.</summary>
public sealed class Likeness
{
    private const int Treads = 8, Ball = 2 * Outline.Parts + Treads, All = Ball + 1;

    private readonly byte[] _bytes = new byte[All * 16];
    private readonly Image _image = Image.CreateEmpty(All, 1, false, Image.Format.Rgbaf);
    private readonly Pose _rest;
    private readonly float _top;
    private int _next;

    public ImageTexture Picture { get; }

    public Likeness(Build build)
    {
        _rest = build.Rest();
        _top = _rest[Joint.Crown].Y + 0.25f;
        Picture = ImageTexture.CreateFromImage(_image);
    }

    private Span<Num4> Numbers => MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan());

    /// <summary>A foot has come down on the fluid. Rings run outwards from there.</summary>
    public void Tread(float x, float z, float hard, float now)
    {
        Numbers[2 * Outline.Parts + _next] = new Num4(x, z, now, hard);
        _next = (_next + 1) % Treads;
    }

    /// <param name="pours">Whether anything runs from the hand: from there, that fast, down to that height, and that thick.</param>
    public void Show(Pose pose, ReadOnlySpan<Num3> cord, float weight, bool pours, Num3 from, Num3 speed, float gravity, float lands, float thick, Num3 split)
    {
        Span<Num4> numbers = Numbers;
        Outline.Write(pose, _rest, Mathf.Lerp(-0.20f, _top, weight), cord, numbers);
        int first = 2 * (Outline.Parts - Outline.OfPour);
        if (pours) Outline.WritePour(from, speed, gravity, lands, thick, numbers, split);
        else numbers[first..(2 * Outline.Parts)].Clear();
        // The smallest ball round all of it, more or less.
        Num3 low = new(1e6f), high = new(-1e6f);
        for (int i = 0; i < (pours ? 2 * Outline.Parts : first); i++)
        {
            var at = new Num3(numbers[i].X, numbers[i].Y, numbers[i].Z);
            (low, high) = (Num3.Min(low, at), Num3.Max(high, at));
        }
        numbers[Ball] = new Num4((low + high) * 0.5f, (high - low).Length() * 0.5f + 0.2f);
        _image.SetData(All, 1, false, Image.Format.Rgbaf, _bytes);
        Picture.Update(_image);
    }
}
