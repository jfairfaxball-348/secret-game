using SecretGame.Core.Figure;

namespace SecretGame.Core.Play;

/// <summary>What can be done with a plumb on a line.</summary>
public enum Sweep
{
    None,
    /// <summary>From the right to the left, back again, and then all the way round: one after the other, if they are asked for in time.</summary>
    Across, Back, Round,
    /// <summary>Straight ahead, out of a slip.</summary>
    Out,
    /// <summary>Over the head and down in front.</summary>
    Over,
    /// <summary>Upright and all the way round, in the air.</summary>
    Wheel,
}

/// <summary>One sweep: how long each part of it takes, and what it does to whoever is in its way.</summary>
/// <param name="Gathers">Seconds until it flies, and how long it flies and rests.</param>
/// <param name="Reach">How far from the middle of whoever swings it the bob gets, in metres.</param>
/// <param name="Loss">What it knocks out of somebody, in m³, if it goes all the way in.</param>
/// <param name="Push">How fast that makes somebody of middling weight, in m/s, and how fast upwards.</param>
/// <param name="Weight">How much of what whoever swings it carries is behind it, 0 to 1.</param>
/// <param name="Stops">For how long both of them stand still when it finds somebody, in seconds.</param>
public sealed record SweepTuning(ByWeight Gathers, ByWeight Flies, ByWeight Rests, ByWeight Reach, ByWeight Loss, ByWeight Push, ByWeight Lift, float Weight, ByWeight Stops, bool Heavy = false);

/// <summary>What one kind of foe is like. What it does is in its own file.</summary>
/// <param name="Holds">How much it could carry, in m³, and how full it is at first, 0 to 1.</param>
/// <param name="Lifts">With less in it than this share it can no longer stay on the ground.</param>
/// <param name="Walks">How fast it goes, in m/s, by how full it is, and how fast it turns, in radians a second.</param>
/// <param name="Gathers">Seconds during which everybody can see what it is about to do, by how full it is.</param>
/// <param name="Flies">How long the blow itself takes, and for how long it can do nothing afterwards.</param>
/// <param name="Reach">How far from its middle the blow gets, in metres.</param>
/// <param name="Iron">What is behind its blow even if there is nothing in it, in m³.</param>
public sealed record FoeTuning(float Holds, float Full, float Lifts, float Wide, float Tall, ByWeight Walks, ByWeight Turns, ByWeight Gathers, float Flies, ByWeight Rests, float Reach, ByWeight Loss, ByWeight Push, float Lift, float Iron, bool Heavy = false);

/// <summary>
/// How fighting goes: every number of it, in one place. Metres, seconds, and m³ of what everybody carries, for there is nothing else to lose.
///
/// The rule behind the numbers holds for everybody. What a blow does depends on how much is behind it, against how much there is in whoever it finds. So whoever is heavy hardly notices
/// what throws the light ones across the land. Whoever is emptied is cast off, and whoever is brimful breaks. Nobody may be beaten by doing one thing over and over.
/// </summary>
public sealed record FightTuning
{
    // ---- one rule for everybody ------------------------------------------------------------------------

    /// <summary>How much of a blow goes in, at the least. The rest rings off.</summary>
    public float Least { get; init; } = 0.04f;
    /// <summary>How steeply that falls when there is less behind a blow than there is in whoever it finds.</summary>
    public float Steep { get; init; } = 1.5f;
    /// <summary>If less than this goes in, whatever struck bounces back.</summary>
    public float Rings { get; init; } = 0.3f;
    /// <summary>Whoever is fuller than this breaks when something heavy finds them, if as much of what is in them is behind it as that.</summary>
    public float Brimful { get; init; } = 0.92f;
    public float Breaks { get; init; } = 0.7f;
    /// <summary>What is behind a blow with the plumb even if nothing is in it, in m³.</summary>
    public float Lead { get; init; } = 6f;

    /// <summary>How much of a blow with so much behind it goes into somebody who holds so much, 0 to 1.</summary>
    public float Bites(float behind, float content) => Math.Clamp(MathF.Pow(behind / MathF.Max(content, 1f), Steep), Least, 1f);

    /// <summary>How much faster or slower than somebody with half of all they can carry a push makes whoever holds so much, in m³.</summary>
    public float Thrown(float content) => 1.25f / (0.35f + 0.043f * MathF.Max(content, 0f));

    // ---- whoever is played -----------------------------------------------------------------------------

