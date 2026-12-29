using SecretGame.Core.Saving;

namespace SecretGame.Core.Figure;

public sealed partial class Body
{
    internal void Keep(Fields s)
    {
        At = s.Value(At); Speed = s.Value(Speed); _weight = s.Value(_weight); Facing = s.Value(Facing);
        Stance = s.Value(Stance); Since = s.Value(Since); Steps = s.Value(Steps); Tidings = s.Value(Tidings);
        Impact = s.Value(Impact); Slope = s.Value(Slope); Afloat = s.Value(Afloat); Submerged = s.Value(Submerged);
        Scrambling = s.Value(Scrambling); Losing = s.Value(Losing); Hanging = s.Value(Hanging); Plunging = s.Value(Plunging);
        Down = s.Value(Down); Lost = s.Value(Lost); Rim = s.Value(Rim); Wanted = s.Value(Wanted);
        Carried = s.Value(Carried); Swept = s.Value(Swept); Faces = s.Value(Faces);
        _jumpAsked = s.Value(_jumpAsked); _slipAsked = s.Value(_slipAsked); _heavyAsked = s.Value(_heavyAsked);
        _grace = s.Value(_grace); _crouch = s.Value(_crouch); _breath = s.Value(_breath); _rest = s.Value(_rest);
        _climb = s.Value(_climb); _downFor = s.Value(_downFor); _slipWay = s.Value(_slipWay);
        _cut = s.Value(_cut); _leapt = s.Value(_leapt); _airSlip = s.Value(_airSlip); _slipHeld = s.Value(_slipHeld); _thrown = s.Value(_thrown);
    }
}

public sealed partial class Bearing
{
    internal void Keep(Fields s)
    {
        foreach (var a in new[] { _is, _speed, _to })
            for (int i = 0; i < a.Length; i++) a[i] = s.Value(a[i]);
        foreach (ref Sole foot in _soles.AsSpan())
        {
            foot.At = s.Value(foot.At); foot.Stands = s.Value(foot.Stands); foot.From = s.Value(foot.From);
            foot.Way = s.Value(foot.Way); foot.Counts = s.Value(foot.Counts); foot.Meant = s.Value(foot.Meant);
            foot.Slack = s.Value(foot.Slack); foot.Ankle = s.Value(foot.Ankle); foot.Drawn = s.Value(foot.Drawn); foot.Heel = s.Value(foot.Heel);
        }
        _rate = s.Value(_rate); _phase = s.Value(_phase); _squash = s.Value(_squash); _squashSpeed = s.Value(_squashSpeed);
        _time = s.Value(_time); _gone = s.Value(_gone); _hangs = s.Value(_hangs); _before = s.Value(_before);
        _pull = s.Value(_pull); _dropSpeed = s.Value(_dropSpeed); _sloshSpeed = s.Value(_sloshSpeed);
        _walks = s.Value(_walks); _wasOnFeet = s.Value(_wasOnFeet); _begun = s.Value(_begun); _lead = s.Value(_lead); _yaw = s.Value(_yaw);
        Stepped = s.Value(Stepped); SteppedAt = s.Value(SteppedAt); SteppedHard = s.Value(SteppedHard);
        Drop = s.Value(Drop); Slosh = s.Value(Slosh); Stooping = s.Value(Stooping); Reeling = s.Value(Reeling);
        for (int i = 0; i < Reaching.Length; i++) Reaching[i] = (s.Value(Reaching[i].At), s.Value(Reaching[i].Share));
        Wields = (s.Value(Wields.Twist), s.Value(Wields.Bow), s.Value(Wields.Sink), s.Value(Wields.Share));
        s.Bones(Pose);
    }
}

public sealed partial class Onlooker
{
    public void Keep(Fields s)
    {
        _focus = s.Value(_focus); _focusSpeed = s.Value(_focusSpeed); _lead = s.Value(_lead);
        _yaw = s.Value(_yaw); _pitch = s.Value(_pitch); _distance = s.Value(_distance); _turn = s.Value(_turn);
        _still = s.Value(_still); _shake = s.Value(_shake); _shakeTime = s.Value(_shakeTime); _raised = s.Value(_raised);
        _fov = s.Value(_fov); _side = s.Value(_side); _sides = s.Value(_sides); _unseen = s.Value(_unseen); _over = s.Value(_over);
        Eye = s.Value(Eye); Target = s.Value(Target); Heeds = s.Value(Heeds); Holds = s.Value(Holds);
        Throng = s.Value(Throng); _throng = s.Value(_throng); ShakeShare = s.Value(ShakeShare);
    }
}

public sealed partial class Cord
{
    public void Keep(Fields s)
    {
        s.Vectors(At);
        s.Vectors(_before);
        _time = s.Value(_time); _taut = s.Value(_taut); _hum = s.Value(_hum); _left = s.Value(_left);
    }
}

public sealed partial class Plumb
{
    public void Keep(Fields s)
    {
        _speed = s.Value(_speed); From = s.Value(From); At = s.Value(At); Out = s.Value(Out); Touches = s.Value(Touches);
    }
}
