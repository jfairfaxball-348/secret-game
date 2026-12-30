using System;
using Godot;
using SecretGame.Core.Flow;

namespace SecretGame.Game.Play;

public sealed partial class Player
{
    // All of them affect the land. Spend bones only on the nearest ones, using the same
    // triangles and material as the living figure, already drawn at the first rehearsal.
    private const int NearSites = 12;
    private readonly Figurine[] _stone = new Figurine[NearSites];
    private readonly Remnant?[] _shownSites = new Remnant?[NearSites];
    private static readonly StringName Fired = "fired";

    private void ShowSites(Vector3 at)
    {
        var all = _view.Remains;
        if (all.Count == 0) return;
        Span<int> nearest = stackalloc int[NearSites];
        Span<float> costs = stackalloc float[NearSites];
        int count = 0;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            float d = at.DistanceSquaredTo(all[i].At.Out());
            int k = count;
            while (k > 0 && costs[k - 1] > d)
            {
                if (k < NearSites) (nearest[k], costs[k]) = (nearest[k - 1], costs[k - 1]);
                k--;
            }
            if (k == NearSites) continue;
            (nearest[k], costs[k]) = (i, d);
            count = Math.Min(count + 1, NearSites);
        }
        for (int i = 0; i < count; i++)
        {
            Remnant site = all[nearest[i]];
            Figurine clay = _stone[i];
            if (_shownSites[i] != site)
            {
                clay.Fit(site.Owner);
                clay.Dress(site.Marks);
                clay.Show(site.Shape, Vector3.Zero, 1f, Vector2.Zero, 0f);
                _shownSites[i] = site;
                clay.Visible = true;
            }
            Vector3 foot = site.At.Out();
            float age = Math.Max(_view.SeenSteps - site.Began, 0) / 30f;
            float ground = _view.Seen.GroundAt(foot.X, foot.Z);
            float sinks = Mathf.SmoothStep(0f, 0.54f, age);
            foot.Y = Mathf.Lerp(foot.Y, ground - 0.12f, sinks);
            clay.Position = foot;
            clay.SetInstanceShaderParameter(Fired, 0.01f + 0.99f * Mathf.SmoothStep(0f, 8f, age));
        }
    }
}