    public SweepTuning Across { get; init; } = new(new(0.055f, 0.10f, 0.21f), new(0.10f, 0.13f, 0.19f), new(0.14f, 0.20f, 0.36f), new(3.0f, 2.75f, 2.5f), new(1.8f, 2.8f, 4.8f), new(2.4f, 3.4f, 4.6f), new(0f, 0f, 0f), 0.5f, new(0.035f, 0.055f, 0.085f));
    public SweepTuning Back { get; init; } = new(new(0.045f, 0.08f, 0.17f), new(0.10f, 0.13f, 0.19f), new(0.14f, 0.20f, 0.36f), new(3.0f, 2.75f, 2.5f), new(1.8f, 2.8f, 4.8f), new(2.4f, 3.4f, 4.6f), new(0f, 0f, 0f), 0.5f, new(0.035f, 0.055f, 0.085f));
    public SweepTuning Round { get; init; } = new(new(0.09f, 0.14f, 0.26f), new(0.19f, 0.24f, 0.32f), new(0.24f, 0.32f, 0.50f), new(3.4f, 3.1f, 2.8f), new(3.0f, 4.8f, 7.8f), new(4.6f, 6.6f, 8.5f), new(4.5f, 5f, 4.5f), 0.7f, new(0.06f, 0.085f, 0.12f));
    public SweepTuning Out { get; init; } = new(new(0.02f, 0.04f, 0.08f), new(0.09f, 0.10f, 0.13f), new(0.18f, 0.24f, 0.36f), new(4.6f, 4.2f, 3.6f), new(2.4f, 3.8f, 6.2f), new(4.6f, 6f, 7.5f), new(1f, 1f, 1f), 0.6f, new(0.045f, 0.065f, 0.095f));
    public SweepTuning Over { get; init; } = new(new(0.20f, 0.28f, 0.42f), new(0.09f, 0.11f, 0.13f), new(0.24f, 0.32f, 0.48f), new(2.3f, 2.2f, 2.1f), new(4f, 7.5f, 13f), new(3.5f, 5f, 6f), new(0f, 0f, 0f), 1f, new(0.06f, 0.09f, 0.14f), Heavy: true);
    public SweepTuning Wheel { get; init; } = new(new(0.03f, 0.05f, 0.10f), new(0.17f, 0.20f, 0.26f), new(0.10f, 0.13f, 0.2f), new(2.6f, 2.5f, 2.4f), new(1.8f, 2.8f, 4.8f), new(2.5f, 3.5f, 4.5f), new(4f, 4f, 3f), 0.5f, new(0.035f, 0.055f, 0.08f));

    public SweepTuning Of(Sweep sweep) => sweep switch { Sweep.Across => Across, Sweep.Back => Back, Sweep.Round => Round, Sweep.Out => Out, Sweep.Over => Over, _ => Wheel };

    /// <summary>How wide the bob is, as a radius in metres.</summary>
    public ByWeight Bob { get; init; } = new(0.075f, 0.17f, 0.31f);
    /// <summary>How far round the place where it comes down over the head it is felt, and how wide a slam is.</summary>
    public ByWeight Cracks { get; init; } = new(0.8f, 1.2f, 1.8f);
    public ByWeight SlamWide { get; init; } = new(1.6f, 2.5f, 3.8f);
    public ByWeight SlamLoss { get; init; } = new(4f, 10f, 18f);
    /// <summary>A strike that is asked for this long too early still counts, and so long after one sweep the next still follows on.</summary>
    public float Early { get; init; } = 0.22f;
    public float Follows { get; init; } = 0.30f;
    /// <summary>How much of its rest has to be over before the next one, or anything else, can cut it short.</summary>
    public float Cuts { get; init; } = 0.30f;
    /// <summary>How fast they can run while it gathers and flies, as a share of the usual, and how fast they step towards whoever they mean.</summary>
    public ByWeight Runs { get; init; } = new(0.75f, 0.45f, 0.25f);
    public ByWeight Steps { get; init; } = new(11f, 8f, 4.5f);
    /// <summary>How far off somebody may be, beyond the reach of a sweep, and how far aside, in radians, for it to turn to them by itself.</summary>
    public float Minds { get; init; } = 2.2f;
    public float Aside { get; init; } = 1.3f;

    /// <summary>What a slip leaves behind, in m³, and at the most as a share of all there is.</summary>
    public float Sheds { get; init; } = 0.6f;
    public float ShedsShare { get; init; } = 0.2f;
    /// <summary>For so long at the beginning of a slip nothing finds them. What they left stands there for nearly as long, and whoever strikes that is cheated, and open.</summary>
    public float Slips { get; init; } = 0.26f;
    public float Cheats { get; init; } = 0.22f;
    /// <summary>How long whoever was cheated stands open, and how much of what they could hold that costs them, 0 to 1.</summary>
    public float Open { get; init; } = 1.5f;
    public float OpenLoss { get; init; } = 0.07f;

