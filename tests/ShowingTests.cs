using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;
using SecretGame.Core.Look;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

public sealed class ShowingTests
{
    [Fact]
    public void Every_letter_and_sign_on_common_keyboards_can_be_written()
    {
        Assert.All("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", c => Assert.NotNull(Letters.Of(c)));
        // English, German, French, Spanish, Scandinavian, Czech.
        Assert.All("`-=[]\\;',./^+#<ÄÖÜ´&é\"'(-è_çà)$ù*!:ñÅØåŠČŘŽÝÁÍÉ", c => Assert.True(Letters.Of(c) != null, $"there is no {c}"));
        Assert.Null(Letters.Of('Ж'));
        Assert.True(Letters.Has("GO ON"));
        Assert.True(Letters.Wide("MM") > Letters.Wide("II"));
    }

    [Fact]
    public void Letters_keep_to_their_lines()
    {
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
            foreach (Vector2 corner in Letters.Of(c)!.Strokes.SelectMany(s => s))
            {
                Assert.InRange(corner.X, 0f, 5.5f);
                Assert.InRange(corner.Y, -0.6f, 6f);
            }
    }

    [Fact]
    public void Each_scene_shows_what_its_act_does()
    {
        var jump = new Showing(Act.Jump);
        Assert.True(Enumerable.Range(0, jump.Pictures).Max(i => jump[i].Above) > 2f);
        Assert.Equal(0f, jump[jump.Pictures - 1].Above, 2);
        var slam = new Showing(Act.Heavy);
        Assert.Contains(Enumerable.Range(0, slam.Pictures), i => slam[i].Struck is >= 0f and < 0.1f);
        var pour = new Showing(Act.Pour);
        Assert.True(pour[0].Weight > 0.85f && pour[pour.Pictures - 1].Weight < 0.2f && pour[pour.Pictures - 1].Pool > 0.9f);
        var draw = new Showing(Act.Draw);
        Assert.True(draw[0].Weight < 0.15f && draw[draw.Pictures - 1].Weight > 0.8f && draw[draw.Pictures - 1].Pool < 0.1f);
        var run = new Showing(Act.Up);
        Assert.True(run[run.Pictures - 1].Along - run[0].Along > 8f);
        foreach (Showing one in new[] { jump, slam, pour, draw, run, new Showing(Act.Slip), new Showing(Act.Strike), new Showing(Act.Focus) })
            for (int i = 0; i < one.Pictures; i++)
                foreach (Vector4 end in one.Limbs(i)) Assert.True(MathF.Abs(end.X) < 3.2f && end.Y is > -0.5f and < 4.2f, $"a limb at {end}");
    }

    [Fact]
    public void What_is_done_to_somebody_is_shown_with_somebody()
    {
        static float High(Showing of, int picture) => of.Other(picture).ToArray().Max(end => end.Y);
        var strike = new Showing(Act.Strike);
        int last = strike.Pictures - 1;
        Assert.InRange(High(strike, 0), 1.5f, 4.5f);
        // The plumb goes out, and whoever is found by it three times falls upwards.
        Assert.True(Enumerable.Range(0, strike.Pictures).Max(i => strike[i].Bob.X * (strike[i].Size > 0f ? 1f : 0f)) > 1f);
        Assert.True(High(strike, last) > High(strike, 0) + 4f, $"{High(strike, last)}");
        Assert.True(MathF.Abs(strike[last].Off) < 1.6f, $"{strike[last].Off}");
        var focus = new Showing(Act.Focus);
        Assert.True(focus[0].Sees < 0.01f && focus[focus.Pictures - 1].Sees > 0.95f);
        Assert.InRange(High(focus, focus.Pictures - 1), 1.5f, 4.5f);
        foreach (Act act in new[] { Act.Jump, Act.Slip, Act.Pour, Act.Draw, Act.Up }) Assert.True(new Showing(act).Other(0).IsEmpty);
    }
}
