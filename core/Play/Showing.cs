using System.Numerics;
using System.Runtime.InteropServices;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;

namespace SecretGame.Core.Play;

/// <summary>
/// A short scene of a figure that does one thing, over and over, seen from the side. It says what a button is for without a word. Nothing in it is drawn by
/// hand: the figure is simply played on a small level place, and its outline is kept. If the thing is done to somebody, there is somebody else.
/// </summary>
public sealed class Showing
{
    public const int PerSecond = 30;
    private const int StepsPerPicture = 4;

    /// <summary>All that is to be known of one picture besides the limbs.</summary>
    /// <param name="Along">How far the figure has come, in metres.</param>
    /// <param name="Above">How high it is above the ground.</param>
    /// <param name="Struck">For how many seconds it has been down after a slam, or -1.</param>
    /// <param name="Pool">How much fluid lies before it, 0 to 1.</param>
    /// <param name="Runs">How much of it runs between the hand and the pool, 0 to 1.</param>
    /// <param name="Hand">Where its right hand is, as limbs are given.</param>
    /// <param name="Off">How far from the middle of the picture it stands, in metres.</param>
    /// <param name="Bob">Where that is which it swings, from the middle of the picture and up from the ground, and how large. It is not to be seen if that is 0.</param>
    /// <param name="Sees">How much it has turned to somebody on purpose, 0 to 1.</param>
    public readonly record struct Picture(float Along, float Above, float Weight, float Struck, float Pool, float Runs, Vector2 Hand, float Off = 0f, Vector2 Bob = default, float Size = 0f, float Sees = 0f);

    private sealed class Level(float high) : IGround
    {
        public bool Has(float x, float z) => true;
        public float GroundAt(float x, float z) => high;
        public float DepthAt(float x, float z) => 0f;
    }

    private const int PerPicture = 2 * (Outline.Parts - Outline.OfPour);
    private readonly List<Vector4> _limbs = [], _others = [];
    private readonly List<Picture> _pictures = [];

    public int Pictures => _pictures.Count;
    public Picture this[int picture] => _pictures[picture];

    /// <summary>
    /// Two for each limb. Along the way and up from the feet, in metres; then how thick at the first, and how full at the second.
    /// </summary>
    public ReadOnlySpan<Vector4> Limbs(int picture) => CollectionsMarshal.AsSpan(_limbs).Slice(picture * PerPicture, PerPicture);

    /// <summary>The same for somebody else, from the middle of the picture and up from the ground. Nothing if there is nobody.</summary>
    public ReadOnlySpan<Vector4> Other(int picture) => _others.Count == 0 ? default : CollectionsMarshal.AsSpan(_others).Slice(picture * PerPicture, PerPicture);

    /// <summary>Acts that a figure can show. The others have no scene.</summary>
    public static bool Can(Act act) => act is Act.Up or Act.Down or Act.Left or Act.Right or Act.Jump or Act.Slip or Act.Heavy or Act.Pour or Act.Draw or Act.Strike or Act.Focus;

    /// <summary>When the button goes down, and for how long, in seconds from the first picture on. Nothing for what is held all the time.</summary>
    public static ReadOnlySpan<(float At, float For)> Presses(Act act) => act switch
    {
        Act.Jump => Jumps,
        Act.Slip => Slips,
        Act.Heavy => Slams,
        Act.Pour or Act.Draw => Hands,
        Act.Strike => Strikes,
        Act.Depths => Turns,
        Act.Focus => Turns,
        _ => default,
    };

    private static readonly (float, float)[] Jumps = [(0.3f, 0.6f)], Slips = [(0.45f, 0.25f)], Slams = [(0.68f, 0.27f)], Hands = [(0.35f, 1.65f)], Turns = [(0.55f, 0.25f)];
    /// <summary>Three in a row, as fast as they follow on each other.</summary>
    private static readonly (float At, float For)[] Strikes = [(0.35f, 0.12f), (0.70f, 0.12f), (1.05f, 0.12f)];

    public Showing(Act act)
    {
        if (act is Act.Strike or Act.Focus) Meet(act);
        else Alone(act);
    }

