using SecretGame.Core.Flow;
using SecretGame.Core.Figure;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public sealed partial class Dive
{
    public byte[] Save() => Fields.Write(s => { s.Value(Seed); s.Value(Distance); s.Value(_capacity); Keep(s); });

    public static Dive Load(byte[] bytes, Exchange vessel)
    {
        Dive? dive = null;
        Fields.Read(bytes, s =>
        {
            dive = new Dive(s.Reader.ReadUInt64(), s.Reader.ReadSingle(), vessel);
            if (s.Reader.ReadInt64() != vessel.Capacity) throw new InvalidDataException("Changed vessel.");
            dive.Keep(s);
            if (dive.Near is < 0 or > 2 || dive._next < 0 || dive._next > dive.Stones.Length ||
                dive.Carried < 0 || dive.Thread < 0 || dive.Carried + dive.Thread > vessel.Capacity)
                throw new InvalidDataException("Invalid descent.");
        });
        return dive!;
    }

    private void Keep(Fields s)
    {
        _down = s.Value(_down); _steps = s.Value(_steps); _next = s.Value(_next); _speed = s.Value(_speed);
        _atCatch = s.Value(_atCatch); _swing = s.Value(_swing); _since = s.Value(_since); StepsHeld = s.Value(StepsHeld);
        Speed = s.Value(Speed); At = s.Value(At); Wind = s.Value(Wind); Lean = s.Value(Lean); Hangs = s.Value(Hangs);
        Pours = s.Value(Pours); Draws = s.Value(Draws); Blows = s.Value(Blows); Broken = s.Value(Broken);
        Near = s.Value(Near); Caught = s.Value(Caught); Carried = s.Value(Carried); Thread = s.Value(Thread); Rain = s.Value(Rain); Lost = s.Value(Lost);
    }
}

public sealed partial class Fray
{
    /// <summary>Positions in this list, never memory addresses, identify the other end of
    /// a transfer. Create every vessel before reading any orders, even for those gone.</summary>
    internal int Index(Exchange? x)
    {
        if (x == null) return Nobody;
        if (x == Who.Exchange) return Player;
        foreach (Foe foe in Foes) if (foe.Exchange == x) return foe.Which;
        throw new InvalidOperationException("Exchange belongs to a different land.");
    }

    internal Exchange? AtIndex(int i) => i switch
    {
        Nobody => null, Player => Who.Exchange,
        _ when i >= 0 && i < Foes.Count => Foes[i].Exchange,
        _ => throw new InvalidDataException("Unknown exchange.")
    };

    public const int WithSlope = -5, WithBanks = -6, WithChoir = -7, WithHours = -8, WithDepths = -9, Layout = -9;

    /// <summary>Which of these is being read or written.</summary>
    internal int Head { get; private set; } = Layout;

    public void Keep(Fields s, bool traveller = true, int layout = Layout)
    {
        if (s.Reading)
        {
            ClearFoes();
            News.Clear();
            Who.Others.Clear();
            _clay = null;
        }
        // Older casts begin with a nonnegative count, even inside a newer
        // envelope. In flight this block sits ahead of the saved camera.
        int head = Head = layout >= 0 && !s.Reading ? Foes.Count : s.Value(layout);
        if (head is <= -3 and >= Layout)
        {
            Who.Practice.Keep(s, traveller);
            if (traveller) Who.Exchange.KeepUse(s);
            if (head <= -4)
            {
                Who.KeepFittings(s, traveller);
                if (traveller) Who.Exchange.KeepHand(s);
            }
            if (head <= WithSlope && traveller)
            {
                Who.Exchange.KeepRush(s);
                Who.Slope.Keep(s);
            }
            if (head <= WithChoir && traveller)
            {
                Tackle.Keep(s);
                Rim.Keep(s);
                Who.Sings = s.Value(Who.Sings);
            }
            else if (s.Reading && traveller) Who.Sings = false;
            if (head <= WithHours && traveller) Ease = s.Value(Ease);
            else if (s.Reading && traveller) Ease = 0f;
        }
        else if ((uint)head > Most) throw new InvalidDataException("Invalid cast.");
        if (s.Reading) Silts = new();
        if (head <= WithBanks) Silts.Keep(s, head <= WithChoir, head <= WithHours, head <= WithDepths);
        int n = head < 0 || !s.Reading ? s.Count(Foes.Count, Most) : head;
        if (s.Reading)
        {
            for (int i = 0; i < n; i++) Add((Kind)s.Reader.ReadInt32(), 0, 0);
        }
        else foreach (Foe foe in Foes) s.Value(foe.Kind);
        foreach (Foe foe in Foes) foe.Keep(s, this);
        if (!traveller) return;
        _sweep = s.Value(_sweep); _time = s.Value(_time); _began = s.Value(_began); _fallen = s.Value(_fallen);
        s.Set(_swept);
        if (s.Value(_clay != null))
        {
            if (s.Reading) _clay = Remnant.Read(s.Reader);
            else _clay!.Write(s.Writer);
            if (head < 0)
            {
                ulong code = s.Value(_clay!.Marks.Code);
                if (s.Reading) _clay = _clay with { Marks = Patina.Read(code) };
            }
        }
        Who.Keep(s, this);
    }
}

