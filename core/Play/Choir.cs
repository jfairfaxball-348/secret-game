using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

/// <summary>
/// One mind in many bodies. It begins where a bank has been under deep fluid for a while, and goes on from there as far as fluid reaches. A bank that it has reached moves as one with all
/// others. Where no fluid leads on, it digs. What the bank was before stays underneath, and comes back when its pool has been dry for a while, or when somebody who comes down hard beside
/// it has kept it from hearing the others for as long (<see cref="House.Hushed"/>). A heavy landing also takes the voice out of the fluid all around.
///
/// All others copy whoever is played. This one makes a gesture and waits for the answer. First it is what was done to them, then it goes on from there. Who gives three answers is one of them,
/// until the last of their weight has gone.
/// </summary>
public sealed class Choir
{
    public const int Side = 81;
    public const float Spacing = 1.25f;
    /// <summary>All of them move at the same moment, once in so many ticks, and for so many.</summary>
    public const int Beat = 156, Moves = 40;
    /// <summary>How long a gesture takes, and how many right answers it wants.</summary>
    public const int Shows = 138, Asks = 3;
    private const byte Loud = 250, Passes = 40, Heard = 60;
    /// <summary>How much louder it gets with each pass where the fluid stands, and with each m/s of it.</summary>
    private const int Creeps = 7, Carried = 18;
    private const float Near = 9.5f;

    private byte[]? _voice;
    private readonly byte[] _rows = new byte[Side];
    private int _line, _pause, _turn, _last = -1000, _sum;
    private Gesture _did;
    private bool _up;
    /// <summary>Whether what has been done in this very step was the right answer. It is over before anything could be saved.</summary>
    private bool _pleased;

    /// <summary>How many banks there are that sing.</summary>
    public int Houses { get; private set; }
    /// <summary>What all of them do with their hands right now, and for how many ticks they have been at it.</summary>
    public Gesture Does { get; private set; }
    public int Since { get; private set; }
    /// <summary>How many right answers in a row there have been.</summary>
    public int Answers { get; private set; }
    /// <summary>Counts what was right, and what was wrong, and how often a bank was won or lost, for whoever shows that.</summary>
    public int Nods { get; private set; }
    public int Shakes { get; private set; }
    public int Won { get; private set; }
    public int Lost { get; private set; }
    /// <summary>How long ago the last of these was, in ticks.</summary>
    public int Stirred { get; private set; } = 9999;
    /// <summary>Whether it can be heard anywhere on this land.</summary>
    public bool Any => Houses > 0 || _sum > 0;
    /// <summary>How loud it is in each place, in rows from the lowest z on, and 0 where nobody hears it.</summary>
    public ReadOnlySpan<byte> Voice => _voice;

    /// <summary>The place of one of them in the row they stand in, turned a little further with each beat.</summary>
    public static Vector2 Stand(int i, float turned)
    {
        var (s, c) = MathF.SinCos(i * 2.399963f + turned);
        return new Vector2(s, c) * (0.46f * MathF.Sqrt(i + 0.6f));
    }

    /// <summary>How far they have turned by then: they stand, and all at once go on a little.</summary>
    public static float Turned(int ticks, float share = 0f)
    {
        int whole = ticks / Beat, part = ticks % Beat;
        float t = Math.Clamp((part + share) / Moves, 0f, 1f);
        return (whole % 24 + t * t * (3f - 2f * t)) * (MathF.Tau / 24f);
    }

    public float At(Vector2 place)
    {
        if (_voice == null) return 0f;
        int x = (int)MathF.Round(place.X / Spacing) + Side / 2, y = (int)MathF.Round(place.Y / Spacing) + Side / 2;
        return (uint)x < Side && (uint)y < Side ? _voice[y * Side + x] : 0f;
    }

    /// <summary>Whether a bank there can hear it.</summary>
    internal bool Reaches(Vector2 place) => At(place) >= Heard;

    /// <summary>Whether what goes over a rim there takes it along.</summary>
    internal bool Sings(Vector2 rim)
    {
        if (_sum == 0) return false;
        for (int k = 0; k < 9; k++) if (At(rim + new Vector2(k % 3 - 1, k / 3 - 1) * Spacing) >= Passes) return true;
        return false;
    }

