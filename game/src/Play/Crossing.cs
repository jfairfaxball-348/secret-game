using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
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
    private Voyage _voyage;
    private ulong _seed;
    private Form _form;
    private int _side = -1;
    private Shard? _current;
    private readonly TravelBook? _book;
    private Visit? _offer;
    private Journey? _opening;
    private readonly Vector3 _sun;
    private readonly Helper _maker;
    private sealed record Made(Shard Shard, Staged Staged, double Took, Place? Saved, Find Find);
    private readonly Made?[] _made = new Made?[3];
    private Phase _phase;
    private double _here;
    private int _pictures, _pick;
    private ulong _left, _from;
    private volatile bool _stages, _quitting;

    public List<string> Told { get; } = [];
    public List<string> Dives { get; } = [];
    public int Which { get; private set; } = -1;
    public int Writes => _book?.Writes ?? 0;
    public double Elapsed => Which >= 0 && Player?.Waiting != true ? _book?.Seconds ?? 0 : 0;
    public LandView View { get; set; } = null!;
    public Action<Shard, Place?, bool> Settle { get; set; } = null!;
    public Action<Shard> Arrive { get; set; } = null!;
    public Player? Player { get; set; }
    public float Stays { get; set; }
    public bool Exact { get; set; }
    public float Drop { get; set; }
    public string Route { get; set; } = "";

    public static readonly string[] Doings = ["nothing else goes on", "the next lands are being made", "one land gives way to another", "in the air"];
    public int Doing => _phase == Phase.Goes ? 2 : _maker.Busy && !_maker.Ready ? 1 : Player?.Air?.Flight != null ? 3 : 0;
    public bool Hands => _phase == Phase.Goes || _stages;

    public Crossing(ulong seed, Vector3 sun, string? book, bool pulse)
    {
        (_seed, _voyage, _sun) = (seed, new Voyage(seed), sun);
        if (book != null) _book = new TravelBook(book, pulse);
        _maker = new Helper("next land", Make);
        _maker.Start();
    }

    public override void _ExitTree() => Stop();

    public void Stop()
    {
        if (_quitting) return;
        _quitting = true;
        Save(0, true);
        _book?.Finish();
        _maker.Dispose();
    }

    private void Make()
    {
        bool alone = Which >= 0, three = alone && Player != null;
        int departure = Which;
        Thread.CurrentThread.Priority = alone ? ThreadPriority.Lowest : ThreadPriority.AboveNormal;
        if (!alone && _book?.Open() is { } j)
        {
            _opening = j;
            _seed = j.Seed;
            _voyage = new Voyage(_seed);
            if (j.Air != null)
            {
                three = true;
                departure = j.Departures;
                _offer = _book.Offer(j.From, departure);
            }
        }
        for (int k = 0; k < (three ? 3 : 1) && !_quitting; k++)
        {
            ulong began = Time.GetTicksUsec();
            Place? saved = three && k == 0 && _offer != null ? _book!.Earlier(_offer) : _opening?.Here;
            var (seed, form) = three ? _voyage.Below(departure, k) : _voyage[departure + 1];
            Shard shard = saved?.Shard ?? LandMaker.Make(seed, form, again: Rubbish.Quiet);
            if (_quitting) return;
            Rubbish.Quiet();
            _stages = true;
            // Only an actual return lets the old site run on. Resuming must not advance it at all.
            Staged staged = new(shard.Land, _sun, _opening?.Here != null ? 0 : Staged.Falls, alone);
            if (three && saved != null) shard.FaceLastSite(staged.Seen);
            _stages = false;
            var find = saved == null ? Find.On(shard, departure + 1) : default;
            _made[k] = new Made(shard, staged, (Time.GetTicksUsec() - began) / 1000.0, saved, find);
        }
    }

    public override void _Process(double delta)
    {
        bool underway = Which >= 0 && Player?.Waiting != true;
        Advance(delta);
        Save(underway ? delta : 0, false);
    }

    private void Save(double delta, bool final)
    {
        if (_book == null || Which < 0 || Player == null || Player.Waiting) return;
        Dive? flight = Player.Air?.Flight;
        Passage phase = flight == null ? Passage.Here : _phase switch
        {
            Phase.Comes => Passage.Approaching, Phase.Goes => Passage.Changing, _ => Passage.Free
        };
        _book.Record(_seed, Which, _from, _form, flight?.Near ?? _side, phase, Player, View, _current, delta, final);
    }

    public void Report(Godot.Collections.Dictionary facts)
    {
        facts["departure"] = Which;
        facts["side"] = Player?.Air?.Flight?.Near ?? _side;
        if (_book == null) return;
        facts["visits"] = _book.Visits;
        facts["writes"] = _book.Writes;
        facts["began"] = _book.Began;
        facts["elapsed"] = _book.Seconds;
    }

    private void Advance(double delta)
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
                    Player.Fray.Depart();
                    _book?.Leave(_current!, Player, Which);
                    Player.Leave(Voyage.Air(_from), Drop > 0 ? Drop : _voyage.Distance(Which), side);
                    _phase = Phase.Falls;
                    return;
                }
                if (!_maker.Ready && !Exact) return;
                _maker.Finish();
                if (_opening is { Air: not null } open)
                {
                    (Which, _from, _form) = (open.Departures, open.From, open.Form);
                    View.Sleeps = true;
                    // The rehearsal land shares the cast. Let its last Act finish
                    // before replacing those vessels with the ones in the file.
                    View.Settle();
                    Player!.Resume(open);
                    _book!.Check(open, Player, View);
                    for (int i = 0; i < 3; i++) Player.Air!.Offer(i, _made[i]!.Shard);
                    Player.Air!.Redraw(Player.Eye.ShakeShare);
                    _opening = null;
                    _phase = Phase.Falls;
                    if (Player.Air.Flight!.Caught)
                    {
                        Player.Waiting = true;
                        Enter(open.Side);
                    }
                }
                else Enter(0);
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
                    if (Player.Waiting)
                    {
                        Player.Waiting = false;
                        Player.Air.Redraw(Player.Eye.ShakeShare);
                        View.Visible = Player.Air.ShowsLand;
                    }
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
        View.Enter(made.Staged, () =>
        {
            Settle(made.Shard, made.Saved, _opening?.Here != null);
            if (Player != null && made.Saved == null) Player.Fray.Who.Find = made.Find;
        });
    }

    private void Land()
    {
        Shard shard = _made[_pick]!.Shard;
        Array.Clear(_made);
        _current = shard;
        if (_opening is { Here: not null } open)
        {
            (Which, _side) = (open.Departures, open.Side);
            View.RestoreTime(open.Feet!);
            Player!.Resume(open);
            _book!.Check(open, Player, View);
            View.Sleeps = Player.Away || Player.Fray.Origin.Aloft;
            View.Held = Player.Fray.Who.Slope.Inside;
            _opening = null;
        }
        else
        {
            if (Which >= 0) _side = _pick;
            Which++;
            Arrive(shard);
            _book?.Arrived();
        }
        (_phase, _here, _from, _form) = (Phase.Stays, 0, shard.Seed, shard.Form);
        _offer = _book?.Offer(_from, Which);
        _maker.Start();
    }
}
