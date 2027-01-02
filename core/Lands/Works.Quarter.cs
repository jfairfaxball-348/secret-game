using System.Numerics;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>Two more that only make sense where weight leans towards weight.</summary>
internal sealed partial class Works
{
    /// <summary>One so heavy that everything about it goes to it. The form says where it stands.</summary>
    public void Anchor(Vector2 at, float holds, float full)
    {
        // All of them have the same proportions, more or less.
        float size = MathF.Cbrt(holds / 4.4f), high = canvas.HighAt(at);
        bool small = holds < 30f;
        if (!small) canvas.To(at, size + 0.9f, 2.2f, (x, z) => high + 0.12f * Rough(x, z, 3f, noise + 81, 2), noise + 82);
        canvas.Harden(at, size + 1f, 2f, 4f);
        int first = Things.Count;
        Things.Add(new Thing(at, size, 1.35f * size, holds, full, Turn()));
        if (!small) Note(Work.Anchor, at, size + 3.4f, size, first);
    }

    private bool Held() => Sized(6.6f, 5f, 2.2f, 0.36f, 2.6f, Hold, 0.11f);

    private void Hold(Vector2 at, float size, Site site)
    {
        // Hardly a hollow at all, and open to where it goes down. Above everything in it would run off there.
        float steep = Math.Clamp(site.Steep, 0.11f, 0.17f);
        Vector2 up = -site.Down, stands = at + up * 0.34f * size;
        canvas.Around(at, size + 2.4f, (i, x, z, away) =>
        {
            float share = 1f - Ease(size - 1.2f, size + 2.2f, away), climbs = (x - at.X) * up.X + (z - at.Y) * up.Y;
            float floor = site.High + steep * climbs + 0.1f * Rough(x, z, 4f, noise + 83, 2) - 0.25f * (1f - Ease(0f, size, away));
            canvas.High[i] += (floor - canvas.High[i]) * share;
            if (Length(x - stands.X, z - stands.Y) < 0.82f * size) canvas.Level[i] = MathF.Max(canvas.Level[i], canvas.High[i] + 1.5f);
        });
        canvas.Harden(at, size + 2f, 1.5f, 3f);
        // A little comes all the time, for some of it always gets away.
        canvas.Springs.Add((stands + 0.4f * size * new Vector2(-up.Y, up.X), 1f, 0.55f));
        Drain(at - up * (size + 1.2f), 3f, 2f, 0.5f, 0.1f, null, 0.03f);
        int first = Things.Count;
        Things.Add(new Thing(stands, 2.35f, 3.3f, 64f, 1f, Turn()));
        Note(Work.Held, at, size + 2.2f, size, first, stands);
    }
}
