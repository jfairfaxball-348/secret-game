using System.Globalization;

namespace SecretGame.Core.Flow;

/// <summary>
/// A few timed actions on a land, written as text, so that a test, a sweep and a capture can all do the same thing.
/// "pour:-15,-15,2,10@0-20; draw:12,8,6,25@60-75" pours 10 m³/s for the first twenty seconds, two metres wide, then draws.
/// "press" takes metres in place of a rate. Times are in seconds of the land's own clock.
/// </summary>
public sealed class LandScript
{
    private enum Verb { Pour, Draw, Press }

    private readonly record struct Deed(Verb Verb, float X, float Y, float Radius, float Amount, float From, float To);

    private readonly List<Deed> _acts = [];

    public static LandScript Parse(string text)
    {
        var script = new LandScript();
        foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] halves = part.Split('@');
            string[] head = halves[0].Split(':');
            float[] n = Numbers(head[1], ',');
            float[] time = halves.Length > 1 ? Numbers(halves[1], '-') : [0f, float.MaxValue];
            script._acts.Add(new Deed(Enum.Parse<Verb>(head[0], ignoreCase: true), n[0], n[1], n[2], n[3], time[0], time[1]));
        }
        return script;

        static float[] Numbers(string list, char separator) =>
            list.Split(separator).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
    }

    /// <summary>The first pour that is due now, if there is one: where, and how much in m³ a second. For whoever draws it.</summary>
    public (float X, float Y, float Flow)? PouringNow(Land land)
    {
        float now = land.Grid.Steps * land.Grid.Settings.StepSeconds;
        foreach (Deed a in _acts) if (a.Verb == Verb.Pour && now >= a.From && now < a.To) return (a.X, a.Y, a.Amount);
        return null;
    }

    /// <summary>Does whatever is due before the land's next step.</summary>
    public void Act(Land land)
    {
        float now = land.Grid.Steps * land.Grid.Settings.StepSeconds;
        foreach (Deed a in _acts)
        {
            if (now < a.From || now >= a.To) continue;
            if (a.Verb == Verb.Pour) land.Pour(a.X, a.Y, a.Radius, land.PerStep(a.Amount));
            else if (a.Verb == Verb.Draw) land.Draw(a.X, a.Y, a.Radius, land.PerStep(a.Amount));
            else land.Press(a.X, a.Y, a.Radius, a.Amount);
        }
    }
}
