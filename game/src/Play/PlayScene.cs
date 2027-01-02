using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Game.Harness;
using SecretGame.Game.World;
using Environment = Godot.Environment;

namespace SecretGame.Game.Play;

/// <summary>
/// One land after another, and somebody on them. Without options it is simply played. For pictures there can be one land only, seen from anywhere, with or without anybody.
/// </summary>
public sealed partial class PlayScene : Node3D
{
    private readonly RunOptions _options;
    private readonly float[]? _view, _side;
    private readonly float[][] _near;
    private Camera3D _camera = null!;
    private Pausing? _pausing;
    private Breath? _breath;
    private string _quality = "";
    private double _time;
    private int _place;
    private bool _placed, _told;
    /// <summary>The height from which the script pours. It stays the same while the ground below is cut away.</summary>
    private float? _pourFrom;
    /// <summary>The first land, which is made while the engine loads what it needs.</summary>
    private readonly Task<(Shard? Shard, Staged Staged)> _first;
    /// <summary>The land they are on, if it was made from a number.</summary>
    private Shard? _shard;
    private Fighter? _bot;
    private Stranger? _stranger;
    /// <summary>On which lands a bot has been that goes the whole way, and how it went there.</summary>
    private readonly System.Collections.Generic.List<string> _diary = [];
    private (string Land, Traveller Goes)? _goes;

    /// <summary>Goes from land to land, if there is more than one.</summary>
    public Crossing? Crossing { get; private set; }
    public LandView View { get; private set; } = null!;
    public Heavens Heavens { get; private set; } = null!;
    public Controls Controls { get; private set; } = null!;
    /// <summary>Nobody, if only the land is to be seen.</summary>
    public Player? Player { get; private set; }
    public DirectionalLight3D Sun => Heavens.Sun;
    public Environment Environment => Heavens.Environment;
    public bool Silence() => _breath?.Silence() ?? false;

    /// <summary>
    /// The land: --land=voyage for one after another, as in play, --stay=seconds for how long on each if a bot plays or nobody does. Or only one: "made" for whatever a seed makes, a <see cref="Form"/>
    /// for one of that, or toys|hill|hollow|dam|ragged. --cells=256, --seed=1, --do="pour:x,y,radius,rate@from-to; ..." (see <see cref="LandScript"/>),
    /// --set="Name=value;..." for any <see cref="FlowSettings"/>, --load=file to start from a saved land instead.
    ///
    /// Who is on it: --at=x,z,above,turn for where they begin, how many metres above the ground, and looking which way in degrees, --weight=0.5,
    /// --act="move:0,1@0.5-3; jump@1.2-1.6" with --by=keys|pad to have it played (see <see cref="Fingers"/>), --bot=careless|average|skilled to have it fight by itself
    /// (see <see cref="Fighter"/>), --pad=name for a controller that is called that,
    /// --hints to have the hints in pictures too. --foes="ewer:x,z,full,awake,turn; ..." for others, all but the first two numbers as usual if left out, and --foes=none for nobody else.
    /// Without it there are those who belong there (see <see cref="Haunts"/>), and nobody on the lands that are only for trying things out.
    /// --pots="x,z,radius,height,holds,full; ..." for vessels besides those that stand there.
    ///
    /// From where it is seen, if not as in play: --view=eye x,y,z,target x,y,z for a fixed place, --turn=speed for a circling one,
    /// --side=turn,distance,rise to stay on one side of whoever is played, --near=x,z,turn,distance,rise/... for somebody who stands at that place, seen from
    /// there; several places take turns of half a second, the first of them until half a second after --near-from=seconds. --film=number for --side to go by one of the others. --fov=how wide in
    /// degrees, --nobody. --quality=high|middle|low (see <see cref="Quality"/>), --unseen (see <see cref="Shaders"/>).
    /// --hide=LandView,RimFalls leaves out whatever the nodes of these classes draw, to find out what it costs or what it is.
    /// </summary>
    public PlayScene(RunOptions options)
    {
        _options = options;
        _first = Task.Run(First);
        if (Travels) Crossing = new Crossing(options.Seed, Heavens.Towards, options.Book, options.Has("pulse"),
            options.Has("sounding") && !options.Opening, options.Has("strand") ? options.Text("strand", "") : null, options.Whole("on", -1),
            TimeSpan.FromHours(Math.Clamp(options.Number("ahead", 0f), -1e6f, 1e6f)), options.Has("below") ? Math.Clamp(options.Whole("below", 1), 1, 2) : 0);
        _view = options.Numbers("view");
        _side = options.Numbers("side");
        _near = options.Text("near", "").Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
    }