    /// <summary>For how long a blow takes their feet from under them, and for how long nothing can find them again.</summary>
    public ByWeight Reels { get; init; } = new(0.46f, 0.30f, 0.16f);
    public float Mercy { get; init; } = 0.75f;
    /// <summary>With no more in them than that they have nothing, in m³.</summary>
    public float Nothing { get; init; } = 0.25f;

    /// <summary>How fast they draw out of somebody, as a share of the usual, and from how far away.</summary>
    public float Drains { get; init; } = 0.5f;
    public float DrainsFrom { get; init; } = 4.8f;
    /// <summary>At the top of its lift the bell can be pulled loose. Share of the lift, distance between feet,
    /// least draw and room needed for the rush into the hands, in m³.</summary>
    public float BellHigh { get; init; } = 0.72f;
    public float BellReach { get; init; } = 4.1f;
    public float BellPull { get; init; } = 0.65f;
    public float BellRush { get; init; } = 8f;
    /// <summary>From how far away they can turn to somebody on purpose, and when they lose them again.</summary>
    public float Heeds { get; init; } = 17f;
    public float Forgets { get; init; } = 24f;

    // ---- the others ------------------------------------------------------------------------------------

    /// <summary>Drinks. A jug on legs.</summary>
    public FoeTuning Ewer { get; init; } = new(26f, 0.55f, 0.04f, 0.62f, 1.75f, new(4.6f, 3.6f, 1.3f), new(5f, 4f, 1.8f), new(0.50f, 0.58f, 0.90f), 0.13f, new(0.50f, 0.65f, 1.0f), 3.5f, new(5.5f, 7.5f, 11f), new(4f, 5f, 8f), 1.5f, 6f);
    /// <summary>Too heavy. What hangs from its shoulders drags along the ground.</summary>
    public FoeTuning Toller { get; init; } = new(80f, 0.85f, 0.20f, 0.95f, 3.0f, new(2.9f, 2.3f, 1.25f), new(3.2f, 2.0f, 1.1f), new(0.75f, 0.90f, 1.10f), 0.20f, new(0.7f, 0.95f, 1.3f), 4.2f, new(6f, 11f, 17f), new(6f, 9f, 11f), 4f, 8f, Heavy: true);
    /// <summary>Almost not there. An empty skin on a thread.</summary>
    public FoeTuning Moult { get; init; } = new(12f, 0f, 0f, 0.42f, 1.75f, new(5.2f, 1.6f, 0.8f), new(6f, 3f, 2f), new(0.70f, 0.75f, 0.9f), 0.26f, new(0.8f, 1.0f, 1.2f), 3.2f, new(4.5f, 5.5f, 6.5f), new(2f, 4f, 5f), 0f, 5f);

    // ---- those of Quarter, where the lighter one comes ----

    /// <summary>Blades that go round whatever is heaviest. Quick, and hardly anything in them.</summary>
    public FoeTuning Swarf { get; init; } = new(20f, 0.60f, 0.05f, 0.70f, 1.35f, new(8.6f, 7.4f, 2.2f), new(9f, 7f, 3f), new(0.72f, 0.80f, 1.1f), 0.25f, new(0.85f, 1.05f, 1.5f), 3.0f, new(4.5f, 6f, 8f), new(2f, 3f, 4f), 1f, 8f);
    /// <summary>Two hoops on a line. What it has runs from the one to the other.</summary>
    public FoeTuning Gemel { get; init; } = new(58f, 0.64f, 0.09f, 0.72f, 1.25f, new(5f, 4f, 2f), new(7f, 5f, 3f), new(0.92f, 1.02f, 1.25f), 0.17f, new(0.55f, 0.75f, 1.1f), 5.2f, new(6f, 10f, 14f), new(5f, 7f, 9f), 3.2f, 9f, Heavy: true);
    /// <summary>Slings what it has, and gives it to whoever that finds.</summary>
    public FoeTuning Ladle { get; init; } = new(30f, 0.55f, 0.05f, 0.60f, 2.7f, new(4.6f, 3.8f, 1.6f), new(4.5f, 3.6f, 1.8f), new(0.78f, 0.86f, 1.1f), 0.8f, new(0.6f, 0.8f, 1.2f), 17f, new(4f, 6f, 8f), new(4.5f, 5.5f, 7f), 1.8f, 16f, Heavy: true);
    /// <summary>Two stones with more in them than anybody can carry. It draws everything in, and grinds.</summary>
    public FoeTuning Quern { get; init; } = new(110f, 0.74f, 0.13f, 1.35f, 1.55f, new(3.0f, 2.1f, 1.2f), new(2.5f, 1.8f, 1.0f), new(1.25f, 1.35f, 1.5f), 0.55f, new(1.1f, 1.4f, 1.8f), 2.9f, new(8f, 13f, 18f), new(7f, 9f, 11f), 3.5f, 10f, Heavy: true);
    /// <summary>A blow from above goes in where a Quern is open, and knocks out so much of all it has, 0 to 1. Something between its stones costs it so much, in m³.</summary>
    public float Eye { get; init; } = 0.30f;
    public float Jam { get; init; } = 14f;
    /// <summary>As much as a blow can knock out of a ring of blades while it flies, in m³.</summary>
    public float Parts { get; init; } = 1.3f;
    /// <summary>How near somebody may come to one that slings before it vaults away over its own pole, and how often it can do that, in metres and seconds.</summary>
    public float Shy { get; init; } = 4.2f;
    public float Vaults { get; init; } = 4.5f;

