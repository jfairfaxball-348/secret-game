# Tech

How to build, run, look at and measure everything. Keep this true: if a command changes, change it here in the same commit.

## Commands

One entry point, from the repository root, in PowerShell (`.\sg build`) or Git Bash (`./sg.cmd build`). Nothing needs to be installed on the machine first except Git.

| Command | What it does | Takes |
|---|---|---|
| `.\sg setup` | Fetches the pinned engine, SDK and export templates into `.local\tools`, checked by SHA-512. Once per clone. | 2 to 3 min |
| `.\sg build` | Compiles everything, and prepares assets if any changed | 2 to 8 s |
| `.\sg test` | Runs every test. `.\sg test Deep` runs those whose full name contains the word | 9 s |
| `.\sg run` | Plays in real time on a private desktop and prints how smooth it was, where the time went, its slowest frames, and what was drawn for the first time too late. `--seconds=15` | that + 5 s |
| `.\sg capture NAME` | Saves chosen frames, one contact sheet and a report in `captures\NAME` | 5 to 15 s |
| `.\sg export` | Builds the Windows program into `build\secret-game`, then proves two launches with no developer tools on the path, the first as on a machine that has never seen the program | 30 s |
| `.\sg bench` | Times the simulation. `--cells=192,256` for some sizes only | 15 s |
| `.\sg lab NAME` | Runs one land many ways at once, without the engine, and draws maps seen from above in `captures\NAME.png` | 1 s for every 30 s of a land's time |
| `.\sg prices` | Times each rendering feature on this graphics chip. `--only=shadow` for some of them, `--only=our` for the parts of our own picture | 35 s |
| `.\sg swatch` | Draws the patterns that all materials are made from, to `captures\swatch.png` | 2 s |
| `.\sg state` | Describes the machine: chips, drivers, lid, display, power | 2 s |
| `.\sg check` | Looks for personal details, hints and misplaced files | 1 s |
| `.\sg save 3` | Checks, commits everything as `Session NN: checkpoint 3`, pushes. `.\sg save complete` at the end, after updating `STATE.md` | 5 s |

Every command exits with 0 only if it worked. An engine error, a script exception or a shader error in the output counts as failure even when the engine itself exits with 0, and stops the run three seconds later. An option nobody knows is refused, so list new ones in `RunOptions.Known`.

`--built` skips the build. Build once, then run several commands side by side with it. Two builds at once fight over files and fail. Three captures at a time is a good number for this machine. Anything that measures time must run alone.

**Always go through `sg`.** There is no .NET on the machine outside `.local`, so anything started directly fails with "You must install .NET". Do not use `.\sg run --visible`: it shows the game on the player's screen.

### Taking pictures

`.\sg capture NAME [options]`, for example:

```
.\sg capture river --frames=30,700,2200 --columns=3 --size=1280x720 --seed=4
.\sg capture front --frames=600:4:12 --columns=4              twelve frames, four apart, from frame 600
.\sg capture close --frames=700 --view=-32,46,30,-14,26,2     fixed camera: eye, then target
```

- 60 frames are one second. Time is exact, so frame N is the same moment on every run. **Two runs give bit-identical pictures**, so `cmp` on two PNGs is a fair regression test.
- Only frames near a kept one are drawn (16 before it). The rest are simulated at full speed: two minutes of play take about 6 seconds. Add `--draw-all` if something only moves when drawn, such as particles.
- Look at `sheet.png` first. It costs one image. A capture of a single frame has no sheet.
- Default size is 1920x1080.

More options, for `capture` and `run`:

| Option | Meaning |
|---|---|
| `--near=x,z,turn,distance,rise/...` | The distance the game is played at: looks at that place on the ground from that direction (degrees), with a figure 1.8 m tall standing there. Several places take turns of half a second. `--nobody` leaves the figure out |
| `--do="pour:x,z,radius,m³/s@from-to; draw:x,z,reach,m³/s@from-to; press:x,z,radius,metres@from-to"` | Timed actions, in seconds of the land's own clock |
| `--load=NAME` | Starts from a stored land: a path, or a name in `captures` without `.land` |
| `--land=hollow`, `hill` or `dam`, `--cells=192`, `--seed=4`, `--set="Name=value;Name=value"` | Another test land, grid, seed, or settings from `FlowSettings` |
| `--quality=high`, `middle` or `low` | How much is drawn (`Quality.cs`) |
| `--near-from=4.5` | When several places take turns, the first stays until half a second after this |
| `--unseen` | Makes every shader of ours new to the graphics driver, as on a machine that starts the program for the first time. Loading then takes 7 to 8 s |
| `--fov=42` | How wide the camera sees, in degrees |
| `--crop=left,top,width,height` | Keeps only that part of each picture |
| `--slit=x0,y0,x1,y1` | Stacks this one line of every frame into `slit.png`, time going down. The only way to see motion in a still: what glides is a smooth line, what hops is a staircase, what stands still is upright, and every pulse is a stripe |

