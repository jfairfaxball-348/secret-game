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

15. **S02. The grid is 256 x 256 with cells of 100/256 m, and every land uses that size of cell.** Chosen from captures at play distance: 192 is visibly coarser at banks and ledges, 384 looks almost the same and takes 6 ms a step in the worst case. Skin, cohesion and slopes were tuned at this size, so a larger land gets more cells and not larger ones.
16. **S02. Rock is one stack of thin bands that each column shifts and toughens; loose matter is kept apart from it.** This makes ledges, falls and undermined banks out of two simple rules (hard rock wears and topples less, loose matter slides), and costs two numbers a cell. A list of layers for each column would have been slower and no better to look at. Real overhangs are impossible on a height grid and are not attempted.
17. **S02. Flows are kept in whole units too, so a save is exact, to the last bit.** Tuning is not saved: old lands follow new settings. Changes of format keep a reader and a file of the old kind for ever.
18. **S02. Motion is carried along by the fluid (`Carry` = 1), and drag goes by the square of the speed of the whole cell.** This adds to decision 12. Without the first, streams on even slopes broke into a ladder of separate waves. Without the second, every river turned to follow the grid. Stronger smoothing also kept streams whole but ironed out every surge, and surges are most of what there is to watch.
19. **S02. Drawing calls fluid in, and calls less the more has gathered.** Taking only what lies under the drawer was dull. Calling at full strength all the time heaped a lake 16 m high.
20. **S02. The renderer draws a smooth surface through the cells, for ground and fluid alike,** and a shore is where the two cross. It removed the staircase from shores, ledges and ridges at almost no cost. Anything that stands on the ground has to use the same formula (`LandPicture.Smooth`).
21. **S02. The tools refuse whatever they do not understand,** and a staged run ends as soon as a script fails. A lost argument had made an hour of pictures show something else than was asked for.
22. **S03. The land works out its own shadow on the processor** (`Shade`), and the engine's sun shadow is only for things that stand on it. The same look for 0.5 ms in place of 2.8.
23. **S03. No screen-space ambient occlusion.** It made the engine draw everything twice. A coarse map of the heights around a place does it (`Surroundings`).
24. **S03. Fluid is lit by its own shader alone:** black ALBEDO, all light in EMISSION and `light()`. One shared file (`silver.gdshaderinc`) serves pools, falls, drops and pours, so that they are visibly one stuff.
25. **S03. What falls past the rim is worked out from when and how it left,** not simulated. Ropes run out to a point and become drops.
26. **S03. The land, and all that follows it for the eye, runs on a thread of its own, and the main thread never waits for it.** This refines decision 10: it is still one thread, and still exact. On the main thread one step in a hundred took 20 ms, and each was a hitch. The price is that fluid is drawn 17 ms later than before, 50 ms at most. In return nobody outside may touch the land while a step is under way: `LandView.Seen` answers questions, `BeforeStep` takes orders.
27. **S03. The edge of fluid is drawn from the root of its depth where a front runs, and from its level where a lake lies.** With the level alone, every front hopped from cell to cell, up to 0.36 m at once, and stood still in between. Stills never showed it, only one line of the picture stacked over time (`--slit`).
28. **S03. Only calm fluid mirrors sharply.** Fast and frothing fluid, and the rings around a pour, take a rough guess at what is around. A sharp picture broken up by ripples looked like agate or like rows of little eyes.
29. **S03. The constants of the flow stay as Session 02 left them.** Session 03 was to tune speed and viscosity until watching is a pleasure. Strips over five seconds at three places, and eight moments across five minutes, gave no reason to. What had looked wrong in the motion was the drawing of it.
30. **S03. Only weight is bright.** The ground of the first palette (`Palette.Half`) was made a quarter darker for that, and even the sun has no disc. A new depth is a new record of ten colours and nothing else.
31. **S03. Three levels of quality, high by default.** Sharpness goes first because nearly all the time is spent on colouring pixels. High takes 5 ms of graphics time here, so the lower two are for weaker machines.
32. **S03. A dam that is to burst stands too steep, or is held by something that lets go.** Loose matter at its own slope never bursts. Fluid that loosens the ground it soaks was tried as a new constant and hardly helped, so it was taken out again.
33. **S03. Whatever can ever appear is drawn in the first picture.** The graphics driver prepares a material when it is first drawn, and on a machine that has never seen it the frame waits. A plain engine material that turned up in play held one up for 1.8 s here. So everything is made while loading, and `LandView.Rehearse` has it drawn at once, though it shows nothing yet. `sg run` names every frame that had to prepare something later.

