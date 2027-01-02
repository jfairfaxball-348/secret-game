using System.Numerics;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Sound;

/// <summary>
/// A descending tone beneath everything, almost out of hearing. Six sines an octave apart pass through the same
/// window in log frequency. Each vanishes before returning at the top. The air itself comes from noise passing
/// through two sizes of cavity, different in each ear. All parameters move on the sample clock.
/// </summary>
public sealed class Air(ulong seed)
{
    public const int Rate = 24000;
    public const int Block = 96;
    private const int Voices = 6;
    private readonly double[] _angle = new double[Voices], _step = new double[Voices];
    private readonly float[] _gain = new float[Voices], _change = new float[Voices];
    private Rng _rng = Rng.For(seed, "breath");
    private Vector2 _low, _broad, _edge, _floor;
    private float _speed, _side, _draw, _pulse, _chest, _loud;
    private double _time;

    /// <summary>Octaves travelled since the beginning. Do not reset on arrival.</summary>
    public double Octaves { get; private set; }

    /// <summary>Start of a gust from striking something. 1 for the hardest landing.</summary>
    public void Blow(float force) => _pulse = Math.Max(_pulse, Math.Clamp(force, 0f, 1f));

    /// <summary>Those who are one, if there are any on this land.</summary>
    public Many Many { get; } = new(seed);

    private Great? _last;
    private Measure _phase;
    private Mood _mood;
    private float _rub, _tight, _pitch, _ring, _pan, _hush = 1;
    private int _quiet;
    private double _turn, _rim;

    /// <summary>Read once per picture. The two edges of the vessel rasp at
    /// different rates. The falling tone keeps its place through the silence.</summary>
    public void Listen(Great? great, float across)
    {
        if (great is Orrery o) { Listen(o, across); return; }
        if (great is not Sounder g) { _last = null; _tight = 0; return; }
        if (_last != g)
        {
            // Reopening the place does not strike it a second time.
            (_last, _phase, _mood) = (g, g.Phase, g.Mood);
        }
        if (_phase != g.Phase)
        {
            _quiet = g.Phase == Measure.Still ? 2 * Rate : Rate / 3;
            _ring = g.Phase == Measure.Still ? 0 : 0.75f;
            _phase = g.Phase;
        }
        if (_mood != g.Mood && g.Mood is Mood.Rises or Mood.Rests or Mood.Open)
        {
            Blow(g.Mood == Mood.Rises ? 0.45f : 0.93f);
            _ring = 1;
        }
        _mood = g.Mood;
        _tight = g.Mood == Mood.Rises ? g.Up : g.Tell;
        _pitch = g.Cut switch { Cut.Score => 211, Cut.Stitch => 132, _ => 74 };
        _pitch *= 1.23f - 0.38f * g.Weight;
        _pan = Math.Clamp(across / 9, -1, 1);
    }

    /// <summary>Hoops that go round hum, and the higher the closer together everything is that goes round with them. When something stops them they ring.</summary>
    private void Listen(Orrery o, float across)
    {
        if (_last != o) (_last, _mood) = (o, o.Mood);
        if (_mood != o.Mood && o.Mood is Mood.Rises or Mood.Strikes or Mood.Open or Mood.Gone)
        {
            if (o.Mood != Mood.Strikes) Blow(o.Mood == Mood.Open ? 0.7f : 0.5f);
            _ring = o.Mood switch { Mood.Open => 1f, Mood.Gone => 1.6f, Mood.Rises => 0.5f, _ => 0.35f };
            if (o.Mood == Mood.Gone) _quiet = Rate / 2;
        }
        _mood = o.Mood;
        _tight = o.Mood switch { Mood.Rises => 0.6f * o.Up, Mood.Gathers => 0.25f + 0.75f * o.Tell, Mood.Strikes => 0.8f, Mood.Seeks or Mood.Rests => 0.16f, _ => 0f };
        _pitch = o.Mood is Mood.Gathers or Mood.Strikes ? o.Round switch { Round.Slings => 196, Round.Bursts => 165, Round.Shuts => 110, _ => 82 } : 98;
        _pitch *= 1.2f - 0.3f * o.Weight;
        _pan = Math.Clamp(across / 9, -1, 1);
    }

