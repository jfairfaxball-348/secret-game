using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;
using SecretGame.Core.Look;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>A view down the hollow line. One live picture of the height field,
/// with the actual divided stream and its three cups repeated in the margin.</summary>
public sealed partial class InnerView : CanvasLayer
{
    private const int Size = Watershed.Size;
    private readonly Controls _controls;
    private readonly Slope _slope;
    private readonly bool _buttons;
    private readonly Sheet _sheet;
    private readonly ColorRect _face;
    private readonly ShaderMaterial _material;
    private readonly Image _field = Image.CreateEmpty(Size, Size, false, Image.Format.Rgbaf);
    private readonly byte[] _bytes = new byte[Size * Size * 16];
    private readonly ImageTexture _picture;
    private static readonly StringName Page = "page", Pour = "pour", Mouth = "mouth";
    private static readonly Color Bone = new(0.85f, 0.83f, 0.73f), Pewter = new(0.53f, 0.63f, 0.63f);
    private float _age, _beat;
    private int _last, _first = 4;
    private Watershed? _seen;
    /// <summary>Whether there is something to be done in the other view that has never been done.</summary>
    public bool Beckons { get; set; }
    private bool _covered;
    private long _step = -1;
    private float _size;
    private readonly float[] _pulse = new float[24];

    public InnerView(Controls controls, Slope slope, bool buttons)
    {
        (_controls, _slope, _buttons, Layer) = (controls, slope, buttons, 7);
        _material = new ShaderMaterial { Shader = Shaders.Load("res://shaders/inside.gdshader") };
        _picture = Handing.Picture(_field);
        _material.SetShaderParameter("relief", _picture);
        AddChild(_face = new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore });
        AddChild(_sheet = new Sheet(Draw));
    }

    private void Send(Watershed hill)
    {
        var grid = hill.Grid;
        Span<float> values = MemoryMarshal.Cast<byte, float>(_bytes.AsSpan());
        int n = 0;
        for (int y = 0; y < Size; y++)
            for (int i = grid.At(0, y); i < grid.At(Size, y); i++)
            {
                values[n++] = grid.Ground[i];
                values[n++] = grid.Depth[i];
                values[n++] = grid.Speed[i];
                values[n++] = hill.Wear(i);
            }
        _field.SetData(Size, Size, false, Image.Format.Rgbaf, _bytes);
        _picture.Update(_field);
        (_seen, _step) = (hill, grid.Steps);
    }

    public override void _Process(double delta)
    {
        bool rehearse = _first > 0;
        if (rehearse) _first--;
        if (!_slope.Inside && !rehearse)
        {
            Uncover();
            if (Visible) Visible = false;
            _age = 0;
            return;
        }
        if (!Visible) Visible = true;
        Vector2 room = _sheet.Room;
        if (room != _face.Size) _face.Size = room;
        _size = Math.Min(room.Y, room.X * 0.575f);
        float seconds = (float)delta;
        _age += seconds;
        _beat += seconds;
        float opacity = rehearse ? 0f : Math.Min(1f, _age * 7f);
        _material.SetShaderParameter(Page, new Vector4(room.X / room.Y, _size / room.Y, _beat, opacity));
        // Draw the land through the opening, then spare the cost of drawing
        // it behind solid clay. All its materials stay alive and ready.
        if (opacity == 1 && !_covered && !GetViewport().Disable3D)
        {
            GetViewport().Disable3D = true;
            _covered = true;
        }
        if (_slope.Hill is not { } hill) return;
        if (hill != _seen || hill.Grid.Steps != _step) Send(hill);
        var river = hill.Rivers[_slope.Way];
        float full = _slope.Ready / (float)Math.Max(1L, _slope.Total);
        _material.SetShaderParameter(Pour, new Vector4(river.Axis.X, river.Axis.Y, full, _slope.Rain / (float)Slope.Deluge));
        _material.SetShaderParameter(Mouth, river.At(13).Out() - Vector2.One * Watershed.Centre);
        int woke = _slope.Awake & ~_last;
        if (woke != 0 && _age > 0.15f) _controls.Rumble(0.21f, 0.25f, 0.14f);
        for (int i = 0; i < 24; i++)
            _pulse[i] = (woke & (1 << i)) != 0 ? 1f : Math.Max(0, _pulse[i] - seconds * 1.24f);
        _last = _slope.Awake;
        _sheet.QueueRedraw();
    }

    private void Uncover()
    {
        if (!_covered) return;
        GetViewport().Disable3D = false;
        _covered = false;
    }

    public override void _ExitTree() => Uncover();

    private void Draw(Sheet sheet)
    {
        if (sheet.Rehearses || !_slope.Inside || _slope.Hill is not { } hill) return;
        Vector2 centre = sheet.Room * 0.5f;
        float cell = _size / Size, scale = _size / 1080f;
        Vector2 At(Vector2 p) => centre + (p - Vector2.One * Watershed.Centre) * cell;
        float show = Math.Min(1f, _age * 6f);
        foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
        {
            var pen = new Pen(sheet.Ink, edge, show * scale, Bone);
            var silver = pen.In(Pen.Chalk);
            for (int k = 0; k < Watershed.Ways; k++)
            {
                var river = hill.Rivers[k];
                bool here = k == _slope.Way;
                int blocked = _slope.Blocked(k);
                var along = river.Axis.Out();
                var side = river.Across.Out();
                if (here)
                {
                    Vector2 lip = At(river.At(13).Out());
                    pen.Path([lip - 3 * cell * (along - side * 0.65f), lip, lip - 3 * cell * (along + side * 0.65f)], 2.6f);
                    DrawDam(pen, At(river.At(34, blocked).Out()), along, side, cell);
                    float t = Mathf.PosMod(_beat * 0.82f, 1);
                    bool drawing = _controls.Hands.Down(Act.Draw);
                    if (drawing) t = 1 - t;
                    float dist = 12 + 36 * t;
                    if (_slope.Ready > 0 || drawing)
                        silver.Dot(At(river.At(dist, -blocked).Out()), 3f * scale);
                }
                foreach (int arm in (ReadOnlySpan<int>)[0, -1, 1])
                {
                    Gift gift = river.Gives(arm);
                    Vector2 cup = At(river.Pool(arm).Out());
                    float pulse = _pulse[(int)gift];
                    if (pulse > 0) silver.Ring(cup, (4 + 5 * (1 - pulse)) * cell, 3 * pulse);
                    bool awake = _slope.Has(gift);
                    if (!here && !awake) continue;
                    Cup(awake ? silver : pen, cup, scale * (here ? 1 : 0.65f), gift, arm);
                }
            }

            var chosen = hill.Rivers[_slope.Way];
            int stop = _slope.Blocked(_slope.Way);
            Vector2 right = centre + Vector2.Right * (0.575f * _size);
            foreach (int arm in (ReadOnlySpan<int>)[0, -1, 1])
            {
                Gift gift = chosen.Gives(arm);
                bool awake = _slope.Has(gift);
                var ink = awake ? silver : pen.In(arm == stop ? Pewter : Bone);
                Vector2 at = right + Vector2.Down * (arm * 139f * scale);
                if (arm != 0)
                {
                    Vector2 outFrom = right - Vector2.Right * (27 * scale);
                    Vector2 to = at - Vector2.Right * (29 * scale);
                    Vector2 elbow = right - Vector2.Right * (57 * scale);
                    ink.Path([outFrom, elbow, elbow + new Vector2(0, arm * 98f) * scale, to], 2.5f);
                    if (arm == stop) DrawDam(pen, elbow + Vector2.Down * (arm * 68 * scale), Vector2.Down, Vector2.Right, scale * 5f);
                }
                Cup(ink, at, scale * 1.24f, gift, arm);
                string name = Slope.Label(gift);
                float high = Math.Min(23.5f, 260 * Letters.High / Letters.Wide(name));
                ink.Word(name, at + new Vector2(42, high * 0.5f) * scale, high * scale, awake ? 3.7f : 2.7f);
            }
            if (_buttons) Buttons(pen, centre - Vector2.Right * (_size * 0.788f), scale);
        }
    }

    private static void DrawDam(Pen pen, Vector2 mid, Vector2 along, Vector2 side, float cell)
    {
        foreach (int sign in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector2 p = mid + sign * along * (0.57f * cell);
            pen.Line(p - side * (2.95f * cell), p + side * (2.95f * cell), 3.75f);
        }
    }

    // One, two or three cuts, in both places. Depth describes the arc.
    private void Cup(Pen pen, Vector2 mid, float scale, Gift gift, int arm)
    {
        float r = 17f * scale;
        float fill = Math.Min(1, _slope.Fill(gift));
        int cuts = arm < 0 ? 2 : arm == 0 ? 1 : 3;
        for (int i = 0; i < cuts; i++)
        {
            Vector2 at = mid + new Vector2((i - (cuts - 1) * 0.5f) * 7 * scale, 0);
            pen.Line(at - Vector2.Down * (r * 0.4f), at + Vector2.Down * (r * 0.4f), 3);
        }
        pen.Ring(mid, r, 1.8f);
        if (_slope.Has(gift)) pen.Ring(mid, r * 1.29f, 3.7f);
        else if (fill > 0.01f)
        {
            Vector2 a = mid + Vector2.Up * r;
            for (int i = 1; i <= 24; i++)
            {
                Vector2 b = mid + Vector2.Up.Rotated(i * Mathf.Tau * fill / 24) * r;
                pen.In(Pen.Chalk).Line(a, b, 5f);
                a = b;
            }
        }
    }

    private static readonly (Act Act, string Label)[] Actions =
    [
        (Act.Up, "STEER"), (Act.Pour, "POUR"), (Act.Draw, "DRAW BACK"),
        (Act.Strike, "MOVE DAM"), (Act.Heavy, "HOLD FOR RAIN"), (Act.Jump, "STRAND"), (Act.Depths, "RETURN")
    ];

    private void Buttons(Pen pen, Vector2 left, float scale)
    {
        Device device = _controls.Hands.Last;
        Make make = Signs.MakeOf(_controls.PadName);
        var bindings = _controls.Preferences.Bindings;
        for (int i = 0; i < Actions.Length; i++)
        {
            var (act, label) = Actions[i];
            bool down = _controls.Hands.Down(act);
            // Whoever has never looked the other way is shown that they can.
            var ink = down || act == Act.Jump && Beckons && Mathf.PosMod(_beat, 1.6f) < 0.8f ? pen.In(Pen.Chalk) : pen;
            Vector2 at = left + Vector2.Down * ((i - 0.5f * (Actions.Length - 1)) * 88 * scale);
            if (i == 0)
                Signs.DrawFour(ink, bindings, device, [Act.Up, Act.Left, Act.Down, Act.Right], make, at, 32 * scale, _beat);
            else if (bindings.Shown(act, device) is { } source)
                Signs.Draw(ink, source, make, at, Math.Min(46f, 96f / Signs.Wide(source, make, 1f)) * scale, down ? 1 : 0);
            string meaning = act == Act.Heavy && down ? "RAIN RESETS ALL" : label;
            if (act == Act.Pour && _slope.Ready == 0 || act == Act.Draw && _slope.Spent == 0)
                ink = pen.In(Pen.Dim);
            ink.Word(meaning, at + new Vector2(71, 10) * scale, 20f * scale, down ? 3.5f : 2.5f);
            if (act == Act.Heavy && _slope.Rain > 0)
            {
                Vector2 start = at + new Vector2(71, 22) * scale;
                ink.Line(start, start + Vector2.Right * (204 * scale * _slope.Rain / Slope.Deluge), 4);
            }
        }
    }
}
