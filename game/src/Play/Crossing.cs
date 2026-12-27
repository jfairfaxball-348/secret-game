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
/// It begins the same way. The first land is made while the engine loads what it needs and the graphics driver prepares the first picture, which shows nothing but haze. So nobody waits for that either.
///
/// It must come after whoever is played in the tree.
/// </summary>
public sealed partial class Crossing : Node
{
    private enum Phase { Stays, Goes }

    /// <summary>So many pictures are drawn before the first land is entered. Everything that there is has to be in the first of them.</summary>
    private const int Rehearsal = 3;

    private readonly Voyage _voyage;
    private readonly Vector3 _sun;
    private readonly Helper _maker;
    private (Shard Shard, Staged Staged)? _made;
    private Phase _phase;
    private double _here;
    private int _pictures;

    /// <summary>What each of the lands so far was, how long it took to make it, and how long to get to it, once the haze had closed.</summary>
    public List<string> Told { get; } = [];
    /// <summary>Which land of the voyage this is. The first is 0, and before that it is -1.</summary>
    public int Which { get; private set; } = -1;
    public LandView View { get; set; } = null!;
    /// <summary>Puts everybody and everything else on a land. It is called while nobody works on any land, after the picture of it has changed over.</summary>
    public Action<Shard> Settle { get; set; } = null!;
    /// <summary>Called when all of that is done. Whoever is played can come down now.</summary>
    public Action<Shard> Arrive { get; set; } = null!;
    /// <summary>Whoever is played, if anybody is.</summary>
    public Player? Player { get; set; }
    /// <summary>So many seconds are spent on each land if nobody is there who could leave it. 0 for ever.</summary>
    public float Stays { get; set; }
    /// <summary>For pictures: waits until the next land is ready, so that the same frame is always the same picture.</summary>
    public bool Exact { get; set; }

    /// <summary>What goes on besides play, for whoever measures it: nothing, the next land is being made, or one land gives way to another.</summary>
    public static readonly string[] Doings = ["nothing else goes on", "the next land is being made", "one land gives way to another"];
    public int Doing => _phase == Phase.Goes ? 2 : _maker.Busy && !_maker.Ready ? 1 : 0;
    /// <summary>Whether a great many new things are being handed to the engine: when a land is made ready for the eye, and when it is entered. For <see cref="Rubbish.AllTheTime"/>.</summary>
    public bool Hands => _phase == Phase.Goes || _stages;

    /// <summary>Begins to make the first land at once, long before there is anything to show it with.</summary>
    public Crossing(Voyage voyage, Vector3 sun)
    {
        (_voyage, _sun) = (voyage, sun);
        _maker = new Helper("next land", Make);
        _maker.Start();
    }

    public override void _ExitTree() => _maker.Dispose();

    private double _took;
    private ulong _left;
    private volatile bool _stages;

    private void Make()
    {
        ulong began = Time.GetTicksUsec();
        // Everybody waits for the first one. All others have minutes, and must not hold up anybody.
        bool alone = Which >= 0;
        Thread.CurrentThread.Priority = alone ? ThreadPriority.Lowest : ThreadPriority.AboveNormal;
        var (seed, form) = _voyage[Which + 1];
        Shard shard = LandMaker.Make(seed, form, again: Rubbish.Quiet);
        // The first is made while the scene is built, and only so much memory was set aside for that. The rest of it can wait until all stands, for the first pictures take longer.
        Rubbish.Quiet();
        _stages = true;
        _made = (shard, new Staged(shard.Land, _sun, Staged.Falls, alone));
        _stages = false;
        _took = (Time.GetTicksUsec() - began) / 1000.0;
    }

    public override void _Process(double delta)
    {
        _here += delta;
        switch (_phase)
        {
            case Phase.Stays:
                if (Which < 0 ? _pictures++ < Rehearsal : Player != null ? !Player.Away : Stays <= 0f || _here < Stays) return;
                if (_left == 0) _left = Time.GetTicksUsec();
                if (!_maker.Ready && !Exact) return;
                _maker.Finish();
                (_phase, _here) = (Phase.Goes, 0);
                (Shard shard, Staged staged) = _made!.Value;
                View.Enter(staged, () => Settle(shard));
                break;
            case Phase.Goes:
                if (View.Enters) return;
                Shard here = _made!.Value.Shard;
                _made = null;
                Which++;
                Told.Add(FormattableString.Invariant($"{here.Form} {here.Seed}: made in {_took:F0} ms at try {here.Tries}, entered in {(Time.GetTicksUsec() - _left) / 1000.0:F0} ms"));
                Arrive(here);
                (_phase, _left) = (Phase.Stays, 0);
                _maker.Start();
                break;
        }
    }
}
