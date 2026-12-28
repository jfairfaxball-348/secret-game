using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>Steers for one of the three visible lands. Looks out for the next rock, and goes round it.</summary>
public static class Diver
{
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
