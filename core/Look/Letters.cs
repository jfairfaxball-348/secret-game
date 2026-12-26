using System.Numerics;

namespace SecretGame.Core.Look;

/// <summary>
/// Our own letters, for what is printed on keys and for the few words that cannot be done without. They are made of straight strokes only, as if cut into
/// clay with a blade: round ones have corners. A capital is six high and stands on zero, y goes up.
/// </summary>
public static class Letters
{
    public const float High = 6f, Between = 1.7f;

    /// <summary>The strokes of a letter, each a row of corners, and how wide it is.</summary>
    public sealed record Letter(Vector2[][] Strokes, float Wide);

    private static readonly Dictionary<char, Letter> All = Read("""
        A 0,0 2,6 4,0 | .7,2.1 3.3,2.1
        B 0,3.2 0,6 2.9,4.7 0,3.2 3.4,1.5 0,0 0,3.2
        C 3.6,5 1.7,6 0,4.1 0,1.9 1.7,0 3.7,1
        D 0,0 0,6 2,6 3.8,4.3 3.8,1.7 2,0 0,0
        E 3.3,6 0,6 0,0 3.4,0 | 0,3.1 2.6,3.1
        F 3.3,6 0,6 0,0 | 0,3.1 2.6,3.1
        G 3.6,5 1.7,6 0,4.1 0,1.9 1.7,0 3.7,1.2 3.7,2.9 2.1,2.9
        H 0,0 0,6 | 3.6,0 3.6,6 | 0,3.1 3.6,3.1
        I 0,0 0,6
        J 2.4,6 2.4,1.5 1.2,0 0,1.2
        K 0,0 0,6 | 3.4,6 0,2.7 | 1.2,3.8 3.6,0
        L 0,6 0,0 3.1,0
        M 0,0 .5,6 2.4,2.2 4.3,6 4.8,0
        N 0,0 0,6 3.7,0 3.7,6
        O 2,6 0,4.1 0,1.9 2,0 4,1.9 4,4.1 2,6
        P 0,0 0,6 3.3,4.4 0,2.7
        Ø 2,6 0,4.1 0,1.9 2,0 4,1.9 4,4.1 2,6 | .4,-.4 3.6,6.4
        Æ 0,0 2.4,6 5.2,6 | 2.6,6 2.6,0 5.3,0 | 2.6,3.1 4.6,3.1 | .8,2.1 2.6,2.1
        ß 0,0 0,4.7 1.5,6 2.9,4.7 1.4,3.3 3.2,1.6 1.5,0
        Q 2,6 0,4.1 0,1.9 2,0 4,1.9 4,4.1 2,6 | 2.4,1.7 4.2,-.5
        R 0,0 0,6 3.3,4.4 0,2.8 3.6,0
        S 3.4,5.2 1.7,6 .1,4.6 3.5,1.6 1.8,0 0,.8
        T 0,6 3.8,6 | 1.9,6 1.9,0
        U 0,6 0,1.3 1.2,0 2.4,0 3.6,1.3 3.6,6
        V 0,6 2,0 4,6
        W 0,6 1.3,0 2.7,4 4.1,0 5.4,6
        X 0,6 3.8,0 | 0,0 3.8,6
        Y 0,6 1.9,2.9 3.8,6 | 1.9,2.9 1.9,0
        Z 0,6 3.6,6 0,0 3.7,0
        0 1.7,6 0,4.2 0,1.8 1.7,0 3.4,1.8 3.4,4.2 1.7,6
        1 0,4.6 1.4,6 1.4,0
        2 0,4.7 1.6,6 3.2,4.6 0,0 3.4,0
        3 0,5.4 1.7,6 3.2,4.7 1.2,3.2 3.4,1.6 1.7,0 0,.7
        4 2.6,0 2.6,6 0,1.8 3.6,1.8
        5 3.2,6 .4,6 .2,3.4 1.8,3.8 3.4,2 1.8,0 0,.7
        6 2.8,6 .2,2.9 .2,1.4 1.8,0 3.4,1.5 1.8,3.3 .2,2
        7 0,6 3.4,6 1,0
        8 1.7,3.2 .2,4.7 1.7,6 3.2,4.7 1.7,3.2 0,1.5 1.7,0 3.4,1.5 1.7,3.2
        9 .6,0 3.2,3.1 3.2,4.6 1.6,6 0,4.5 1.6,2.7 3.2,4
        . 0,0 0,.5
        , .5,.5 0,-1
        : 0,.6 0,1.1 | 0,3.4 0,3.9
        ; .5,.5 0,-1 | .5,3.3 .5,3.8
        ' 0,6 0,4.4
        " 0,6 0,4.4 | 1.3,6 1.3,4.4
        ` 0,6 1,4.8
        ´ 1,6 0,4.8
        - 0,2.8 2.6,2.8
        _ 0,0 3.4,0
        = 0,2 2.8,2 | 0,3.8 2.8,3.8
        + 0,2.9 3,2.9 | 1.5,4.4 1.5,1.4
        * 1.5,5.8 1.5,3 | .2,5.1 2.8,3.7 | .2,3.7 2.8,5.1
        / 0,-.4 2.6,6.4
        \ 0,6.4 2.6,-.4
        | 0,-.6 0,6.6
        [ 1.4,6.4 0,6.4 0,-.4 1.4,-.4
        ] 0,6.4 1.4,6.4 1.4,-.4 0,-.4
        ( 1.3,6.4 0,4.4 0,1.6 1.3,-.4
        ) 0,6.4 1.3,4.4 1.3,1.6 0,-.4
        < 2.8,5 0,3 2.8,1
        > 0,5 2.8,3 0,1
        ^ 0,4.2 1.3,6 2.6,4.2
        ~ 0,2.6 .9,3.4 2.1,2.4 3,3.2
        ! 0,6 0,1.8 | 0,.5 0,0
        ? 0,5 1.5,6 3,4.7 1.4,3.1 1.4,1.9 | 1.4,.5 1.4,0
        # .9,5.4 .5,.6 | 2.9,5.4 2.5,.6 | 0,2.1 3.2,2.1 | .2,3.9 3.4,3.9
        & 3.6,0 .7,4.6 1.6,6 2.5,4.7 .2,2 .2,1.2 1.4,0 3.5,2.6
        $ 3.2,4.6 1.6,5.4 .2,4.3 3.2,1.7 1.7,.6 0,1.4 | 1.7,6.6 1.7,-.6
        % 3.6,6 0,0 | .7,6 0,5.2 .7,4.4 1.4,5.2 .7,6 | 2.9,1.6 2.2,.8 2.9,0 3.6,.8 2.9,1.6
        """);