    /// <summary>
    /// Whether somebody's heavy landing takes their voice away there. It goes by the weight behind it, and by how far it is, up and down as well. Whoever answers with one frightens nobody.
    /// </summary>
    internal bool Hushes(Somebody who, Vector3 place) => !_pleased && Vector3.DistanceSquared(who.Body.At, place) < Wide(who) * Wide(who);

    private static float Wide(Somebody who) => 6f + 12f * Somebody.Slam(who.Body.Impact, who.Body.Weight);

    internal void Step(SeenLand land, Somebody who, Vector2 feet, IReadOnlyList<House> banks, IReadOnlyList<Fall> falls, int ticks, bool fresh)
    {
        if (!who.Sings && (who.Body.Tidings & Tidings.Slammed) != 0) Silence(land, who, feet);
        _pleased = false;
        int houses = 0;
        foreach (House b in banks) if (b.Sings) houses++;
        if (houses > Houses) (Won, Stirred) = (Won + 1, 0);
        else if (houses < Houses) (Lost, Stirred) = (Lost + 1, 0);
        else if (Stirred < 9999) Stirred++;
        Houses = houses;
        // Whoever comes down hard has to go up first. Only now is it clear that this was all.
        if (_up && who.Body.OnGround && ticks - _last > 4) (_up, _) = (false, Judge(Gesture.Leap));
        Spread(land, who, banks, falls);
        if (who.Sings && who.Exchange.Weight <= 0.004f) (who.Sings, Stirred) = (false, 0);
        if (Houses == 0)
        {
            (Does, Answers, _pause) = (Gesture.None, 0, 0);
            return;
        }
        if (ticks % Beat == 0)
            foreach (House b in banks)
                if (b.Sings)
                {
                    b.Work(land, who, banks, this);
                    // Every pool of theirs breathes in at the same moment. Nothing is added to it.
                    if (!b.Hushed) who.Exchange.Press(b.Pool, 1.9f, -0.4f, 4);
                }
        if (who.Sings) Follow(who, banks, fresh);
        else Ask(who, feet, banks);
    }

    // ---- how far it can be heard --------------------------------------------------------------------------------

    private void Spread(SeenLand land, Somebody who, IReadOnlyList<House> banks, IReadOnlyList<Fall> falls)
    {
        Span<Vector3> from = stackalloc Vector3[24];
        int n = 0;
        foreach (House b in banks) if (b.Sings && !b.Hushed) from[n++] = new(b.Pool.X, b.Pool.Y, 2.3f);
        foreach (Fall f in falls) if (f.Sings && n < 22) from[n++] = new(f.X, f.Y, f.Radius + 1f);
        int hands = n;
        if (who.Sings && who.Exchange.Requested is var order)
        {
            if (order.Pour > 0f && n < 23) from[n++] = new(who.Aim.Place.X, who.Aim.Place.Z, 1.9f);
            if (order.Draw > 0f && order.Of < 0 && order.Out == null) from[n++] = new(order.Source.X, order.Source.Z, 1.9f);
        }
        if (n == 0 && _sum == 0) return;
        _voice ??= new byte[Side * Side];
        // Down and up again in turn, so that it goes as fast one way as the other.
        int row = _line < Side ? _line : 2 * Side - 1 - _line;
        _line = (_line + 1) % (2 * Side);
        float z = (row - Side / 2) * Spacing;
        bool near = _rows[row] > 0 || row > 0 && _rows[row - 1] >= Passes || row < Side - 1 && _rows[row + 1] >= Passes;
        for (int k = 0; k < n && !near; k++) near = MathF.Abs(from[k].Y - z) <= from[k].Z;
        if (!near) return;
        int start = row * Side, most = 0;
        byte left = 0;
        for (int i = 0; i < Side; i++)
        {
            int at = start + i;
            byte was = _voice[at], west = left;
            left = was;
            float x = (i - Side / 2) * Spacing;
            bool begins = false, heard = false;
            int first = 0;
            for (; first < n && !begins; first++) begins = (from[first].X - x) * (from[first].X - x) + (from[first].Y - z) * (from[first].Y - z) <= from[first].Z * from[first].Z;
            for (int k = 0; k < 9 && !heard; k++) heard = Beside(row, i, k, west) >= Passes;
            if (was == 0 && !heard && !begins) continue;
            int to = 0, by = Creeps;
            if (land.Has(x, z) && land.DepthAt(x, z) >= 0.06f)
            {
                // What comes out of somebody's hands is over in a moment, so it is all there at once.
                if (begins) (to, by) = (Loud, first > hands ? Loud : 4 * Creeps);
                else if (heard)
                {
                    // It goes with the fluid, like dye. Against a stream it gets nowhere.
                    Vector2 flow = land.FlowAt(x, z);
                    for (int k = 0; k < 9; k++)
                    {
                        int beside = Beside(row, i, k, west);
                        // Only from where it is louder. Two places that hear nothing but each other would go on for half a minute.
                        if (beside < Passes || beside <= was || beside - 4 < to) continue;
                        float along = -((k % 3 - 1) * flow.X + (k / 3 - 1) * flow.Y);
                        if (along < -0.25f) continue;
                        (to, by) = (beside - 4, Creeps + (int)(Carried * MathF.Min(along, 1.5f)));
                    }
                }
            }
            int now = was < to ? Math.Min(to, was + Math.Max(by, 1)) : Math.Max(to, was - 12);
            _voice[at] = (byte)now;
            most = Math.Max(most, now);
        }
        _sum += most - _rows[row];
        _rows[row] = (byte)most;
    }