    private string Named => _options.Text("land", "voyage");
    private bool Travels => Named == "voyage" && !_options.Has("load");
    private bool Toys => Named == "toys" && !_options.Has("load");

    /// <summary>Makes what is there first. This runs beside everything else that is done while loading.</summary>
    private (Shard?, Staged) First()
    {
        if (Travels) return (null, Staged.Nowhere(Heavens.Towards));
        if (Named == "court") return (null, new Staged(BankHand.Court(_options.Seed, 256), Heavens.Towards));
        if (Named == "pools") return (null, new Staged(BankHand.Pools(), Heavens.Towards, Staged.Falls));
        if (Named == "trough") return (null, new Staged(BankHand.Trough(1.1f, 256, 256), Heavens.Towards, Staged.Falls));
        if (Named is "sounding" or "moons")
        {
            Shard great = Sounding.Make(_options.Seed, Named == "moons" ? Depth.Quarter : Depth.Half);
            return (great, new Staged(great.Land, Heavens.Towards, Staged.Falls));
        }
        FlowSettings settings = new FlowSettings().Changed(_options.Text("set", ""));
        if (_options.Has("load")) return (null, new Staged(LandFile.Read(System.IO.File.ReadAllBytes(_options.Text("load", "")), settings), Heavens.Towards));
        return LandMaker.Named(Named, _options.Seed) is { } shard ? (shard, new Staged(Pots(shard.Land), Heavens.Towards, Staged.Falls))
            : (null, new Staged(TestLand.Named(Named, _options.Whole("cells", 256), _options.Seed, settings), Heavens.Towards));
    }

