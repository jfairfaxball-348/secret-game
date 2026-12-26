using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>
/// What passes between somebody and the land: what they pour and draw, and how they press on the fluid when they come down on it. The land runs on a
/// thread of its own, so wishes are set down here by the main thread, handed over between two steps (<see cref="HandOver"/>), and carried out before each step
/// (<see cref="Act"/>). What is carried is counted in the land's own units, so that nothing is ever lost on the way.
/// </summary>
public sealed class Exchange(LandView view, Land land)
{
    /// <summary>How much somebody can carry, in m³, and how fast they can pour and draw it, in m³ a second.</summary>
    public const float Most = Vessel.Most, PourRate = Vessel.PourRate, DrawRate = Vessel.DrawRate;
    /// <summary>What runs from a hand is drawn as if it were only this much of what it is, or it would be thicker than whoever pours it.</summary>
    public const float Shown = 0.17f;
    /// <summary>From how far around fluid comes when it is called.</summary>
    private const float Reach = 6f;

    private readonly record struct Order(float Pour, Vector3 From, Vector3 Speed, Vector2 Lands, float Draw, Vector2 At);
    private record struct Blow(Vector2 At, float Radius, float Metres, int Steps, float Hard = 0f, int Droplets = 0);

    private Order _next, _now;
    private readonly List<Blow> _blows = [], _coming = [];
    private long _carried;
    private readonly long _most = land.Grid.UnitsOf(Most);

    /// <summary>How hard whatever is poured falls, in m/s².</summary>
    public float Gravity { get; } = land.Grid.Settings.Gravity;

    /// <summary>How much is carried, as a share of the most, as of the last step that is over.</summary>
    public float Weight { get; private set; }

    /// <summary>At the start: out of nowhere.</summary>
    public void Carry(float weight)
    {
        _carried = (long)(_most * Math.Clamp((double)weight, 0, 1));
        Weight = weight;
    }

    /// <summary>What is wanted from now on. Rates from 0 to 1.</summary>
    public void Want(float pour, Vector3 from, Vector3 speed, Vector2 lands, float draw, Vector2 at) => _next = new Order(pour, from, speed, lands, draw, at);

    /// <summary>Something has come down there: pushes the fluid away as if this many metres of it stood on top, for so many steps.</summary>
    public void Press(Vector2 at, float radius, float metres, int steps) => _coming.Add(new Blow(at, radius, metres, steps));

    /// <summary>Something has hit the fluid there, and droplets fly, so fast and so many.</summary>
    public void Splash(Vector2 at, float radius, float hard, int many) => _coming.Add(new Blow(at, radius, 0f, 1, hard, many));

    /// <summary>On the main thread, between two steps.</summary>
    public void HandOver()
    {
        _now = _next;
        _blows.AddRange(_coming);
        _coming.Clear();
        Weight = (float)((double)_carried / _most);
    }

    /// <summary>On the thread of the land, before each step.</summary>
    public void Act()
    {
        if (_now.Pour > 0f && _carried > 0)
        {
            long units = Math.Min(land.PerStep(_now.Pour * PourRate), _carried);
            long poured = land.Pour(_now.Lands.X, _now.Lands.Y, 1.4f, units);
            _carried -= poured;
            if (poured > 0) view.Pour(_now.From, _now.Speed, _now.Pour * PourRate * Shown, _now.Lands);
        }
        if (_now.Draw > 0f && _carried < _most) _carried += land.Draw(_now.At.X, _now.At.Y, Reach, Math.Min(land.PerStep(_now.Draw * DrawRate), _most - _carried));
        for (int i = _blows.Count - 1; i >= 0; i--)
        {
            Blow blow = _blows[i];
            if (blow.Droplets > 0) view.Splash(blow.At, blow.Radius, blow.Hard, blow.Droplets);
            else land.Press(blow.At.X, blow.At.Y, blow.Radius, blow.Metres);
            if (blow.Steps <= 1) _blows.RemoveAt(i); else _blows[i] = blow with { Steps = blow.Steps - 1, Metres = blow.Metres * 0.6f };
        }
    }
}
