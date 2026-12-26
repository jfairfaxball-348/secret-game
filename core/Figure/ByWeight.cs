namespace SecretGame.Core.Figure;

/// <summary>
/// A number that depends on how heavy somebody is: its value at no weight, at half of all they can carry, and at all of it. In between it
/// runs smoothly through the three, without a kink and without ever going beyond its neighbours, so that a little more weight always
/// makes a little difference and never the wrong way.
/// </summary>
public readonly record struct ByWeight(float Light, float Middle, float Heavy)
{
    public float At(float weight)
    {
        float w = Math.Clamp(weight, 0f, 1f), first = Middle - Light, second = Heavy - Middle;
        // How steeply it passes through the middle: flat if it turns back there.
        float across = first * second > 0f ? 2f * first * second / (first + second) : 0f;
        return w < 0.5f ? Curve(Light, Middle, End(first, across), across, 2f * w) : Curve(Middle, Heavy, across, End(second, across), 2f * w - 1f);
    }

    private static float End(float rise, float across)
    {
        float end = 1.5f * rise - 0.5f * across;
        return end * rise <= 0f ? 0f : end;
    }

    private static float Curve(float a, float b, float leaves, float arrives, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return a * (2f * t3 - 3f * t2 + 1f) + leaves * (t3 - 2f * t2 + t) + b * (3f * t2 - 2f * t3) + arrives * (t3 - t2);
    }
}
