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
        float fast = _player.Fray.Origin.Aloft ? 43f : dive?.Speed ?? Mathf.Max(0f, -_player.Body.Speed.Y);
        if (_fast > 7f && _player.Body.OnGround && dive == null && !_player.Fray.Origin.Aloft) _air.Blow(_fast / 60f);
        _fast = fast;
        int blows = dive?.Blows ?? 0;
        if (blows > _blows) _air.Blow(0.82f);
        _blows = blows;
        int due = _playback.GetFramesAvailable() / Air.Block;
        Skips = _playback.GetSkips();
        for (int i = 0; i < due; i++)
        {
            _air.Write(MemoryMarshal.Cast<Vector2, System.Numerics.Vector2>(_frames.AsSpan()), fast, dive?.Wind.X ?? 0f, dive?.Draws ?? 0f);
            if (_playback.PushBuffer(_frames.AsSpan())) Samples += Air.Block;
        }
    }
}
