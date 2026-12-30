using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Hands;

/// <summary>
/// What the player's hands are doing now. It is told of every key, button and stick as it moves, and turns that into wishes. A tap so short that it is
/// over before the next picture still counts.
/// </summary>
public sealed class Holding(Bindings bindings)
{
    /// <summary>A stick that is pushed less than this rests, and one that is pushed more than that is pushed all the way.</summary>
    public const float Rests = 0.17f, Full = 0.94f;
    /// <summary>A trigger or a stick counts as pressed from here, and as let go from there.</summary>
    private const float On = 0.5f, Off = 0.35f;

    private static readonly int Count = Enum.GetValues<Act>().Length;

    private readonly Dictionary<Source, float> _values = [];
    private readonly float[] _of = new float[Count];
    private readonly bool[] _down = new bool[Count];
    private readonly int[] _pressed = new int[Count];

    public Bindings Bindings { get; } = bindings;

    /// <summary>What was used last. What is shown to the player follows it.</summary>
    public Device Last { get; private set; } = Device.Keys;
    /// <summary>For the time until something is used.</summary>
    public void Assume(Device device) => Last = device;

    /// <summary>Counts whatever was pressed, bound or not, so that somebody who waits for "anything" need not look at each.</summary>
    public int Presses { get; private set; }

    /// <summary>Something has moved. Keys and buttons are 0 or 1, triggers 0 to 1, sticks -1 to 1.</summary>
    public void Set(Part part, int code, float value)
    {
        if (part == Part.Axis)
        {
            One(new Source(part, code), MathF.Max(value, 0f));
            One(new Source(part, code, true), MathF.Max(-value, 0f));
        }
        else One(new Source(part, code), value);
    }

    private void One(Source source, float value)
    {
        _values.TryGetValue(source, out float before);
        if (value == before) return;
        _values[source] = value;
        // A stick that trembles in its rest is not in use.
        if (value >= On) Last = source.Device;
        if (value >= On && before < On) Presses++;
        foreach (Act act in Bindings.Acts)
        {
            IReadOnlyList<Source> of = Bindings.Of(act);
            bool its = false;
            float most = 0f;
            for (int i = 0; i < of.Count; i++)
            {
                if (of[i] == source) its = true;
                if (_values.TryGetValue(of[i], out float now)) most = MathF.Max(most, now);
            }
            if (!its) continue;
            int a = (int)act;
            _of[a] = most;
            bool down = _down[a] ? most > Off : most >= On;
            if (down && !_down[a]) _pressed[a]++;
            _down[a] = down;
        }
    }

    /// <summary>Lets go of everything, for whoever no longer hears about it: the window is behind another, or the controller has gone.</summary>
    public void Release()
    {
        _values.Clear();
        Array.Clear(_of);
        Array.Clear(_down);
        Array.Clear(_pressed);
    }

    public bool Down(Act act) => _down[(int)act];
    public float How(Act act) => _of[(int)act];

    /// <summary>How often an act was asked for since the last time somebody took it.</summary>
    public int Take(Act act)
    {
        int count = _pressed[(int)act];
        _pressed[(int)act] = 0;
        return count;
    }

    /// <summary>Whatever was pressed until now was meant for somebody else. What is still held stays held.</summary>
    public void Forget() => Array.Clear(_pressed);

    /// <summary>Right and up on whatever moves the body, and on whatever nudges the camera. Never longer than 1.</summary>
    public Vector2 Stick => Shaped(How(Act.Right) - How(Act.Left), How(Act.Up) - How(Act.Down));
    public Vector2 Eye => Shaped(How(Act.EyeRight) - How(Act.EyeLeft), How(Act.EyeUp) - How(Act.EyeDown));

    /// <summary>Evenly round, with nothing in the middle and a little more care for small movements.</summary>
    private static Vector2 Shaped(float x, float y)
    {
        var raw = new Vector2(x, y);
        float far = raw.Length();
        if (far <= Rests) return Vector2.Zero;
        float share = MathF.Min((far - Rests) / (Full - Rests), 1f);
        return raw / far * MathF.Pow(share, 1.15f);
    }

    /// <summary>
    /// What is wanted now. Whatever was pressed since the last time is handed out once.
    /// </summary>
    /// <param name="meant">Which way on the land the stick means, for that depends on the camera.</param>
    public Wish Wish(Func<Vector2, Vector2> meant)
    {
        var (held, pressed) = (Deeds.None, Deeds.None);
        foreach (var (act, deed) in Pairs)
        {
            if (Down(act)) held |= deed;
            if (Take(act) > 0) pressed |= deed;
        }
        return new Wish(meant(Stick), held, pressed, Beyond(How(Act.Pour)), Beyond(How(Act.Draw)));
    }

    private static readonly (Act, Deeds)[] Pairs = [(Act.Jump, Deeds.Jump), (Act.Slip, Deeds.Slip), (Act.Heavy, Deeds.Heavy), (Act.Strike, Deeds.Strike), (Act.Focus, Deeds.Focus), (Act.Gear, Deeds.Gear), (Act.Depths, Deeds.Depths)];

    private static float Beyond(float trigger) => Math.Clamp((trigger - 0.06f) / 0.9f, 0f, 1f);
}