**Nothing that moves is judged by stills alone.** Fronts that hopped from cell to cell looked perfect in every single picture of Session 03, and showed at once in a slit.

Views that show what matters, on a land with ten minutes of history. `.\sg lab old --seed=1,4 --dry "--do=pour:-17,-18,3,7@0-900" --times=600 --save` makes it in 16 s, as `old-2-600`. Patterns need about 300 frames to settle.

| Scene | Options |
|---|---|
| Pour and fall | `--load=old-2-600 --near=-14,-14,40,17,28 "--do=pour:-17,-18,3,7@600-1200"`, frame 310 |
| Pool | `--load=old-2-600 --near=30,-30,-60,17,22 "--do=pour:28,-26,1.6,6@600-1200"`, frame 440 |
| Overflow | `--load=old-2-600 --near=44,-8,120,20,22 "--do=pour:46,-6,3,30@600-1200"`, frame 600 |
| Breach | `--land=dam --near=4,2,14,32,19`, frames 600 to 1500 |
| A front coming down | `--land=hill --near=13,2,75,15,32 --frames=520:30:12 --columns=4` |
| All of it | `--load=old-2-600 --view=62,56,78,2,9,4 "--do=pour:-17,-18,3,7@600-1200"`, frame 400 |

### Tuning, and seeing a long history quickly

`.\sg lab` runs every combination of `--ways="A=1|A=2;B=3"`, `--seed=1,2` and `--cells=192,256` at once, a row for each, with a column for each of `--times=20,60,180`. It prints numbers for each row: how much is wet, how deep it was cut, how much was moved. `--dry` takes away the test land's own spring. `--save` keeps every moment as `captures\NAME-ROW-TIME.land`, and `--load=` in a capture opens it. That is how to look at ten minutes of history: half a minute of `lab`, then a capture of 20 frames for each moment.

```
.\sg lab pour --seed=1,4 --dry "--do=pour:-17,-18,3,7@0-900" --times=60,300,600 --save --panel=300
.\sg capture late --built --load=pour-2-600 --frames=20 --view=62,56,78,2,9,4
```

## Where things are

| Folder | Holds |
|---|---|
| `core/` | The simulation and rules. Plain .NET, no engine types. `Flow/` is the fluid, the ground, their files and what is to be drawn of them. `Look/` makes patterns and shapes for the eye. `Util/` is seeded randomness, noise, checksums, the helper thread and a stopwatch |
| `game/` | The engine project. `src/Harness/` unattended runs and measuring, `src/World/` what is drawn, `shaders/`. The first lines of every shader say what it is and what to include before it |
| `tests/` | xUnit tests for `core`. `data/` holds files written by older versions, which must open for ever |
| `tools/` | `sg.ps1` all commands, `setup.ps1`, `env.ps1` paths and versions, `check.ps1`, `kit/` the private stage, machine state, benchmark, lab |
| `.local/` | Ignored. Tools, package cache, settings and saves of staged runs |
| `captures/`, `build/` | Ignored. Pictures and reports, the exported program |

`game/src/Main.cs` reads the options after a bare `--` and starts the right thing. With no options the program simply plays.

## The machine

Measured in Session 01.

| | |
|---|---|
| Processor | Intel i7-11800H, 8 cores, 16 threads, vectors of 8 floats |
| Memory | 15.7 GB, about 8.5 GB free with the agent running |
| Graphics | NVIDIA RTX 3050 Ti Laptop, 4 GB, driver 595.97. Also Intel UHD, which drives the panel |
| Display | 1920x1080 at 144 Hz, 150% scaling |
| System | Windows 11 Home, build 26300 |
| Disk | 374 GB free |
| Power | Balanced plan. Closing the lid does nothing, never sleeps, on mains or battery. All of Session 01 ran on mains |
| Already there | The player's own Godot 4.6.3 (not .NET) in Downloads and its settings in AppData: never touched. No Blender. Python 3.12, Node, GitHub CLI, VS 2022 Build Tools |