Tried in S03 and dropped: the engine's sun shadow for the land (2.8 ms), soft edges on that shadow (1.2 ms), SSAO (2 to 3 ms), a shadow of the pour (a hard black bar across the pool), a sharp mirror for all fluid (ten times the cost, and worse).

34. **S04. Whoever moves about is our own code in `core`, 120 steps a second, without the engine's physics.** The ground is only heights to them (`IGround`). So bots and tests play the real thing, 4500 journeys in a minute, and a press answers in the step in which it is heard. The price: anything that is not a height, such as other bodies or things that stand on the land, must be told to it by us.
35. **S04. Light is quick, high and slippery, heavy is slow, low and sure.** Light goes over things and heavy goes up them. Every number of moving runs smoothly through three values: empty, half full, full. All of them are in `BodyTuning`.
36. **S04. Gliding goes by weight.** Held on after a slip, a body glides, and the slope pulls it the more the heavier it is. Whoever fills up on the hill and empties at its foot is fast for nothing. It was not in the brief, and it makes a way of travelling out of the two verbs.
37. **S04. The eye looks after itself,** and never enters the ground. The second stick only nudges it. Nothing ever needs it.
38. **S04. The figure is a thing that hung from a line.** A ring where a head would be, a cord through it that was cut, a drop floating in the ring, a plumb bob at the hip. The cord stands straight up over whoever is light, running or not, and lies limp on whoever is heavy, so weight can be read from behind at a glance, and pouring makes it rise. It is dark with pale marks, like a line for sounding depths, so some of it shows on any ground. It first streamed behind the runner, which said "scarf" and *Journey* at once. The bob runs out to the ground in a jump and shows where one will land, so there is no marker. How full the body is shows as damp that climbs in it, without a hard line.
39. **S04. We keep track of the hands ourselves, not with the engine's input map.** A tap that is over before the next picture has to count, what was used last has to be known, and all of it can be tested without the engine. Keys go by where they lie, not by what is printed on them.
40. **S04. Falling past the rim is no end.** One falls into haze, and out of haze above the place where one last stood well. It costs 2 seconds and nothing else, until some session has a reason to make it cost more.
41. **S04. The fluid mirrors and shows a body as 30 round limbs,** handed to its shader in one small picture. Drawing the scene twice would have cost several milliseconds. Other bodies can be given to it the same way, a few at a time.
42. **S04. Hints are little figures over a button, without a word.** They are the real body, played on a small level place, so they change when moving changes. They only show what the player could have done for a while and has not, and never what they have done once.
43. **S04. The pause is the only screen there is.** One line of figures, each over its button, where buttons are changed, and six words below: GO ON, SHAKE, RUMBLE, DETAIL, RESET, LEAVE. It opens by itself when the controller goes or the window falls behind another. The arrows, enter and escape always work in it, so that nobody can lock themselves out.
44. **S04. Our own letters, cut from straight strokes.** There is no font in the game, and nothing to license.
45. **S04. It starts at once, in full screen.** No title, no menu, nothing to press first. Staged runs are told to use a window.
46. **S04. Three pictures may wait for the screen,** as the engine has it. With two, a press would show one refresh sooner, but a private desktop cannot show whether that makes play uneven here, and unevenness is worse than 16 ms. For the session on performance.
47. **S04. A bot that is stuck lets go of weight,** as a player would. At full weight 2 of 4500 journeys ended in a gorge with walls of 3 to 6 m. Making heavy bodies climb better would have cost them their character. Whoever is too heavy for a place can always pour, and that is a lesson the game can teach without a word.

Tried in S04 and dropped: the engine's own calls for drawing lines (13 microseconds each, 40 to 60 ms a picture for the pause).

## Tools installed

All of these are portable copies inside `.local/`. `.\sg setup` fetches the first three; the build fetches the rest.

| Tool | Version | Source | Session |
|---|---|---|---|
| Godot Engine, .NET build, Windows x64 | 4.8-stable | github.com/godotengine/godot-builds | 01 |
| Godot export templates, .NET build (Windows files only) | 4.8-stable | github.com/godotengine/godot-builds | 01 |
| .NET SDK, Windows x64 zip | 10.0.405 | builds.dotnet.microsoft.com | 01 |
| Godot.NET.Sdk, GodotSharp (packages) | 4.8.0 | nuget.org | 01 |
| xunit.v3 (package, tests only) | 4.0.4 | nuget.org | 01 |
