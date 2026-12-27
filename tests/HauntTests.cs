using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

/// <summary>Who lies where on the toy land.</summary>
public class HauntTests
{
    [Fact]
    public void They_lie_on_dry_and_level_ground_with_room_between_one_place_and_the_next()
    {
        Land land = ToyLand.Make(256, 1);
        float wakes = FightTuning.Default.Wakes;
        var wrong = new List<string>();
        foreach (Haunts.Haunt haunt in Haunts.All)
        {
            foreach (var (kind, x, z) in haunt.Who)
            {
                float here = land.GroundAt(x, z), least = here, most = here;
                for (int i = 0; i < 12; i++)
                {
                    var (sin, cos) = MathF.SinCos(i * MathF.Tau / 12f);
                    float at = land.GroundAt(x + 1.6f * sin, z + 1.6f * cos);
                    (least, most) = (MathF.Min(least, at), MathF.Max(most, at));
                }
                if (most - least > 1.7f) wrong.Add($"{haunt.Name}, {kind}: from {least:F1} to {most:F1}");
                if (land.DepthAt(x, z) > 0f) wrong.Add($"{haunt.Name}, {kind}: {land.DepthAt(x, z):F2} deep");
                if ((new Vector2(x, z) - ToyLand.Start).Length() < wakes + 1.5f) wrong.Add($"{haunt.Name}, {kind}: too near to where one begins");
                foreach (Sinker s in land.Sinkers.All)
                    if ((new Vector2(s.At.X - x, s.At.Z - z)).Length() < s.Radius + 1.5f) wrong.Add($"{haunt.Name}, {kind}: something stands on it");
                foreach (Haunts.Haunt other in Haunts.All)
                    if (other.Name != haunt.Name)
                        foreach (var (_, ox, oz) in other.Who)
                            if ((new Vector2(ox - x, oz - z)).Length() < 1.5f * wakes) wrong.Add($"{haunt.Name}, {kind}: {(new Vector2(ox - x, oz - z)).Length():F1} m from {other.Name}");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Nobody_gets_up_before_somebody_comes_and_only_those_whom_somebody_comes_near()
    {
        var play = new Playing(ToyLand.Make(256, 1), ToyLand.Start.X, ToyLand.Start.Y, weight: 0.5f);
        Haunts.Fill(play.Fray);
        // The land runs for a minute, and somebody stands where they came down.
        play.For(60f);
        Assert.All(play.Fray.Foes, foe => Assert.True(foe.Mood == Mood.Sleeps, $"{foe.Kind} at {foe.At}: {foe.Mood}, {play.Seen.DepthAt(foe.At.X, foe.At.Z):F2} deep"));
        for (float t = 0f; t < 8f && !play.Fray.Foes[0].Awake; t += 1f / 30f) play.Step(new Wish(Vector2.Normalize(new Vector2(play.Fray.Foes[0].At.X - play.Who.Body.At.X, play.Fray.Foes[0].At.Z - play.Who.Body.At.Z))));
        Assert.True(play.Fray.Foes[0].Awake);
        Assert.Equal(1, play.Fray.Foes.Count(foe => foe.Awake));
    }
}