public sealed partial class Somebody
{
    internal void Keep(Fields s, Fray fray)
    {
        Body.Keep(s);
        Bearing.Keep(s);
        Swing.Keep(s);
        Aim.Keep(s, fray.Head <= Fray.WithDepths);
        Exchange.Keep(s, fray);
        _pours = s.Value(_pours); _draws = s.Value(_draws); _low = s.Value(_low); _ploughed = s.Value(_ploughed);
        _kept = s.Value(_kept); _keptFor = s.Value(_keptFor); _means = s.Value(_means); _way = s.Value(_way);
        Rides = s.Value(Rides); Pouring = s.Value(Pouring); Drawing = s.Value(Drawing); Hoisted = s.Value(Hoisted);
        Heeds = s.Value(Heeds); Halts = s.Value(Halts); Reels = s.Value(Reels); Mercy = s.Value(Mercy); Left = s.Value(Left); Stays = s.Value(Stays);
        s.List(Others, o =>
        {
            int i = s.Value(o.Which);
            return new Other(i, s.Value(o.At), s.Value(o.Speed), s.Value(o.Wide), s.Value(o.Tall), s.Value(o.Awake), fray.Foes[i].Exchange, fray.Head <= Fray.WithDepths ? s.Value(o.Slack) : 1f);
        });
        if (s.Reading) Ground.Look(Body.At);
    }
}

public sealed partial class Swing
{
    internal void Keep(Fields s)
    {
        _weight = s.Value(_weight); _since = s.Value(_since); _ended = s.Value(_ended); _asked = s.Value(_asked);
        _last = s.Value(_last); _rang = s.Value(_rang); Now = s.Value(Now); Stage = s.Value(Stage); Share = s.Value(Share);
        Count = s.Value(Count); Flew = s.Value(Flew); Fell = s.Value(Fell); Turn = s.Value(Turn); Before = s.Value(Before);
        Out = s.Value(Out); Size = s.Value(Size); Bob = s.Value(Bob);
        if (s.Reading) _t = tuning.Of(Now == Sweep.None ? _last == Sweep.None ? Sweep.Across : _last : Now);
    }
}

public sealed partial class Aim
{
    internal void Keep(Fields s, bool bends)
    {
        if (bends) Bent = s.Value(Bent);
        else if (s.Reading) Bent = default;
        _pours = s.Value(_pours); _draws = s.Value(_draws); _swollen = s.Value(_swollen); _arc = s.Value(_arc); _steps = s.Value(_steps);
        Strength = s.Value(Strength); Place = s.Value(Place); Into = s.Value(Into); Onto = s.Value(Onto); Out = s.Value(Out);
        Speed = s.Value(Speed); Seconds = s.Value(Seconds); Source = s.Value(Source); Of = s.Value(Of); Found = s.Value(Found);
    }
}

