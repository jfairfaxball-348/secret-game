# Tech

How to build, run, look at and measure everything. Keep this true: if a command changes, change it here in the same commit.

## Commands

One entry point, from the repository root, in PowerShell (`.\sg build`) or Git Bash (`./sg.cmd build`). Nothing needs to be installed on the machine first except Git.

| Command | What it does | Takes |
|---|---|---|
| `.\sg setup` | Fetches the pinned engine, SDK and export templates into `.local\tools`, checked by SHA-512. Once per clone. | 2 to 3 min |
| `.\sg build` | Compiles everything, and prepares assets if any changed | 2 to 8 s |
| `.\sg test` | Runs every test. `.\sg test Deep` runs those whose full name contains the word | 3 s |
| `.\sg run` | Plays in real time on a private desktop and prints how smooth it was. `--seconds=15` | that + 5 s |
| `.\sg capture NAME` | Saves chosen frames, one contact sheet and a report in `captures\NAME` | 5 to 15 s |
| `.\sg export` | Builds the Windows program into `build\secret-game`, then proves a first and a second launch with no developer tools on the path | 25 s |
| `.\sg bench` | Times the simulation | 6 s |
| `.\sg prices` | Times each rendering feature on this graphics chip. `--only=shadow` for some of them | 35 s |
| `.\sg state` | Describes the machine: chips, drivers, lid, display, power | 2 s |
| `.\sg check` | Looks for personal details, hints and misplaced files | 1 s |
| `.\sg save 3` | Checks, commits everything as `Session NN: checkpoint 3`, pushes. `.\sg save complete` at the end, after updating `STATE.md` | 5 s |

Every command exits with 0 only if it worked. An engine error, a script exception or a shader error in the output counts as failure even when the engine itself exits with 0.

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
- Look at `sheet.png` first. It costs one image.
- Default size is 1920x1080.

## Where things are

| Folder | Holds |
|---|---|
| `core/` | The simulation and rules. Plain .NET, no engine types. `Flow/` is the fluid, `Util/` seeded randomness and noise |
| `game/` | The engine project. `src/Harness/` unattended runs and measuring, `src/World/` what is drawn, `shaders/` |
| `tests/` | xUnit tests for `core` |
| `tools/` | `sg.ps1` all commands, `setup.ps1`, `env.ps1` paths and versions, `check.ps1`, `kit/` the private stage, machine state, benchmark |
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

| | Budget | Session 01 |
|---|---|---|
| Graphics chip, usual | 10 ms | 2.4 ms |
| Graphics chip, worst scene | 13 ms | |
| Simulation, usual | 1 ms | 0.15 ms at 192x192 |
| Simulation, worst | 3 ms | 0.40 ms at 192x192, 2.6 ms at 384x384 |
| Everything else on the main thread | 5 ms | under 0.5 ms |
| Process memory | 3 GB | 0.7 GB |
| Video memory | 2.5 GB of 4 | 0.2 GB |
| Launch to first picture | 10 s to playing | 3.3 s first ever, 2.7 s after |
| Managed rubbish per frame | near 0 | 0.9 KB |

Handing a 1080p frame from the NVIDIA chip to the panel costs about 6 ms, but overlaps with drawing the next one. So a light scene never beats 7 ms a frame, and a heavy one costs only 1 to 2 ms more than its graphics time.

### What rendering features cost

Milliseconds on the graphics chip at 1080p, on top of a plain scene of 1.3 ms. Vulkan. Noise is about 0.1 ms. Repeat with `.\sg prices`.

| Feature | ms | Feature | ms |
|---|---|---|---|
| Sun shadow, 2 splits, 2048 | 0.25 | Both surfaces at 384x384 squares | 0.75 |
| Sun shadow, 4 splits, 4096 | 0.6 | Both surfaces at 768x768 squares | 3.0 |
| Sun shadow, 4 splits, 8192, high | 1.2 | 1,000 solids of 200 triangles | 0.14 |
| Contact shading (SSAO) | 0.5 | 10,000 solids | 1.2 |
| Screen bounce light (SSIL) | 1.0 | 10,000 solids with sun shadow | 2.9 |
| Screen reflections (SSR), 48 steps | 0.75 | 40,000 solids | 4.4 |
| Glow | 0.65 | 64 point lights | 0.8 |
| Volumetric fog | 0.2 | 4 point lights with shadow | 0.3 |
| Global light field (SDFGI) | 1.0 | 50,000 particles | 0.2 |
| MSAA 2x / 4x | 0.5 / 1.0 | 10 see-through full-screen layers | 1.1 |
| TAA | 0.85 | Full-screen march, 16 steps of 2 octaves | 2.3 |
| FSR 2 at full size / from 67% | 1.8 / 1.0 | Full-screen march, 48 steps | 7.5 |
| FXAA, SMAA, depth fog | under 0.1 | Full-screen march, 128 steps | 20 |

