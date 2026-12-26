# Decisions

Newest last. Format: number, session, decision, reason. Supersede old entries rather than deleting them.

1. **S00. Godot 4.8 .NET with C#.** Free, light enough for 16 GB of RAM, scenes are text that agents can edit, and it runs headless. C# gives compile-time checks and enough speed for simulation. Unreal is too heavy for this laptop and for unattended agents. Session 01 confirms the choice on the real machine.
2. **S00. The simulation is a plain .NET library with no Godot types.** Most of the game can then be tested in seconds without an engine.
3. **S00. The camera never needs aiming.** The player dislikes the mouse, and keyboard play must be equal to controller play.
4. **S00. Fluid runs on a height grid, not particles or voxels.** It gives the readable, mouldable behaviour we need at a cost we can afford, and the grids can later be joined into one world.
5. **S00. No text dumps, collectibles, shops, crafting or fetch quests.** All are stated dislikes.
6. **S00. Sessions commit straight to the default branch.** There is one worker at a time and no reviewer who may see the diff.
7. **S01. Godot 4.8 .NET with C# is confirmed.** On the real machine a 192x192 grid with wear takes 0.15 ms a step against a budget of 3, a lit scene takes 2.4 ms of graphics time at 1080p, the exported program shows its first picture in 1.8 to 3.4 s, and it all works unattended. Nothing measured argues for another engine.
8. **S01. Vulkan is the main graphics back end, Direct3D 12 the fallback.** Drawing costs the same and the pictures match to 0.015 of 255. But the first launch ever takes 6.8 s to the first picture on Direct3D 12 against 2.6 to 3.4 s on Vulkan, and that gap grows with every shader. Direct3D uses about 250 MB less memory, which we do not need.
9. **S01. Everything an agent runs happens on a private Windows desktop,** with no sound and its own settings folder (`tools/kit/Stage.cs`). It protects the secret, cannot disturb the player, works with the lid closed and the display off, and always ends. No new tool may open a window any other way.
10. **S01. The simulation stays on the processor, on one thread.** Vectorised C# is fast enough for four times the planned number of cells. Moving it to the graphics chip would cost determinism, easy tests and easy saving.
11. **S01. Volume is counted in whole units of 2^-16 m, stored in ordinary floats.** Conservation is then exact by construction, not approximately true and corrected. It limits heights and depths to 256 m, which is plenty.
12. **S01. The fluid is a local-inertia scheme with implicit laminar drag, cohesion between strands, and steps split by depth.** The plain virtual-pipes method alone broke into jagged fronts and exploded in deep fluid. Both faults were measured, fixed and are guarded by tests. See `TECH.md`.
13. **S01. Nothing is installed on the machine.** The engine, the SDK and the export templates are portable copies in `.local/tools`, with their checksums pinned in `tools/setup.ps1`.
14. **S01. Commits go through `sg save`.** It refuses to commit personal details, hints or stray files, writes only the allowed subjects, and uses a neutral author. The first commit of Session 01 (`391f633`) went out under the player's own git identity before this existed. Pushed history is not rewritten, so it stays.

## Tools installed

All of these are portable copies inside `.local/`. `.\sg setup` fetches the first three; the build fetches the rest.

| Tool | Version | Source | Session |
|---|---|---|---|
| Godot Engine, .NET build, Windows x64 | 4.8-stable | github.com/godotengine/godot-builds | 01 |
| Godot export templates, .NET build (Windows files only) | 4.8-stable | github.com/godotengine/godot-builds | 01 |
| .NET SDK, Windows x64 zip | 10.0.405 | builds.dotnet.microsoft.com | 01 |
| Godot.NET.Sdk, GodotSharp (packages) | 4.8.0 | nuget.org | 01 |
| xunit.v3 (package, tests only) | 4.0.4 | nuget.org | 01 |
