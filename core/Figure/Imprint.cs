namespace SecretGame.Core.Figure;

/// <summary>Five pairs of bits. Zero means the original body, including all older journeys.
/// Each other value is the actual mould met on the way down, independent of its place in the row.</summary>
public readonly record struct Imprint
{
    public const int Parts = 5;
    public int Code { get; }
    public Imprint(int code)
    {
        if ((uint)code >= 1 << (Parts * 2)) throw new InvalidDataException("Invalid measures.");
        Code = code;
    }

    public int this[int part] => (Code >> (part * 2)) & 3;
    public Imprint With(int part, int choice)
    {
        if ((uint)part >= Parts || choice is < 1 or > 3) throw new ArgumentOutOfRangeException();
        int shift = part * 2;
        return new((Code & ~(3 << shift)) | (choice << shift));
    }

    public int Glaze => this[2];
    public int Cloth => this[3];
    public int Oddity => this[4];

    // The same rest mesh follows the new joints, including in the air. The length of a
    // stride and what a blow can reach stay properties of movement, not of this choice.
    public Build Measures
    {
        get
        {
            var b = Build.Default;
            float width = this[0] switch { 1 => 0.72f, 2 => 1.08f, 3 => 1.51f, _ => 1f };
            float leg = this[1] switch { 1 => 0.77f, 3 => 1.23f, _ => 1f };
            float arm = this[1] switch { 1 => 1.09f, 2 => 1.32f, 3 => 0.91f, _ => 1f };
            if (width == 1 && leg == 1 && arm == 1) return b;
            return b with
            {
                Stout = width, Shoulders = b.Shoulders * width, Hips = b.Hips * MathF.Sqrt(width),
                Thigh = b.Thigh * leg, Shin = b.Shin * leg, Arm = b.Arm * arm, Forearm = b.Forearm * arm,
                Chest = b.Chest * (1.25f - 0.25f * leg), Neck = b.Neck * (2f - width),
            };
        }
    }
}