Shadow, SSAO, glow, fog and SMAA together: 1.6 ms. Almost anything is affordable except long per-pixel marches, so give those a low-resolution buffer or few steps.

## The fluid

`core/Flow/FlowGrid.cs`. Each edge between two cells is a pipe holding a flow. One step: speed up every pipe by the difference in surface height, damp it by a drag solved implicitly, blend it a little with its four neighbours, stop any cell from giving more than it has, move the fluid, then wear the ground, carry silt and let steep ground slide.

Four things are load-bearing. Tests guard each of them.

1. **Exact conservation.** Depth, silt and ground are whole multiples of 2^-16 m, and transfers are cut to whole multiples before they are given and taken. Below 256 m a 32-bit float adds such numbers without rounding, so volume is conserved to the last bit for ever, with no correction. Anything that changes a field must keep to `FlowGrid.Quantise`, and heights must stay under 256 m.
2. **Repeatability.** All arithmetic is per cell. Never sum across vector lanes, never use `Vector.MultiplyAddEstimate`, never let the order of work matter. `FlowOracleTests` compares the fast version with a plain one, bit for bit.
3. **Splitting deep steps.** Waves in deep fluid outrun the grid and blow up into a checkerboard: one step copes with 10 m at half-metre cells and fails at 15 m. `PartsNeeded` splits the step by the deepest cell.
4. **Cohesion.** Blending each pipe with its neighbours is viscosity between strands. At 0 the moving fronts break into a jagged comb. At 0.3 they are round and heavy.

Milliseconds per step on one thread, 30 steps a second:

| Grid | Usual | With wear | Everything 30 m deep |
|---|---|---|---|
| 128 | 0.05 | 0.06 | 0.11 (2 parts) |
| 192 | 0.12 | 0.15 | 0.40 (3 parts) |
| 256 | 0.22 | 0.48 | 0.74 (3 parts) |
| 384 | 1.1 | 1.1 | 2.6 (5 parts) |
| 512 | 1.7 | 2.7 | 5.7 (6 parts) |

No threads and no graphics-chip simulation are needed at any size we would want.

The width must be a multiple of 16. `At(x, y)` gives the array index, and rows are padded, so never assume `y * Width + x`.

## Rules for code

- `core` never references the engine, never reads the clock, and gets all randomness from `Rng.For(seed, "purpose")`. A new purpose never disturbs an old one. Never use `System.Random`.
- Name the axes as `core` does: `x` right, `y` down the grid. On screen that is `x` and `z`.
- Release and debug builds both optimise `core`, so simulation timings in `.\sg run` are real.
- The main scene is code, not `.tscn`. Add scenes only where they earn it.
- Commit the `.uid` and `.import` files the engine writes. `.gitattributes` keeps every file at LF.
- Compiler warnings are errors.

## Traps already found

- The export refuses to run without a classic `.sln`. That is why `secret-game.sln` is at the root and `project.godot` points up to it. An `.slnx` will not do.
- `Viewport.GetTexture().GetWidth()` is wrong for the main window when the canvas is stretched. Use `DisplayServer.WindowGetSize()`. The image itself has the right size.
- `Environment` is ambiguous between the engine and .NET. Put `using Environment = Godot.Environment;` after the other usings.
- The first frames after a feature is switched on include compiling its shaders. Let 14 or more pass before timing.
- The graphics chip changes its clock speed constantly. Compare a feature with a baseline measured right beside it, never with an old number.
- The compiler leaves a helper process running for ten minutes after a build. It holds files in `.local\tools`, so stop it before deleting that folder.
- Inside the Claude desktop app, the shell sees a private copy of `%APPDATA%`. A folder created there from here is not the one the player's own programs see.
- `Edit > replace all` on code is how a session breaks its own work. After a mechanical change, run `.\sg capture` before and after and compare the pictures with `cmp`.
