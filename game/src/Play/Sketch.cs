using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;
using SecretGame.Core.Play;
using Num2 = System.Numerics.Vector2;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.Play;

/// <summary>Draws what an act does, with a few strokes on a line that is the ground. It says without a word what a button is for.</summary>
public sealed class Sketch
{
    /// <summary>What is full of weight is drawn as thick as it is, and what is empty with a thin line.</summary>
    private const float Thin = 0.030f;

    private readonly Dictionary<Act, Showing> _showings = [];

    /// <summary>Plays every act once, which takes a moment. Do it while loading.</summary>
    public Sketch()
    {
        foreach (Act[] deed in Choosing.Deeds) if (Showing.Can(deed[0])) _showings[deed[0]] = new Showing(deed[0]);
    }

    /// <summary>How long it takes until it begins again, in seconds. A little time to rest is part of it.</summary>
    private float Lasts(Act act) => _showings.TryGetValue(act, out Showing? showing) ? (float)showing.Pictures / Showing.PerSecond + (act is Act.Up ? 0f : 0.7f) : 3f;

    /// <summary>The moment at which it can best be seen what happens, for a picture that stands still.</summary>
    public float Telling(Act act) => act switch
    {
        Act.Up => 0.4f,
        Act.Jump => 0.72f,
        Act.Slip => 0.64f,
        Act.Heavy => Struck(act) + 0.10f,
        Act.Pour or Act.Draw => 1.3f,
        // Just before it gets there.
        Act.Strike => 0.50f,
        Act.Focus => 1.45f,
        _ => 0f,
    };

    public static void Fitting(Pen pen, Vector2 foot, float metre, bool absorb, float t)
    {
        Vector2 At(float x, float y) => foot + metre * new Vector2(x, -y);
        Vector2 hand = At(0.62f, 1.16f);
        pen.Ring(At(0, 1.78f), 0.12f * metre, 2.7f);
        pen.Line(At(0, 1.63f), At(0, 0.88f), 5);
        pen.Path([At(-0.16f, 0), At(0, 0.88f), At(0.22f, 0.03f)], 3);
        pen.Path([At(-0.3f, 0.9f), At(0, 1.48f), hand], 3);
        Vector2 end = absorb ? At(0, 1.28f) : hand;
        var hook = At(1.12f, 1.68f).Lerp(end, t);
        float scale = metre * (absorb ? 1 - t : 1f);
        if (scale > 1)
        {
            pen.Ring(hook, 0.142f * scale, 3);
            pen.Path([hook + scale * new Vector2(0.1f, -0.1f), hook + scale * new Vector2(0.26f, -0.3f),
                hook + scale * new Vector2(0.27f, 0.18f)], 3);
        }
        if (absorb)
            for (int i = 0; i < 6; i++)
                pen.Dot(end.Lerp(hook, i / 6f) + Vector2.FromAngle(i * 2.4f) * (t * 0.13f * metre), 1 + 2 * t);
    }

    private float Struck(Act act)
    {
        Showing showing = _showings[act];
        for (int i = 0; i < showing.Pictures; i++) if (showing[i].Struck >= 0f) return (float)i / Showing.PerSecond;
        return 0f;
    }

    /// <summary>Which picture is to be seen at a time. As long as it is the same, nothing needs to be drawn again.</summary>
    public int Picture(Act act, float time)
    {
        int picture = (int)(time % Lasts(act) * Showing.PerSecond);
        return _showings.TryGetValue(act, out Showing? showing) ? Math.Min(picture, showing.Pictures - 1) : picture;
    }

