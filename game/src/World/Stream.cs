using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;

namespace SecretGame.Game.World;

/// <summary>
/// Draws fluid that runs through the air: one heavy rope of it. What it needs to know is from where it was
/// thrown, how fast, how much, and when something catches it, at every step of the last two seconds. The shader works out how far each bit has
/// come since, so the rope swings and trails after whoever pours, and ends and begins cleanly. One that is drawn towards a hand follows that hand.
/// </summary>
public sealed partial class Stream : MeshInstance3D
{
    /// <summary>How many steps are remembered.</summary>
    private const int Rows = 64;
    private const int Along = 180, Around = 24;

    private FlowGrid _grid;
    private readonly ShaderMaterial _material;
    private readonly byte[] _bytes = new byte[Rows * 3 * 16];
    private readonly Image _image = Image.CreateEmpty(Rows, 3, false, Image.Format.Rgbaf);
    private readonly ImageTexture _picture;
    private long _lastFlow = long.MinValue / 2, _written = -1;
    private (Vector3 From, Vector3 Speed, float Flow, float Seconds, Vector2 Bent) _next;

    public Stream(Land land, ShaderMaterial material)
    {
        _grid = land.Grid;
        _material = material;
        MaterialOverride = material;
        _picture = ImageTexture.CreateFromImage(_image);
        material.SetShaderParameter("poured", _picture);
        material.SetShaderParameter("step_seconds", _grid.Settings.StepSeconds);
        material.SetShaderParameter("gravity", Flights.Pull);
        // Corners carry nothing but where they are around the rope and along it.
        Mesh = new PlaneMesh { Size = Vector2.One, SubdivideWidth = Around - 1, SubdivideDepth = Along - 1, CustomAabb = new Aabb(-0.7f * land.Wide, -40, -0.7f * land.Deep, 1.4f * land.Wide, 160, 1.4f * land.Deep) };
        Visible = false;
        // It is as bright as what it falls into. A shadow there would be a dark bar out of nowhere.
        CastShadow = ShadowCastingSetting.Off;
    }

    /// <summary>Goes on with another land, on which nothing has been poured yet.</summary>
    public void Take(Land land)
    {
        (_grid, _lastFlow, _written, _next) = (land.Grid, long.MinValue / 2, -1, default);
        Visible = false;
    }

    /// <summary>Pours during the coming step: from where, how fast it leaves in m/s, how much in m³ a second, and how long it flies until it is caught.</summary>
    /// <param name="bent">How hard it is drawn aside on its way, along x and z, in m/s².</param>
    public void Pour(Vector3 from, Vector3 speed, float flow, float seconds = 9f, Vector2 bent = default) => _next = (from, speed, flow, seconds, bent);

    /// <summary>It is drawn towards this place, wherever that has got to in the meantime.</summary>
    public void Towards(Vector3 hand) => _material.SetShaderParameter(HandName, new Vector4(hand.X, hand.Y, hand.Z, 1f));

    /// <summary>Call after every step of the land.</summary>
    public void Step()
    {
        Span<float> to = MemoryMarshal.Cast<byte, float>(_bytes.AsSpan());
        int row = (int)(_grid.Watched % Rows);
        if (_next.Flow > 0f)
        {
            // A rope that has just begun must not reach back to where the last one was.
            if (_grid.Watched - _lastFlow > 1) for (int k = 0; k < Rows; k++) Put(to, k, _next with { Flow = 0f });
            _lastFlow = _grid.Watched;
        }
        else if (_written >= 0)
        {
            // Goes on from where it ended, with nothing in it.
            int last = (int)((_grid.Watched + Rows - 1) % Rows);
            _next = (new Vector3(to[4 * last], to[4 * last + 1], to[4 * last + 2]), new Vector3(to[4 * (Rows + last)], to[4 * (Rows + last) + 1], to[4 * (Rows + last) + 2]), 0f, to[4 * (Rows + last) + 3], new Vector2(to[4 * (2 * Rows + last)], to[4 * (2 * Rows + last) + 1]));
        }
        Put(to, row, _next);
        _written = _grid.Watched;
        _next.Flow = 0f;
    }

    private static void Put(Span<float> to, int row, in (Vector3 From, Vector3 Speed, float Flow, float Seconds, Vector2 Bent) what)
    {
        (to[4 * row], to[4 * row + 1], to[4 * row + 2], to[4 * row + 3]) = (what.From.X, what.From.Y, what.From.Z, what.Flow);
        int second = 4 * (Rows + row);
        (to[second], to[second + 1], to[second + 2], to[second + 3]) = (what.Speed.X, what.Speed.Y, what.Speed.Z, what.Seconds);
        int third = 4 * (2 * Rows + row);
        (to[third], to[third + 1]) = (what.Bent.X, what.Bent.Y);
    }

    public void Send()
    {
        Visible = _grid.Watched - _lastFlow < Rows;
        if (!Visible) return;
        _image.SetData(Rows, 3, false, Image.Format.Rgbaf, _bytes);
        _picture.Update(_image);
        _material.SetShaderParameter(Latest, (int)(_grid.Watched % Rows));
    }

    /// <param name="now">Seconds of the land's clock.</param>
    public void Move(double now)
    {
        const double turn = 8.0;
        _material.SetShaderParameter(Turned, (float)(now / turn - Math.Floor(now / turn)));
    }

    private static readonly StringName Turned = "turned", Latest = "latest", HandName = "hand";
}