    /// <summary>Nothing is to be heard any more where the blow is felt. It comes back from outside, no faster than it came the first time.</summary>
    private void Silence(SeenLand land, Somebody who, Vector2 feet)
    {
        if (_voice == null || _sum == 0) return;
        int reach = (int)(Wide(who) / Spacing) + 1, x = (int)MathF.Round(feet.X / Spacing) + Side / 2, y = (int)MathF.Round(feet.Y / Spacing) + Side / 2;
        for (int row = Math.Max(0, y - reach); row <= Math.Min(Side - 1, y + reach); row++)
        {
            if (_rows[row] == 0) continue;
            Span<byte> line = _voice.AsSpan(row * Side, Side);
            for (int i = Math.Max(0, x - reach); i <= Math.Min(Side - 1, x + reach); i++)
            {
                Vector2 at = new((i - Side / 2) * Spacing, (row - Side / 2) * Spacing);
                if (line[i] > 0 && Hushes(who, new(at.X, land.GroundAt(at.X, at.Y), at.Y))) line[i] = 0;
            }
            byte most = 0;
            foreach (byte loud in line) most = Math.Max(most, loud);
            _sum += most - _rows[row];
            _rows[row] = most;
        }
    }

    /// <summary>One of the eight places around one, or nothing for itself. What stood to its left has been done already, and is given.</summary>
    private int Beside(int row, int i, int k, byte west)
    {
        int x = i + k % 3 - 1, y = row + k / 3 - 1;
        return k == 4 || (uint)x >= Side || (uint)y >= Side ? 0 : k == 3 ? west : _voice![y * Side + x];
    }

    // ---- what it does with its hands ----------------------------------------------------------------------------

    /// <summary>The bank of theirs that somebody stands in front of. Whoever is light jumps high, and leaping is one of the answers, so that does not take them away.</summary>
    private static House? Before(Somebody who, Vector2 feet, IReadOnlyList<House> banks)
    {
        House? best = null;
        float least = Near * Near;
        foreach (House b in banks)
            if (b.Sings && !b.Hushed && Vector2.DistanceSquared(Vector2.Lerp(b.Home, b.Pool, 0.5f), feet) is var d && d < least && who.Body.At.Y - b.Ground is > -5f and < 12f) (least, best) = (d, b);
        return best;
    }

    private void Ask(Somebody who, Vector2 feet, IReadOnlyList<House> banks)
    {
        if (Before(who, feet, banks) is not { } bank)
        {
            if (Does != Gesture.None && Since > Shows || ++_pause > 700) (Does, Answers) = (Gesture.None, 0);
            else if (Does != Gesture.None) Since++;
            return;
        }
        if (Does == Gesture.None)
        {
            if (_pause > 90) _pause = 90;
            if (--_pause > 0) return;
            // It begins with what was done to these here last, before they were one, and comes back to it until it is done again. Most of them were drowned, so it pours.
            // After that never the same twice, and never what somebody cannot do now. It does not begin with a blow, for whoever only comes down hard wants them to be silent.
            bool Can(Gesture g) => g != Gesture.None && !(g == Gesture.Pour && who.Exchange.Weight < 0.08f) && !(g == Gesture.Draw && who.Exchange.Weight > 0.96f) && !(g == Gesture.Stamp && Answers == 0);
            Gesture before = Answers > 0 ? Next : Gesture.None, first = Answers == 0 && Can(bank.Lesson) ? bank.Lesson : Gesture.None;
            do _turn = (_turn * 1021 + 4093) & 0xffff;
            while (Next == before || !Can(Next) || first != Gesture.None && Next != first);
            (Does, Since) = (Next, 0);
        }
        // It waits, and after a while it shows the same again.
        else if (++Since > Shows + 620) Since = 0;
    }