    // What stands above or below a letter in other languages, from the middle of it: the letters that have it, those without it, and its strokes.
    private static readonly (string With, string Without, Vector2[][] Strokes)[] Marks =
    [
        ("ÀÈÌÒÙ", "AEIOU", [[new(-0.9f, 8.2f), new(0.3f, 7f)]]),
        ("ÁÉÍÓÚÝŃŚŹĆĹŔ", "AEIOUYNSZCLR", [[new(0.9f, 8.2f), new(-0.3f, 7f)]]),
        ("ÂÊÎÔÛ", "AEIOU", [[new(-1.1f, 7f), new(0f, 8.2f), new(1.1f, 7f)]]),
        ("ÃÑÕ", "ANO", [[new(-1.3f, 7.2f), new(-0.4f, 7.9f), new(0.5f, 7.2f), new(1.4f, 7.9f)]]),
        ("ÄËÏÖÜŸ", "AEIOUY", [[new(-0.9f, 7.2f), new(-0.9f, 7.7f)], [new(0.9f, 7.2f), new(0.9f, 7.7f)]]),
        ("ÅŮ", "AU", [[new(0f, 8.5f), new(-0.7f, 7.8f), new(0f, 7.1f), new(0.7f, 7.8f), new(0f, 8.5f)]]),
        ("ŠČŘŽĚŇĎŤĽ", "SCRZENDTL", [[new(-1.1f, 8.2f), new(0f, 7f), new(1.1f, 8.2f)]]),
        ("ÇŞĄĘ", "CSAE", [[new(0f, 0f), new(0.6f, -1f), new(-0.4f, -1.7f)]]),
    ];

    private static Dictionary<char, Letter> Read(string text)
    {
        var all = new Dictionary<char, Letter>();
        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            Vector2[][] strokes = [.. line[1..].Trim().Split(" | ").Select(stroke => stroke.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(corner =>
            {
                string[] xy = corner.Split(',');
                return new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
            }).ToArray())];
            all[line[0]] = new Letter(strokes, strokes.Max(s => s.Max(c => c.X)));
        }
        return all;
    }

    /// <summary>A letter with whatever stands above it. Null if there is none like it, as for other alphabets.</summary>
    public static Letter? Of(char letter)
    {
        char capital = char.ToUpperInvariant(letter);
        if (All.TryGetValue(capital, out Letter? plain)) return plain;
        foreach (var (with, without, marks) in Marks)
        {
            int at = with.IndexOf(capital);
            if (at < 0) continue;
            plain = All[without[at]];
            return All[capital] = new Letter([.. plain.Strokes, .. marks.Select(s => s.Select(c => c + new Vector2(plain.Wide * 0.5f, 0f)).ToArray())], plain.Wide);
        }
        return null;
    }

    /// <summary>Whether all of it can be written.</summary>
    public static bool Has(string text) => text.All(c => c == ' ' || Of(c) != null);

    /// <summary>How wide a word is, in the same measure.</summary>
    public static float Wide(string text)
    {
        float wide = 0f;
        foreach (char c in text) wide += (c == ' ' ? 1.8f : Of(c)?.Wide ?? 0f) + Between;
        return MathF.Max(wide - Between, 0f);
    }
}
