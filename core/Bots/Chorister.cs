using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>What somebody makes of those who are one: brings them about and lets them be, holds them where they are, or answers them.</summary>
public enum Answer { LetsBe, Holds, Joins }

/// <summary>Floods a bank on any land and then does one of three things. Hands and feet do all of it, and nothing tells it which is right.</summary>
public sealed class Chorister(Playing play, Answer how, ulong seed = 1)
{
    private readonly Tinker _bot = new(play, seed) { Scout = new Scout(play.Land) };
    public List<string> Diary => _bot.Diary;
    private Choir Choir => play.Fray.Silts.Choir;
    private Vector2 At => new(play.Who.Body.At.X, play.Who.Body.At.Z);

    private bool Fill()
    {
        for (int n = 0; n < 2 && play.Exchange.Weight < 0.9f; n++)
        {
            if (new Scout(play.Land).Well(At, play.Exchange.Weight, 0.4f, n * 3f) is not { } well) return false;
            _bot.Go(well, 2f, 30f);
            _bot.Draw(well, 1f, 9f);
        }
        return play.Exchange.Weight > 0.5f;
    }

    private void Near(Vector2 to, float far)
    {
        Vector2 off = At - to;
        if (off.Length() > far + 1.5f) _bot.Go(to + Vector2.Normalize(off + new Vector2(0.1f, 0f)) * far, 1.5f, 30f);
    }

    /// <summary>Pours over the nearest banks until one of them is under. Returns whether there is one that sings.</summary>
    public bool Begin(float patience = 110f)
    {
        float until = play.Seconds + patience;
        var scout = new Scout(play.Land);
        while (Choir.Houses == 0 && play.Seconds < until)
        {
            House? bank = play.Fray.Silts.Banks.Where(b => scout.Far(At, b.Home, play.Exchange.Weight) < 70f)
                .MinBy(b => Vector2.Distance(b.Home, At) - 12f * play.Seen.DepthAt(b.Home.X, b.Home.Y));
            if (bank == null) { _bot.Wait(4f); continue; }
            for (int n = 0; n < 3 && Choir.Houses == 0 && play.Seconds < until; n++)
            {
                if (!Fill()) break;
                Near(bank.Home, 4f);
                _bot.Pour(bank.Home, 2.6f);
            }
            for (int i = 0; i < 12 && Choir.Houses == 0; i++) _bot.Wait(1f);
        }
        return Choir.Houses > 0;
    }

    /// <summary>For so many seconds it does what it came for.</summary>
    public void Go(float seconds)
    {
        float until = play.Seconds + seconds;
        var hands = new Cantor();
        while (play.Seconds < until)
        {
            House? bank = play.Fray.Silts.Banks.Where(b => b.Sings).MinBy(b => Vector2.DistanceSquared(b.Home, At));
            switch (how)
            {
                case Answer.Holds when bank != null:
                    // Out of their pool, and away with it, where nobody lives.
                    Near(bank.Pool, 4f);
                    _bot.Draw(bank.Pool, 1f, 5f);
                    if (play.Exchange.Weight > 0.9f && new Scout(play.Land).Brim(At, play.Exchange.Weight) is { } rim && _bot.Go(rim, 1f, 25f))
                    {
                        Vector2 off = play.Seen.Inwards(rim.X, rim.Y);
                        _bot.Pour(rim - off * 6f, 3f);
                    }
                    break;
                case Answer.Joins when bank != null && !play.Who.Sings:
                    Near(Vector2.Lerp(bank.Home, bank.Pool, 0.5f), 4f);
                    for (int i = 0; i < 20 * 30 && !play.Who.Sings; i++) play.Let(() => hands.Decide(play.Fray));
                    break;
                default:
                    _bot.Wait(1f);
                    break;
            }
        }
    }
}
