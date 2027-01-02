using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
///
/// The same thread goes down the strand once somebody has left a land. Nobody waits for that longer than it takes to get to the land they may come to next, if that hangs there. All others go on while the
/// thread has nothing better to do, in the air or after the next landing.
/// </summary>
public sealed partial class Crossing : Node
{
    private enum Phase { Stays, Falls, Goes, Comes }
    private const int Rehearsal = 3;
    /// <summary>So far from the end of a fall whatever can wait has to, in metres. Otherwise the fall would take longer for it. And so long at most when a book is opened in the middle of one, in seconds.</summary>
    private const float Late = Dive.Catch + 360f + 160f, Opens = 2.5f;
    /// <summary>Whoever opens the book and does nothing can play on so many seconds after they have started the program.</summary>
    private const double Soon = 9.2;
    private Voyage _voyage;
    private ulong _seed;
    private Form _form;
    private int _side = -1;
    private Shard? _current;
    private readonly TravelBook? _book;
    private Destinations _offers;
    private readonly bool _trial;
    /// <summary>How far they have got, and how far they had when the three lands below were made ready. Nobody knows how a fight with a great one ends before it does.</summary>
    private Progress _went, _for;
    /// <summary>In which light it lies where they are, and where they are about to be.</summary>
    private Depth _depth, _entering;
    private Journey? _opening;
    /// <summary>What has become of the land underfoot, if the book was closed for a while.</summary>
    private Homecoming? _home;
    /// <summary>From when to when that was worked out, in seconds since somebody has started the program.</summary>
    private (double From, double To) _came;
    private readonly Vector3 _sun;
    private readonly Helper _maker;
    private sealed record Made(Shard Shard, Staged Staged, double Took, Place? Saved, Find Find);
    private readonly Made?[] _made = new Made?[3];
    private Phase _phase;
    private double _here;
    private int _pictures, _pick;
    private ulong _left, _from;
    private volatile bool _stages, _quitting;
    /// <summary>What the maker goes by: the strand as it was when it began, and the lands that had been left by then. After a turn, as they are then.</summary>
    private Strand _strand = new();
    private Visit[] _past = [];
    /// <summary>And what hour it is then.</summary>
    private double _hour;
    private Task _kept = Task.CompletedTask;
    /// <summary>What the maker is at: the next lands, when somebody has come to one. What the one on the left needs that hangs on the strand, now that they have left. Or whatever else there has to go on.</summary>
    private enum Work { Lands, Next, Rest }
    private Work _work;
    /// <summary>Whoever is at the strand is to come to an end.</summary>
    private volatile bool _hurry;
    /// <summary>The first land on the strand that may go on now. Somebody is on one above it, or about to be.</summary>
    private int _after;
    /// <summary>The lands that it got through with, and those that cannot be opened any more. They stay as they are, and nobody comes to them.</summary>
    private Visit[] _renewed = [];
    private readonly HashSet<ulong> _gone = [];
    /// <summary>What was still falling from one land to another when it had to stop.</summary>
    private Tide.Burst[] _wave = [];
    /// <summary>Whether the three lands below are there to be seen, and whether nothing is left to do on the strand for now.</summary>
    private bool _offered, _rests;
    /// <summary>The strand as it was before somebody here laid hands on it. What they change counts from when they leave.</summary>
    private int _untouched;

    public List<string> Told { get; } = [];
    public List<string> Dives { get; } = [];
    public List<string> Turns { get; } = [];
    /// <summary>What the lands on the strand look like from here.</summary>
    public Vistas Vistas { get; } = new();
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
    /// <summary>On the stage: a strand that a bot has made, for a new book to begin with.</summary>
    private readonly string? _given;
    /// <summary>On which of its lands to begin, or -1 for the usual first one.</summary>
    private readonly int _on;
    private Place? _begin;

