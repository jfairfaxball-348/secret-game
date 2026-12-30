using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Bots;

/// <summary>What can be made out below the falling figure, from left to right.</summary>
public readonly record struct Hollows(float Across, Imprint Left, Imprint Middle, Imprint Right);

/// <summary>A newcomer. Give it only visible choices. No access to a land, voyage,
/// timers, future positions, hidden opponents, goals or a path planner.</summary>
public sealed partial class Stranger
{
    private readonly Imprint _likes;
    public Stranger(int taste)
    {
        if (taste is < 0 or >= 243) throw new ArgumentOutOfRangeException(nameof(taste));
        int sort = (97 * taste + 22) % 243;
        for (int i = 0; i < Imprint.Parts; i++, sort /= 3) _likes = _likes.With(i, 1 + sort % 3);
    }

    public Wish Steer(Hollows seen)
    {
        for (int i = 0; i < Imprint.Parts; i++)
        {
            if (seen.Left[i] == seen.Right[i]) continue;
            float want = seen.Left[i] == _likes[i] ? -1f : seen.Middle[i] == _likes[i] ? 0f : 1f;
            float direction = want - seen.Across;
            return Math.Abs(direction) < 0.095f ? default : new Wish(new Vector2(Math.Sign(direction), 0));
        }
        return default;
    }
}