    private Vector2 Resonance(Vector2 noise)
    {
        _rub += (_tight - _rub) * 0.0026f;
        _ring *= 0.99975f;
        double step = Math.Tau * _pitch / Rate;
        _turn += step * (0.64 + 0.76 * _rub);
        _rim += step * (2.217 + 0.83 * _rub + 0.022 * noise.X);
        float rub = (float)Math.Sin(_turn) * 0.047f + (float)Math.Sin(_rim) * 0.017f;
        float click = _ring * (float)(Math.Sin(_turn) * 0.10 + Math.Sin(_rim) * 0.045);
        return new Vector2(1 - 0.37f * _pan, 1 + 0.37f * _pan) * (click + _rub * rub)
            + noise * (0.12f * _rub + 0.10f * _ring);
    }

    private void Choir()
    {
        for (int i = 0; i < Voices; i++)
        {
            double pitch = (i - Octaves) / Voices;
            pitch -= Math.Floor(pitch);
            double window = Math.Sin(pitch * Math.PI);
            _step[i] = Math.Tau * 20.0 * Math.Pow(2.0, Voices * pitch) / Rate;
            _change[i] = ((float)(window * window * window * window) - _gain[i]) / Block;
        }
        Octaves += (0.023 + _speed * 0.054) * Block / Rate;
    }

    /// <param name="frames">Exactly one block of stereo samples.</param>
    /// <param name="fall">Speed downwards in m/s.</param>
    /// <param name="across">Speed of the wind to the right in m/s.</param>
    /// <param name="draw">How hard the hands are drawing the air.</param>
    public void Write(Span<Vector2> frames, float fall, float across, float draw)
    {
        if (frames.Length != Block) throw new ArgumentException("One block at a time.");
        Choir();
        bool many = !Many.Silent;
        if (many) Many.Begin();
        float fast = Math.Clamp(fall / 60f, 0f, 1f);
        float wind = Math.Clamp(across * 0.1f, -1f, 1f);
        float pull = Math.Clamp(draw, 0f, 1f);
        float swell = 0.82f + 0.11f * (float)Math.Sin(1.9 * _time) + 0.07f * (float)Math.Sin(3.74 * _time);
        _time += (double)Block / Rate;
        for (int k = 0; k < Block; k++)
        {
            _speed += (fast - _speed) * 0.00048f;
            _side += (wind - _side) * 0.00027f;
            _draw += (pull - _draw) * 0.00070f;
            _loud += (1f - _loud) * 0.00007f;
            _chest += (_pulse - _chest) * 0.011f;
            _pulse *= 0.99955f;
            float note = 0f;
            for (int i = 0; i < Voices; i++)
            {
                _gain[i] += _change[i];
                _angle[i] += _step[i];
                if (_angle[i] >= Math.Tau) _angle[i] -= Math.Tau;
                note += _gain[i] * (float)Math.Sin(_angle[i]);
            }
            float together = _rng.NextFloat() - 0.5f;
            var air = new Vector2(_rng.NextFloat() - 0.5f + together, _rng.NextFloat() - 0.5f + together);
            _low += (air - _low) * 0.037f;
            _floor += (_low - _floor) * 0.010f;
            _broad += (air - _broad) * (0.063f + 0.176f * _speed);
            _edge += (air - _edge) * (0.45f + _draw * 0.23f);
            float gust = (0.035f + 0.52f * _speed) * (swell + 0.22f * MathF.Abs(_side));
            Vector2 body = (_low - _floor) * (gust + 1.4f * _chest);
            Vector2 hiss = (_broad - _low) * (0.34f * gust + 0.04f * _draw);
            Vector2 high = (_edge - _broad) * (0.041f * _speed + 0.078f * _draw + 0.09f * _chest);
            Vector2 stereo = new(1f - 0.38f * _side, 1f + 0.38f * _side);
            Vector2 mix = (body + hiss + high) * stereo + new Vector2(note * (0.0042f + 0.008f * _speed));
            if (_tight > 0 || _rub > 0.00001f || _ring > 0.00001f) mix += Resonance(_broad - _floor);
            if (many) mix += Many.Next(_broad - _floor);
            if (_quiet > 0) { _quiet--; _hush = MathF.Max(0, _hush - 0.002f); }
            else _hush = MathF.Min(1, _hush + 0.00016f);
            frames[k] = (_hush * _loud) * mix / (Vector2.One + Vector2.Abs(mix));
        }
    }
}