    /// <summary>With no more than that left in it after a blow, in m³, a great one of hoops falls in on itself.</summary>
    public float Spent { get; init; } = 2f;
    /// <summary>Hoops about all the weight they could get. Light things go round it.</summary>
    public FoeTuning Orrery { get; init; } = new(125f, 0.72f, 0f, 1.25f, 2.9f, new(3.6f, 2.8f, 1.9f), new(5f, 4f, 3f), new(0.88f, 0.96f, 1.05f), 0.8f, new(0.5f, 0.7f, 0.9f), 24f, new(11f, 15f, 20f), new(6f, 7.5f, 9f), 2.0f, 14f, Heavy: true);

    /// <summary>The Sounder has one buried foot. The hollow part of it can still be lifted.</summary>
    public FoeTuning Sounder { get; init; } = new(68f, 0.89f, 0f, 2.15f, 5.4f, new(0, 0, 0), new(4, 4, 4), new(1, 1, 1), 0.28f, new(0.72f, 0.72f, 0.72f), 16f, new(22, 28, 36), new(7, 8, 10), 2.1f, 52f, Heavy: true);
    // The three strokes. Wind up, time to cross the mark and time to draw back.
    public (float Tell, float Fly, float Pause) Stroke(Cut cut) => cut switch
    {
        Cut.Score => (0.98f, 0.64f, 0.64f),
        Cut.Stitch => (0.64f, 0.22f, 0.21f),
        _ => (1.12f, Sounder.Flies, 0.86f),
    };
    public float LiftsAt => 8f;
    public float SeatsAt => 36f;
    public float OpensAt => 2f;

    public FoeTuning Of(Kind kind) => kind switch
    {
        Kind.Ewer => Ewer, Kind.Toller => Toller, Kind.Moult => Moult, Kind.Sounder => Sounder,
        Kind.Swarf => Swarf, Kind.Gemel => Gemel, Kind.Ladle => Ladle, Kind.Quern => Quern, Kind.Orrery => Orrery,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>How well they see where somebody will be when their blow gets there, 0 to 1.</summary>
    public float Leads { get; init; } = 0.8f;
    /// <summary>From how far away weight wakes them, and how far off they take a blow against another one as one against them.</summary>
    public float Wakes { get; init; } = 11f;
    public float Hears { get; init; } = 7f;
    /// <summary>How long it takes them to get up out of the ground.</summary>
    public float Rises { get; init; } = 1.25f;
    /// <summary>Whoever carries less than this share of what they could is not worth it, unless they have struck in the last so many seconds.</summary>
    public float Worth { get; init; } = 0.05f;
    public float Angry { get; init; } = 7f;
    /// <summary>How far they follow, before they go back to where they lay.</summary>
    public float Follow { get; init; } = 26f;
    /// <summary>How many of them may go for the same one at once, and how long after one the next may begin.</summary>
    public int AtOnce { get; init; } = 2;
    public float After { get; init; } = 0.3f;
    /// <summary>For how long a blow that goes in makes them reel, and for how long after that nothing can.</summary>
    public float FoeReels { get; init; } = 0.42f;
    public float Steady { get; init; } = 1.7f;
    /// <summary>How long a heavy blow from above pins them down.</summary>
    public float Pins { get; init; } = 1.1f;
    /// <summary>How high whoever is emptied floats, in metres.</summary>
    public float Floats { get; init; } = 1.3f;
    /// <summary>With less in it than this, in m³, a blow only pushes the one that is almost not there aside, this fast.</summary>
    public float Feather { get; init; } = 1.6f;
    public float Wafts { get; init; } = 9f;

    /// <summary>What comes down on somebody: how fast it has to be, and how much of what it weighs it knocks out of them.</summary>
    public float Falls { get; init; } = 5f;
    public float FallsLoss { get; init; } = 0.55f;
    /// <summary>The same for what flies at somebody, where vessels do that: how fast, in m/s, and how much it knocks out of them for every m/s, in m³.</summary>
    public float Flies { get; init; } = 4.8f;
    public float FliesLoss { get; init; } = 0.52f;

    public static readonly FightTuning Default = new();
}