The engine picks the NVIDIA chip by itself. The Intel chip is not a fallback: the same scene takes 309 ms a frame on it.

## Working unattended

Proven in Session 01 with the **lid closed and the display off**, on both graphics back ends.

- Every staged run lives on its own private Windows desktop (`tools/kit/Stage.cs`). Its window is real and fully rendered, but never on the player's screen, taskbar or alt-tab list, and it cannot take the keyboard. It has a time limit, and dies with its parent.
- Staged runs use the silent audio driver and keep settings and saves in `.local\stage-home`, never in the player's profile.
- **Display sync must stay off in staged runs.** Nothing refreshes a private desktop, so with sync on each frame waits about 46 ms, and about half a second when the display is off. `sg` turns it off. The game itself keeps it on for the player.
- If the first back end cannot draw, `sg capture` retries with the second. Force one with `--driver=d3d12`.
- Not tested: a locked session. The private desktop is never the active one anyway, so locking should change nothing.

## Budgets

Target: 60 frames a second at 1920x1080, which is 16.7 ms.

| | Budget | Session 02 | Session 03 |
|---|---|---|---|
| Graphics chip, usual | 10 ms | 4.1 ms | 4.0 to 5.7 ms |
| Graphics chip, worst scene | 13 ms | | 7.3 ms, close to a pour that goes over the rim |
| Simulation, usual | 1 ms a step | 0.41 ms at 256x256 | 0.45 ms, on a thread of its own |
| Simulation, worst | 3 ms a step | 1.6 ms with every cell 30 m deep | 1.8 ms |
| What follows the land for the eye, on the same thread | 10 ms a step | | 1.3 to 1.6 ms, and 2.5 to 4 ms to write its pictures |
| Everything else on the main thread | 5 ms | under 0.5 ms | 0.5 to 1.5 ms |
| Whole frame, 99 in 100, and the slowest | 16.7 ms | | about 10 ms, and 15 ms |
| Process memory | 3 GB | 0.7 GB | 0.9 GB |
| Video memory | 2.5 GB of 4 | 0.2 GB | 0.33 GB |
| Launch to first picture | 10 s to playing | 3.5 to 5.7 s first ever, 2.0 to 2.5 s after | 8.0 s if the graphics driver has never seen the program, 1.9 to 2.6 s after |
| Managed rubbish per frame | near 0 | 1.5 KB | 0.3 KB |

The slowest steps are not slow work. They come in bursts of a few milliseconds, at different steps every time, while the thread runs without a break: Windows has moved it to a core that is still at a low clock. Expect any code to take five times as long now and then. On a thread that wakes thirty times a second this happens to about one step in a hundred, which then takes 10 to 20 ms. That is why the land has a thread of its own.

Handing a 1080p frame from the NVIDIA chip to the panel costs about 6 ms, but overlaps with drawing the next one. So a light scene never beats 7 ms a frame, and a heavy one costs only 1 to 2 ms more than its graphics time.

### What rendering features cost

Milliseconds on the graphics chip at 1080p, on top of a plain scene of 2.3 ms. Vulkan. Noise is about 0.1 ms. Repeat with `.\sg prices`.

| Feature | ms | Feature | ms |
|---|---|---|---|
| Sun shadow, 2 splits, 2048 | 0.6 | Both surfaces at 384x384 squares, not 510x510 | -0.5 |
| Sun shadow, 4 splits, 4096 | 1.2 | Both surfaces at 768x768 squares | 1.2 |
| Sun shadow, 4 splits, 8192, high | 2.1 | 1,000 solids of 200 triangles | 0.1 |
| Contact shading (SSAO) | 0.35 | 10,000 solids | 1.0 |
| Screen bounce light (SSIL) | 0.9 | 10,000 solids with sun shadow | 4.0 |
| Screen reflections (SSR), 48 steps | 0.55 | 40,000 solids | 4.4 |
| Glow | 0.5 | 64 point lights | 2.4 |
| Volumetric fog | 0.2 | 4 point lights with shadow | 0.6 |
| Global light field (SDFGI) | 1.0 | 50,000 particles | 0.1 |
| MSAA 2x / 4x | 0.65 / 1.3 | 10 see-through full-screen layers | 0.8 |
| TAA | 0.9 | Full-screen march, 16 steps of 2 octaves | 2.8 |
| FSR 2 at full size / from 67% | 2.8 / 0.9 | Full-screen march, 48 steps | 8.1 |
| FXAA, SMAA, depth fog | 0.2 or less | Full-screen march, 128 steps | 21 |