    /// <param name="foot">Where the feet of somebody who stands there would be.</param>
    /// <param name="metre">How large a metre is drawn.</param>
    public void Draw(in Pen pen, Act act, int picture, Vector2 foot, float metre, Invitation target = Invitation.None)
    {
        float line = MathF.Max(metre * Thin, 1.6f);
        if (act == Act.Depths)
        {
            Vector2 centre = foot - Vector2.Down * metre;
            float open = Mathf.SmoothStep(0.55f, 1.3f, picture / (float)Showing.PerSecond);
            pen.Ring(centre, metre * 0.23f, line);
            for (int k = 0; k < Watershed.Ways; k++)
            {
                Vector2 way = Watershed.Axis(k).Out();
                Vector2 a = centre + way * (0.23f * metre), b = centre + way * (0.78f * metre);
                pen.Line(a, b, line);
                pen.Ring(b, metre * 0.11f, line);
                if (k == 1 || k == 5) pen.Dot(a.Lerp(b, open), 0.085f * metre);
            }
            return;
        }
        if (act == Act.Gear)
        {
            Fitting(pen, foot, metre, false, picture == 0 ? 1 : Mathf.SmoothStep(0.1f, 0.64f, picture / (2f * Showing.PerSecond)));
            return;
        }
        if (act == Act.Pause)
        {
            // Everything stands still: two strokes that stand on the ground.
            foreach (float x in (ReadOnlySpan<float>)[-0.32f, 0.32f]) pen.Line(foot + new Vector2(x, -0.22f) * metre, foot + new Vector2(x, -1.75f) * metre, metre * 0.17f);
            return;
        }
        if (!_showings.TryGetValue(act, out Showing? showing))
        {
            DrawEye(pen, picture, foot, metre, line);
            return;
        }
        Showing.Picture now = showing[picture];
        if (target is Invitation.Fill or Invitation.Lift or Invitation.Drain or Invitation.Drench)
        {
            foot.X -= 1.3f * metre;
            DrawTransfer(pen, target, now, picture, foot, metre, line);
            DrawLimbs(pen, showing.Limbs(picture), foot, metre, line);
            return;
        }
        float up = now.Above * metre;
        if (act is Act.Up or Act.Slip or Act.Jump)
        {
            // The ground goes by below it, because it stays in the middle.
            const float every = 1.15f, wide = 1.5f;
            for (float x = -wide + every - Mathf.PosMod(now.Along, every); x < wide; x += every)
                pen.Line(foot + new Vector2(x * metre, 0.12f * metre), foot + new Vector2((x + 0.22f) * metre, 0.12f * metre), line);
        }
        ReadOnlySpan<Num4> other = showing.Other(picture);
        if (!other.IsEmpty)
        {
            DrawLimbs(pen, other, foot, metre, line);
            if (now.Size > 0f) DrawBob(pen, showing, picture, foot, metre, line);
            if (now.Sees > 0.02f) DrawFrame(pen, showing, picture, foot, metre, line);
        }
        // What lies there is flat and thick in the middle.
        if (now.Pool > 0.02f)
        {
            float half = 0.52f * MathF.Sqrt(now.Pool), at = 1.12f;
            pen.Line(foot + new Vector2(at - half, -0.035f) * metre, foot + new Vector2(at + half, -0.035f) * metre, 0.07f * metre);
            pen.Line(foot + new Vector2(at - half * 0.5f, -0.07f) * metre, foot + new Vector2(at + half * 0.5f, -0.07f) * metre, 0.10f * metre * MathF.Sqrt(now.Pool));
        }
        if (now.Runs > 0.05f)
        {
            // From the hand in a bow down to the middle of it, or up from there.
            var hand = new Vector2(now.Hand.X, -now.Hand.Y);
            var pool = new Vector2(1.12f, -0.06f);
            Vector2 last = hand, bend = act == Act.Pour ? new Vector2(pool.X, hand.Y - 0.12f) : new Vector2(hand.X + 0.18f, -0.02f);
            for (int i = 1; i <= 7; i++)
            {
                float t = i / 7f;
                Vector2 next = hand.Lerp(bend, t).Lerp(bend.Lerp(pool, t), t);
                pen.Line(foot + last * metre, foot + next * metre, (0.075f + 0.02f * MathF.Sin((picture * 0.9f + i) * 1.7f)) * metre * now.Runs);
                last = next;
            }
        }
        if (now.Struck >= 0f)
        {
            // It has broken the ground.
            float share = Mathf.Clamp(now.Struck / 0.12f, 0f, 1f);
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Vector2 a = foot + new Vector2(side * 0.30f, 0.07f) * metre, b = foot + new Vector2(side * (0.30f + 0.42f * share), 0.24f * share + 0.02f) * metre, c = foot + new Vector2(side * (0.30f + 0.80f * share), 0.09f) * metre, d = foot + new Vector2(side * (0.30f + 1.20f * share), 0.22f * share) * metre;
                pen.Line(a, b, line * 1.5f);
                pen.Line(b, c, line * 1.3f);
                pen.Line(c, d, line);
            }
        }
        DrawLimbs(pen, showing.Limbs(picture), foot + new Vector2(now.Off * metre, -up), metre, line);
    }

    // The same little scene as in the pause, with the receiving end of the stream in view.
    // Follow the widening of the stroke to see which way it runs.
    private void DrawTransfer(in Pen pen, Invitation target, Showing.Picture now, int picture, Vector2 foot, float metre, float line)
    {
        bool pours = target is Invitation.Fill or Invitation.Drench;
        float wet = now.Pool, high = 1.15f * (1f - Mathf.SmoothStep(0.16f, 0.84f, wet));
        Vector2 there = foot + new Vector2(2.62f, -high) * metre;
        Vector2 into = there - new Vector2(0f, 1.03f * metre);
        if (target is Invitation.Fill or Invitation.Lift)
        {
            Vector2 neck = into - new Vector2(0f, 0.38f * metre);
            pen.Line(neck, there with { Y = foot.Y - 3f * metre }, line);
            foreach (float dir in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var rim = into + new Vector2(dir * 0.41f, 0f) * metre;
                pen.Path([neck, rim, there + new Vector2(dir * 0.65f, 0f) * metre, there], line * 1.3f);
            }
            pen.Line(into - Vector2.Right * 0.41f * metre, into + Vector2.Right * 0.41f * metre, line);
            for (int i = 1; i <= 8 * wet; i++)
            {
                var centre = there - new Vector2(0f, i * 0.117f * metre);
                var across = new Vector2((0.52f - i * 0.028f) * metre, 0f);
                pen.Line(centre - across, centre + across, 0.125f * metre);
            }
        }
        else
        {
            // The second silhouette gains or loses the very weight leaving or entering the first.
            var other = _showings[pours ? Act.Draw : Act.Pour];
            DrawLimbs(pen, other.Limbs(picture), there, metre, line);
        }
        if (now.Runs <= 0.05f) return;
        Vector2 hand = On(now.Hand, foot, metre);
        Vector2 bend = new((hand.X + into.X) * 0.5f, MathF.Min(hand.Y, into.Y) - 0.72f * metre);
        Vector2 last = hand;
        for (int i = 1; i <= 14; i++)
        {
            float t = i / 14f;
            Vector2 next = hand.Lerp(bend, t).Lerp(bend.Lerp(into, t), t);
            float surge = MathF.Pow(MathF.Max(0f, MathF.Cos((pours ? t : 1f - t) * Mathf.Tau - picture * 0.36f)), 4f);
            pen.Line(last, next, metre * now.Runs * (0.04f + 0.12f * surge));
            last = next;
        }
    }

    private static Vector2 On(Num2 at, Vector2 foot, float metre) => foot + new Vector2(at.X, -at.Y) * metre;

    /// <summary>What is swung on a line, and the way it has just come.</summary>
    private static void DrawBob(in Pen pen, Showing showing, int picture, Vector2 foot, float metre, float line)
    {
        const int trail = 4;
        Showing.Picture now = showing[picture];
        Vector2 bob = On(now.Bob, foot, metre), next = bob;
        for (int i = 1; i <= trail && picture - i >= 0 && showing[picture - i].Size > 0f; i++)
        {
            Vector2 last = On(showing[picture - i].Bob, foot, metre);
            // Only what is quick leaves one.
            if ((last - next).Length() < 0.10f * metre) break;
            pen.Line(last, next, MathF.Max(0.8f * now.Size * metre * (1f - i / (trail + 1f)), 1.2f));
            next = last;
        }
        pen.Line(On(now.Hand, foot + new Vector2(now.Off, -now.Above) * metre, metre), bob, line);
        pen.Dot(bob, MathF.Max(now.Size * metre, 1.5f * line));
    }

    /// <summary>A frame that closes in on both of them.</summary>
    private static void DrawFrame(in Pen pen, Showing showing, int picture, Vector2 foot, float metre, float line)
    {
        Showing.Picture now = showing[picture];
        float other = 0f, open = 1f - now.Sees;
        foreach (Num4 end in showing.Other(picture)) other = MathF.Max(other, end.X);
        float left = now.Off - 0.42f - 0.7f * open, right = other + 0.20f + 0.7f * open, top = 2.20f + 0.4f * open;
        const float corner = 0.34f;
        foreach (float x in (ReadOnlySpan<float>)[-1f, 1f])
            foreach (float y in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Vector2 at = foot + new Vector2(x < 0f ? left : right, y < 0f ? -top : -0.20f) * metre;
                pen.Line(at, at - new Vector2(x * corner * metre, 0f), line * 1.4f * MathF.Min(now.Sees * 3f, 1f));
                pen.Line(at, at - new Vector2(0f, y * corner * metre), line * 1.4f * MathF.Min(now.Sees * 3f, 1f));
            }
    }

    private static void DrawLimbs(in Pen pen, ReadOnlySpan<Num4> limbs, Vector2 foot, float metre, float line)
    {
        // The head is a ring, and here one that always faces whoever looks. From the side nobody would know it.
        Num4 chin = limbs[2 * Outline.OfBones], crown = limbs[2 * Outline.OfBones + 3];
        Vector2 head = foot + new Vector2(chin.X + crown.X, -chin.Y - crown.Y) * 0.5f * metre;
        float round = metre * 0.135f;
        pen.Ring(head, round, MathF.Max(line, metre * 0.055f * Mathf.Clamp(limbs[2 * Outline.OfBones + 1].W, 0f, 1f)));
        for (int i = 0; i + 1 < limbs.Length; i += 2)
        {
            if (i / 2 is >= Outline.OfBones and < Outline.OfBones + Outline.OfRing) continue;
            Num4 from = limbs[i], to = limbs[i + 1];
            Vector2 a = foot + new Vector2(from.X, -from.Y) * metre, b = foot + new Vector2(to.X, -to.Y) * metre;
            // Nothing is in the ring.
            if (from.W <= 0f || !Outside(ref a, b, head, round) || !Outside(ref b, a, head, round)) continue;
            pen.Line(a, b, MathF.Max(line, metre * 2f * from.W * Mathf.Clamp(to.W, 0f, 1f)));
        }
    }

    /// <summary>Moves an end that lies in a circle to its edge, towards the other end.</summary>
    /// <returns>False if there is nothing left of it.</returns>
    private static bool Outside(ref Vector2 end, Vector2 other, Vector2 middle, float radius)
    {
        if (end.DistanceSquaredTo(middle) >= radius * radius) return true;
        if (other.DistanceSquaredTo(middle) <= radius * radius) return false;
        // Halving is exact enough for a few pixels.
        Vector2 inside = end, outside = other;
        for (int i = 0; i < 7; i++)
        {
            Vector2 half = (inside + outside) * 0.5f;
            if (half.DistanceSquaredTo(middle) < radius * radius) inside = half;
            else outside = half;
        }
        end = outside;
        return true;
    }

    /// <summary>Somebody who stands still in a frame, and the frame wanders.</summary>
    private void DrawEye(in Pen pen, int picture, Vector2 foot, float metre, float line)
    {
        float t = (float)picture / Showing.PerSecond / 3f * Mathf.Tau;
        Vector2 middle = foot + new Vector2(0.42f * MathF.Sin(t), -1.10f + 0.16f * MathF.Sin(2f * t)) * metre, half = new Vector2(1.10f, 0.80f) * metre;
        const float corner = 0.34f;
        foreach (float x in (ReadOnlySpan<float>)[-1f, 1f])
            foreach (float y in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Vector2 at = middle + new Vector2(half.X * x, half.Y * y);
                pen.Line(at, at - new Vector2(x * corner * metre, 0f), line * 1.4f);
                pen.Line(at, at - new Vector2(0f, y * corner * metre), line * 1.4f);
            }
        DrawLimbs(pen, _showings[Act.Draw].Limbs(0), foot, metre, line);
    }
}
