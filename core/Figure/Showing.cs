using System.Numerics;
using SecretGame.Core.Hands;

namespace SecretGame.Core.Figure;

/// <summary>
/// A short scene of a figure that does one thing, over and over, seen from the side. It says what a button is for without a word. Nothing in it is drawn by
/// hand: the figure is simply played on a small level place, and its outline is kept.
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
    public readonly record struct Picture(float Along, float Above, float Weight, float Struck, float Pool, float Runs, Vector2 Hand);

    private sealed class Level : IGround
    {
        public bool Has(float x, float z) => true;
        public float GroundAt(float x, float z) => 0f;
        public float DepthAt(float x, float z) => 0f;
    }

    private const int PerPicture = 2 * (Outline.Parts - Outline.OfPour);
    private readonly List<Vector4> _limbs = [];
    private readonly List<Picture> _pictures = [];

    public int Pictures => _pictures.Count;
    public Picture this[int picture] => _pictures[picture];

    /// <summary>
    /// Two for each limb. Along the way and up from the feet, in metres; then how thick at the first, and how full at the second.
    /// </summary>
    public ReadOnlySpan<Vector4> Limbs(int picture) => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_limbs).Slice(picture * PerPicture, PerPicture);

    /// <summary>Acts that a figure can show. The others have no scene.</summary>
    public static bool Can(Act act) => act is Act.Up or Act.Down or Act.Left or Act.Right or Act.Jump or Act.Slip or Act.Heavy or Act.Pour or Act.Draw;

    public Showing(Act act)
    {
        var ground = new Level();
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
            for (int k = 0; k < PerPicture; k++) _limbs.Add(new Vector4(Flat(new Vector3(limbs[k].X, limbs[k].Y, limbs[k].Z) - body.At), 0f, limbs[k].W));
            _pictures.Add(new Picture(body.At.Z, body.At.Y, body.Weight, struck, Math.Clamp(pool, 0f, 1f), flows * Math.Clamp(reach * 2f - 1f, 0f, 1f), Flat(bearing.Pose[Joint.FingersR] - body.At)));
        }
    }

    /// <summary>From the side, and a little from in front, so that both arms and both legs can be seen.</summary>
    private static Vector2 Flat(Vector3 at) => new(at.Z * 0.94f - at.X * 0.34f, at.Y);
}