    private void Alone(Act act)
    {
        var ground = new Level(0f);
        var body = new Body { Weight = act switch { Act.Heavy => 0.85f, Act.Pour => 0.9f, Act.Draw => 0.08f, _ => 0.3f } };
        var bearing = new Bearing();
        var cord = new Cord();
        Pose rest = bearing.Build.Rest();
        float top = rest[Joint.Crown].Y + 0.25f;
        body.Drop(new Vector3(0f, 0.01f, 0f), facing: 0f);
        for (int i = 0; i < 10; i++) body.Step(default, ground);
        bearing.Begin(body, ground);
        cord.Begin(body, bearing.Pose);

        float all = act switch { Act.Jump => 2.5f, Act.Heavy => 2.7f, Act.Slip => 1.9f, Act.Pour or Act.Draw => 2.8f, _ => 1.6f };
        const float before = 1.2f;
        float struck = -1f, pool = act == Act.Draw ? 1f : 0f;
        Span<Vector4> limbs = stackalloc Vector4[2 * Outline.Parts];
        int steps = (int)((before + all) * PerSecond) * StepsPerPicture;
        for (int i = 0; i < steps; i++)
        {
            float t = i * Body.StepSeconds - before, since = t - Body.StepSeconds;
            bool At(float when) => t >= when && since < when;
            bool runs = act is not (Act.Pour or Act.Draw or Act.Heavy);
            var (held, pressed) = (Deeds.None, Deeds.None);
            switch (act)
            {
                case Act.Jump:
                    if (At(0.35f)) pressed |= Deeds.Jump;
                    if (t is >= 0.35f and < 1.45f) held |= Deeds.Jump;
                    break;
                case Act.Slip:
                    if (At(0.5f)) pressed |= Deeds.Slip;
                    break;
                case Act.Heavy:
                    if (At(0.25f)) pressed |= Deeds.Jump;
                    if (t is >= 0.25f and < 0.8f) held |= Deeds.Jump;
                    if (At(0.72f)) pressed |= Deeds.Heavy;
                    break;
            }
            body.Step(new Wish(runs ? Vector2.UnitY : Vector2.Zero, held, pressed), ground);
            float flows = act is Act.Pour or Act.Draw && t is > 0.4f and < 2.0f ? 1f : 0f;
            if (flows > 0f)
            {
                float much = Body.StepSeconds / 1.6f * (act == Act.Pour ? 1f : -1f);
                pool += much;
                body.Weight -= much * 0.8f;
            }
            Vector3 low = body.At + new Vector3(0f, 0.42f, 0.42f);
            bearing.Stooping += ((act == Act.Draw ? flows : 0f) - bearing.Stooping) / 12f;
            float reach = act == Act.Pour ? bearing.Reaching[1].Share + (flows - bearing.Reaching[1].Share) / 12f : bearing.Stooping;
            bearing.Reaching[1] = act == Act.Pour ? (bearing.Pose[Joint.ShoulderR] + new Vector3(0f, 0.10f, 0.54f), reach) : (low + new Vector3(-0.17f, 0f, 0f), reach);
            bearing.Reaching[0] = (low + new Vector3(0.17f, 0f, 0f), act == Act.Draw ? reach : 0f);
            bearing.Step(body, ground);
            cord.Step(body, bearing.Pose, ground);
            if ((body.Tidings & Tidings.Slammed) != 0) struck = 0f;
            else if (struck >= 0f) struck += Body.StepSeconds;
            if (t < 0f || i % StepsPerPicture != 0) continue;
            Outline.Write(bearing.Pose, rest, -0.20f + (top + 0.20f) * body.Weight, cord.At, limbs);
            Keep(_limbs, limbs, body.At);
            _pictures.Add(new Picture(body.At.Z, body.At.Y, body.Weight, struck, Math.Clamp(pool, 0f, 1f), flows * Math.Clamp(reach * 2f - 1f, 0f, 1f), Flat(bearing.Pose[Joint.FingersR] - body.At)));
        }
    }

