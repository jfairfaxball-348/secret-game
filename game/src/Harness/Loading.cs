using System;
using System.Collections.Generic;
using System.Globalization;

namespace SecretGame.Game.Harness;

/// <summary>How long each part of loading took, since the program was started. "sg run" and "sg export" print it.</summary>
internal static class Loading
{
    private static readonly List<string> Parts = [];
    private static double _last;

    /// <summary>This part is done. The next one begins here.</summary>
    public static void Done(string what)
    {
        double now = Report.SinceLaunch() / 1000;
        Parts.Add(string.Create(CultureInfo.InvariantCulture, $"{what} {now - _last:F2}"));
        _last = now;
    }

    public static string Told => string.Join(", ", Parts);
}
