using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

public class RemnantTests
{
    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public void The_pose_stays_and_the_clay_parts_the_fluid_even_after_loading(int seed)
    {
        var land = Grounds.Of(192, (x, y) => 10f + seed * 0.018f * x, new FlowSettings { Rim = Rim.Wall });
        var play = new Playing(land, 0f, 0f, weight: 0.09f);
        play.For(0.3f);
        play.Fray.Add(Kind.Ewer, 0f, 3f, 0.9f, awake: true, facing: MathF.PI);
        long before = play.Everything;
        for (int i = 0; i < 600 && !play.Fray.Lost; i++)
            play.Let(() => play.Fray.Foes[0].Angry <= 0f && play.Exchange.Weight <= 0f
                ? new Wish(Vector2.UnitY, Deeds.Strike, Deeds.Strike) : default);
        Assert.True(play.Fray.Lost);
        play.For(1.5f);
        Remnant site = Assert.Single(land.Remains);
        Assert.True(play.Who.Body.At.Y > site.At.Y + 8f);
        Assert.Equal(0, play.Exchange.Carried);
        Assert.Equal(before, play.Everything);
        Assert.True(land.GroundAt(site.At.X, site.At.Z) < 9.85f);
        Land again = LandFile.Read(LandFile.Write(land));
        long sprang = land.SprungUnits;
        for (int i = 0; i < Remnant.Weeps; i++) { land.Step(); again.Step(); }
        Assert.Equal(land.Fingerprint(), again.Fingerprint());
        Assert.Equal(0, again.Unaccounted);
        Assert.True(land.SprungUnits > sprang);
        long end = again.SprungUnits;
        again.Step();
        Assert.Equal(end, again.SprungUnits);
        Remnant old = Assert.Single(again.Remains);
        Assert.Equal(site.At, old.At);
        Assert.Equal(site.Shape.Joints, old.Shape.Joints);
        Assert.Equal(site.Shape.Fronts, old.Shape.Fronts);
    }
}
