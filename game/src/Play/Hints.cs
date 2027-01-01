using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;
using SecretGame.Core.Play;

namespace SecretGame.Game.Play;

/// <summary>
/// Shows below, without a word, what a button is for: the button as it looks on whatever was used last, and beside it somebody who does it. What
/// is shown and when is decided in <see cref="Hinting"/>.
/// </summary>
public sealed partial class Hints : CanvasLayer
{
    private const float High = 62f, Metre = 50f, Comes = 0.35f, Goes = 0.45f;

    private readonly Controls _controls;
    private readonly Sketch _sketch;
    private readonly Hinting _hinting;
    private readonly Sheet _sheet;
    private Act _act;
    private Invitation _target;
    private bool _beside;
    private Piece _try;
    private int _held;
    private float _nearTime;
    /// <summary>How thick the strokes are, 0 to 1.</summary>
    private float _share;
    private float _time, _did, _moved, _poured, _drawn;
    private (Act, int, float, Device, string) _last;

    /// <summary>Whether anything is shown. It learns what the player can do in any case.</summary>
    public bool Shows { get; init; } = true;

    public Hints(Controls controls, Sketch sketch)
    {
        (_controls, _sketch, _hinting) = (controls, sketch, new Hinting(controls.Preferences));
        Layer = 5;
        AddChild(_sheet = new Sheet(Draw));
    }

    public void Within() => _hinting.Learn(Act.Depths);

    /// <summary>Tells it what whoever is played has done since the last picture.</summary>
    /// <param name="near">How far away the nearest of the others is who is up to something.</param>
    /// <param name="ties">Whether this land could be tied to others, and none is yet.</param>
    public void Watch(float seconds, Somebody who, Tidings tidings, bool moves, bool wet, float near, bool trickle = false, bool quiet = false, bool ties = false)
    {
        Body body = who.Body;
        if (who.Last != Piece.None) _hinting.Learn(Act.Gear);
        float pours = who.Pouring, draws = who.Exchange.Came > 0f ? who.Drawing : 0f;
        if (who.Swing.Busy && who.Swing.Now != Sweep.Over) _hinting.Learn(Act.Strike);
        if (who.Heeds >= 0) _hinting.Learn(Act.Focus);
        _moved = moves && body.OnGround ? _moved + seconds : 0f;
        _poured = pours > 0f ? _poured + seconds : 0f;
        _drawn = draws > 0f ? _drawn + seconds : 0f;
        if (_moved > 0.5f) _hinting.Learn(Act.Up);
        if ((tidings & (Tidings.Jumped | Tidings.Kicked)) != 0) _hinting.Learn(Act.Jump);
        if ((tidings & Tidings.Slipped) != 0) _hinting.Learn(Act.Slip);
        if ((tidings & (Tidings.Slammed | Tidings.Stamped)) != 0) _hinting.Learn(Act.Heavy);
        if (_poured > 0.5f) _hinting.Learn(Act.Pour);
        if (_drawn > 0.5f) _hinting.Learn(Act.Draw);
        if (!Shows) return;
        bool beside = who.Nearby && who.Body.Level.LengthSquared() < 2.25f;
        Piece use = who.Last != Piece.None && !who.Absorbed && who.SinceFit is > 72 and < 640 &&
            who.Practice.Done(who.Last) == 0 && near > 6 ? who.Last : Piece.None;
        if (beside || use != Piece.None || _beside || _try != Piece.None)
        {
            _nearTime = beside == _beside && use == _try ? _nearTime + seconds : 0;
            (_beside, _try, _held) = (beside, use, who.Choice);
            _sheet.QueueRedraw();
        }
        var known = _controls.Preferences.Known;
        var ahead = who.Aim.Invites(who, near, known.Contains(Act.Pour), known.Contains(Act.Draw));
        if (trickle && (moves || ahead == Invitation.None))
        {
            if (!known.Contains(Act.Pour) && body.Weight > 0.18f) ahead = Invitation.Spill;
            else if (!known.Contains(Act.Draw) && body.Weight < 0.85f) ahead = Invitation.Drink;
        }
        bool within = !who.Hidden && !beside && use == Piece.None && !who.Swing.Busy && who.Choice == 0 &&
            who.Reels <= 0 && pours <= 0 && who.Drawing <= 0 && (who.Slope.Water >= 1.5f || ties) && body.Stance == Stance.Stand;
        _hinting.Step(seconds, new Doings(body.OnGround && body.Down <= 0f && body.Lost <= 0f, moves, wet, body.Weight, near, ahead, quiet, within));
        if (_hinting.Now is { } now)
        {
            if (_share <= 0f || _act == now && _target == _hinting.Target)
            {
                if (_share <= 0f) (_act, _time, _did, _target) = (now, 0f, 0f, _hinting.Target);
                _share = MathF.Min(1f, _share + seconds / Comes);
            }
            else _share = MathF.Max(0f, _share - seconds / Goes);
        }
        else if (_share > 0f)
        {
            if (_hinting.Did) _did += seconds;
            // Whoever did it sees the button go down before the hint goes.
            if (!_hinting.Did || _did > 0.25f) _share = MathF.Max(0f, _share - seconds / Goes);
        }
        _time += seconds;
        var next = (_act, _share > 0f ? _sketch.Picture(_act, _time) : 0, _share, _controls.Hands.Last, _controls.PadName);
        if (next == _last) return;
        _last = next;
        _sheet.QueueRedraw();
    }

    private float _steer;
    public void InAir(Origin o)
    {
        if (!Shows) return;
        float strength = !o.Again && o.Tick is >= 105 and <= 496 && Math.Abs(o.Across) < 0.08f
            ? Math.Min(Math.Min((o.Tick - 105) / 50f, (496 - o.Tick) / 50f), 1f) : 0f;
        if (_steer == strength) return;
        _steer = strength;
        _sheet.QueueRedraw();
    }