    public static readonly string[] Doings = ["nothing else goes on", "the next lands are being made", "one land gives way to another", "in the air", "the strand goes on", "the strand goes on, in the air"];
    public int Doing => _phase == Phase.Goes ? 2 : (_maker.Busy && !_maker.Ready, _work, Player?.Air?.Flight != null) switch
    {
        (true, Work.Lands, _) => 1, (true, _, false) => 4, (true, _, true) => 5, (_, _, true) => 3, _ => 0
    };
    public bool Hands => _phase == Phase.Goes || _stages;

    public Crossing(ulong seed, Vector3 sun, string? book, bool pulse, bool trial, string? given = null, int on = -1, TimeSpan ahead = default, int broken = 0)
    {
        _went = _for = new Progress(broken, broken > 0 ? Progress.Lower : 0);
        _depth = _went.Depth;
        (_trial, _given, _on) = (trial, given, on);
        if (given != null && book == null) throw new ArgumentException("--strand needs a book of its own: add --record=N.");
        (_seed, _voyage, _sun) = (seed, new Voyage(seed), sun);
        if (book != null) _book = new TravelBook(book, pulse, ahead);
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
        Vistas.Dispose();
    }

    private void Make()
    {
        bool alone = Which >= 0, three = alone && Player != null;
        int departure = Which;
        if (_work != Work.Lands)
        {
            Thread.CurrentThread.Priority = _work == Work.Next ? ThreadPriority.BelowNormal : ThreadPriority.Lowest;
            _kept.Wait();
            if (_work == Work.Rest) Turn(-1);
            else
            {
                Next();
                if (!_quitting) One(0, departure, alone, three);
            }
            return;
        }
        Thread.CurrentThread.Priority = alone ? ThreadPriority.Lowest : ThreadPriority.AboveNormal;
        if (!alone && _book?.Open() is { } j)
        {
            _opening = j = Come(j);
            if (_quitting) return;
            _seed = j.Seed;
            _voyage = new Voyage(_seed);
            (_went, _for, _depth, _hour) = (j.Went, j.Went, j.Depth, _book.Hour);
            if (j.Air != null)
            {
                three = true;
                departure = j.Departures;
                _past = _book.Past;
                _strand = j.Strand?.Copy() ?? new();
                _offers = Destinations.Choose(_voyage, There(_past), j.From, departure, _for, _strand.Way);
                Next();
            }
        }
        if (!alone && _opening == null && _given != null)
        {
            var (strand, lands) = Core.Bots.Wayfarer.Read(_given);
            (_strand, _past) = (strand, Array.ConvertAll(lands, l => _book!.Renew(l.Visit, l.Place, 0)));
            if (_on >= 0) _begin = lands[_on].Place;
        }
        // Whatever hangs on the strand will have gone on before one gets there, and is opened then.
        bool later = alone && three && _offers.Earlier(0) is { } first && _strand.Find(first.Seed) >= 0;
        for (int k = later ? 1 : 0; k < (three ? 3 : 1) && !_quitting; k++) One(k, departure, alone, three);
    }

    /// <summary>
    /// Whoever was away for a while finds the land underfoot as it has become. That goes on alongside everything else that has to be made ready, and takes less time than some of that. If it ever fails on
    /// a land, they find that one as they left it: nobody loses a whole journey because something did not grow.
    /// </summary>
    private Journey Come(Journey j)
    {
        double from = Harness.Report.SinceLaunch() / 1000.0;
        try
        {
            _home = Homecoming.Of(j, _book!.Closed, _sun.In(), () => _quitting);
            _came = (from, Harness.Report.SinceLaunch() / 1000.0);
            return _home?.Journey ?? j;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            GD.PushError($"nothing has gone on: {e}");
            return _book!.Open()!;
        }
    }