Shadow, SSAO, glow, fog and SMAA together: 2.7 ms. Almost anything is affordable except long per-pixel marches, so give those a low-resolution buffer or few steps.

These were measured on the plain scene of Session 01. What the parts of our own picture cost, from Session 03, near and far (`.\sg prices --only=our --load=old-2-600`):

| | Near | Far |
|---|---|---|
| Everything, quality high | 5.4 | 4.9 |
| Quality middle: drawn at 75%, a shorter mirror | 3.7 | 3.7 |
| Quality low: drawn at 50%, no mirror, glow or shadows of things | 1.6 | 1.4 |
| Fluid | 1.9 | 0.1 |
| Ground | 1.4 | 3.0 |
| Broken sides | 0.1 | 0.5 |
| The mirror in calm fluid | 0.3 | 0.1 |
| Glow | 0.7 | 0.6 |
| Shadows of things that stand on the land | 0.5 | 0.3 |
| Contact shading (SSAO), left out | 2.0 | 2.9 |

## The fluid and the ground

All in `core/Flow`. Everything outside `core` should talk to `Land`, which counts in metres from the middle of the land and keeps the books.

| File | Holds |
|---|---|
| `Land.cs` | One land: the grid, springs, drains, pour, draw, press, and totals of everything that came and went |
| `FlowGrid.cs` | The state, and what others may do to it, in cells |
| `FlowGrid.Motion.cs`, `FlowGrid.Wear.cs` | One step: moving the fluid, then wearing the ground |
| `FlowSettings.cs` | Every constant, with what it does. `--set` and `--ways` change them by name |
| `Layers.cs` | What rock lies at which height |
| `LandFile.cs` | A whole land as bytes, and back, exactly |
| `LandPicture.cs` | What a renderer needs, and the height of the ground as it is drawn |
| `LandScript.cs`, `TestLand.cs` | Timed actions as text, and stand-in lands |

### What can be done to a land

| Call | Does |
|---|---|
| `Pour(x, y, radius, units)` | Adds exactly that much in a soft round patch |
| `Draw(x, y, reach, units)` | Takes up to that much from the inner third of its reach, and calls in the rest from all of it, uphill if need be. It calls less the more has gathered, so a lake sinks smoothly while a film on a slope comes running. Call it once a step for as long as it goes on. Returns what was taken |
| `Press(x, y, radius, metres)` | For the next step only, the fluid feels the ground raised (it is pushed away) or lowered (it runs in). Gives and takes nothing. Meant for slams, heavy steps and wind |
| `PerStep(m³ per second)` | A rate in units |
| `Springs`, `Drains` | Do the same for ever |
| `Grid.RimUnits`, `Grid.RimSiltUnits` | Everything that ever fell off, for each stretch of 8 cells of rim. `Grid.StretchAt(i)` says where a stretch is and which way is out |

### One step

Each edge between two cells is a pipe holding a flow.

1. A pipe takes on some of the motion of the pipes beside it (`Cohesion`) and of those the fluid has just come through (`Carry`).
2. The difference in surface height pushes it. Thin fluid has a skin (`BeadHeight`), so that a front stands up round before it wets dry ground, and films creep back into streams.
3. The ground drags on it: by its thickness (`Viscosity`), and by the square of its speed (`Roughness`).
4. No cell may give more than it has. Then fluid and silt move.
5. Fast fluid picks up what lies loose, then the rock under it, by its hardness. Fluid that falls digs at its foot. Slow fluid drops what it carries.
6. Loose matter slides beyond a slope of 0.65. Rock stands at 1.3 times its hardness, 5 at most. What topples is loose from then on.

`Ground` is the height of everything solid, and `Loose` is how much of the top of it is loose. Rock comes from one stack of 1024 bands, 12.5 cm each, with a hardness for each band. Each column shifts the stack (`Bend`) and multiplies it (`Tough`). `Hardness` is looked up from that and is not to be written.

### What is load-bearing

Most of these were faults first. Tests guard all but the jagged comb in number 4, which has to be seen.

