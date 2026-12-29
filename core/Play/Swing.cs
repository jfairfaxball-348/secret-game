using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Play;

/// <summary>How far somebody is with whatever they are striking with.</summary>
public enum Stage { Gathers, Flies, Rests }

/// <summary>
/// The plumb at somebody's hip, when they strike with it. Their weight runs down the line into it, so that it is small, quick and far away with a light one and large, slow and near
/// with a heavy one. It goes back first, then round, and then home. Where it is decides whom it finds, so what is seen is what is so.
/// </summary>
public sealed partial class Swing(FightTuning tuning)
{
    private const float Dt = Body.StepSeconds;
    /// <summary>From how high up it is swung, over the feet, and how high up it goes round.</summary>
    public const float Shoulder = 1.32f, Level = 1.02f;

    private SweepTuning _t = tuning.Across;
    private float _weight, _since, _ended = 9f, _asked;
    private Sweep _last;
    private bool _rang;

    public Sweep Now { get; private set; }
    public Stage Stage { get; private set; }
    public bool Busy => Now != Sweep.None;
    public SweepTuning Tuning => _t;
    /// <summary>How far it is with this stage, 0 to 1.</summary>
    public float Share { get; private set; }
    /// <summary>How heavy whoever swings it was when it began.</summary>
    public float Weight => _weight;
    /// <summary>One more with every sweep, so that nobody is struck by the same one twice.</summary>
    public int Count { get; private set; }
    /// <summary>It began to fly in this step, or came down.</summary>
    public bool Flew { get; private set; }
    public bool Fell { get; private set; }
    /// <summary>Something let it bounce back.</summary>
    public bool Rang => _rang;

    /// <summary>How far round it is: from straight ahead to the left if it is level, and from straight ahead upwards if it is upright. Where it was a step before.</summary>
    public float Turn { get; private set; }
    public float Before { get; private set; }
    /// <summary>How far out it is, from the middle of whoever swings it, in metres, and how large.</summary>
    public float Out { get; private set; }
    public float Size { get; private set; }
    /// <summary>Whether it goes round upright.</summary>
    public bool Upright => Now is Sweep.Over or Sweep.Wheel;
    /// <summary>Where it is in the world.</summary>
    public Vector3 Bob { get; private set; }

    public void Begin()
    {
        (Now, _last, _ended, _asked, _rang, Flew, Fell) = (Sweep.None, Sweep.None, 9f, 0f, false, false, false);
    }

    /// <summary>A strike is asked for. It counts for a little while.</summary>
    public void Ask() => _asked = tuning.Early;

    /// <summary>Whether what they are doing can be cut short by something else.</summary>
    public bool Yields => !Busy || Stage == Stage.Gathers && Now != Sweep.Over || Stage == Stage.Gathers && Share < 0.5f || Stage == Stage.Rests && Share >= tuning.Cuts;

    /// <summary>Something else has cut it short.</summary>
    public void Stop()
    {
        if (!Busy) return;
        (_last, _ended, Now) = (Now, 0f, Sweep.None);
    }

    /// <summary>It found something that it does not go into, and goes back where it came from.</summary>
    public void Ring()
    {
        if (!Busy || Stage != Stage.Flies) return;
        _rang = true;
        Enter(Stage.Rests);
    }

    /// <summary>Whether a sweep begins now, if one was asked for.</summary>
    public bool Takes(Body body)
    {
        if (_asked <= 0f || Busy && !(Stage == Stage.Rests && Share >= tuning.Cuts)) return false;
        return body.Stance != Stance.Slam && body.Down <= 0f;
    }

    /// <summary>Begins the one that fits what they are doing.</summary>
    public void Strike(Body body)
    {
        Sweep last = Busy ? Now : _ended < tuning.Follows ? _last : Sweep.None, next = last switch { Sweep.Across or Sweep.Out => Sweep.Back, Sweep.Back => Sweep.Round, _ => Sweep.Across };
        if (!body.OnGround) next = Sweep.Wheel;
        else if (body.Stance is Stance.Slip or Stance.Glide) next = Sweep.Out;
        Start(next, body.Weight);
    }

    public void Start(Sweep sweep, float weight)
    {
        (Now, _weight, _asked, _rang) = (sweep, weight, 0f, false);
        _t = tuning.Of(sweep);
        Count++;
        Enter(Stage.Gathers);
        (Turn, Before) = (From(sweep), From(sweep));
    }

    private void Enter(Stage stage) => (Stage, _since, Share) = (stage, 0f, 0f);

    private float Seconds => (Stage switch { Stage.Gathers => _t.Gathers, Stage.Flies => _t.Flies, _ => _t.Rests }).At(_weight);

    /// <summary>Whoever swings it stands still for a moment, and so does it.</summary>
    public void Quiet() => (Flew, Fell, Before) = (false, false, Turn);

    /// <summary>One step of the body's clock. "faces" is where they are turned, in radians.</summary>
    public void Step(Vector3 feet, float faces, float floor)
    {
        (Flew, Fell) = (false, false);
        _asked = MathF.Max(0f, _asked - Dt);
        Before = Turn;
        if (!Busy) { _ended += Dt; return; }
        _since += Dt;
        float all = Seconds;
        if (_since >= all)
        {
            float over = _since - all;
            if (Stage == Stage.Rests) { (_last, _ended, Now) = (Now, 0f, Sweep.None); return; }
            if (Stage == Stage.Flies) Fell = true;
            else Flew = true;
            Enter(Stage == Stage.Gathers ? Stage.Flies : Stage.Rests);
            _since = over;
        }
        Share = Math.Clamp(_since / Seconds, 0f, 1f);
        Move();
        Place(feet, faces, floor);
    }

