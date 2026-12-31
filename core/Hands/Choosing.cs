namespace SecretGame.Core.Hands;

/// <summary>What a press means while the world stands still.</summary>
public enum Go { Up, Down, Left, Right, Choose, Back }

/// <summary>
/// What the player can do while the world stands still. One row holds everything that hands can do, and whatever is bound to one of them can be changed
/// there; the other row holds the few things that need a word. It hears presses and knows nothing of how it is drawn.
/// </summary>
/// <param name="always">What always means the same here, however things are bound, so that nobody can lock themselves out.</param>
public sealed class Choosing(Preferences preferences, IReadOnlyDictionary<Source, Go> always)
{
    /// <summary>The acts that somebody can do. Those that belong together are changed one after the other. Whoever makes a new act work adds it here.</summary>
    public static readonly Act[][] Deeds =
    [
        [Act.Up, Act.Left, Act.Down, Act.Right], [Act.Jump], [Act.Slip], [Act.Strike], [Act.Heavy], [Act.Focus], [Act.Draw], [Act.Pour],
        [Act.Gear], [Act.Depths], [Act.EyeUp, Act.EyeLeft, Act.EyeDown, Act.EyeRight], [Act.Pause],
    ];

    public enum Word { On, Shake, Rumble, Detail, Usual, Leave }

    public static readonly Word[] Words = Enum.GetValues<Word>();
    private static readonly string[] Details = ["low", "middle", "high"];

    public bool Open { get; private set; }
    /// <summary>In the row of words, and not in that of the deeds.</summary>
    public bool Below { get; private set; } = true;
    public int Deed { get; private set; }
    public Word At { get; private set; }

    /// <summary>For which act of the chosen deed something is to be pressed now, or null if nobody was asked.</summary>
    public Act? Asks => _asks < 0 ? null : Deeds[Deed][_asks];
    private int _asks = -1;

    /// <summary>Seconds since something was last chosen or changed, for whoever draws it.</summary>
    public float Since { get; private set; }

    /// <summary>The player wants to stop playing.</summary>
    public bool Leaves { get; private set; }
    /// <summary>Whoever only presses things at random never wants to, and plays on.</summary>
    public bool Stays { get; init; }

    /// <summary>Counts the changes to what the player has set.</summary>
    public int Changes { get; private set; }

    public void Begin()
    {
        (Open, Below, At, Deed, _asks, Since) = (true, true, Word.On, 0, -1, 0f);
    }

    public void Step(float seconds) => Since += seconds;

    /// <summary>How much of a setting there is, in quarters or in thirds.</summary>
    public (int Of, int Most) Level(Word word) => word switch
    {
        Word.Shake => ((int)MathF.Round(preferences.Shake * 4f), 4),
        Word.Rumble => ((int)MathF.Round(preferences.Rumble * 4f), 4),
        Word.Detail => (Array.IndexOf(Details, preferences.Quality) + 1, 3),
        _ => (0, 0),
    };

    public void Press(Source source)
    {
        if (!Open) return;
        Since = 0f;
        if (Asks is { } asked)
        {
            // Whoever changed their mind presses what brought them here. Everything else can be bound, also what means something in this row.
            bool back = asked != Act.Pause && (always.TryGetValue(source, out Go go) && go == Go.Back && source.Device == Device.Keys || Of(source) == Act.Pause);
            if (!back)
            {
                preferences.Bindings.Move(asked, source);
                Changes++;
            }
            if (back || ++_asks >= Deeds[Deed].Length) _asks = -1;
            return;
        }
        switch (Means(source))
        {
            case Go.Up: Below = false; break;
            case Go.Down: Below = true; break;
            case Go.Left: Sideways(-1); break;
            case Go.Right: Sideways(1); break;
            case Go.Back: Open = false; break;
            case Go.Choose when Below: Use(); break;
            case Go.Choose: _asks = 0; break;
        }
    }

    private void Sideways(int by)
    {
        if (Below) At = Words[(Array.IndexOf(Words, At) + by + Words.Length) % Words.Length];
        else Deed = (Deed + by + Deeds.Length) % Deeds.Length;
    }

    private void Use()
    {
        // Everything goes down by one, and from nothing back to all of it.
        static float Less(float share) => share <= 0.01f ? 1f : MathF.Max(0f, MathF.Round(share * 4f) - 1f) / 4f;
        switch (At)
        {
            case Word.On: Open = false; return;
            case Word.Leave when Stays: Open = false; return;
            case Word.Leave: Leaves = true; return;
            case Word.Shake: preferences.Shake = Less(preferences.Shake); break;
            case Word.Rumble: preferences.Rumble = Less(preferences.Rumble); break;
            case Word.Detail: preferences.Quality = Details[(Array.IndexOf(Details, preferences.Quality) + Details.Length - 1) % Details.Length]; break;
            case Word.Usual: preferences.Bindings.Reset(); break;
        }
        Changes++;
    }

    private Act? Of(Source source)
    {
        foreach (Act act in Bindings.Acts) if (preferences.Bindings.Of(act).Contains(source)) return act;
        return null;
    }

    private Go? Means(Source source)
    {
        if (always.TryGetValue(source, out Go go)) return go;
        return Of(source) switch
        {
            Act.Up => Go.Up,
            Act.Down => Go.Down,
            Act.Left => Go.Left,
            Act.Right => Go.Right,
            Act.Jump => Go.Choose,
            Act.Slip or Act.Pause => Go.Back,
            _ => null,
        };
    }
}