1. **Exact conservation.** Depth, silt, ground, loose matter and flows are whole multiples of 2^-16, and transfers are cut to whole multiples before they are given and taken. Below 256 m a 32-bit float adds such numbers without rounding, so volume is conserved to the last bit for ever, with no correction, and a save is exact. Anything that changes a field must keep to `FlowGrid.Quantise`, and heights must stay under 256 m.
2. **Repeatability.** All arithmetic is per cell. Never sum across vector lanes, never use `Vector.MultiplyAddEstimate`, never let the order of work matter. `FlowOracleTests` compares the fast version with a plain one, bit for bit: a change to the pipe law must be made in both. `FlowWidthTests` runs everything again with narrower vectors.
3. **Splitting deep steps.** Waves in deep fluid outrun the grid and blow up into a checkerboard. `PartsFor` splits the step by the deepest cell.
4. **Cohesion, but no more than half.** At 0, moving fronts break into a jagged comb. Above a half share a step, neighbours swap signs for ever.
5. **Drag by the speed of the whole cell,** not of the single pipe. Otherwise the two parts of a slanting motion are slowed differently, and every river turns to follow the grid. Limits on the speed of single pipes do the same harm.
6. **Sharp edges.** `Sharpness` works out how deep the fluid is at the edge of a cell and not in its middle. At 0, streams that run at a slant smear into sheets.
7. **Carry.** At 0, a stream on an even slope of 0.6 or more breaks into a ladder of waves with dry ground between them. At 1.5, every surge is flat within 20 m. At 1 streams stay whole and surges stay surges.
8. **Rows that sleep.** Rows where nothing can move are skipped. `NothingSleeps` turns that off, and a test proves that both give the same bits. A new pass must keep to `_from` and `_to`, or work on everything.
9. **Sliding along edges and corners in turn.** Along edges only, every heap is a pyramid with four sides.

### Time

Milliseconds a step on one thread, 30 steps a second:

| Grid | Usual | With wear | Everything 30 m deep |
|---|---|---|---|
| 128 | 0.08 | 0.11 | 0.29 (2 parts) |
| 192 | 0.16 | 0.26 | 0.92 (3 parts) |
| 256 | 0.28 | 0.43 | 1.7 (3 parts) |
| 384 | 0.70 | 1.1 | 6.3 (5 parts) |
| 512 | 2.1 | 2.7 | 13 (6 parts) |

**The grid is 256 x 256, cells of 0.39 m.** From play distance 192 looks coarser at banks and ledges, while 384 looks almost the same and breaks the budget in deep fluid. Physics that depends on the size of a cell was tuned at this one, so every land should have cells of 100/256 m, and be larger or smaller by having more or fewer of them. Width and height must be multiples of 16. `At(x, y)` gives the array index, and rows are padded, so never assume `y * Width + x`.

### Saving

`LandFile.Write` and `Read`. A land that was saved and loaded goes on to the last bit like one that was not. 215 to 265 KB for a busy 256 x 256 land, 18 ms to write and 12 ms to read. That is longer than a frame: copy the arrays on the main thread, and pack them on another.

The file has a version and a checksum. When its body changes: raise `Version`, keep a reader for the old one, and add a file written by the old one to `tests/data` with a test like `Version_1_still_opens`. Tuning is not saved, so old lands follow new settings.

### Drawing

`LandPicture.Write` gives ground, depth, silt and speed for each cell, and `LandView` hands them to the shaders as a texture. Three things to know:

- **What is drawn is a smooth surface through the cells,** not the cells. `smooth_state` in `state.gdshaderinc`, `LandPicture.Smooth` and `SeenLand` in `core` are the same formula. Whatever stands on the ground must ask `LandView.Seen`, or it will float or sink: by a centimetre on open ground, by up to 0.6 m at ledges.
- **The depth is the one to draw, not the true one.** Films too thin to see are damp ground. Beside fluid the depth goes on below zero, and where it crosses zero is the edge. For play, ask the grid.
- **Pictures are late,** by 17 ms and up to one step: 50 ms at most. The shaders blend between the last two steps, which makes 30 steps a second look like 60 or 144.

The surfaces are cut into 8 x 8 tiles, so that what is out of sight costs nothing, and dry tiles have no fluid drawn. Two squares to a cell put a corner wherever the smooth surface bends.