    // ---- where it is -----------------------------------------------------------------------------------

    private static float From(Sweep sweep) => sweep switch { Sweep.Across => -2.35f, Sweep.Back => 2.35f, Sweep.Round => -2.2f, Sweep.Out => 0f, Sweep.Over => 2.75f, _ => 3.4f };
    private static float To(Sweep sweep) => sweep switch { Sweep.Across => 1.45f, Sweep.Back => -1.45f, Sweep.Round => 5.3f, Sweep.Out => 0f, Sweep.Over => -0.62f, _ => -3.0f };

    private void Move()
    {
        float from = From(Now), to = To(Now), reach = _t.Reach.At(_weight), full = tuning.Bob.At(_weight);
        switch (Stage)
        {
            case Stage.Gathers:
                // Back first, and weight runs into it.
                float back = 1f - (1f - Share) * (1f - Share);
                Turn = from * (0.45f + 0.55f * back) + (Upright ? 0f : 0.10f * from * MathF.Sin(MathF.PI * back));
                Out = 0.35f + (Now == Sweep.Out ? 0f : 0.55f * back);
                Size = 0.05f + (full - 0.05f) * back;
                break;
            case Stage.Flies:
                float eased = Now is Sweep.Over ? Share * Share * (1.6f - 0.6f * Share) : 0.5f - 0.5f * MathF.Cos(MathF.PI * MathF.Min(1f, 0.12f + 0.88f * Share)) - 0.035f * (1f - Share);
                Turn = from + (to - from) * eased;
                Out = Now == Sweep.Out ? 0.35f + (reach - 0.35f) * MathF.Sin(0.5f * MathF.PI * Share) : 0.9f + (reach - 0.9f) * MathF.Min(1f, 2.4f * Share);
                Size = full;
                break;
            default:
                float home = Share * Share * (3f - 2f * Share), kept = 1f - home;
                if (_rang) Turn += (from * 0.5f - Turn) * 0.05f;
                else if (Now != Sweep.Over) Turn += (to - from) * 0.05f * kept * kept * Dt * 60f * 0.35f;
                // What has come down over the head lies there for a moment, and is pulled in then.
                if (Now == Sweep.Over) kept = 1f - Smooth(0.35f, 1f, Share);
                Out = 0.3f + (MathF.Min(Out, reach) - 0.3f) * (Now == Sweep.Over ? 1f : 0.95f);
                Out = MathF.Min(Out, 0.3f + (reach - 0.3f) * kept);
                Size = 0.05f + (full - 0.05f) * kept;
                break;
        }
    }

    private void Place(Vector3 feet, float faces, float floor)
    {
        if (Upright)
        {
            var (sin, cos) = MathF.SinCos(Turn);
            var ahead = new Vector3(MathF.Sin(faces), 0f, MathF.Cos(faces));
            Bob = feet + new Vector3(0f, Shoulder + sin * Out, 0f) + ahead * (cos * Out);
            if (Now == Sweep.Over && Bob.Y < floor + Size * 0.6f) Bob = Bob with { Y = floor + Size * 0.6f };
            return;
        }
        // Low at the back, and a little lower on the far side, so that it does not look like something on a table.
        float a = faces + Turn, tilt = MathF.Cos(Turn) * 0.12f * (Now == Sweep.Back ? -1f : 1f);
        Bob = feet + new Vector3(MathF.Sin(a) * Out, Level + tilt * Out - (Stage == Stage.Flies ? 0f : 0.25f * (1f - Out / 3f)), MathF.Cos(a) * Out);
    }

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    // ---- whom it finds ---------------------------------------------------------------------------------

    /// <summary>Whether it goes through somebody in this step: so far from whoever swings it and so far aside, and as high up as that over their feet.</summary>
    /// <param name="to">From the middle of whoever swings it, along x and z.</param>
    /// <param name="wide">How wide they are, and from how high to how high they reach, over the feet of whoever swings it.</param>
    public bool Finds(Vector2 to, float wide, float low, float high, float faces)
    {
        if (!Busy || Stage != Stage.Flies) return false;
        float away = to.Length(), aside = away > 1e-3f ? MathF.IEEERemainder(MathF.Atan2(to.X, to.Y) - faces, MathF.Tau) : 0f;
        switch (Now)
        {
            case Sweep.Over: return false;
            case Sweep.Out:
                float along = away * MathF.Cos(aside), off = away * MathF.Abs(MathF.Sin(aside));
                return along > -wide && along - wide < Out + Size && off < wide + Size + 0.35f && low < Level + 0.9f && high > Level - 0.9f;
            case Sweep.Wheel:
                off = away * MathF.Abs(MathF.Sin(aside));
                var from = new Vector2(0f, Shoulder);
                Vector2 near = Vector2.Clamp(from, new Vector2(away * MathF.Cos(aside) - wide, low), new Vector2(away * MathF.Cos(aside) + wide, high));
                return off < wide + Size + 0.5f && (near - from).Length() < Out + Size;
            default:
                if (away - wide > Out + Size || low > Level + 0.95f || high < Level - 0.95f) return false;
                if (away < wide + 0.45f) return true;
                float half = MathF.Asin(MathF.Min(1f, (wide + Size) / away)), least = MathF.Min(Before, Turn) - half, most = MathF.Max(Before, Turn) + half;
                for (float at = aside - MathF.Tau; at < most; at += MathF.Tau) if (at >= least) return true;
                return false;
        }
    }
}
