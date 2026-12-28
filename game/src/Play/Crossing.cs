using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>
/// The first land is made alongside loading. On each arrival a thread that gives way to all others begins
/// the next three. Their actual heights, shores and fluid can be seen in the dive. By the time the thread
/// of the bob catches, the land below is ready. Changing over takes several pictures, all still high up.
/// Comes after whoever is played in the tree.
/// </summary>
public sealed partial class Crossing : Node
{
    private enum Phase { Stays, Falls, Goes, Comes }
    private const int Rehearsal = 3;
    private readonly Voyage _voyage;
    private readonly Vector3 _sun;
    private readonly Helper _maker;
    private sealed record Made(Shard Shard, Staged Staged, double Took);
    private readonly Made?[] _made = new Made?[3];
    private Phase _phase;
    private double _here;
    private int _pictures, _pick;
    private ulong _left, _from;
    private volatile bool _stages, _quitting;

    public List<string> Told { get; } = [];
    public List<string> Dives { get; } = [];
    public int Which { get; private set; } = -1;
    public LandView View { get; set; } = null!;
    public Action<Shard> Settle { get; set; } = null!;
    public Action<Shard> Arrive { get; set; } = null!;
    public Player? Player { get; set; }
    public float Stays { get; set; }
    public bool Exact { get; set; }
    public float Drop { get; set; }
    public string Route { get; set; } = "";

    public static readonly string[] Doings = ["nothing else goes on", "the next lands are being made", "one land gives way to another", "in the air"];
    public int Doing => _phase == Phase.Goes ? 2 : _maker.Busy && !_maker.Ready ? 1 : Player?.Air?.Flight != null ? 3 : 0;
    public bool Hands => _phase == Phase.Goes || _stages;

    public Crossing(Voyage voyage, Vector3 sun)
    {
        (_voyage, _sun) = (voyage, sun);
        _maker = new Helper("next land", Make);
        _maker.Start();
    }

    public override void _ExitTree() => Stop();

    public void Stop()
    {
        _quitting = true;
        _maker.Dispose();
    }

    private void Make()
    {
        bool alone = Which >= 0, three = alone && Player != null;
        Thread.CurrentThread.Priority = alone ? ThreadPriority.Lowest : ThreadPriority.AboveNormal;
        for (int k = 0; k < (three ? 3 : 1) && !_quitting; k++)
        {
            ulong began = Time.GetTicksUsec();
            var (seed, form) = three ? _voyage.Below(Which, k) : _voyage[Which + 1];
            Shard shard = LandMaker.Make(seed, form, again: Rubbish.Quiet);
            if (_quitting) return;
            Rubbish.Quiet();
            _stages = true;
            Staged staged = new(shard.Land, _sun, Staged.Falls, alone);
            _stages = false;
            _made[k] = new Made(shard, staged, (Time.GetTicksUsec() - began) / 1000.0);
        }
    }

    public override void _Process(double delta)
    {
        _here += delta;
        switch (_phase)
        {
            case Phase.Stays:
                if (Which < 0 ? _pictures++ < Rehearsal : Player != null ? !Player.Away : Stays <= 0f || _here < Stays) return;
                if (Which >= 0 && Player != null)
                {
                    View.Sleeps = true;
                    if (!View.Asleep) return;
                    int side = Route.Length == 0 ? -1 : Route[Which % Route.Length] - '0';
                    Player.Leave(Voyage.Air(_from), Drop > 0 ? Drop : _voyage.Distance(Which), side);
                    _phase = Phase.Falls;
                    return;
                }
                if (!_maker.Ready && !Exact) return;
                _maker.Finish();
                Enter(0);
                break;
            case Phase.Falls:
                Descent air = Player!.Air!;
                if (_maker.Busy)
                {
                    if (!_maker.Ready && !Exact) return;
                    _maker.Finish();
                    for (int i = 0; i < 3; i++) air.Offer(i, _made[i]!.Shard);
                }
                if (air.Flight!.Caught) Enter(air.Flight.Near);
                break;
            case Phase.Goes:
                if (View.Enters) return;
                Made here = _made[_pick]!;
                Told.Add(FormattableString.Invariant($"{here.Shard.Form} {here.Shard.Seed}: made in {here.Took:F0} ms at try {here.Shard.Tries}, entered in {(Time.GetTicksUsec() - _left) / 1000.0:F0} ms"));
                if (Player?.Air?.Flight != null)
                {
                    Player.Air.ReadyBelow = true;
                    _phase = Phase.Comes;
                }
                else Land();
                break;
            case Phase.Comes:
                Dive dive = Player!.Air!.Flight!;
                if (!dive.Done) return;
                Dives.Add(Describe(dive));
                Land();
                break;
        }
    }

    public static string Describe(Dive dive) => FormattableString.Invariant($"{dive.Down:F1}/{dive.Distance:F0} m in {dive.Time:F3} s, side {dive.Near}, {dive.Speed:F2} m/s, {dive.Blows} blows, weight {dive.Weight:F3}, line {dive.String:F3}, {dive.StepsHeld} steps held");

    private void Enter(int pick)
    {
        (_phase, _pick, _left) = (Phase.Goes, pick, Time.GetTicksUsec());
        Made made = _made[pick]!;
        View.Enter(made.Staged, () => Settle(made.Shard));
    }

    private void Land()
    {
        Shard shard = _made[_pick]!.Shard;
        Array.Clear(_made);
        Which++;
        Arrive(shard);
        (_phase, _here, _from) = (Phase.Stays, 0, shard.Seed);
        _maker.Start();
    }
}
