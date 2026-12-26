using System;
using System.Diagnostics;
using Godot;

namespace SecretGame.Game.Harness;

public static class Report
{
    /// <summary>What the run was drawn with. Holds nothing that identifies the machine's owner.</summary>
    public static Godot.Collections.Dictionary Environment(Viewport viewport)
    {
        Vector2 size = viewport.GetVisibleRect().Size;
        Vector2I pixels = viewport.GetTexture() is { } texture ? new Vector2I(texture.GetWidth(), texture.GetHeight()) : new Vector2I((int)size.X, (int)size.Y);
        return new Godot.Collections.Dictionary
        {
            ["engine"] = Engine.GetVersionInfo()["string"],
            ["build"] = OS.HasFeature("editor") ? "development" : OS.IsDebugBuild() ? "debug export" : "release export",
            ["graphics"] = RenderingServer.GetVideoAdapterName(),
            ["driver"] = RenderingServer.GetCurrentRenderingDriverName(),
            ["api"] = RenderingServer.GetVideoAdapterApiVersion(),
            ["pixels"] = $"{pixels.X}x{pixels.Y}",
            ["managed_mb"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 1),
            ["process_mb"] = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0, 1),
            ["video_mb"] = Math.Round(RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576.0, 1),
        };
    }

    /// <summary>Milliseconds since Windows created this process, which is what a person waiting would feel.</summary>
    public static double SinceLaunch() => (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
}