public abstract partial class Foe
{
    internal void Keep(Fields s, Fray fray)
    {
        Exchange.Keep(s, fray);
        Bulk.Keep(s);
        s.Set(_found);
        Rng.State = s.Value(Rng.State); _reels = s.Value(_reels); Home = s.Value(Home); Mood = s.Value(Mood);
        Since = s.Value(Since); Weight = s.Value(Weight); Halts = s.Value(Halts); Steady = s.Value(Steady); Angry = s.Value(Angry);
        Pinned = s.Value(Pinned); Calm = s.Value(Calm); Other = s.Value(Other); Tip = s.Value(Tip); Before = s.Value(Before);
        Size = s.Value(Size); Aimed = s.Value(Aimed); Drinking = s.Value(Drinking); Fell = s.Value(Fell); FellOff = s.Value(FellOff);
        Gathering = s.Value(Gathering);
        if (fray.Head <= Fray.WithDepths) Bruised = s.Value(Bruised);
        else if (s.Reading) Bruised = 0f;
        KeepOwn(s);
        if (s.Reading) Ground.Look(At);
    }

    internal abstract void KeepOwn(Fields s);
}

public sealed partial class Bulk
{
    internal void Keep(Fields s)
    {
        At = s.Value(At); Speed = s.Value(Speed); Facing = s.Value(Facing); OnGround = s.Value(OnGround);
        Impact = s.Value(Impact); Floor = s.Value(Floor); Depth = s.Value(Depth);
    }
}

public sealed partial class Ewer
{
    internal override void KeepOwn(Fields s)
    {
        _pool = s.Value(_pool); _looks = s.Value(_looks); _dry = s.Value(_dry); _idle = s.Value(_idle); _from = s.Value(_from);
    }
}

public sealed partial class Toller
{
    internal override void KeepOwn(Fields s)
    {
        _from = s.Value(_from); _idle = s.Value(_idle);
    }
}

public sealed partial class Moult
{
    internal override void KeepOwn(Fields s)
    {
        _from = s.Value(_from); _idle = s.Value(_idle); _wafted = s.Value(_wafted); _down = s.Value(_down);
    }
}

public sealed partial class Swarf
{
    internal override void KeepOwn(Fields s)
    {
        _round = s.Value(_round); _goal = s.Value(_goal); _past = s.Value(_past); _wide = s.Value(_wide); _from = s.Value(_from); _turn = s.Value(_turn);
        _looks = s.Value(_looks); _idle = s.Value(_idle); _girth = s.Value(_girth); _mark = s.Value(_mark);
    }
}

public sealed partial class Gemel
{
    internal override void KeepOwn(Fields s)
    {
        _end = s.Value(_end); _from = s.Value(_from); _to = s.Value(_to); _began = s.Value(_began);
        _flies = s.Value(_flies); _runs = s.Value(_runs); _idle = s.Value(_idle); _placed = s.Value(_placed); _caught = s.Value(_caught);
    }
}

public sealed partial class Ladle
{
    internal override void KeepOwn(Fields s)
    {
        _pool = s.Value(_pool); _shot = s.Value(_shot); _speed = s.Value(_speed); _looks = s.Value(_looks); _dry = s.Value(_dry);
        _idle = s.Value(_idle); _load = s.Value(_load); _for = s.Value(_for); _flies = s.Value(_flies); _vaults = s.Value(_vaults);
    }
}

public sealed partial class Quern
{
    internal override void KeepOwn(Fields s)
    {
        _idle = s.Value(_idle); _spin = s.Value(_spin); _turn = s.Value(_turn); _jam = s.Value(_jam);
    }
}

