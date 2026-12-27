using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Lands;

/// <summary>
/// What a land is made of: how thick its soft and hard beds are, how they lie, and how much of that shows in the shape of the ground. Soft earth makes gentle slopes and hard beds
/// make steps, as in every land that has been worn for long.
/// </summary>
internal sealed class Rock
{
    /// <summary>How thick the soft beds and the hard ones are, in metres, from and to.</summary>
    public (float From, float To) Soft = (1.5f, 3.2f), Hard = (0.6f, 1.3f);
    /// <summary>How hard the hard ones are. Soft earth is 1.</summary>
    public (float From, float To) Hardness = (5f, 12f);
    /// <summary>Hard beds that lie where the form needs them, by their heights in the stack. If there are any, no others lie within a metre of them.</summary>
    public readonly List<(float From, float To)> Caps = [];
    /// <summary>Added to a height to find its place in the stack, by place. Beds dip where this rises.</summary>
    public Func<float, float, float> Bend = (_, _) => 0f;
    /// <summary>0 to 1: how much the beds show in the shape of the ground.</summary>
    public float Shows = 0.6f;
    /// <summary>How much tougher or weaker the rock is from one place to the next.</summary>
    public float Knots = 0.55f;

    /// <summary>How much steeper hard beds stand than the slope they lie in.</summary>
    private const float Steeper = 4f;

    public void Lay(float[] hardness, Rng rng)
    {
        const float band = Layers.Band;
        int Bands((float From, float To) thick) => Math.Max(1, (int)MathF.Round(rng.Range(thick.From, thick.To) / band));
        for (int at = 0; at < hardness.Length;)
        {
            for (int n = Bands(Soft); n > 0 && at < hardness.Length; n--) hardness[at++] = rng.Range(0.8f, 1.1f);
            float hard = rng.Range(Hardness.From, Hardness.To);
            for (int n = Bands(Hard); n > 0 && at < hardness.Length; n--) hardness[at++] = hard;
        }
        if (Caps.Count == 0) return;
        const int clear = (int)(1f / band);
        foreach (var (from, to) in Caps)
            for (int i = Math.Max(0, (int)(from / band) - clear); i < Math.Min(hardness.Length, (int)(to / band) + clear); i++) hardness[i] = rng.Range(0.8f, 1.1f);
        foreach (var (from, to) in Caps)
        {
            float hard = rng.Range(Hardness.From, Hardness.To);
            for (int i = Math.Max(0, (int)MathF.Round(from / band)); i < Math.Min(hardness.Length, (int)MathF.Round(to / band)); i++) hardness[i] = hard;
        }
    }

    /// <summary>
    /// For every place in the stack where the ground ends up that would have been there without any beds, in bands. A soft bed and the hard one over it take as much room together as before,
    /// but the hard one gets a small part of the slope only.
    /// </summary>
    public static float[] Steps(float[] hardness)
    {
        const float hard = 3f;
        var steps = new float[hardness.Length + 1];
        for (int from = 0; from < hardness.Length;)
        {
            int top = from;
            while (top < hardness.Length && hardness[top] < hard) top++;
            int to = top;
            while (to < hardness.Length && hardness[to] >= hard) to++;
            float soft = to - from - (to - top) / Steeper;
            for (int i = from; i < to; i++)
            {
                float gone = i - from;
                steps[i] = gone < soft ? from + gone * (top - from) / MathF.Max(soft, 1e-3f) : top + (gone - soft) * Steeper;
            }
            from = to;
        }
        steps[^1] = hardness.Length;
        return steps;
    }

    /// <summary>The height of the ground at a place that would be so high without any beds.</summary>
    public float Stepped(float[] steps, float high, float bend, float share)
    {
        float at = Math.Clamp((high + bend) / Layers.Band, 0f, steps.Length - 1.001f);
        int i = (int)at;
        float stepped = (steps[i] + (steps[i + 1] - steps[i]) * (at - i)) * Layers.Band - bend;
        return high + (stepped - high) * Shows * share;
    }
}
