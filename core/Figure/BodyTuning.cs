namespace SecretGame.Core.Figure;

/// <summary>
/// How moving feels: every number of it, in one place. Metres, seconds, and slopes as rise over run. What depends on weight is given for
/// somebody with none, with half of all they can carry, and with all of it.
///
/// The rule behind the numbers: light is quick, high and slippery, heavy is slow, low and sure. Light goes over things and heavy goes up them.
/// Neither may ever be stuck, and neither may be better at everything.
/// </summary>
public sealed record BodyTuning
{
    // ---- on the ground ---------------------------------------------------------------------------------

    /// <summary>The fastest run on level ground.</summary>
    public ByWeight Run { get; init; } = new(10f, 7.6f, 4.9f);
    /// <summary>How quickly it gets going, m/s².</summary>
    public ByWeight Speeding { get; init; } = new(62f, 58f, 30f);
    /// <summary>How quickly it stops when nothing is asked of it. The light one slides on a little, the heavy one is planted.</summary>
    public ByWeight Stopping { get; init; } = new(50f, 60f, 68f);
    /// <summary>How quickly speed above a run is lost, such as after a slip.</summary>
    public ByWeight Calming { get; init; } = new(9f, 16f, 26f);
    /// <summary>How fast it turns to where it is going, radians a second.</summary>
    public ByWeight Turning { get; init; } = new(20f, 15f, 9f);
    /// <summary>The steepest slope it can walk up, and stand on. The heavy one digs its feet in.</summary>
    public ByWeight Grip { get; init; } = new(1.05f, 1.6f, 3.2f);
    /// <summary>On anything steeper it slides down. How much of that speed it loses in a second by dragging its feet.</summary>
    public float Dragging { get; init; } = 0.9f;
    /// <summary>On a slope as steep as that, how much of its speed is left.</summary>
    public float Uphill { get; init; } = 0.4f;
    /// <summary>How long it can scramble up something steeper before it has to stand on good ground again.</summary>
    public ByWeight Breath { get; init; } = new(0.34f, 0.44f, 0.7f);
    /// <summary>How fast it goes up then, along the face.</summary>
    public ByWeight Scramble { get; init; } = new(7.5f, 5.6f, 3f);
    /// <summary>
    /// The ground is judged over this far to every side, as feet and legs would even it out. A step that is lower than a leg therefore is only a slope.
    /// </summary>
    public float Stride { get; init; } = 0.32f;
    /// <summary>How hard it keeps to ground that falls away, m/s². The light one flies off the crest of a hill.</summary>
    public ByWeight Stick { get; init; } = new(20f, 85f, 240f);
    /// <summary>With this much air under its feet it is no longer on the ground.</summary>
    public float Off { get; init; } = 0.3f;

    // ---- jumping, hanging and falling ------------------------------------------------------------------

    /// <summary>How high the longest jump goes.</summary>
    public ByWeight Jump { get; init; } = new(4.7f, 3.3f, 1.7f);
    /// <summary>What pulls it down while it rises.</summary>
    public ByWeight Rising { get; init; } = new(14f, 23f, 36f);
    /// <summary>So many times more if the button is let go: a short press is a small jump.</summary>
    public float Cut { get; init; } = 2.6f;
    /// <summary>What pulls it down as it falls, and the fastest it falls.</summary>
    public ByWeight Falling { get; init; } = new(17f, 32f, 50f);
    public ByWeight Fastest { get; init; } = new(12f, 30f, 60f);
    /// <summary>The same while it hangs: the button is still held, and it rises no faster than <see cref="HangFrom"/>.</summary>
    public ByWeight Hanging { get; init; } = new(4.2f, 11f, 34f);
    public ByWeight HangFastest { get; init; } = new(2.3f, 7f, 40f);
    public float HangFrom { get; init; } = 2f;
    /// <summary>How well it can be steered in the air, m/s², and how fast it goes there.</summary>
    public ByWeight AirSpeeding { get; init; } = new(26f, 20f, 10f);
    public ByWeight AirSpeed { get; init; } = new(10f, 8.2f, 5.4f);
    /// <summary>Nobody leaps with all that weight without bending their knees first.</summary>
    public ByWeight Crouch { get; init; } = new(0f, 0f, 0.055f);
    /// <summary>For so long after the ground is gone a jump still counts.</summary>
    public float Grace { get; init; } = 0.11f;
    /// <summary>It also counts as long as somebody who never jumped is no higher than this over the ground.</summary>
    public float Hop { get; init; } = 0.7f;
    /// <summary>A button pressed this long too early still counts.</summary>
    public float Early { get; init; } = 0.14f;
    /// <summary>A jump off a steep face goes this much less high, and so fast away from it.</summary>
    public float Kick { get; init; } = 0.82f;
    public float KickAway { get; init; } = 3.6f;

    // ---- slipping and gliding --------------------------------------------------------------------------

    /// <summary>How far a slip goes, how long it takes, and how soon after it there can be another.</summary>
    public ByWeight SlipFar { get; init; } = new(7.8f, 5.4f, 3.3f);
    public ByWeight SlipSeconds { get; init; } = new(0.44f, 0.35f, 0.31f);
    public ByWeight SlipRest { get; init; } = new(0.12f, 0.18f, 0.34f);
    /// <summary>
    /// Held on after a slip it glides, and goes by the slope alone. What pulls it depends on its weight, so whoever is heavy on the way
    /// down and light on the way up gains speed at every hill.
    /// </summary>
    public ByWeight GlidePull { get; init; } = new(8f, 19f, 36f);
    public ByWeight GlideDrag { get; init; } = new(0.55f, 0.75f, 1.1f);
    /// <summary>Drag of the air, per metre. Together with the pull it sets how fast a long slope can make it.</summary>
    public float GlideAir { get; init; } = 0.022f;
    public ByWeight GlideTurning { get; init; } = new(3.4f, 2.6f, 1.7f);
    public float GlideSlowest { get; init; } = 2f;

    // ---- slamming --------------------------------------------------------------------------------------

    /// <summary>It gathers itself for a moment, so that everybody can see what is coming. Then it goes straight down.</summary>
    public ByWeight SlamGather { get; init; } = new(0.13f, 0.16f, 0.20f);
    public ByWeight SlamSpeed { get; init; } = new(20f, 38f, 62f);
    /// <summary>For so long after it has hit it stays down, unless it jumps or slips out of it after the first part.</summary>
    public ByWeight SlamRest { get; init; } = new(0.14f, 0.24f, 0.42f);
    public float SlamHeld { get; init; } = 0.35f;
    /// <summary>Lower than this it is no slam, only a stamp.</summary>
    public float SlamFrom { get; init; } = 0.7f;

    // ---- in the fluid ----------------------------------------------------------------------------------

    /// <summary>How deep it sinks in. The fluid is weight itself, so somebody without any stands on it, and somebody full of it walks along the bed.</summary>
    public ByWeight Draft { get; init; } = new(0.07f, 0.8f, 5f);
    /// <summary>How much of its hold on the ground it keeps while it floats, and how much speed is left when it wades up to its chest.</summary>
    public float Afloat { get; init; } = 0.4f;
    public float Wading { get; init; } = 0.55f;

    public static readonly BodyTuning Default = new();
}