    private void One(int k, int departure, bool alone, bool three)
    {
        ulong began = Time.GetTicksUsec();
        Place? saved = three && _offers.Earlier(k) is { } visit ? Opened(visit.Seed, visit) : three ? null : _opening?.Here ?? _begin;
        // There is a new one in its place then, as if they had never been there.
        if (three && saved == null) _offers = k == 0 ? _offers with { Left = null } : k == 1 ? _offers with { Middle = null } : _offers with { Right = null };
        bool sounding = three ? k == 1 && _offers.Sounding : !alone && _trial;
        var (seed, form) = three ? _voyage.Below(departure, k, _offers.Turns ? default : _for) : _voyage.One(departure + 1, _for.Depth);
        Shard shard = saved?.Shard ?? (sounding ? Sounding.Make(_voyage.Great(_for.Depth), _for.Depth)
            : LandMaker.Make(seed, form, again: Rubbish.Quiet));
        if (_quitting) return;
        Rubbish.Quiet();
        bool turns = three && _offers.Turns;
        if (turns && saved == null) saved = Place.Of(shard);
        bool returns = saved != null && (three || _begin != null);
        if (returns) _strand.Feed(shard.Land, shard.Seed);
        // Whoever falls to it now gets there after the fall, even if it is made before that.
        double hours = returns && three ? _hour + (_work == Work.Next || _opening != null ? 0 : Away.Fall) - (_offers.Earlier(k)?.Hour ?? 0) : 0;
        // Whoever comes back to the lands above finds that somebody has had time there, however short it seemed to them.
        if (turns && Tide.Wake(saved!, Math.Max(hours, Away.Ages), () => _quitting) is { } woken) saved = woken;
        else if (!turns && hours > Away.Brief && Tide.Age(saved!, hours, () => _quitting) is { } aged) saved = aged;
        if (_quitting) return;
        _stages = true;
        // Only an actual return lets the old site run on. Resuming must not advance it at all.
        Staged staged = new(shard.Land, _sun, _opening?.Here != null ? 0 : Staged.Falls, alone);
        if (returns && k == 0 && !turns) shard.FaceLastSite(staged.Seen);
        if (returns) shard.FindFoot(staged.Seen);
        if (turns) shard.FaceMost(staged.Seen, saved!.Hearths());
        _stages = false;
        var find = saved == null ? Find.On(shard, departure + 1) : default;
        _made[k] = new Made(shard, staged, (Time.GetTicksUsec() - began) / 1000.0, saved, find);
    }

    private double Hours(Mooring m) => !_gone.Contains(m.Seed) && Array.Find(_past, p => p.Seed == m.Seed) is { } visit ? _hour - visit.Hour : 0;

    /// <summary>If the land on the left hangs on the strand, it goes on before somebody sees it, and so does everything above that they have changed something for.</summary>
    private void Next()
    {
        if (_offers.Left is not { } left || _strand.Find(left.Seed) is not (>= 0 and var which)) return;
        Turn(which);
        _offers = _offers with { Left = Array.Find(_past, p => p.Seed == left.Seed) };
    }

    /// <summary>
    /// Goes down the strand for as long as there is time, on the maker's thread. Everything that it does not get to stays as it was and has to go on later. Nothing is lost by that: what is on its way from
    /// one land to the next comes down then, and while that is something of somebody's own the thread does not stop.
    /// </summary>
    /// <param name="next">No farther than to this land, or -1.</param>
    private void Turn(int next)
    {
        _renewed = [];
        if (_book == null) return;
        int from = next < 0 ? Tide.First(_strand, Hours, _after) : _strand.FirstDue is >= 0 and var due && due < next ? due : next, many = 0;
        if (from < 0) return;
        ulong began = Time.GetTicksUsec(), until = _opening == null || Exact ? ulong.MaxValue : began + (ulong)(Opens * 1e6);
        bool enough = false;
        Visit[] past = [.. _past];
        List<Visit> renewed = [];
        int Of(ulong seed) => Array.FindIndex(past, p => p.Seed == seed);
        Tide.Run(_strand, from, Hours, m => Opened(m.Seed, Of(m.Seed) is >= 0 and var i ? past[i] : null),
            (m, place) =>
            {
                Visit visit = past[Of(m.Seed)] = _book.Renew(past[Of(m.Seed)], place, _hour);
                renewed.Add(visit);
                Vistas.Put(visit, place);
                many++;
            },
            () => _quitting || _hurry || enough || Time.GetTicksUsec() > until,
            (strand, wave) =>
            {
                (_strand, _past, _renewed, _wave) = (strand, [.. past], [.. renewed], wave);
                enough = next >= 0 && !strand.All[next].Due;
            }, _wave);
        Turns.Add(FormattableString.Invariant($"{_work} from {from}: {_renewed.Length} of {many} in {(Time.GetTicksUsec() - began) / 1000.0:F0} ms"));
    }

