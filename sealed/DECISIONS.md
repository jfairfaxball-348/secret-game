# Decisions

Newest last. Format: number, session, decision, reason. Supersede old entries rather than deleting them.

1. **S00. Godot 4.8 .NET with C#.** Free, light enough for 16 GB of RAM, scenes are text that agents can edit, and it runs headless. C# gives compile-time checks and enough speed for simulation. Unreal is too heavy for this laptop and for unattended agents. Session 01 confirms the choice on the real machine.
2. **S00. The simulation is a plain .NET library with no Godot types.** Most of the game can then be tested in seconds without an engine.
3. **S00. The camera never needs aiming.** The player dislikes the mouse, and keyboard play must be equal to controller play.
4. **S00. Fluid runs on a height grid, not particles or voxels.** It gives the readable, mouldable behaviour we need at a cost we can afford, and the grids can later be joined into one world.
5. **S00. No text dumps, collectibles, shops, crafting or fetch quests.** All are stated dislikes.
6. **S00. Sessions commit straight to the default branch.** There is one worker at a time and no reviewer who may see the diff.

## Tools installed

| Tool | Version | Source | Session |
|---|---|---|---|