    private Gesture Next => (Gesture)(1 + (_turn >> 9 & 3));

    /// <summary>Whoever is played has done something. Holding on to it is not doing it again.</summary>
    internal void See(Gesture did, int ticks)
    {
        bool anew = did != _did || ticks - _last > 30;
        (_did, _last, _up) = (did, ticks, did == Gesture.Leap);
        if (anew && !_up) Judge(did);
    }

    private bool Judge(Gesture did)
    {
        if (Does == Gesture.None || Since < 50) return false;
        bool right = _pleased = did == Does;
        if (right) (Answers, Nods, _pause) = (Answers + 1, Nods + 1, 60);
        else (Answers, Shakes, _pause) = (0, Shakes + 1, 200);
        (Does, Stirred) = (Gesture.None, 0);
        return right;
    }

    /// <summary>Whoever is one of them has all their hands.</summary>
    private void Follow(Somebody who, IReadOnlyList<House> banks, bool fresh)
    {
        Tidings news = who.Body.Tidings;
        bool stamps = (news & Tidings.Slammed) != 0, leaps = (news & Tidings.Jumped) != 0;
        Gesture now = stamps ? Gesture.Stamp : leaps ? Gesture.Leap : who.Pouring > 0f ? Gesture.Pour : who.Drawing > 0f ? Gesture.Draw : Gesture.None;
        if (stamps || leaps || now != Gesture.None && now != Does) (Does, Since) = (now, 0);
        else if (Does != Gesture.None && ++Since > Shows && now != Does) Does = Gesture.None;
        else if (now == Does && Since > Shows / 2 && now is Gesture.Pour or Gesture.Draw) Since = Shows / 2;
        if (stamps || leaps)
            foreach (House b in banks)
                if (b.Sings)
                {
                    who.Exchange.Press(b.Pool, 3f, stamps ? 1.5f : -0.7f, 6);
                    if (stamps) who.Exchange.Splash(b.Pool, 1.6f, 6.5f, 34);
                }
        if (!fresh) return;
        Order order = who.Exchange.Requested;
        if (order.Pour <= 0f && order.Draw <= 0f) return;
        float more = 1f + 0.35f * Math.Min(Houses, 5);
        (order.Pour, order.Draw) = (order.Pour * more, order.Draw * more);
        who.Exchange.Want(order);
    }

    internal void Join(Somebody who)
    {
        if (Answers < Asks || who.Sings) return;
        (who.Sings, Answers, Stirred) = (true, 0, 0);
    }

    internal void Keep(Fields s)
    {
        if (s.Value(_sum > 0))
        {
            _voice ??= new byte[Side * Side];
            if (s.Reading) s.Reader.BaseStream.ReadExactly(_voice);
            else s.Writer.Write(_voice);
            if (s.Reading)
            {
                _sum = 0;
                for (int row = 0; row < Side; row++) _sum += _rows[row] = _voice.AsSpan(row * Side, Side).ToArray().Max();
            }
        }
        _line = s.Count(_line, 2 * Side - 1);
        _pause = s.Value(_pause); _turn = s.Value(_turn); _last = s.Value(_last); _did = s.Value(_did); _up = s.Value(_up);
        Houses = s.Count(Houses, Silts.Most); Does = s.Value(Does); Since = s.Value(Since); Answers = s.Count(Answers, Asks);
        Nods = s.Value(Nods); Shakes = s.Value(Shakes); Won = s.Value(Won); Lost = s.Value(Lost); Stirred = s.Value(Stirred);
        if (!Enum.IsDefined(Does) || !Enum.IsDefined(_did)) throw new InvalidDataException("Unknown gesture.");
    }
}
