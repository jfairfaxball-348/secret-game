using System.Numerics;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Sound;

/// <summary>
/// The voice of those who are one: a few throats on one note, never quite the same, behind one mouth. It swells on the beat on which they all move. What they do with their hands bends the note, so that it
/// can be told with closed eyes. With every right answer one more throat comes in and the mouth opens. A wrong one shuts it.
/// </summary>
public sealed class Many(ulong seed)
{
    private const int Throats = 6;
    private const float Rate = Air.Rate;
    private static readonly float[] Notes = [1f, 1f, 1f, 1.5f, 2f, 3f], Weights = [1f, 0.9f, 0.55f, 0.6f, 0.42f, 0.24f];
    /// <summary>A mouth that hums, and one that is open: two tones that it lets through best, in Hz.</summary>
    private static readonly Vector2 Hums = new(310f, 780f), Sings = new(640f, 1120f);

    private readonly float _root = 86f * MathF.Pow(2f, Rng.For(seed, "one voice").NextFloat() * 5f / 12f);
    private readonly float[] _angle = new float[Throats], _here = new float[Throats];
    private float _level, _pan, _loud, _side, _bend = 1f, _to = 1f, _open, _shut, _time;
    private int _in = 3, _nods = -1, _shakes;
    private Vector2 _mouth = Hums;
    // Two tones in two ears, and what each of them was in the last two samples.
    private Vector2 _a1, _a2, _b1, _b2, _turnA, _turnB;
    private float _gainA, _gainB;

    /// <summary>Nothing of it is left in the air.</summary>
    public bool Silent => _level <= 0f && _loud < 1e-5f;

    /// <summary>Once a picture.</summary>
    /// <param name="near">How close the nearest of them are, from 0 to 1.</param>
    /// <param name="pan">On which side, from -1 to 1.</param>
    /// <param name="into">How much of the beat has gone by, from 0 to 1.</param>
    /// <param name="phase">How far the gesture is, and above 1 while they wait for the answer.</param>
    /// <param name="one">Whether whoever listens is one of them.</param>
    public void Listen(float near, float pan, float into, Gesture does, float phase, int answers, int nods, int shakes, bool one)
    {
        if (_nods < 0) (_nods, _shakes) = (nods, shakes);
        if (nods > _nods) _open = 1f;
        if (shakes > _shakes) _shut = 1f;
        (_nods, _shakes, _pan) = (nods, shakes, Math.Clamp(pan, -1f, 1f));
        float p = Math.Clamp(phase, 0f, 1f), arc = MathF.Sin(MathF.PI * p);
        static float Ease(float a, float b, float x) => Math.Clamp((x - a) / (b - a), 0f, 1f) is var t ? t * t * (3f - 2f * t) : 0f;
        float steps = does switch
        {
            Gesture.Leap => 7f * arc,
            Gesture.Stamp => 2f * Ease(0.1f, 0.36f, p) - 14f * Ease(0.42f, 0.5f, p) * (1f - Ease(0.72f, 1f, p)) - 2f * Ease(0.72f, 1f, p),
            Gesture.Pour => -5f * arc,
            Gesture.Draw => 4f * arc,
            _ => 0f,
        };
        _to = MathF.Pow(2f, steps / 12f);
        float swell = does == Gesture.None ? 0.26f + 0.74f * MathF.Exp(-into * 3.1f) : phase <= 1f ? 0.5f + 0.5f * arc : 0.62f;
        _in = one ? Throats : Math.Min(3 + answers, Throats);
        _level = Math.Clamp(near, 0f, 1f) * (one ? MathF.Max(swell, 0.6f) : swell);
    }

    /// <summary>Before each block: what changes too slowly to be looked at in every sample.</summary>
    internal void Begin()
    {
        _time += Air.Block / Rate;
        _open *= 0.9965f;
        _shut = MathF.Max(0f, _shut - 1.2f * Air.Block / Rate);
        _mouth += (Vector2.Lerp(Hums, Sings, Math.Clamp(_open + 0.16f * (_in - 3), 0f, 1f)) - _mouth) * 0.03f;
        (_turnA, _gainA) = Tone(_mouth.X, 95f);
        (_turnB, _gainB) = Tone(_mouth.Y, 130f);
    }

    /// <summary>Lets one pitch through as loud as it comes, and the others the less the further off they are.</summary>
    private static (Vector2 Turn, float Gain) Tone(float pitch, float wide)
    {
        float r = MathF.Exp(-MathF.PI * wide / Rate), turn = MathF.Tau * pitch / Rate;
        return (new Vector2(2f * r * MathF.Cos(turn), r * r), (1f - r) * MathF.Sqrt(1f - 2f * r * MathF.Cos(2f * turn) + r * r));
    }

    /// <param name="air">Noise from both ears. A throat is not only a tone.</param>
    internal Vector2 Next(Vector2 air)
    {
        float level = _shut > 0.35f ? 0f : _level;
        _loud += (level - _loud) * (level > _loud ? 0.0011f : 0.00042f);
        _side += (_pan - _side) * 0.0004f;
        _bend += (_to - _bend) * 0.0013f;
        Vector2 tone = default;
        for (int i = 0; i < Throats; i++)
        {
            _here[i] += ((i < _in ? 1f : 0f) - _here[i]) * 0.0002f;
            float off = 1f + 0.0042f * MathF.Sin(_time * (2.1f + 0.63f * i) + 2f * i) + 0.021f * _shut * (i % 2 * 2 - 1);
            float at = _angle[i] += _root * Notes[i] * _bend * off / Rate;
            if (at >= 1f) _angle[i] = at -= 1f;
            // A soft pulse: its overtones fall with the square of their number, and a little of a harder one.
            float pulse = (1f - 6f * at * (1f - at) + 0.22f * (2f * at - 1f)) * Weights[i] * _here[i];
            tone += i % 2 == 0 ? new Vector2(pulse, 0.45f * pulse) : new Vector2(0.45f * pulse, pulse);
        }
        Vector2 into = tone + 1.6f * air;
        Vector2 a = _gainA * into + _turnA.X * _a1 - _turnA.Y * _a2, b = _gainB * into + _turnB.X * _b1 - _turnB.Y * _b2;
        (_a1, _a2, _b1, _b2) = (a, _a1, b, _b1);
        Vector2 through = (0.34f * a + 0.55f * b + 0.012f * tone) * _loud;
        return through * new Vector2(1f - 0.55f * _side, 1f + 0.55f * _side);
    }
}
