using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public enum Measure { Laden, Lifted, Seated, Still }
public enum Cut { Bore, Score, Stitch }

/// <summary>
/// A plumb that sticks in the ground. As the cup empties the vanes lift it clear
/// of its socket. Fill it again to drive the foot through the crust. Now the
/// same weight holds the broken halves together. There is no other account.
/// </summary>
public sealed class Sounder(int which, Land land, SeenLand seen, FightTuning fight, ulong seed)
    : Great(Kind.Sounder, which, land, seen, fight, seed)
{
    private Vector3 _from, _across;
    private float _change, _lift, _reach;
    private bool _engaged;
    private int _scrape;
    public int Strokes { get; private set; }
    public Measure Phase { get; private set; }
    public Cut Cut { get; private set; }
    public float Lift => _lift;
    public float Changed => _change;
    public override bool Engaged => _engaged && There;
    public override bool Done => Phase == Measure.Still;
    public float Flight => Fight.Stroke(Cut).Fly;
    public float Travel => Mood == Mood.Strikes ? MathF.Min(Since / Flight, 1f) : 0f;
    public float Foot => Phase == Measure.Still ? 0.35f : 0.76f;
    public const float Span = 3.4f;

    // Four buried flanges remain as steps when the stem is gone.
    internal float Ledge(float x, float z)
    {
        x = MathF.Abs(x - Home.X);
        z = MathF.Abs(z - Home.Z);
        float tip = MathF.Max(x, z), side = MathF.Min(x, z);
        return Foot * Math.Clamp((Span - tip) / 1.6f, 0, 1) * Math.Clamp((0.88f - side) * 2, 0, 1);
    }

    protected override bool Firm => true;

    internal override void KeepOwn(Fields s)
    {
        Phase = s.Value(Phase); Cut = s.Value(Cut);
        Strokes = s.Count(Strokes, int.MaxValue); _scrape = s.Count(_scrape);
        _from = s.Value(_from); _across = s.Value(_across);
        _change = s.Value(_change); _lift = s.Value(_lift); _reach = s.Value(_reach);
        _engaged = s.Value(_engaged);
        if (!Enum.IsDefined(Phase) || !Enum.IsDefined(Cut) || (Phase == Measure.Still) != (Mood == Mood.Gone))
            throw new InvalidDataException("Invalid sounding.");
    }

    protected override void Move(Fray fray)
    {
        Bulk.Drop(Home with { Y = Floor(Home) }, Bulk.Facing);
        _lift += ((Phase == Measure.Lifted ? 1f : 0f) - _lift) * Dt * 3.8f;
        _change = MathF.Max(0, _change - Dt);
        var body = fray.Who.Body;
        Vector2 to = new(body.At.X - Home.X, body.At.Z - Home.Z);
        float far = to.Length();
        if (fray.Lost || fray.Dropped || far > Tuning.Reach + 5f)
        {
            _engaged = false;
            if (Awake) Become(Mood.Sleeps);
            return;
        }
        if (!Engaged)
        {
            if (Mood == Mood.Sleeps)
            {
                if (far >= Fight.Wakes + 2 || body.At.Y - At.Y > 4f || !fray.Worthy && Angry <= 0 && Exchange.Soaked == 0 && fray.Who.Drawing == 0) return;
                Wake(fray);
            }
            _engaged = true;
        }
        if (Mood == Mood.Rises)
        {
            if (Up >= 1) Become(Mood.Seeks);
            return;
        }
        float held = Exchange.Content;
        if (Phase == Measure.Laden && held <= Fight.LiftsAt) Change(fray, Measure.Lifted);
        else if (Phase == Measure.Lifted && held >= Fight.SeatsAt) Change(fray, Measure.Seated);
        else if (Phase == Measure.Seated && held <= Fight.OpensAt) { Settle(fray); return; }
        if (_change > 0f) return;
        if (Mood == Mood.Open)
        {
            if (Since < Fight.Open) return;
            Become(Mood.Seeks);
        }
        if (Mood == Mood.Seeks && (far > Tuning.Reach || body.At.Y - At.Y > 6f)) return;
        Think(fray);
    }

    private void Change(Fray fray, Measure phase)
    {
        Phase = phase;
        _change = 1.45f;
        Become(Mood.Seeks);
        var at = new Vector2(Home.X, Home.Z);
        bool falls = phase == Measure.Seated;
        Exchange.Press(at, 5, 6, 6);
        Exchange.Dent(at, falls ? 4.8f : 3.1f, falls ? 1.7f : 0.7f, 12);
        fray.Tell(falls ? What.Fell : What.Woke, Which, Which, At, falls ? -Vector3.UnitY : Vector3.UnitY, 1, 0);
    }

    internal void Settle(Fray fray)
    {
        float contents = Exchange.Content;
        Phase = Measure.Still;
        _engaged = false;
        Tip = At;
        Exchange.Want(new Order { Of = -1, Rides = -1 });
        Exchange.LoseAll(Middle, Vector3.UnitY * 4, 3);
        // The marks open out into four beds. The spring above them keeps running.
        for (int k = 0; k < 4; k++)
        {
            Vector2 dir = k switch { 0 => Vector2.UnitX, 1 => Vector2.UnitY, 2 => -Vector2.UnitX, _ => -Vector2.UnitY };
            for (int i = 0; i < 7; i++)
                Exchange.Dent(new Vector2(Home.X, Home.Z) + dir * (1f + i * 1.35f), 1.68f, 1.12f - i * 0.1f, 20);
        }
        Exchange.Press(new(Home.X, Home.Z), 4f, 6f, 6);
        Break();
        fray.Tell(What.Broke, Which, Fray.Player, Middle, Vector3.UnitY, 1, contents);
    }

    protected override void Think(Fray fray)
    {
        if (Mood == Mood.Seeks && Calm <= 0f && fray.Lets(this))
        {
            Cut = Phase switch { Measure.Laden => Cut.Bore, Measure.Lifted => Cut.Score, _ => Cut.Stitch };
            Gather(fray, Cut == Cut.Score);
            Gathering = Fight.Stroke(Cut).Tell;
            Strokes++;
            _scrape = 0;
        }
        if (Mood == Mood.Gathers)
        {
            // No tracking in the last part of the wind-up. The hanging thread
            // shows the mark. The moving foot of it is also the collision point.
            if (Tell < 0.54f)
            {
                var goal = fray.Who.Body.At;
                var to = new Vector2(goal.X - Home.X, goal.Z - Home.Z);
                _reach = Math.Clamp(to.Length(), 1.3f, Tuning.Reach);
                Vector2 way = to.LengthSquared() < 0.01f ? Bulk.Ahead : Vector2.Normalize(to);
                Bulk.Turn(way, 6f);
                _across = new(way.Y, 0, -way.X);
                if ((Strokes & 1) == 0) _across = -_across;
                Aimed = Surface(At + new Vector3(way.X, 0, way.Y) * _reach);
            }
            if (Since >= Gathering)
            {
                _from = Tip;
                Become(Mood.Strikes);
            }
        }
        if (Mood == Mood.Strikes)
        {
            bool score = Cut == Cut.Score;
            if (score && Travel >= _scrape / 12f)
            {
                var p = SweepAt(_scrape++ / 12f);
                Exchange.Dent(new(p.X, p.Z), 1.1f, 0.24f, 3);
                Exchange.Press(new(p.X, p.Z), 1.5f, 2, 3);
            }
            if (Since < Flight) return;
            Tip = score ? SweepAt(1) : Aimed;
            Fell = true;
            var at = new Vector2(Tip.X, Tip.Z);
            Exchange.Dent(at, 2.05f, Cut == Cut.Bore ? 1.25f : 0.68f, 4);
            Exchange.Press(at, 3f, 7f, 5);
            fray.Tell(What.Fell, Which, Which, Tip, -Vector3.UnitY, 0.85f, 0);
            Become(Mood.Rests);
        }
        if (Mood == Mood.Rests && Since >= Fight.Stroke(Cut).Pause) Become(Mood.Seeks);
    }

    private Vector3 Surface(Vector3 p) => p with { Y = Floor(p) + 0.44f };

    public Vector3 SweepAt(float t)
    {
        var (sin, cos) = MathF.SinCos((2f * t - 1f) * 1.42f);
        Vector3 radius = Aimed - At;
        return Surface(At + radius * cos + _across * (_reach * sin));
    }

    protected override void Hold(float dt)
    {
        Size = Cut switch { Cut.Score => 1.04f, Cut.Bore => 1.57f, _ => 1.28f };
        if (Mood == Mood.Gathers)
        {
            Vector3 goal = Cut == Cut.Score ? SweepAt(0) : Aimed + Vector3.UnitY * (Cut == Cut.Bore ? 6.6f : 5.1f);
            Lead(goal, 0.075f, dt);
        }
        else if (Mood == Mood.Strikes)
            Tip = Cut == Cut.Score ? SweepAt(Travel) : Vector3.Lerp(_from, Aimed, Travel * Travel);
        else if (!(Mood == Mood.Rests && Since < 0.18f || Fell || !There))
            Lead(At + Ahead3 * 2.8f + Vector3.UnitY * (0.45f + 1.6f * Up + 2.5f * _lift), 0.18f, dt);
    }
}
