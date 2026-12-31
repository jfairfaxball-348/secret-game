using System;
using System.Linq;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Game.Play;

public sealed partial class Player
{
    // The view has to be in place before the first step. In the air, use exactly the
    // departure pose until Arrive resets it, even if the new land is already underneath.
    public bool Waiting { get; set; }
    public byte[] Save(bool leaving, int layout = Fray.Layout) => Fields.Write(s =>
    {
        if (leaving) _fray.Keep(s, layout: layout);
        Keep(s);
    });

    public void Resume(Journey j)
    {
        Fields.Read(j.Player, s =>
        {
            if (j.Air != null) _fray.Keep(s);
            Keep(s);
        });
        if (BitConverter.ToInt32(j.Air != null ? j.Player : j.Here!.People) > Fray.WithSlope)
            _who.Slope.Earlier(j.Seed);
        _fray.Origin.Restore(j.Origin, _who.Bearing, _fray.Lost ||
            j.Here?.Shard.Land.Remains.Count > 0 || j.Past.Any(p => p.Sites > 0));
        _figure.Fit(_fray.Origin.Now);
        _figure.Dress(_who.Practice.Look);
        if (j.Air == null)
        {
            if (_fray.Origin.Aloft) BeginForms();
            else Draw((float)(_clock / Body.StepSeconds));
            return;
        }
        HideLand();
        Air!.Resume(j.Air, _who.Exchange);
    }

    private void Keep(Fields s)
    {
        Eye.Keep(s);
        _cord.Keep(s);
        _plumb.Keep(s);
        _held = s.Value(_held); _swung = s.Value(_swung); _shed = s.Value(_shed); _shedAt = s.Value(_shedAt);
        _clock = s.Value(_clock); _safe = s.Value(_safe); _safer = s.Value(_safer); _stood = s.Value(_stood);
        Stands = s.Value(Stands); _haze = s.Value(_haze); Away = s.Value(Away); _touch = s.Value(_touch); Landings = s.Value(Landings);
        s.Bones(_left);
        s.Bones(_poseBefore);
        s.Bones(_poseNow);
        s.Vectors(_cordBefore);
        s.Vectors(_cordNow);
        Shown Frame(Shown f) => new(s.Value(f.At), s.Value(f.Eye), s.Value(f.Target), s.Value(f.Fov),
            s.Value(f.Drop), s.Value(f.Slosh), s.Value(f.From), s.Value(f.Bob), s.Value(f.Size));
        _before = Frame(_before);
        _now = Frame(_now);
    }
}

public sealed partial class Descent
{
    public byte[] Save() => Fields.Write(s =>
    {
        byte[] bytes = Flight!.Save();
        s.Value(bytes.Length);
        s.Writer.Write(bytes);
        Keep(s);
    });

    public void Resume(byte[] bytes, Exchange vessel)
    {
        Fields.Read(bytes, s =>
        {
            Begin(Dive.Load(s.Reader.ReadBytes(s.Count(0)), vessel), -1);
            Keep(s);
        });
    }

    public void Redraw(float shake) => Draw(Flight!, (float)(_clock / Body.StepSeconds), shake);

    private void Keep(Fields s)
    {
        _clock = s.Value(_clock); _before = s.Value(_before); _left = s.Value(_left); _side = s.Value(_side);
        _pull = s.Value(_pull); _sight = s.Value(_sight); _bob = s.Value(_bob); _seen = s.Value(_seen);
        _field.Keep(s);
    }
}
