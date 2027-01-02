using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using Xunit;

namespace SecretGame.Tests;

public class GuiseTests
{
    private static bool Fine(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>Half a minute of a fight with everything that can happen in one, and a look at every joint after every step.</summary>
    [Theory]
    [InlineData(Kind.Ewer)]
    [InlineData(Kind.Toller)]
    [InlineData(Kind.Moult)]
    [InlineData(Kind.Swarf)]
    [InlineData(Kind.Gemel)]
    [InlineData(Kind.Ladle)]
    [InlineData(Kind.Quern)]
    public void What_they_look_like_hangs_together(Kind kind)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            Playing play = Bout.Set([kind, kind], seed);
            var bot = new Fighter(Skill.Careless, Habit.None, seed);
            Guise[] guises = [.. play.Fray.Foes.Select(Guise.Of)];
            Vector3[][] before = [.. guises.Select(g => new Vector3[g.Pose.Joints.Length])];
            var moods = new HashSet<Mood>();
            int steps = 0;
            float furthest = 0f;
            string where = "";
            while (play.Seconds < 30f && !play.Fray.Lost && play.Fray.Foes.Any(f => f.Mood != Mood.Gone))
                play.Let(() =>
                {
                    Wish wish = bot.Decide(play.Fray);
                    foreach (Guise g in guises)
                    {
                        int k = Array.IndexOf(guises, g);
                        Foe foe = play.Fray.Foes[k];
                        g.Step();
                        moods.Add(foe.Mood);
                        if (!g.Shows) continue;
                        Assert.All(g.Pose.Joints, j => Assert.True(Fine(j)));
                        Assert.All(g.Pose.Fronts, f => Assert.True(Fine(f) && f.Length() > 1e-5f));
                        Assert.All(g.Wide, w => Assert.InRange(w, 0.3f, 2.5f));
                        Assert.InRange(g.Fullness, 0f, 1f);
                        foreach (Gleam lump in g.Gleams) Assert.True(Fine(lump.At) && Fine(lump.Way) && lump.Wide is >= 0f and < 1.5f && (lump.Wide == 0f || lump.Way.Length() is > 0.005f and < 3f));
                        Vector3 around = g.Mould.Around;
                        foreach (Vector3 j in g.Pose.Joints) Assert.InRange(new Vector2(j.X - foe.At.X, j.Z - foe.At.Z).Length(), 0f, around.X);
                        if (g.Mould.Coarse > 0f)
                            foreach (Vector3 p in g.Line)
                                Assert.True(Fine(p) && MathF.Abs(p.X - foe.At.X) < around.X && MathF.Abs(p.Z - foe.At.Z) < around.X && p.Y > foe.At.Y - around.Y && p.Y < foe.At.Y + around.Z, $"its rope is at {p}, and it at {foe.At}, {foe.Mood} for {foe.Since:0.00} s, seed {seed}");
                        if (steps > 8 && !g.Anew)
                            for (int i = 0; i < before[k].Length; i++)
                                if ((g.Pose.Joints[i] - before[k][i]).Length() is var far && far > furthest) (furthest, where) = (far, $"joint {i}, {foe.Mood} for {foe.Since:0.000} s, {(foe.Other ? "other" : "usual")}, body {foe.Bulk.Speed.Length():0.0} m/s, seed {seed}");
                        g.Pose.Joints.CopyTo(before[k], 0);
                    }
                    steps++;
                    return wish;
                });
            Assert.True(steps > 400);
            Assert.Contains(Mood.Gathers, moods);
            // The fastest thing there is goes 50 metres in a second, and turns over as it does.
            Assert.True(furthest is > 0.02f and < 1f, $"{furthest} m: {where}");
        }
    }

    /// <summary>With legs that long nobody would believe in feet that slide.</summary>
    [Theory]
    [InlineData(Kind.Ewer)]
    [InlineData(Kind.Toller)]
    [InlineData(Kind.Ladle)]
    public void Feet_stand_still(Kind kind)
    {
        var play = new Playing(Bout.Yard(3), 0f, 9f, weight: 0.5f);
        Foe foe = play.Fray.Add(kind, 0f, -4f, awake: true);
        Guise guise = Guise.Of(foe);
        int[] feet = kind switch { Kind.Ewer => [13, 16, 19, 22], Kind.Ladle => [14, 17, 20], _ => [14, 15] };
        var last = new Vector3[feet.Length];
        int stood = 0, went = 0, off = 0, steps = 0;
        play.Seen.Blend = 1f;
        while (play.Seconds < 6f)
            play.Let(() =>
            {
                guise.Step();
                for (int i = 0; i < feet.Length; i++)
                {
                    Vector3 foot = guise.Pose.Joints[feet[i]];
                    if (steps > 30 && foe.Mood == Mood.Seeks)
                    {
                        float moved = (foot - last[i]).Length();
                        if (moved < 0.004f) stood++; else went++;
                        if (moved < 0.004f && MathF.Abs(foot.Y - foe.Ground.GroundAt(foot.X, foot.Z)) > 0.2f) off++;
                    }
                    last[i] = foot;
                }
                steps++;
                return default;
            });
        Assert.True(stood > went / 2, $"{stood} steps stood, {went} went");
        Assert.True(off < stood / 20, $"{off} of {stood} not on the ground");
        Assert.True(went > 60);
    }

    [Theory]
    [InlineData(Kind.Ewer)]
    [InlineData(Kind.Toller)]
    [InlineData(Kind.Moult)]
    [InlineData(Kind.Sounder)]
    [InlineData(Kind.Swarf)]
    [InlineData(Kind.Gemel)]
    [InlineData(Kind.Ladle)]
    [InlineData(Kind.Quern)]
    [InlineData(Kind.Orrery)]
    public void Their_shapes_are_whole(Kind kind)
    {
        Mould mould = Mould.Of(kind);
        var mesh = mould.Shape();
        Assert.InRange(mesh.Triangles.Length / 3, 4000, 60000);
        Assert.All(mesh.Corners, c => Assert.True(Fine(c)));
        Assert.All(mesh.Facing, f => Assert.InRange(f.Length(), 0.98f, 1.02f));
        // Every triangle is turned outwards, as far as its corners say.
        int wrong = 0;
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            var (a, b, c) = (mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2]);
            Vector3 way = Vector3.Cross(mesh.Corners[b] - mesh.Corners[a], mesh.Corners[c] - mesh.Corners[a]);
            if (Vector3.Dot(way, mesh.Facing[a] + mesh.Facing[b] + mesh.Facing[c]) > 0f) wrong++;
        }
        int all = mesh.Triangles.Length / 3;
        Assert.True(wrong < all / 100 || wrong > all - all / 100, $"{wrong} of {all}");
        // And out is where it is not clay: each piece has something inside it.
        var inside = new double[mould.Between.Length];
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            var (a, b, c) = (mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2]);
            Vector3 middle = mould.Rest.Joints[mould.Between[(int)mesh.Bones[4 * a]].From];
            inside[(int)mesh.Bones[4 * a]] += Vector3.Dot(mesh.Corners[a] - middle, Vector3.Cross(mesh.Corners[b] - middle, mesh.Corners[c] - middle)) / 6.0;
        }
        if (kind >= Kind.Swarf) Assert.All(inside, v => Assert.True(v < -1e-5, $"{string.Join(", ", inside.Select(x => x.ToString("0.0000")))}"));
        else Assert.True(inside.Sum() < 0);
        int bones = mould.Between.Length;
        foreach (float bone in mesh.Bones) Assert.InRange(bone, 0f, bones - 1f);
    }

    /// <summary>A pose at rest moves nothing, for whatever make, and nobody is wider unless it is said.</summary>
    [Fact]
    public void At_rest_nothing_moves()
    {
        for (int kind = -1; kind < Mould.Kinds; kind++)
        {
            Mould? mould = kind < 0 ? null : Mould.Of((Kind)kind);
            Pose rest = mould?.Rest ?? Build.Default.Rest();
            var between = mould?.Between ?? Build.Pairs;
            var rows = new Vector4[3 * between.Length];
            if (mould == null) rest.Write(rest, rows);
            else rest.Write(rest, between, default, rows);
            for (int b = 0; b < between.Length; b++)
            {
                Assert.True((rows[3 * b] - Vector4.UnitX).Length() < 1e-4f && (rows[3 * b + 1] - Vector4.UnitY).Length() < 1e-4f && (rows[3 * b + 2] - Vector4.UnitZ).Length() < 1e-4f, $"{kind} {b}");
            }
            if (mould != null) continue;
            var ones = new float[between.Length];
            Array.Fill(ones, 1f);
            var same = new Vector4[rows.Length];
            rest.Write(rest, between, ones, same);
            Assert.Equal(rows, same);
        }
    }
}