public sealed partial class Orrery
{
    internal override void KeepOwn(Fields s)
    {
        _many = s.Count(_many, Many);
        for (int i = 0; i < _many; i++)
        {
            ref Moon m = ref _moons[i];
            m.Which = s.Count(m.Which, Sinkers.Most); m.Bound = s.Value(m.Bound); m.Angle = s.Value(m.Angle); m.Free = s.Value(m.Free);
            if (!Enum.IsDefined(m.Bound)) throw new InvalidDataException("Invalid moon.");
        }
        Round = s.Value(Round); _slung = s.Value(_slung); _again = s.Value(_again); _row = s.Value(_row); _last = s.Value(_last); _yields = s.Value(_yields); _engaged = s.Value(_engaged); _way = s.Value(_way); _between = s.Value(_between);
        _out = s.Value(_out); _high = s.Value(_high); _pace = s.Value(_pace); _calls = s.Value(_calls); _flight = s.Value(_flight); _far = s.Value(_far);
        _roll = s.Value(_roll); _idle = s.Value(_idle); _time = s.Value(_time); _flees = s.Value(_flees); _was = s.Value(_was); _grows = s.Value(_grows); _drawn = s.Value(_drawn); _broke = s.Value(_broke);
        if (!Enum.IsDefined(Round) || _slung < -1 || _slung >= _many) throw new InvalidDataException("Invalid moon.");
    }
}

public sealed partial class Exchange
{
    internal void KeepRush(Fields s) => _rush = s.Value(_rush);

    internal void KeepHand(Fields s)
    {
        _next.Hand = s.Value(_next.Hand); _next.Stage = s.Count(_next.Stage, 2);
        _now.Hand = s.Value(_now.Hand); _now.Stage = s.Count(_now.Stage, 2);
    }

    internal void KeepUse(Fields s)
    {
        float size = s.Value(Most);
        if (size is not (Vessel.Most or 44 or 46 or 48 or 50)) throw new InvalidDataException("Invalid capacity.");
        Size(size);
        _poured = s.Value(_poured);
        _drawn = s.Value(_drawn);
    }

    internal void Keep(Fields s, Fray fray)
    {
        Exchange? Link(Exchange? x) => fray.AtIndex(s.Value(s.Reading ? 0 : fray.Index(x)));
        Blow Impact(Blow b) => new(s.Value(b.What), s.Value(b.At), s.Value(b.Radius), s.Value(b.Much), s.Value(b.Steps), s.Value(b.Droplets));
        Loss Lost(Loss l) => new(s.Value(l.Units), s.Value(l.From), s.Value(l.Speed), s.Value(l.Spreads), Link(l.Into));
        Order Asked(Order o)
        {
            o.Pour = s.Value(o.Pour); o.From = s.Value(o.From); o.Speed = s.Value(o.Speed); o.Seconds = s.Value(o.Seconds);
            o.Draw = s.Value(o.Draw); o.Source = s.Value(o.Source); o.Of = s.Value(o.Of); o.HandL = s.Value(o.HandL); o.HandR = s.Value(o.HandR);
            o.Rides = s.Value(o.Rides); o.Off = s.Value(o.Off); o.Catches = s.Value(o.Catches); o.At = s.Value(o.At);
            o.Wide = s.Value(o.Wide); o.Tall = s.Value(o.Tall);
            o.Out = Link(o.Out);
            o.Bent = fray.Head <= Fray.WithDepths ? s.Value(o.Bent) : default;
            return o;
        }

        _next = Asked(_next);
        _now = Asked(_now);
        s.List(_blows, Impact);
        s.List(_coming, Impact);
        s.List(_pushes, p => (s.Value(p.Which), s.Value(p.How)));
        s.List(_pushing, p => (s.Value(p.Which), s.Value(p.How)));
        s.List(_losses, Lost);
        s.List(_losing, Lost);
        _carried = s.Value(_carried); _seen = s.Value(_seen); _owed = s.Value(_owed); _shuts = s.Value(_shuts);
        _soaked = s.Value(_soaked); _hosed = s.Value(_hosed); _came = s.Value(_came); Weight = s.Value(Weight);
        Soaked = s.Value(Soaked); Hosed = s.Value(Hosed); Came = s.Value(Came);
        if (_carried < 0 || _carried > Capacity) throw new InvalidDataException("Invalid amount.");
        if (s.Reading) Gouts.Clear();
    }
}