    public Act? VisibleAct => Shows && Visible && !_beside && _try == Piece.None && _share >= 0.52f ? _act : null;

    // Two simultaneous button pairs, each beside the consequence. Use the
    // current bindings on both halves of the drawing even after a device change.
    private void Take(Sheet sheet)
    {
        float share = Mathf.SmoothStep(0, 0.24f, _nearTime);
        Vector2 centre = new(sheet.Room.X * 0.5f, sheet.Room.Y * 0.885f);
        var device = _controls.Hands.Last;
        var make = Signs.MakeOf(_controls.PadName);
        foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
        {
            void Buttons(Pen pen, Vector2 at, Act a, Act? b, float down)
            {
                var bindings = _controls.Preferences.Bindings;
                if (bindings.Shown(a, device) is not { } first) return;
                float h = 49;
                if (b != null && bindings.Shown(b.Value, device) is { } second)
                {
                    float w = Signs.Wide(first, make, h), v = Signs.Wide(second, make, h);
                    Signs.Draw(pen, first, make, at - Vector2.Right * (v * 0.5f + 6), h, down);
                    Signs.Draw(pen, second, make, at + Vector2.Right * (w * 0.5f + 6), h, down);
                }
                else Signs.Draw(pen, first, make, at, h, down);
            }
            float u = Mathf.PosMod(_nearTime, 2.4f);
            float t = Mathf.SmoothStep(0.48f, 1.32f, u);
            if (_beside)
            {
                foreach (int sign in (ReadOnlySpan<int>)[1, -1])
                {
                    bool holds = _held * sign > 0;
                    var pen = new Pen(sheet.Ink, edge, share, _held * sign < 0 ? Pen.Dim : Pen.Chalk);
                    Vector2 at = centre + new Vector2(-sign * 151, 0);
                    Buttons(pen, at - Vector2.Right * 51, Act.Gear, sign > 0 ? Act.Pour : Act.Draw,
                        holds || _held == 0 && u is > 0.48f and < 1.42f ? 1 : 0);
                    Sketch.Fitting(pen, at + new Vector2(46, 43), 48, sign < 0, holds ? Math.Abs(_held) / (float)Somebody.Hold : t);
                }
            }
            else
            {
                (Act a, Act? b) = _try switch
                {
                    Piece.Fork or Piece.Spout => (Act.Gear, Act.Pour),
                    Piece.Wick or Piece.Auger => (Act.Gear, Act.Draw),
                    Piece.Keel => (Act.Slip, (Act?)null),
                    Piece.Spring => (Act.Jump, Act.Heavy),
                    Piece.Sail => (Act.Jump, Act.Pour),
                    Piece.Yoke => (Act.Draw, null),
                    _ => (Act.Gear, null),
                };
                Buttons(new Pen(sheet.Ink, edge, share), centre, a, b, u > 0.6f && u < (b == null ? 0.84f : 1.6f) ? 1 : 0);
            }
        }
    }

    private void Draw(Sheet sheet)
    {
        if (_steer > 0f)
        {
            var pad = _controls.Hands.Last;
            foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
            {
                var stroke = new Pen(sheet.Ink, edge, _steer);
                foreach (Act a in (ReadOnlySpan<Act>)[Act.Left, Act.Right])
                    if (_controls.Preferences.Bindings.Shown(a, pad) is { } button)
                        Signs.Draw(stroke, button, Signs.MakeOf(_controls.PadName),
                            sheet.Room * new Vector2(a == Act.Left ? 0.24f : 0.76f, 0.54f), High * 0.77f);
            }
            return;
        }
        if (_beside || _try != Piece.None) { Take(sheet); return; }
        if (_share <= 0f) return;
        Vector2 room = sheet.Room;
        Device device = _controls.Hands.Last;
        Make make = Signs.MakeOf(_controls.PadName);
        Bindings bindings = _controls.Preferences.Bindings;
        bool four = _act == Act.Up;
        float wide = four ? High * 0.72f * 1.12f * 3f : bindings.Shown(_act, device) is { } its ? Signs.Wide(its, make, High) : High;
        // Two of them need more room than one.
        bool two = _act is Act.Strike or Act.Focus || _target is Invitation.Fill or Invitation.Lift or Invitation.Drain or Invitation.Drench;
        float gap = two ? 212f : 118f, half = two ? 2.5f : 1.6f;
        var foot = new Vector2(room.X * 0.5f + (wide + gap) * 0.5f, room.Y * 0.925f);
        var middle = new Vector2(foot.X - gap - wide * 0.5f, foot.Y - High * 0.62f);
        int picture = _sketch.Picture(_act, _time);
        // The button goes down when the figure does it, or when the player has.
        float seconds = (float)picture / Showing.PerSecond, down = _did > 0f ? 1f : 0f;
        foreach (var (at, lasts) in Showing.Presses(_act)) if (seconds > at && seconds < at + lasts) down = 1f;
        foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
        {
            var pen = new Pen(sheet.Ink, edge, _share);
            pen.Line(foot + new Vector2(-half * Metre, 0f), foot + new Vector2(half * Metre, 0f), 1.6f);
            _sketch.Draw(pen, _act, picture, foot, Metre, _target);
            if (four) Signs.DrawFour(pen, bindings, device, [Act.Up, Act.Left, Act.Down, Act.Right], make, middle, High * 0.72f, Mathf.PosMod(_time * 2.2f, Mathf.Tau));
            else if (bindings.Shown(_act, device) is { } source) Signs.Draw(pen, source, make, middle, High, down);
        }
    }
}
