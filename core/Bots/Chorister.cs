using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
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

    private Vector2 _safe;

    /// <summary>Whoever has fallen over the rim comes back above the place where they last stood, as in play.</summary>
    private void Back()
    {
        if (play.Who.Body.Lost > 0f) play.Arrive(_safe.X, _safe.Y, 0f);
        else if (play.Who.Body.OnGround) _safe = At;
    }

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
            Back();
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

    private House? _beside;
    private float _blow = -99f;

    /// <summary>
    /// Comes down hard beside one of them, again and again until it is what it was, and then goes on to the next. The uppermost comes first, for fluid takes the voice along and never back up.
    /// The heavier it is, the more of them hear it. Deep fluid that lies over them keeps them as they are, so between two blows it is drawn off and thrown away.
    /// </summary>
    private void Hush()
    {
        float Level(Vector2 at) => play.Seen.GroundAt(at.X, at.Y) + play.Seen.DepthAt(at.X, at.Y);
        House bank = _beside is { Sings: true } same ? same : play.Fray.Silts.Banks.Where(b => b.Sings).MaxBy(b => Level(b.Pool))!;
        if (bank != _beside || Vector2.Distance(At, bank.Home) > 6.4f)
        {
            (_beside, _blow) = (bank, -99f);
            if (Spot(bank) is not { } spot || !_bot.Go(spot, 1f, 25f)) { _bot.Wait(1f); return; }
        }
        if (play.Seconds - _blow > 9f)
        {
            if (play.Exchange.Weight < 0.8f) _bot.Draw(play.Seen.DepthAt(bank.Home.X, bank.Home.Y) > 0.2f ? bank.Home : bank.Pool, 1f, 2f);
            _bot.Slam();
            // If that was what they were asking for they only nod.
            _blow = bank.Hushed || !bank.Sings ? play.Seconds : -99f;
        }
        else if (play.Seen.DepthAt(bank.Home.X, bank.Home.Y) <= 0.35f) _bot.Wait(0.5f);
        else if (play.Exchange.Weight < 0.9f) _bot.Draw(bank.Home, 1f, 2.5f);
        else _bot.Pour(At + 7f * Vector2.Normalize(At - bank.Home + new Vector2(0.01f, 0f)), 2.5f);
    }

    /// <summary>The nearest place on foot beside a bank, a dry one if there is any, away from its pool, for a blow throws fluid about.</summary>
    private Vector2? Spot(House bank)
    {
        Reach reach = new Scout(play.Land).For(play.Exchange.Weight);
        float[] ways = reach.Ways(reach.Near(At, 6f), false, out _);
        int best = -1;
        float least = 200f;
        for (int i = 0; i < ways.Length; i++)
        {
            if (ways[i] >= least || !reach.Stands(i) || reach.Middle(i) is var at && (Vector2.Distance(at, bank.Home) > 5.4f || Vector2.Distance(at, bank.Pool) < 2.4f)) continue;
            float far = ways[i] + (play.Seen.DepthAt(at.X, at.Y) < 0.05f ? 0f : 60f);
            if (far < least) (least, best) = (far, i);
        }
        return best < 0 ? null : reach.Middle(best);
    }

    /// <summary>For so many seconds it does what it came for.</summary>
    public void Go(float seconds)
    {
        float until = play.Seconds + seconds;
        var hands = new Cantor();
        while (play.Seconds < until)
        {
            Back();
            House? bank = play.Fray.Silts.Banks.Where(b => b.Sings).MinBy(b => Vector2.DistanceSquared(b.Home, At));
            switch (how)
            {
                case Answer.Holds when bank != null:
                    Hush();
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