    /// <summary>
    /// With somebody else, who only stands there. Struck, they lose what is in them, blow by blow, and with nothing left they fall upwards. Turned to, they are always in front.
    /// </summary>
    private void Meet(Act act)
    {
        const float high = 6f, before = 0.8f;
        bool strikes = act == Act.Strike;
        // From the middle of the picture: where the one stands who does it, and where the other.
        float from = strikes ? -1.05f : -0.62f, to = strikes ? 1.15f : 1.02f, all = strikes ? 2.9f : 4.2f;
        var grid = new FlowGrid(32, 32, new FlowSettings());
        for (int i = 0; i < grid.Ground.Length; i++) grid.Ground[i] = high;
        var play = new Playing(new Land(grid), 0f, from, weight: 0.42f, facing: strikes ? 0f : 2.1f);
        Somebody who = play.Who;
        var ground = new Level(high);
        var other = new Body { Weight = 0.60f };
        var its = new Bearing();
        Cord cord = new(), itsCord = new();
        Pose rest = its.Build.Rest();
        float top = rest[Joint.Crown].Y + 0.25f, sees = 0f;
        other.Drop(new Vector3(0f, high + 0.01f, to), facing: MathF.PI);
        for (int i = 0; i < 10; i++) other.Step(default, ground);
        its.Begin(other, ground);
        cord.Begin(who.Body, who.Bearing.Pose);
        itsCord.Begin(other, its.Pose);
        var limbs = new Vector4[2 * Outline.Parts];
        int struck = -1, blows = 0, step = 0, steps = (int)((before + all) * PerSecond) * StepsPerPicture;
        float halts = 0f;
        while (step < steps)
            play.Let(() =>
            {
                float t = step * Body.StepSeconds - before, since = t - Body.StepSeconds;
                Deeds pressed = Deeds.None;
                foreach (var (at, _) in Presses(act)) if (t >= at && since < at) pressed = strikes ? Deeds.Strike : Deeds.Focus;
                // Once turned to somebody, they go away and come back, and never turn their back.
                Vector2 way = strikes || t < 1.1f ? default : new Vector2(0f, t < 1.6f ? -0.30f : t is > 2.4f and < 3.0f ? 0.25f : 0f);
                Watch(step, t);
                who.Others.Clear();
                if (other.Stance != Stance.Cast) who.Others.Add(new Other(0, other.At, other.Speed, Somebody.Wide, Somebody.Tall, true, play.Exchange));
                step++;
                return new Wish(way, pressed, pressed);
            });

        // What is there after the last step, with the other one's next.
        void Watch(int now, float t)
        {
            if (halts > 0f) halts -= Body.StepSeconds;
            else
            {
                other.Step(default, ground);
                its.Reeling = MathF.Max(0f, its.Reeling - Body.StepSeconds / 0.30f);
                its.Step(other, ground);
                itsCord.Step(other, its.Pose, ground);
            }
            cord.Step(who.Body, who.Bearing.Pose, ground);
            Vector3 away = other.At - who.Body.At;
            if (strikes && struck != who.Swing.Count && other.Stance != Stance.Cast && who.Swing.Finds(new Vector2(away.X, away.Z), Somebody.Wide, away.Y, away.Y + Somebody.Tall, who.Body.Facing))
            {
                struck = who.Swing.Count;
                halts = 0.06f;
                who.Halt(halts);
                other.Weight -= 0.30f;
                if (++blows < 3)
                {
                    var thrown = new Vector3(0f, 0f, 1.9f);
                    other.Stumble(thrown);
                    its.Flinch(thrown * 2.2f);
                    its.Reeling = 1f;
                }
                else { other.Weight = 0f; other.CastOff(); }
            }
            sees += ((who.Heeds >= 0 ? 1f : 0f) - sees) * 0.045f;
            if (t < 0f || now % StepsPerPicture != 0) return;
            var middle = new Vector3(0f, high, 0f);
            Outline.Write(who.Bearing.Pose, rest, -0.20f + (top + 0.20f) * who.Body.Weight, cord.At, limbs);
            Keep(_limbs, limbs, who.Body.At);
            Outline.Write(its.Pose, rest, -0.20f + (top + 0.20f) * other.Weight, itsCord.At, limbs);
            Keep(_others, limbs, middle);
            _pictures.Add(new Picture(who.Body.At.Z - from, who.Body.At.Y - high, who.Body.Weight, -1f, 0f, 0f, Flat(who.Bearing.Pose[Joint.FingersR] - who.Body.At),
                Flat(who.Body.At - middle).X, Round(who.Swing.Bob - middle), who.Swing.Busy ? who.Swing.Size : 0f, sees));
        }
    }

    private static void Keep(List<Vector4> to, ReadOnlySpan<Vector4> limbs, Vector3 middle)
    {
        for (int k = 0; k < PerPicture; k++) to.Add(new Vector4(Flat(new Vector3(limbs[k].X, limbs[k].Y, limbs[k].Z) - middle), 0f, limbs[k].W));
    }

    /// <summary>For what goes round them on a line, as if it were seen a little from above as well. Otherwise it would only go to and fro.</summary>
    private static Vector2 Round(Vector3 at) => Flat(at) + new Vector2(0f, 0.17f * at.X);

    /// <summary>From the side, and a little from in front, so that both arms and both legs can be seen.</summary>
    private static Vector2 Flat(Vector3 at) => new(at.Z * 0.94f - at.X * 0.34f, at.Y);
}