    /// <summary>One that cannot be read any more stays out of it. Nobody else's journey ends because of that.</summary>
    private Place? Opened(ulong seed, Visit? visit)
    {
        try
        {
            if (visit != null) return _book!.Earlier(visit);
        }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushError($"a land is not to be had: {e.Message}");
        }
        _gone.Add(seed);
        return null;
    }

    /// <summary>What the maker found on its way down counts from now on.</summary>
    private void Turned()
    {
        Strand strand = Player!.Fray.Strand;
        bool touched = strand.Changes != _untouched;
        if (_renewed.Length + _gone.Count > 0)
        {
            _book?.Renewed(_renewed);
            strand.Renew(_strand, [.. _renewed.Select(v => v.Seed), .. _gone]);
        }
        _renewed = [];
        if (!touched) _untouched = strand.Changes;
    }

    /// <summary>The maker begins with something, with everything that is known now.</summary>
    private void Begin(Work work)
    {
        (_work, _hurry, _rests) = (work, false, false);
        (_past, _hour) = (_book?.Past ?? [], _book?.Hour ?? 0);
        _strand = Player?.Fray.Strand.Copy() ?? new();
        _kept = _book?.Kept ?? Task.CompletedTask;
        if (work == Work.Lands) _offers = Destinations.Choose(_voyage, There(_past), _from, Which, _for = Expects, _strand.Way);
        if (work == Work.Next) _offers = _offers with { Left = Leads };
        _maker.Start();
    }

    /// <summary>Where one comes to on the left from here, if they have been there before.</summary>
    private Visit? Leads => Destinations.Choose(_voyage, There(_book?.Past ?? []), _from, Which, _went, Player?.Fray.Strand.Way ?? 0).Left;

    /// <summary>How far they will have got if they leave as things are now.</summary>
    private Progress Expects => _phase == Phase.Stays && _current is { Sounding: true } here && (int)here.Depth == _went.Broken && Player?.Fray.Great?.Done == true ? _went.Break(Which) : _went;

    private Visit[] There(Visit[] past) => _gone.Count == 0 ? past : Array.FindAll(past, p => !_gone.Contains(p.Seed));

    /// <summary>Takes back what the maker has done, if it is ready. Otherwise only the stage waits for it.</summary>
    private bool Finished()
    {
        if (!_maker.Busy) return true;
        if (!_maker.Ready && !Exact) return false;
        _maker.Finish();
        if (_work != Work.Lands) Turned();
        return true;
    }

    /// <summary>Whenever the maker has nothing better to do, whatever still has to go on does, from the top of the strand down. What comes down on somebody does not change under their hands, so if they are on
    /// one of these lands, or about to be, only those below it do.</summary>
    private void Rest()
    {
        bool stays = _phase == Phase.Stays;
        // On the stage everything has to go on at the same moment every time.
        if (_book == null || _rests || stays && Exact || !Finished()) return;
        Strand strand = Player!.Fray.Strand;
        if (stays && strand.Changes != _untouched) return;
        int Below(ulong? seed) => seed is { } s ? strand.Find(s) + 1 : 0;
        _after = Math.Max(Below(stays ? _from : _offers.Left?.Seed), Below(_offers.Middle?.Seed));
        (_past, _hour) = (_book.Past, _book.Hour);
        if (Tide.First(strand, Hours, _after) >= 0) Begin(Work.Rest);
        else _rests = true;
    }

    public override void _Process(double delta)
    {
        bool underway = Which >= 0 && Player?.Waiting != true;
        Advance(delta);
        Save(underway ? delta : 0, false);
        // One who comes back after a while finds the others painted long before they look.
        if (_phase == Phase.Stays && Which >= 0 && Player != null && _book is { Kept.IsCompleted: true } && !_quitting)
            Vistas.Want(Player.Fray.Strand, _book.Past, Player.Fray.Here, _book.Earlier);
    }

    private void Save(double delta, bool final)
    {
        // Whoever closes the book again before they have seen what has changed since has not been there.
        if (_book == null || Which < 0 || Player == null || Player.Waiting || View.Lapse != null) return;
        Dive? flight = Player.Air?.Flight;
        Passage phase = flight == null ? Passage.Here : _phase switch
        {
            Phase.Comes => Passage.Approaching, Phase.Goes => Passage.Changing, _ => Passage.Free
        };
        _book.Record(_seed, Which, _from, _form, flight?.Near ?? _side, phase, Player, View, _current, delta, final, _went, _depth);
    }

    public void Report(Godot.Collections.Dictionary facts)
    {
        facts["departure"] = Which;
        facts["depth"] = _depth.ToString();
        facts["broken"] = _went.Broken;
        facts["peopled"] = _went.Peopled;
        facts["side"] = Player?.Air?.Flight?.Near ?? _side;
        if (_book == null) return;
        facts["visits"] = _book.Visits;
        facts["swept"] = _book.Swept;
        facts["turns"] = string.Join(" / ", Turns);
        facts["writes"] = _book.Writes;
        facts["closed"] = _book.Closed;
        facts["hour"] = _book.Hour;
        if (_home != null) facts["came"] = FormattableString.Invariant($"{_came.From:F2} to {_came.To:F2} s");
        if (_home?.Greeting != null) facts["returned"] = Player!.Returned;
        if (_home?.Lapse != null) facts["lapsed"] = View.Lapse != null ? $"{_home.Lapse.Done} of {Lapse.All}" : View.Lapsed == _home.Ends ? "as expected" : "somewhere else";
        if (_home != null) facts["changed"] = string.Join(" ", _home.Sights.Select(s => FormattableString.Invariant($"{s.House}:{s.Worth:F2}"))) + (_home.Greeting is { } g ? $", shows {g.Sight.House}" : ", shows nothing");
        facts["began"] = _book.Began;
        facts["elapsed"] = _book.Seconds;
    }

    private void Advance(double delta)
    {
        _here += delta;
        switch (_phase)
        {
            case Phase.Stays:
                if (Which >= 0 && Player is { Away: false })
                {
                    // What was made ready while nobody knew how it would end here is not what comes next.
                    if (Expects != _for && Finished()) Begin(Work.Lands);
                    Rest();
                    return;
                }
                if (Which < 0 ? _pictures++ < Rehearsal : Player == null && (Stays <= 0f || _here < Stays)) return;
                if (Which >= 0 && Player != null)
                {
                    View.Sleeps = true;
                    if (!View.Asleep) return;
                    int side = Route.Length == 0 ? -1 : Route[Which % Route.Length] - '0';
                    Player.Fray.Depart();
                    _went = Expects;
                    _book?.Leave(_current!, Player, Which, _depth);
                    Player.Fray.Strand.Left(_from);
                    Player.Leave(Voyage.Air(_from), Drop > 0 ? Drop : _voyage.Distance(Which), side);
                    (_phase, _offered) = (Phase.Falls, false);
                    return;
                }
                if (!_maker.Ready && !Exact) return;
                _maker.Finish();
                if (_opening != null) Player!.Fray.Take(_opening.Strand?.Copy() ?? new());
                else if (_strand.All.Count > 0)
                {
                    _book!.Given(_past);
                    Player!.Fray.Take(_strand.Copy());
                }
                if (_opening is { Air: not null } open)
                {
                    (Which, _from, _form) = (open.Departures, open.From, open.Form);
                    View.Sleeps = true;
                    // The rehearsal land shares the cast. Let its last Act finish
                    // before replacing those vessels with the ones in the file.
                    View.Settle();
                    Palette.At(_depth).Apply();
                    Player!.Resume(open);
                    _book!.Check(open, Player, View);
                    Player.Welcome(_book.Closed);
                    _untouched = Player.Fray.Strand.Changes;
                    Turned();
                    Offer(Player.Air!);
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
                if (!_offered)
                {
                    bool next = _maker.Busy && _work == Work.Next;
                    if (!Exact && (_maker.Busy && _work == Work.Rest || air.Flight!.Left < Late)) _hurry = true;
                    if (!Finished()) return;
                    if (_for != _went)
                    {
                        Begin(Work.Lands);
                        return;
                    }
                    // One that hangs on the strand goes on first. So does one that the thread leads to only now.
                    if (!next && _book != null && (_made[0] == null || Leads is var left && (left?.Id != _offers.Left?.Id || left != null && Player.Fray.Strand.Find(left.Seed) >= 0)))
                    {
                        Begin(Work.Next);
                        return;
                    }
                    Offer(air);
                }
                else if (!air.Flight!.Caught) Rest();
                if (air.Flight!.Caught) Enter(air.Flight.Near);
                break;
            case Phase.Goes:
                ChangeLight();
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
                ChangeLight();
                Dive dive = Player!.Air!.Flight!;
                if (!dive.Done) return;
                Dives.Add(Describe(dive));
                Land();
                break;
        }
    }

    public static string Describe(Dive dive) => FormattableString.Invariant($"{dive.Down:F1}/{dive.Distance:F0} m in {dive.Time:F3} s, side {dive.Near}, {dive.Speed:F2} m/s, {dive.Blows} blows, weight {dive.Weight:F3}, line {dive.String:F3}, {dive.StepsHeld} steps held");

    private void Offer(Descent air)
    {
        for (int i = 0; i < 3; i++)
            air.Offer(i, _made[i]!.Shard, Palette.At(_offers.Depth(i, _for)));
        (_offered, _rests) = (true, false);
    }

    private void ChangeLight()
    {
        if (_depth != _entering && Player?.Air?.Flight is { } dive)
            Palette.At(_depth).Towards(Palette.At(_entering), Math.Min(1, dive.Guided * 1.4f));
    }

    private void Enter(int pick)
    {
        _entering = Player?.Air?.Flight != null ? _offers.Depth(pick, _for) : _depth;
        (_phase, _pick, _left) = (Phase.Goes, pick, Time.GetTicksUsec());
        // The maker has to be there for the next lands on landing.
        if (!Exact) _hurry = true;
        Made made = _made[pick]!;
        View.Enter(made.Staged, () =>
        {
            if (Player?.Air?.Flight == null) Palette.At(_entering).Apply();
            Palette.At(_entering).Tint(made.Shard.Seed);
            Settle(made.Shard, made.Saved, _opening?.Here != null);
            if ((_went.Peopled || _offers.Turns) && _opening?.Here == null) Player?.Fray.Silts.Wake();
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
            if (open.Feet is { } feet) View.RestoreTime(feet);
            Player!.Resume(open);
            if (_home != null)
            {
                // On the stage it takes as long every time.
                if (!Exact) _home.Greeting?.Within((float)(Soon - Harness.Report.SinceLaunch() / 1000.0));
                Player.Return(_home);
            }
            else _book!.Check(open, Player, View);
            Player.Welcome(_book!.Closed);
            if (_went.Peopled) Player.Fray.Silts.Wake();
            View.Sleeps = Player.Away || Player.Fray.Origin.Aloft;
            View.Held = Player.Fray.Within;
            _opening = null;
        }
        else
        {
            if (Which >= 0) _side = _pick;
            if (Player != null && _offers.Turns) _went = _went with { Peopled = true };
            Which++;
            Arrive(shard);
            _book?.Arrived();
        }
        (_phase, _here, _from, _form) = (Phase.Stays, 0, shard.Seed, shard.Form);
        _depth = _entering;
        if (_maker.Busy)
        {
            _maker.Finish();
            Turned();
        }
        _untouched = Player?.Fray.Strand.Changes ?? 0;
        Begin(Work.Lands);
    }
}