**The edge of fluid** (`LandPicture.cs`) is what the eye judges most. Two rules pull against each other. A still lake must end in a smooth line, so where the ground rises, the level surface is carried on under it. A front must glide and not hop from cell to cell, so there the *root* of the depth is carried on, which runs straight through a front because fluid tapers off like the square of the way. How much the ground rises from the last wet cell to the first dry one decides between them. `LandPictureTests.A_front_glides` guards the second: the worst jump is 1.3 times the usual way, and was 23 times before.

## The thread of the land

A step with everything around it takes 4 to 7 ms, and now and then 20 or more. So `LandView` does all of it on a thread of its own (`core/Util/Helper.cs`), while the main thread draws.

- **While a step is under way nobody else may touch the land.** The hooks are the only doors:

| To | Use |
|---|---|
| know where the ground is, how it slopes, how deep and fast the fluid is | `LandView.Seen` (`SeenLand`), at any moment. It answers with what is on the screen |
| pour, draw or press | `BeforeStep`. Called on the land's thread before every step. It must not touch the scene |
| hand over what a step needs from the scene, such as where somebody stands | `BeforeWork`. Called on the main thread before one or more steps begin |
| show a pour from above | `LandView.Pour(from, speed, flow, lands)` inside `BeforeStep`, together with `Land.Pour` for the fluid itself |
| save the land, or change it at once | `Settle()` first. Until the next frame the land then belongs to the main thread |

- **The main thread never waits.** If a step is late, the last picture stays for another frame. If steps take longer than they stand for, the land runs slower and the frame rate stays.
- **`Exact` is for captures:** it waits, so that frame N is the same picture on every run.
- `WarmUp` runs 40 steps on a tiny land while loading. Otherwise the first steps are compiled as they run, and hold up the land for 40 ms.
- **What appears for the first time in play holds up a frame** on a machine that has never seen it: 1.8 s for a plain engine material in a test. So make everything while loading, and have `Rehearse` draw it in the first picture, even if it shows nothing yet. The last line of `sg run` names each frame that had to prepare something new, and is missing if none did. It goes by the engine's own count, so it is right even where the driver knows the material and the frame was quick.
- `sg run` prints where the time goes: "waiting" and "handing over" are the main thread's, "aside" is the land's.

## How it looks

The brief's rule is that only weight is bright. Everything else keeps to a narrow, dull palette (`Palette.cs`, one record for each depth, handed to every shader as global values by `Apply`).

| File | Does |
|---|---|
| `core/Look/Swatch.cs` | Two 1024 x 1024 pictures of patterns that repeat without a seam: `silk` for fluid, `matter` for all else. Every shader looks them up at several sizes. Cheaper than noise for each pixel, and they blur correctly far away |
| `core/Flow/Drift.cs` | For every cell, where the fluid now in it was some time ago. The shader draws the pattern of that place, so it is carried, stretched and folded like the fluid, and as sharp as you like. Two pairs of layers begin anew by turns: every 3 s for fast fluid, every 18 s for lakes |
| `silver.gdshaderinc` | The one bright stuff: flakes that lie along the currents, under a clear surface that mirrors. Shared by pools (`fluid`), sheets over the rim (`falls`), drops (`rim_drop`, `droplet`) and pours (`stream`), so that all are visibly one thing. All light goes into EMISSION and `light()`, and ALBEDO is black |
| `mirror.gdshaderinc` | Calm fluid marches a ray over the heights in ten steps. Wild fluid takes a rough guess instead: a sharp picture in it looks like agate, and costs more |
| `sky.gdshaderinc` | `sky_at(direction)`: the background and everything that mirrors it agree. `soft_sky` in `silver` is the same without shapes, and without a point overhead, which would show as a star in every fold |
| `FarShapes.cs` | The five far shapes, drawn once into a picture |
| `rock.gdshaderinc` | Beds from the simulation's real layers, leaves within them, cracks in hard ones |
| `core/Flow/Shade.cs` | The land's shadow on itself, for ground, fluid and things alike, in one sweep over the grid. **It needs a sun that stands more over y than over x,** at most 1.5 to 1. The engine's sun shadow is only for things that stand on the land |
| `core/Flow/Surroundings.cs` | A coarse map: the light that fluid casts on what is near it, and how open a place is. Takes the place of SSAO |
| `core/Look/BrokenStone.cs` | The broken sides and the underside. Facets slope into one another over a strip: a sheer step lies between two rows of corners and shows as a black slit |
| `core/Flow/Overflow.cs`, `RimFalls.cs` | What falls past the rim. It is not simulated: the record of when and how it left is enough to know where it is |
| `core/Flow/Spray.cs`, `SprayView.cs` | Droplets where fluid lands hard, thrown once and worked out from then on |
| `Stream.cs` | A pour from above, one heavy rope that swings after whoever pours. It casts no shadow in the engine, and stirs the pool it falls into |
| `Quality.cs` | Three levels. First sharpness goes, then the mirror, then glow and shadows. The land runs the same at all of them |

