using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using SecretGame.Core.Lands;
using SecretGame.Core.Util;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>
/// Takes whoever is played from one land to the next. That one is made while they are still on the last, by a thread that gives way to all others. When they have fallen over the edge, and the haze has
/// closed in on the eye, everybody who knows the old land is given the new one, a little in each frame. If somebody leaves so early that it is not ready, they fall through the haze until it is.
///
/// It must come after whoever is played in the tree.
/// </summary>
public sealed partial class Crossing : Node
{
    private enum Phase { Stays, Goes }

    private readonly Voyage _voyage;
    private readonly LandView _view;
    private readonly Vector3 _sun;
    private readonly Helper _maker;
    private readonly Action<Shard> _settle;
    private (Shard Shard, Staged Staged)? _made;
    private Phase _phase;
    private double _here;

    /// <summary>What each of the lands so far was, how long it took to make it, and how long to get to it, once the haze had closed.</summary>
    public List<string> Told { get; } = [];
    /// <summary>Which land of the voyage this is. The first is 0.</summary>
    public int Which { get; private set; }
    /// <summary>Whoever is played, if anybody is.</summary>
    public Player? Player { get; init; }
    /// <summary>So many seconds are spent on each land if nobody is there who could leave it. 0 for ever.</summary>
    public float Stays { get; init; }
    /// <summary>For pictures: waits until the next land is ready, so that the same frame is always the same picture.</summary>
    public bool Exact { get; init; }

    /// <summary>What goes on besides play, for whoever measures it: nothing, the next land is being made, or one land gives way to another.</summary>
    public static readonly string[] Doings = ["nothing else goes on", "the next land is being made", "one land gives way to another"];
    public int Doing => _phase == Phase.Goes ? 2 : _maker.Busy && !_maker.Ready ? 1 : 0;

    /// <param name="settle">Puts everybody and everything else on a land. It is called while nobody works on any land, after the picture of it has changed over.</param>
    public Crossing(Voyage voyage, LandView view, Vector3 sun, Action<Shard> settle)
    {
        (_voyage, _view, _sun, _settle) = (voyage, view, sun, settle);
        _maker = new Helper("next land", Make, ThreadPriority.Lowest);
        _maker.Start();
    }

    public override void _ExitTree() => _maker.Dispose();

    /// <summary>What a land needs before it can be shown.</summary>
    /// <param name="alone">Whether nobody else may be held up by it.</param>
    public static (Shard, Staged) Make((ulong Seed, Form Form) what, Vector3 sun, bool alone)
    {
        Shard shard = LandMaker.Make(what.Seed, what.Form);
        return (shard, new Staged(shard.Land, sun, Staged.Falls, alone));
    }

    private double _took;
    private ulong _left;

    private void Make()
    {
        ulong began = Time.GetTicksUsec();
        _made = Make(_voyage[Which + 1], _sun, true);
        _took = (Time.GetTicksUsec() - began) / 1000.0;
    }

    public override void _Process(double delta)
    {
        _here += delta;
        switch (_phase)
        {
            case Phase.Stays:
                if (Player != null ? !Player.Away : Stays <= 0f || _here < Stays) return;
                if (_left == 0) _left = Time.GetTicksUsec();
                if (!_maker.Ready && !Exact) return;
                _maker.Finish();
                (_phase, _here) = (Phase.Goes, 0);
                (Shard shard, Staged staged) = _made!.Value;
                _view.Enter(staged, () => _settle(shard));
                break;
            case Phase.Goes:
                if (_view.Enters) return;
                Shard here = _made!.Value.Shard;
                _made = null;
                Which++;
                Told.Add(FormattableString.Invariant($"{here.Form} {here.Seed}: made in {_took:F0} ms at try {here.Tries}, entered in {(Time.GetTicksUsec() - _left) / 1000.0:F0} ms"));
                Player?.Arrive(here.Start, here.Facing);
                (_phase, _left) = (Phase.Stays, 0);
                _maker.Start();
                break;
        }
    }
}
