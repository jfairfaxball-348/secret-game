using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public sealed partial class Somebody
{
    // A new trial beginning with the skill of a previous traveller.
    public byte[] Training() => Fields.Write(s => { Practice.Keep(s, true); Slope.Keep(s); });
    public void BeginTrial(byte[] training)
    {
        float weight = Exchange.Weight;
        Fields.Read(training, s => { Practice.Keep(s, true); Slope.Keep(s); });
        Practice.Leave();
        Exchange.Size(Practice.Capacity);
        Exchange.Carry(weight);
        Body.Weight = weight;
    }

    internal void Settle()
    {
        Vector3 kick = Exchange.Settle(Practice, Body.At);
        if (kick != default && Body.Stance == Stance.Air) Body.Shove(default, kick);
    }

    private void Learn(in Wish wish)
    {
        if (Body.Stance == Stance.Cast || Body.Lost > 0f) return;
        Vector3 at = Body.At;
        Tidings news = Body.Tidings;
        if ((news & Tidings.Jumped) != 0) Practice.Learn(at, Use.Jump, 1f);
        if ((news & Tidings.Slipped) != 0) Practice.Learn(at, Use.Slip, 1f);
        if ((news & Tidings.Landed) != 0 && Body.Impact > 4f)
            Practice.Learn(at, Use.Land, Math.Min(Body.Impact * 0.08f, 2f));
        if (Body.Stance == Stance.Air && Body.Speed.Y < -1f)
            Practice.Learn(at, Use.Fall, -Body.Speed.Y * Dt * 0.14f);
        if (Body.Stance != Stance.Stand || Reels > 0f) return;
        if (wish.Move.LengthSquared() > 0.01f)
            Practice.Learn(at, Use.Run, Body.Level.Length() * Dt * 0.16f);
        else if (Body.Level.LengthSquared() < 0.01f && !Swing.Busy && wish.Draw == 0 && wish.Pour == 0)
            Practice.Learn(at, Use.Still, Dt * 0.4f);
    }
}
