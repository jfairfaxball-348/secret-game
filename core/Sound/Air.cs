using System.Numerics;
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
            frames[k] = _loud * mix / (Vector2.One + Vector2.Abs(mix));
        }
    }
}
