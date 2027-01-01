using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Sound;

namespace SecretGame.Game.Play;

/// <summary>One uninterrupted stream. The engine takes over clocking it and pauses it with the scene.</summary>
public sealed partial class Breath : AudioStreamPlayer
{
    private readonly Air _air;
    private readonly Player _player;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly Vector2[] _frames = new Vector2[Air.Block];
    private int _blows;
    private float _fast;
    public long Samples { get; private set; }
    public int Skips { get; private set; }

    public Breath(Player player, ulong seed)
    {
        _player = player;
        _air = new Air(seed);
        Stream = new AudioStreamGenerator { MixRate = Air.Rate, BufferLength = 0.13f };
    }

    public bool Silence()
    {
        if (_playback == null) return false;
        Stop();
        AudioStream stream = Stream;
        Stream = null;
        _playback.Dispose();
        _playback = null;
        stream.Dispose();
        return true;
    }

    public override void _Process(double delta)
    {
        if (_playback == null)
        {
            if (_player.Away) return;
            Play();
            _playback = (AudioStreamGeneratorPlayback)GetStreamPlayback();
        }
        var dive = _player.Air?.Flight;
        var guardian = _player.Away ? null : _player.Fray.Guardian;
        float across = 0;
        if (guardian != null) across = System.Numerics.Vector3.Dot(guardian.Tip - _player.Body.At,
            new(_player.Eye.Right.X, 0f, _player.Eye.Right.Y));
        _air.Listen(guardian, across);
        Hear(dive == null && !_player.Away && !_player.Fray.Within);
        float fast = _player.Fray.Origin.Aloft ? 43f : dive?.Speed ?? Mathf.Max(0f, -_player.Body.Speed.Y);
        if (_fast > 7f && _player.Body.OnGround && dive == null && !_player.Fray.Origin.Aloft) _air.Blow(_fast / 60f);
        _fast = fast;
        int blows = dive?.Blows ?? 0;
        if (blows > _blows) _air.Blow(0.82f);
        _blows = blows;
        // Days that go by in moments sound like a fall.
        float rush = 34f * (_player.Greeting?.Rush ?? 0f);
        int due = _playback.GetFramesAvailable() / Air.Block;
        Skips = _playback.GetSkips();
        for (int i = 0; i < due; i++)
        {
            _air.Write(MemoryMarshal.Cast<Vector2, System.Numerics.Vector2>(_frames.AsSpan()), Mathf.Max(fast, rush), dive?.Wind.X ?? 0f, dive?.Draws ?? 0f);
            if (_playback.PushBuffer(_frames.AsSpan())) Samples += Air.Block;
        }
    }

    /// <summary>Those who are one are heard from their pools. Nobody hears them in the air.</summary>
    private void Hear(bool can)
    {
        var silts = _player.Fray.Silts;
        var choir = silts.Choir;
        bool one = can && _player.Fray.Who.Sings;
        float near = one ? 0.6f : 0f, side = 0f, all = 0.001f;
        if (can)
        {
            var at = _player.Ears;
            foreach (var pool in _player.Pools())
            {
                var off = pool - new System.Numerics.Vector2(at.X, at.Z);
                float close = 1f / (1f + off.LengthSquared() / 150f);
                near = Mathf.Max(near, close);
                side += close * (off.X * _player.Eye.Right.X + off.Y * _player.Eye.Right.Y) / (off.Length() + 3f);
                all += close;
            }
        }
        float phase = choir.Does == Core.Play.Gesture.None ? 0f : choir.Since / (float)Core.Play.Choir.Shows;
        // However fast their time goes by, the beat stays what it is.
        float ticks = _player.Recalls ? (float)(Time.GetTicksMsec() * 0.12 % Core.Play.Choir.Beat) : silts.Ticks % Core.Play.Choir.Beat;
        _air.Many.Listen(near, side / all, ticks / Core.Play.Choir.Beat, choir.Does, phase, choir.Answers, choir.Nods, choir.Shakes, one);
    }
}
