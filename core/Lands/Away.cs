namespace SecretGame.Core.Lands;

/// <summary>
/// How time goes by on the lands while nobody is there. Each of them knows at which hour somebody was last there, and the journey knows what hour it is. That only ever goes on: by the time between two
/// openings of the book, and by a fixed time for every fall. Nobody here looks at a clock.
/// </summary>
public static class Away
{
    /// <summary>For how many hours one falls, as far as the lands are concerned.</summary>
    public const double Fall = 24;
    /// <summary>After so many hours two thirds of all that can grow has. After three days nearly all of it has.</summary>
    public const double Slow = 28.8;
    /// <summary>Whoever is back within this has only looked away. Everything is exactly as it was.</summary>
    public const double Brief = 1.0 / 6;
    /// <summary>More than a year is as good as a year.</summary>
    public const double Most = 366 * 24;
    /// <summary>Whoever was away for so long gets a gentler welcome.</summary>
    public const double Long = 72;
    /// <summary>Time is not the same all the way down. Whoever comes back to the lands above for the first time finds that at least so many hours have gone by there.</summary>
    public const double Ages = 400;

    /// <summary>The hours between two moments by the clock on the wall. Somebody may have set that back, or far forward, or it may have been wrong all along. Then it is nothing, or a year at most.</summary>
    public static double Between(DateTime then, DateTime now) => then == default || now <= then ? 0 : Math.Min((now - then).TotalHours, Most);

    /// <summary>How much of something there is after so many more hours, 0 to 1: a lot at first, and then less and less. In how many parts they come makes no difference.</summary>
    public static float Ripen(float ripe, double hours) => hours <= 0 ? ripe : (float)Math.Clamp(1 - (1 - (double)ripe) * Math.Exp(-hours / Slow), ripe, 1);
}