None of it changes the simulation, and none of it is saved.

## Rules for code

- `core` never references the engine, never reads the clock, and gets all randomness from `Rng.For(seed, "purpose")`. A new purpose never disturbs an old one. Never use `System.Random`.
- Name the axes as `core` does: `x` right, `y` down the grid. On screen that is `x` and `z`.
- Release and debug builds both optimise `core`, so simulation timings in `.\sg run` are real.
- The main scene is code, not `.tscn`. Add scenes only where they earn it.
- Commit the `.uid` and `.import` files the engine writes. `.gitattributes` keeps every file at LF.
- Compiler warnings are errors.
- **Nothing new for the engine in a frame.** Every plain string it is handed becomes a new object, and so does every engine object put into a `Variant`, such as a texture for a shader (115 bytes and a finaliser each). So names are `static readonly StringName`s, and textures that change are bound by their `Rid` with `RenderingServer.MaterialSetParam`. This took the rubbish from 7.6 KB a frame to 0.3.
- What the eye follows (`Drift`, `Shade`, `Spray` and so on) may read the simulation and must never change it.
- Look at the first lines of a shader file for what it needs included before it. The order matters.

## Traps already found

- The export refuses to run without a classic `.sln`. That is why `secret-game.sln` is at the root and `project.godot` points up to it. An `.slnx` will not do.
- `Viewport.GetTexture().GetWidth()` is wrong for the main window when the canvas is stretched. Use `DisplayServer.WindowGetSize()`. The image itself has the right size.
- `Environment` is ambiguous between the engine and .NET. Put `using Environment = Godot.Environment;` after the other usings.
- The first frames after a feature is switched on include compiling its shaders. Let 14 or more pass before timing.
- The graphics chip changes its clock speed constantly. Compare a feature with a baseline measured right beside it, never with an old number.
- The compiler leaves a helper process running for ten minutes after a build. It holds files in `.local\tools`, so stop it before deleting that folder.
- Inside the Claude desktop app, the shell sees a private copy of `%APPDATA%`. A folder created there from here is not the one the player's own programs see.
- `Edit > replace all` on code is how a session breaks its own work. After a mechanical change, run `.\sg capture` before and after and compare the pictures with `cmp`.
- PowerShell 5.1 remembers which arguments looked like its own parameters, and passes them on without quotes. Everything after a space in `--do="pour:...; draw:..."` was lost without a word. `sg.ps1` copies every argument to make it forget.
- A shader's `varying` cannot be passed to a function as `out`. Use a local and assign it.
- A class called `Script` clashes with the engine's own. A method called `Set` on anything that is an engine object hides the engine's.
- In shaders, `E`, `PI` and `TAU` are already names, and every `uniform` and `varying` needs a line of its own.
- `pow()` of a slightly negative number is NaN. One such pixel shows as a black speck in a huge white bloom. Clamp first.
- SSAO makes the engine draw everything a second time. So does anything else that needs normals before the picture.
- Patterns placed by the direction of a face jump from one triangle to the next. Look them up along x and along z, and mix (`turned_to_x`).
- Slopes worked out from the screen (`dFdx`, `dFdy`) give each triangle a shade of its own, which shows as fine stripes on dense meshes. Give the mesh proper normals.
- A shape that closes on itself needs its last corner to be its first to the last bit, or the sky shines through the seam.
- Loose matter stands at a slope of 0.65. A dam that is steeper sinks by itself within a minute, and a gentler one never bursts, however full the lake: it is only worn down slowly, to 10 or 20 m³/s. A dam that is to burst has to stand too steep from the start, or be held by something that lets go.
- The engine runs in its own folder, so paths given to it must be absolute. `sg` does this for `--load`.
- An exception in `_Ready` does not end the engine. It carries on with an empty scene.
