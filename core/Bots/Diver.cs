using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>Steers for one of the three visible lands. Looks out for the next rock, and goes round it.</summary>
public static class Diver
{
    /// <summary>
    /// Leaves from the ground with almost nothing to think about. For timing complete journeys, including the bot.
    /// Looks for an open run to an edge, jumping on the way. Empties if it still hasn't got out after six seconds.
    /// </summary>
    public static Func<Fray, Wish> Leave(float after)
    {
        int steps = 0;
        Vector2 along = default;
        return fray =>
        {
            Somebody who = fray.Who;
            Body body = who.Body;
            if (steps == 0 && !body.OnGround) return default;
            if (++steps * Body.StepSeconds < after) return default;
            if (body.Lost > 0f) return default;
            if (along == default || steps % 48 == 0)
            {
                IGround land = who.Ground;
                Vector2 from = new(body.At.X, body.At.Z);
                float best = float.MaxValue;
                for (int k = 0; k < 40; k++)
                {
                    var (sin, cos) = MathF.SinCos(MathF.Tau * k / 40f);
                    Vector2 way = new(sin, cos);
                    float hill = 0f;
                    for (float d = 0.8f; d < 80f; d += 0.8f)
                    {
                        Vector2 at = from + way * d;
                        if (land.Has(at.X, at.Y))
                        {
                            hill = Math.Max(hill, land.GroundAt(at.X, at.Y) - body.At.Y);
                            continue;
                        }
                        float cost = d + MathF.Max(0, hill - 1.1f) * 3f - Vector2.Dot(way, body.Level) * 0.4f;
                        if (cost < best) (best, along) = (cost, way);
                        break;
                    }
                }
            }
            Deeds jump = body.OnGround && steps % 32 == 0 ? Deeds.Jump : Deeds.None;
            return new Wish(along, jump, jump, Pour: steps * Body.StepSeconds > after + 6f ? 1f : 0f);
        };
    }

    public static Wish Decide(Dive dive, int side, bool fill = false)
    {
        Vector2 move = dive.Below(side) - dive.At;
        if (!dive.Caught)
        {
            for (int i = dive.First; i < dive.Stones.Length; i++)
            {
                var stone = dive.Stones[i];
                float ahead = stone.Down - dive.Down;
                if (ahead > dive.Speed * 1.7f + 8f) break;
                Vector2 off = dive.At - stone.At;
                if (ahead < -stone.Radius || off.Length() > stone.Radius + 12f) continue;
                move = new Vector2(0f, off.Y < 0f ? -16f : 16f);
                break;
            }
        }
        return new Wish(move / MathF.Max(13f, move.Length()), Draw: fill ? 1f : 0f);
    }
}