    /// <summary>Puts vessels there besides those that belong there, if the options say so.</summary>
    private Land Pots(Land land)
    {
        foreach (string one in _options.Text("pots", "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            float[] n = one.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            land.Sinkers.Add(n[0], n[1], n[2], n[3], n[4], n[5]);
        }
        return land;
    }

    public override void _Ready()
    {
        Shaders.Unseen = _options.Has("unseen") ? _options.Text("unseen", "") : null;
        var script = LandScript.Parse(_options.Text("do", _options.Has("load") ? "" : Named switch { "hill" => "pour:-3,1,3.5,10@0-22", "dam" => "pour:0,-28,3,30@0-30", _ => "" }));
        // Nobody plays when pictures are taken or time is measured.
        bool alone = _options.Has("out") || _options.Has("prices") || _options.Has("react"), timed = _options.Number("play", 0f) > 0f;
        AddChild(Controls = new Controls(!alone));
        if (_options.Has("pad")) Controls.Pretend(_options.Text("pad", ""));
        if (_options.Has("act")) AddChild(new Fingers(Controls, _options.Text("act", ""), _options.Text("by", "keys") == "pad" ? Device.Pad : Device.Keys));
        AddChild(Heavens = new Heavens(Palette.Half));
        Fray? fray = null;
        Loading.Done("the sky");
        // All that can do without the land comes before it, for it is still being made.
        bool empty = _options.Has("nobody") || (_view != null || _options.Has("turn")) && !_options.Has("at");
        Sketch? sketch = empty ? null : new Sketch();
        Loading.Done("the little scenes");
        (_shard, Staged staged) = _first.Result;
        Loading.Done("waiting for the land");
        AddChild(View = new LandView(staged, Heavens)
        {
            Exact = _options.Has("out") && !timed,
            BeforeWork = _ => fray?.HandOver(),
            BeforeStep = land =>
            {
                fray?.Act();
                if (script.PouringNow(land) is (var x, var y, var flow))
                {
                    int i = land.Grid.At(Mathf.RoundToInt(land.CellX(x)), Mathf.RoundToInt(land.CellY(y)));
                    View.Pour(new Vector3(x, _pourFrom ??= land.Grid.Ground[i] + 11f, y), new Vector3(0, -2.5f, 0), flow, new Vector2(x, y));
                }
                else _pourFrom = null;
                script.Act(land);
            },
        });
        Loading.Done("its look");
        var sinkers = new SinkerView(View, Heavens);
        View.AddChild(sinkers);
        // A single land from further down has its own light from the first picture on.
        Palette light = Palette.At(_shard?.Depth ?? Depth.Half);
        if (light != Palette.Half) light.Apply();
        light.Tint(_shard?.Seed);
        Loading.Done("what stands on it");
        AddChild(_camera = new Camera3D { Fov = _options.Number("fov", 42f), Far = 1200f });
        if (sketch != null)
        {
            var exchange = new Exchange(View.Land, View);
            exchange.Carry(_options.Number("weight", 0.5f));
            fray = new Fray(View.Land, View.Seen, new Somebody(View.Seen, exchange, seed: _options.Seed), null, _options.Seed);
            View.Filings.Lodes = fray.Lodes;
            Others(fray);
            var hints = new Hints(Controls, sketch) { Shows = !alone || timed || _options.Has("hints") || _options.Opening };
            AddChild(Player = new Player(View, Heavens, Controls, fray, _camera, hints, Travels));
            // A capture skips most pictures and stops to encode the rest. It has no audio clock.
            if (!View.Exact) AddChild(_breath = new Breath(Player, _options.Seed));
            AddChild(_pausing = new Pausing(Controls, sketch, _options.Text("act", "").StartsWith("random:")) { Changed = Follow, Hides = hints });
            Loading.Done("whoever is played");
            if (!alone)
            {
                Controls.Lost = _pausing.Open;
                Input.MouseMode = Input.MouseModeEnum.Hidden;
            }
            if (_near.Length > 0) Player.Filmed = at => (at + Vector3.Up * 1.5f + Away(_near[_place][2], _near[_place][3], _near[_place][4]), at + Vector3.Up * 1.5f, _options.Number("fov", 42f));
            else if (_side is [var turn, var far, var rise])
            {
                int film = _options.Whole("film", -1);
                Player.Filmed = at =>
                {
                    Vector3 middle = film >= 0 ? fray.Foes[film].Middle.Out() : at + Vector3.Up * 1.1f;
                    return (middle + Away(turn, far, rise), middle, _options.Number("fov", 42f));
                };
            }
            else if (_view != null || _options.Has("turn")) Player.Filmed = _ => Fixed();
            if (Travels)
            {
                // Close to what is there, so that all of it is in the first picture.
                Player.Begin(0f, 0f, 4f, 0f);
                Player.Wait();
            }
            else
            {
                if (_options.Has("banks") || Named is "pools" or "court" or "trough") fray.Silts.Wake();
                if (_shard != null) fray.Who.Find = Find.On(_shard, 0);
                Bot();
                Begin();
                Trial(fray.Who);
            }
        }
        if (Crossing != null)
        {
            (Crossing.View, Crossing.Player, Crossing.Exact) = (View, Player, View.Exact);
            if (Player != null) Player.Depths.Vistas = Crossing.Vistas;
            Crossing.Drop = _options.Number("drop", 0f);
            Crossing.Route = _options.Text("route", _options.Has("bot") ? _options.Text("bot", "").StartsWith("through") ? "1" : "102" : "");
            if (_options.Has("drop") && (!(Crossing.Drop >= Dive.Shortest) || Crossing.Drop > 6000f))
                throw new ArgumentException("Use --drop=1200 to 6000 metres.");
            if (Crossing.Route.Any(c => c is < '0' or > '2')) throw new ArgumentException("Use only 0, 1, 2 in --route.");
            if (Player == null) Crossing.Stays = _options.Number("stay", 0f);
            Crossing.Settle = (shard, saved, resume) =>
            {
                _shard = shard;
                sinkers.Take();
                if (fray == null) return;
                fray.Enter(shard.Land, shard.Seed);
                if (saved != null) saved.Restore(fray, resume);
                else Others(fray);
                if (_options.Has("banks") && !resume) fray.Silts.Wake();
                Player!.Enter();
                Bot();
            };
            Crossing.Arrive = shard =>
            {
                Player?.Arrive(shard.Start, shard.Facing);
                if (Player != null && Crossing.Which == 0)
                {
                    if (_options.Opening)
                    {
                        Player.Fray.Origin.Bank(shard.Land, shard.Start, shard.Facing, shard.Landmark.At, Player.Body.Weight);
                        Player.First(shard.Seed);
                    }
                    else if (_options.Has("at")) Begin();
                    Trial(Player.Fray.Who);
                }
            };
            AddChild(Crossing);
        }
        _camera.MakeCurrent();
        PlaceCamera();
        if (_options.Has("quality")) Controls.Preferences.Quality = _options.Text("quality", "high");
        Follow();
    }

    private void Trial(Somebody who)
    {
        if (_options.Has("practice") && _options.Has("out"))
            who.BeginTrial(System.IO.File.ReadAllBytes(_options.Text("practice", "")));
        if (_options.Has("find"))
            who.Find = new(Enum.Parse<Piece>(_options.Text("find", ""), true), new(who.Body.At.X, who.Body.At.Z + 1.9f));
        if (_options.Has("worn"))
        {
            var all = _options.Text("worn", "").Split(',');
            who.Practice.TryOn(all.Take(3).Select(n => Enum.Parse<Piece>(n, true)), all.Length == 4 ? int.Parse(all[3]) : 0);
        }
    }

    /// <summary>Puts whoever is played where the land or the options want them.</summary>
    private void Begin()
    {
        float[] at = _options.Numbers("at") ?? [];
        float Of(int index, float usual) => index < at.Length ? at[index] : usual;
        System.Numerics.Vector2 start = _shard?.Start ?? (Toys ? ToyLand.Start : default);
        Player!.Begin(Of(0, start.X), Of(1, start.Y), Of(2, 45f), at.Length > 3 ? Mathf.DegToRad(at[3]) : _shard?.Facing ?? 0f);
    }


    /// <summary>Somebody to play in the player's stead, if asked for: one who knows this land.</summary>
    private void Bot()
    {
        if (!_options.Has("bot")) return;
        string skill = _options.Text("bot", "average");
        if (Enum.TryParse<HabitAtWater>(skill, true, out var habit))
        {
            var hand = new BankHand(habit);
            Player!.Led = _ => hand.Decide();
            return;
        }
        if (skill is "light" or "heavy" or "hasty" or "pass")
        {
            var hand = new SoundingHand(skill is "heavy" or "pass", Hearing.Practised(), _options.Seed, skill == "hasty");
            var leave = Diver.Leave(_options.Number("stay", 1.8f));
            // The second of them wants somebody who fights, and not somebody who listens.
            var fighter = new Fighter(Skill.Skilled, Habit.None, _options.Seed);
            Player!.Led = fray => skill == "pass" && fray.Great is not { Done: false }
                ? leave(fray) : fray.Great is Orrery ? fighter.Decide(fray) : hand.Decide(fray);
            return;
        }
        if (skill == "new")
        {
            var stranger = _stranger ??= new Stranger(_options.Whole("taste", 0));
            Player!.Steer = stranger.Steer;
            Player.Led = _ => Player.Follow(stranger);
            return;
        }
        if (skill.StartsWith("through"))
        {
            // From the first air on: like a newcomer as long as nobody else is there, and then on and on.
            var novice = _stranger ??= new Stranger(_options.Whole("taste", 0));
            if (_shard == null) return;
            var goes = new Traveller(skill.EndsWith("careless") ? Skill.Careless : skill.EndsWith("average") ? Skill.Average : Skill.Skilled, _options.Seed + (ulong)(Crossing?.Which ?? 0) + 1, _shard.Land, _options.Number("stay", 75f));
            // Only what it came to is kept. Whoever holds on to them holds on to every land that they have looked at, 10 MB each.
            if (Diary() is { } last) _diary.Add(last);
            _goes = (FormattableString.Invariant($"{(Crossing?.Which ?? 0) + 1} {LandMaker.DepthOf(_shard.Form)} {_shard.Form}"), goes);
            Player!.Steer = novice.Steer;
            Player.Led = fray => fray.Origin.Alone ? Player.Follow(novice) : goes.Decide(fray);
            return;
        }
        if (skill == "diver")
        {
            Player!.Led = Diver.Leave(_options.Number("stay", 0.45f));
            return;
        }
        if (skill == "ties")
        {
            // Ties whatever it comes to, pushes it aside, now and then hangs it at the top, and goes on.
            ulong here = 0;
            Rigger hands = new();
            Func<Fray, Wish> leave = _ => default;
            Player!.Led = fray =>
            {
                if (fray.Here != here)
                {
                    here = fray.Here;
                    int n = fray.Strand.All.Count;
                    hands = new Rigger().Tie(here).Slide(here, n % 3 * 12f - 12f);
                    if (n % 3 == 2) hands.Move(here, 0);
                    leave = Diver.Leave(_options.Number("stay", 0.45f));
                }
                return hands.Done ? leave(fray) : hands.Decide(fray);
            };
            return;
        }
        if (skill == "sings")
        {
            var hand = new Cantor();
            Player!.Led = hand.Decide;
            return;
        }
        Habit only = Enum.TryParse<Habit>(skill, true, out var one) ? one : Habit.None;
        _bot = new Fighter(skill == "careless" ? Skill.Careless : skill == "skilled" || only != Habit.None ? Skill.Skilled : Skill.Average, only, _options.Seed + (ulong)((Crossing?.Which ?? -1) + 1)) { Scout = _shard != null ? new Scout(_shard.Land) : null };
        float stays = _options.Number("stay", 0f);
        int left = (int)(stays / Core.Figure.Body.StepSeconds);
        Fighter bot = _bot;
        Player!.Led = fray =>
        {
            if (stays > 0f && left-- <= 0) bot.Leaves = true;
            return bot.Decide(fray);
        };
    }

    /// <summary>Puts the others where they belong, or where the options say.</summary>
    private void Others(Fray fray)
    {
        string asked = _options.Text("foes", "");
        if (asked == "none") return;
        if (asked == "")
        {
            if (Toys) Haunts.Fill(fray);
            else if (_shard != null) foreach (Haunts.Haunt haunt in _shard.Haunts) Haunts.Fill(fray, haunt, _shard.Start);
            // Before there is any land, one of each, so that whatever draws them has done it once.
            else if (Travels) Haunts.Fill(fray, new Haunts.Haunt("nowhere", [(Kind.Ewer, -3f, 2f), (Kind.Toller, 0f, 4f), (Kind.Moult, -3f, -2f), (Kind.Sounder, 3f, 2f), (Kind.Swarf, 5f, -2f), (Kind.Gemel, -6f, 2f), (Kind.Ladle, 6f, 5f), (Kind.Quern, -6f, -4f), (Kind.Orrery, 0f, 9f)]), default);
        }
        foreach (string one in asked.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = one.Split(':');
            float[] n = parts[1].Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            fray.Add(Enum.Parse<Kind>(parts[0], true), n[0], n[1], n.Length > 2 && n[2] >= 0f ? n[2] : null, n.Length > 3 && n[3] > 0f, n.Length > 4 ? Mathf.DegToRad(n[4]) : 0f);
        }
    }

    /// <summary>What has come so far of the land that a bot is on which goes the whole way.</summary>
    private string? Diary() => _goes is var (land, goes) ? $"{land}: {goes}" : null;

    /// <summary>For the report: on which land a picture is taken, or which was the last if there is none underfoot.</summary>
    public string Where() => _shard == null ? Named : $"{LandMaker.DepthOf(_shard.Form)} {_shard.Form}{(Player is { } p && (p.Away || p.Fray.Origin.Aloft) ? ", falling" : "")}";

    /// <summary>For the report of a run: what has been done in it, and how it ended.</summary>
    public Godot.Collections.Dictionary Facts()
    {
        var facts = new Godot.Collections.Dictionary { ["done"] = string.Join(" ", Controls.Preferences.Known.Order()), ["paused"] = GetTree().Paused };
        if (_shard != null) facts["land"] = $"{_shard.Form} {_shard.Seed}";
        if (Diary() is { } now) facts["diary"] = new Godot.Collections.Array<string>(_diary.Append(now));
        if (Crossing != null) facts["lands"] = new Godot.Collections.Array<string>(Crossing.Told);
        if (Crossing != null) facts["dives"] = new Godot.Collections.Array<string>(Crossing.Dives);
        if (Player == null) return facts;
        if (_breath != null)
        {
            facts["audio_frames"] = _breath.Samples;
            facts["audio_skips"] = _breath.Skips;
        }
        var first = Player.Fray.Origin;
        var silts = Player.Fray.Silts;
        facts["silts"] = silts.Count;
        facts["quality"] = _quality;
        facts["banks"] = string.Join(" / ", silts.Banks.Select(b =>
            FormattableString.Invariant($"{b.Life} {b.Home.X:F2},{b.Home.Y:F2} {b.Count} {b.Built} {b.Repeats}x{b.Lesson}")));
        if (Player.Fray.Guardian is { } g)
            facts["sounding"] = FormattableString.Invariant($"{g.Phase} {g.Mood} {g.Cut} {g.Strokes} {g.Exchange.Content:F2}");
        if (Player.Fray.Great is Orrery o)
            facts["sounding"] = FormattableString.Invariant($"{(o.Done ? "done" : o.Engaged ? "engaged" : "alone")} {o.Mood} {o.Round} {o.Count(Bound.Its)}/{o.Count(Bound.Yours)}/{o.Moons.Length} {o.Exchange.Content:F2}");
        var who = Player.Fray.Who;
        var worn = who.Practice;
        var strand = Player.Fray.Strand;
        var tackle = Player.Fray.Tackle;
        facts["strand"] = string.Join(" ", strand.All.Select(m => FormattableString.Invariant($"{m.Seed}:{m.Slide:F2}")));
        facts["knots"] = $"{tackle.Tied} {tackle.Loosened} {tackle.Swapped}";
        facts["leads"] = strand.Way.ToString();
        facts["above"] = FormattableString.Invariant($"{View.Land.Falls.Count} {View.Land.Falls.Sum(f => f.Units) / 429497.0 / 10.0:F2}");
        facts["open"] = tackle.Open;
        facts["capacity"] = who.Exchange.Most;
        facts["inside"] = who.Slope.Inside;
        facts["earned"] = who.Slope.Earned;
        facts["spent"] = who.Slope.Spent;
        facts["available"] = who.Slope.Water;
        facts["way"] = who.Slope.Way;
        facts["awake"] = string.Join(" ", Enum.GetValues<Gift>().Where(who.Slope.Has));
        if (who.Slope.Hill is { } hill)
        {
            facts["river"] = hill.Rivers[who.Slope.Way].First.ToString();
            facts["hill"] = hill.Grid.Fingerprint().ToString("X16");
            facts["missing"] = who.Slope.Spent - hill.Grid.FluidUnits();
        }
        facts["practice"] = worn.Total;
        facts["marks"] = (long)worn.Look.Code;
        facts["worn"] = $"{worn.Hand} {worn.Back} {worn.Line}";
        facts["used"] = $"{worn.Done(worn.Hand):F2} {worn.Done(worn.Back):F2} {worn.Done(worn.Line):F2}";
        facts["find"] = $"{who.Find.Piece} {who.Find.At}";
        facts["choosing"] = who.Choice;
        facts["took"] = $"{who.Last} {who.Absorbed}";
        if (_stranger is { } novice)
        {
            facts["saw_rise"] = novice.SawRise;
            facts["signs"] = novice.Signs;
            facts["walks"] = novice.Walks;
            facts["leaps"] = novice.Leaps;
            facts["pours"] = novice.Pours;
            facts["draws"] = novice.Draws;
            facts["first_pour"] = novice.FirstPour;
            facts["first_draw"] = novice.FirstDraw;
        }
        var many = Player.Fray.Silts.Choir;
        facts["many"] = $"{many.Houses} banks, {many.Nods} right, {many.Shakes} wrong, {many.Won} won, {many.Lost} lost, {(who.Sings ? "one of them" : "not one of them")}";
        facts["first"] = first.Tick;
        facts["bank"] = first.Time;
        facts["rain"] = first.Left;
        facts["poured"] = first.Poured;
        facts["drew"] = first.Drew;
        facts["turn"] = first.Turn;
        facts["woke"] = first.WakesAt?.ToString() ?? "";
        facts["measures"] = first.Now.Code;
        facts["original"] = first.Original.Code;
        facts["loss"] = first.FirstLoss?.Code ?? -1;
        facts["landings"] = Player.Landings;
        facts["at"] = Player.Body.At.Out();
        facts["weight"] = Math.Round(Player.Body.Weight, 3);
        facts["speed"] = Player.Body.Speed.Out();
        facts["sites"] = View.Remains.Count;
        if (Crossing != null) Crossing.Report(facts);
        if (Player.Air?.Flight is { } dive) facts["flight"] = Crossing.Describe(dive);
        if (Player.Air is { Stray: true }) GD.PushError("Something of the air is left over a land.");
        facts["yaw"] = Math.Round(Mathf.RadToDeg(Player.Eye.Yaw), 1);
        facts["others"] = string.Join(" ", Player.Fray.Foes.Select(f => $"{f.Kind}:{f.Mood}:{f.Weight:0.00}"));
        return facts;
    }

    /// <summary>Does what the player has set.</summary>
    private void Follow()
    {
        if (Player != null) Player.Eye.ShakeShare = Controls.Preferences.Shake;
        if (_quality == Controls.Preferences.Quality) return;
        _quality = Controls.Preferences.Quality;
        Quality.Named(_quality).Apply(GetViewport(), View, Heavens);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        PlaceCamera();
        if (_told || Player is not { Stands: true }) return;
        // The one word it says by itself, and nobody who plays ever sees it. Whoever tries out the exported program waits for it before pressing anything.
        _told = true;
        Console.Error.WriteLine("ready");
        string[] hidden = _options.Text("hide", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (hidden.Length > 0) Hide(GetTree().Root, hidden);
    }

    /// <summary>Without some parts of the picture, by the names of their classes, to see what they cost.</summary>
    private static void Hide(Node node, string[] hidden, bool all = false)
    {
        all |= hidden.Contains(node.GetType().Name);
        if (all && node is VisualInstance3D seen) seen.Layers = 0;
        foreach (Node child in node.GetChildren(true)) Hide(child, hidden, all);
    }

    /// <summary>From somebody to whoever films them, with angles in degrees.</summary>
    private static Vector3 Away(float turn, float distance, float rise)
    {
        (turn, rise) = (Mathf.DegToRad(turn), Mathf.DegToRad(rise));
        return new Vector3(Mathf.Sin(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Cos(turn) * Mathf.Cos(rise)) * distance;
    }

    private (Vector3, Vector3, float) Fixed()
    {
        float fov = _options.Number("fov", 42f);
        if (_view is [var ex, var ey, var ez, var tx, var ty, var tz]) return (new Vector3(ex, ey, ez), new Vector3(tx, ty, tz), fov);
        float angle = 0.62f + (float)_time * _options.Number("turn", 0.05f);
        var target = new Vector3(0, 13, 0);
        return (target + new Vector3(Mathf.Sin(angle) * 104f, 62f, Mathf.Cos(angle) * 104f), target, fov);
    }

    private void PlaceCamera()
    {
        if (_near.Length > 0)
        {
            int place = Mathf.Clamp((int)((_time - _options.Number("near-from", 0f)) / 0.5), 0, _near.Length - 1);
            float[] n = _near[place];
            if (Player == null)
            {
                Vector3 at = new Vector3(n[0], View.Seen.GroundAt(n[0], n[1]) + 1.5f, n[1]);
                _camera.LookAtFromPosition(at + Away(n[2], n[3], n[4]), at);
            }
            else if (place != _place || !_placed)
            {
                (_place, _placed) = (place, true);
                Player.Begin(n[0], n[1], 0.01f, Mathf.DegToRad(n[2] + 35f));
            }
        }
        else if (Player == null)
        {
            var (eye, target, _) = Fixed();
            _camera.LookAtFromPosition(eye, target);
        }
    }
}
