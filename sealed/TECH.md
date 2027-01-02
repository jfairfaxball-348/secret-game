# Tech

How to build, run, look at and measure everything. Keep this true: if a command changes, change it here in the same commit.

## Commands

One entry point, from the repository root, in PowerShell (`.\sg build`) or Git Bash (`./sg.cmd build`). Nothing needs to be installed on the machine first except Git.

| Command | What it does | Takes |
|---|---|---|
| `.\sg setup` | Fetches the pinned engine, SDK and export templates into `.local\tools`, checked by SHA-512. Once per clone. | 2 to 3 min |
| `.\sg build` | Compiles everything, and prepares assets if any changed | 2 to 8 s |
| `.\sg test` | Runs every test. `.\sg test Deep` runs those whose full name contains the word. `--built` skips the build, so use only after building the tests | 55 s |
| `.\sg run` | Plays in real time on a private desktop and prints how smooth it was, also while the next land is made and while one gives way to another, where the time went, its slowest frames, how long each part of loading took, and what was drawn for the first time too late. `--seconds=15`. `--exported` plays the program that `sg export` has made: see "Traps", on code that runs for the first time. To compare with earlier sessions add `--land=toys`. To go through many lands add `--bot=average --stay=5`. Like everything that measures time, it says CAREFUL in the end if something else was using the processor | that + 5 s |
| `.\sg capture NAME` | Saves chosen frames, one contact sheet and a report in `captures\NAME` | 5 to 15 s |
| `.\sg match 101 102` | Compares two numbered quits at the same play time, down to pending orders and both pictures underfoot. See “Trying a loss and a return” | 1 s |
| `.\sg interrupt` | After export, cuts off the staged program and verifies the recovery at each restart. Options include `--count=100 --seed=9` and `--mode=walk`, `travel`, `ties` or `edge`. `ties` has a bot tie, push and swap lands, and also fails if one that was tied is missing after a cut. Keeps CSV and raw logs in a new directory | 15 to 35 min for 100 |
| `.\sg export` | Builds the Windows program into `build\secret-game`, then proves seven starts with no developer tools on the path. A fresh start and a restart share the first descent. Three run side by side with forced collection (see "Handing things to the engine"). One does every act, one falls to the right, one steers and asks to change shape with both triggers. One more, alone and for 90 s, goes over to other lands and ties them. The last opens full screen with no options and is walked about in, paused and left by real key messages. Afterwards its settings must remember what was done. Once (S16) the engine had written the whole program after 25 s and then did not close until the limit of 300 s. Run it again if that happens | about 5 min |
| `.\sg starts` | Starts the exported program again and again, three side by side, and says how many went wrong. For what shows once in a hundred starts. Each begins with another number, so that all kinds of first lands come up, also those that take more than one try. `--count=45`, and any option of the program. Run `sg export` first | 2 min |
| `.\sg lands NAME` | Makes many lands, looks each of them over, says how many are good and what is wrong with the others, and with a name draws maps of all of them to `captures\NAME.png`. `--seeds=24 --from=1 --form=all` (each form in turn) or `--form=bowl`, `--list` for a line for each, `--tries=1` to see how often the first try is good, `--reach=0.5` marks what somebody of that weight cannot get to. **`--deep=60` is the real proof:** each runs for another minute with somebody and all others on it, bots cross it at three weights before and after, and every land is compared with every other. `.\sg lands --seeds=500 --deep=60` is what Session 07 promised. **Run at least `--form=all --seeds=52 --deep=60` after every change to `core/Lands`, to the fluid or to the body** | 30 s for 500, 4 to 10 min with `--deep=60` |
| `.\sg walk` | Prints how moving feels as a table of numbers, then lets bots cross worn lands at five weights. Fails if one never arrives. `--feel` for the table only, `--worst` lists the slowest trips and the longest times the body was hidden, `--trips=100 --seed=4,5,6 --worn=900` is the hard version (1 min). The worn lands are kept in `captures\worn`: delete them after any change to the fluid | 3 s, 19 s when it has to make them |
| `.\sg tinker` | Lets a bot change the toy land in eight ways, with the hands and feet of whoever plays, and sets each next to the same land left alone. Then saves and loads all of it. Fails if a change does not show, or if the loaded land is not the same to the last bit. Below the table is what the bot did and when. `--each` gives every change a land of its own, to see what goes wrong, `--seed=2` takes another land. `--made=39 --from=1` has it work every machine on lands that were made instead, each on a fresh copy, `--only=Needle` those of one kind. Where it fails it gets two more goes, setting out from anywhere on the land, for it slips now and then. **Run it after every change to moving, pouring or the land** | 10 s, 1 min for 39 |
| `.\sg spar` | Lets bots fight: three of different skill, and seven that do one thing over and over, against five sets of foes, 12 times each. Fails unless the better one is clearly better, and unless everything done over and over loses somewhere. `--seed=101`, `--only=skilled` for one bot, `--each` says how every fight ended that was not won, `--tell=3` tells one fight blow by blow. `--toys` has them visit the seven places of the toy land where somebody lies instead (1 min). `--made=26 --from=1` has a bot go through whole lands that were made, from place to place until nobody is left, `--form=twins` those of one form, `--tell` says second by second what it does. **Run it after every change to `FightTuning`, to a foe, or to how anybody moves** | 35 s |
| `.\sg react` | Presses real keys at random moments and times them to the finished picture | 45 s |
| `.\sg hands` | Plays one script with keys alone and with a controller alone. Accepts `--quality=low` too. The default is high. Fails unless every act was done and all 41 pictures are the same to the last bit. Three foes stand about for it. **Add new acts to `$EveryAct` in `sg.ps1`, which `sg export` uses as well, and to the list of what must have been done** | 1 min |
| `.\sg slope` | Makes three histories with real orders, compares ten habits on each, reopens the results and tries 35 builds in 2,100 fights. Use `--short` to skip the fights. Both write `captures\practice-1.bin`, `-2.bin` and `-5.bin` for staged play. | about 2 min |
| `.\sg sounding` | Four attempts at each weight, five careless trials each, three equal-history comparisons, on six real bowls. Use `--short --seed=2` for one bowl with two careless trials per side and no history, `--tell` to see the last attempt and comparisons as they happen. | several minutes |
| `.\sg orbits` | Every bot and every habit against the guardian of Quarter, 6 times each. Fails unless the better one is clearly better and no habit wins. `--fights=8`, `--only=skilled` or `--only=Drains` for one of them, `--tell` for what happened when. Four with `--only` side by side are the quickest way | 90 s |
| `.\sg turn` | The first minutes of sixteen voyages, each come back to hundreds of hours later: who is there, who can be seen, who looks up, who shows what was done there. `--lands=16 --seed=101 --hours=400`. `--rain=1.5,3,7` instead lets so many m³/s come down for three days where people live, in both depths, and compares what they make of it | about 1 min |
| `.\sg banks` | A single dry hollow with four histories per seed, each compared through three quits. Then a crowded bank and a real break. Use `--short` for the twelve histories only or `--tell` for the first seed second by second. | about 20 s |
| `.\sg strand` | A bot ties one land below the other and says what came of it. `--ways` compares three bots that want different things (3 voyages, 75 s), `--rim` makes the same voyage twice, has the rim of one land cut in one of them only, and compares the two (2 min). `--grow=72` says what would become of a strand that was saved if so many hours went by (20 s). See "The strand, and the many" | 7 s |
| `.\sg away` | Three bots close their books in the middle of a land. Each is opened after 5 minutes, an hour, a day, three days, three weeks, a year, an hour earlier, 40 years earlier and 900 years later, then played on and compared. Fails if anything is lost, unaccounted or different from what it should be. `--seed=1 --lands=3`. See "While nobody is there" | 3 to 9 min |
| `.\sg choir` | Twelve real lands on which the many begin, each let be, held back and joined from the same moment, and read back twice. Fails unless they can be held back on two thirds of these, joined on two thirds, and nothing is lost. `--tell` says what happened every five seconds | 80 s |
| `.\sg bench` | Times the simulation. `--cells=192,256` for some sizes only | 15 s |
| `.\sg practice` | 900 one-minute yards in succession. Tries the high bell and a quit in flight at every capacity. Compares the same fights with the experience of 0, 1, 5 and 15 hours. Also checks a repeated exchange in one place | several minutes |
| `.\sg lab NAME` | Runs one land many ways at once, without the engine, and draws maps seen from above in `captures\NAME.png` | 1 s for every 30 s of a land's time |
| `.\sg prices` | Times each rendering feature on this graphics chip. `--only=shadow` for some of them, `--only=our` for the parts of our own picture | 35 s |
| `.\sg swatch` | Draws the patterns that all materials are made from, to `captures\swatch.png` | 2 s |
| `.\sg state` | Describes the machine: chips, drivers, lid, display, power, and how busy it is | 3 s |
| `.\sg check` | Looks for personal details, hints and misplaced files | 1 s |
| `.\sg save 3` | Checks, commits everything as `Session NN: checkpoint 3`, pushes. `.\sg save complete` at the end, after updating `STATE.md` | 5 s |

`lands`, `tinker`, `spar` and `turn` look at Half unless they are given `--depth=quarter`.

Every command exits with 0 only if it worked. An engine error, a script exception or a shader error in the output counts as failure even when the engine itself exits with 0, and stops the run three seconds later. An option nobody knows is refused, so list new ones in `RunOptions.Known`.

`--built` skips the build. Build once, then run several commands side by side with it. Two builds at once fight over files and fail. Three captures at a time is a good number for this machine. Anything that measures time must run alone.

**Always go through `sg`.** There is no .NET on the machine outside `.local`, so anything started directly fails with "You must install .NET". Do not use `.\sg run --visible`: it shows the game on the player's screen.

### Trying four banks

Fresh ordinary play starts at middle (9/16 upscaled, five mirror steps, one square across a cell, glow and shadows). Existing preferences win. For historical comparisons the private stage still uses high unless told. Use `--quality=middle` to measure the new starting detail and `--quality=low` for the fallback.

On a voyage the silt first stirs after the second guardian has let go, and from then on wherever it is quiet, in the Bowl of the first as well (`sg banks` wakes it there by hand). In an unrecorded trial use `--banks` to begin with the same rule already in force. It also works when starting a fresh numbered trial. It never changes an exact resume. Give it at least 8 s for anybody to take shape. For instance

```
.\sg capture cups --land=court --weight=1 --at=0,-5.92,0.01,0 --bot=fill --frames=689,1003,1200,1720,1870,2417
.\sg capture scoop --land=court --weight=1 --at=0,-5.92,0.01,0 --bot=stir --view=-5,14,-8,0,12.6,-4.1 --frames=1416,1780,2015,2304,2610,2886
.\sg run --exported --land=pools --at=0,0,0.01,0 --view=0,38,-35,0,10,0 --fov=48 --seconds=80 --quality=middle
```

The four hands are `fill`, `skim`, `empty` and `stir`. Same starting weight, same seed, no presses outside the two triggers. In `sg banks` the dry court is 64 cells across. For pictures it has the very same middle at 256. A bot starts its thinking over when a book opens. The comparison in `sg banks` resumes the input at the identical tick instead. `--land=pools` lets all twelve real households form in sight. Use `--at` as well as `--view` or there will be nobody there. The timings split the frames into three ranges of population. For an exact count in each range omit `--watch`, which samples at most 8192 frames for those lines. The last column of watch.csv is the number of Silts.

The main thread owns all Silts. One row of their search per body tick. They move in turns, one tenth per tick, using SeenLand, with feet interpolated between steps. The shore reads the local current, depth and amount of exposed bank once a second. Let a change hold for ten readings. A structure begins to help after four courses within 4 m, at the ordinary hands or on takeoff or contact. A copied hand makes a pressure order on the real pool. The rings, steps and trips in progress are part of the local cast, not the worker grid. Journey and visit 6, cast −6. Keep −5 as the first cast with a saved slope. A flight can keep any old cast until it lands. Loaded works already stand and the angle on a wheel begins anew.

### Taking pictures

`.\sg capture NAME [options]`, for example:

```
.\sg capture river --frames=30,700,2200 --columns=3 --size=1280x720 --seed=4
.\sg capture front --frames=600:4:12 --columns=4              twelve frames, four apart, from frame 600
.\sg capture close --frames=700 --view=-32,46,30,-14,26,2     fixed camera: eye, then target
```

- 60 frames are one second. Time is exact, so frame N is the same moment on every run. Compare the PNGs exactly first. At high quality in Sessions 11 and 12 rerunning even the same input sometimes moved a colour channel by one on a few pixels. Session 13 saw it once at low too, on a single pixel of frame 774. In Session 16 four runs with keys at high were all the same, and three with the controller each had one or two other pictures with 1 to 3 pixels one step off. At low all agreed. Where it comes from is not known. Compare repeated runs of each device and the play state before drawing conclusions. `sg hands` still requires all 41 hashes to agree.
- Only frames near a kept one are drawn (16 before it). The rest are simulated at full speed: two minutes of play take about 6 seconds. Add `--draw-all` if something only moves when drawn, such as particles.
- Look at `sheet.png` first. It costs one image. A capture of a single frame has no sheet.
- Default size is 1920x1080.

More options, for `capture` and `run`:

| Option | Meaning |
|---|---|
| `--at=x,z,above,turn` | Where whoever is played begins, how many metres above the ground, looking which way in degrees: 0 along +z, 90 along +x. Without it they fall in from 45 m |
| `--weight=0.5` | How full they are, 0 to 1 |
| `--find=Fork` | Sets the loose fitting 1.9 m along positive Z from the first start for a staged trial. Hold gear and pour to fit it or gear and draw to absorb it. |
| `--worn=Fork,Sail,Knot,2` | Wear up to three named fittings for the close view. A fourth number gives the stage, 0 to 2. Use None for a gap. No practice given to the body. |
| `--practice=PATH` | Start a fresh trial with a history from `sg slope`. Give the absolute path. Only with staged output. For these histories all the water earned is still in the centre. |
| `--act="move:0,1@0.5-3; jump@1.2-1.6; pour:0.5@2-4"` | Plays by a script, see below |
| `--by=keys` or `pad`, `--pad="Xbox Series"` | With which device, and what the controller calls itself |
| `--side=turn,distance,rise` | Films whoever is played from one side, for looking at movement. `--side=90,5.2,6 --fov=32` fills the picture |
| `--film=0` | Together with `--side`: films the foe with this number, and not whoever is played |
| `--foes="ewer:x,z,full,awake,turn;toller:..."` | Who else is there: `ewer`, `toller` or `moult`, where, how full from 0 to 1 (-1 for the usual), whether awake (1), and turned which way in degrees. `none` for nobody. Without it the toy land has the 14 of `Haunts`, a land that was made has its own, and the older lands have nobody |
| `--bot=average`, `careless` or `skilled` | A bot plays in place of the player, with everything drawn. `--bot=drains`, `strikes`, `slams` and so on does one thing over and over, as in `sg spar`. It goes past the hands. How long it thinks is left out of the length of a frame, and told by itself |
| `--stay=5` | So many seconds on each land, and then on to the next. With a bot it goes to the edge and jumps. With `--nobody` the land simply changes, which is how to get many into one contact sheet |
| `--route=102` | Through the air only, let a bot steer for the middle, left and right in turn, taking on weight. Give any sequence of 0, 1 and 2. With `--bot` it does this by default. Without either the hands are yours. For the first departure almost at once try `--at=53,0,2,90` |
| `--bot=ties`, `--bot=sings` | Ties, pushes and swaps the lands it comes to, with `--stay=`, and gives the many the right answers |
| `--bot=diver` | Looks for an open edge on foot, jumps off, steers through the air and repeats. Waits `--stay=0.45` seconds after touching ground on each land. Takes little time to think. For a timed chain use `sg run --exported --seconds=300 --bot=diver --drop=1200 --weight=1`. Check `facts.landings`, `timing.slowest_including_bot_ms` and `timing.over_50_including_bot` in `captures/run/report.json` |
| `--sounding` | Begin a staged voyage on its special Bowl. Works with `--record=N`, never with the opening. Unlike `--land=sounding` the journey can continue. |
| `--below`, `--below=2` | Begin a staged voyage in Quarter, with one guardian broken or with two. With two the next fall is the turn |
| `--bot=pass` | Walk off each ordinary land, fight in the Bowl, then leave it. Use `--route=1` for a straight journey and `--drop=1200` to shorten each dive. |
| `--bot=through`, `through-average`, `through-careless` | Plays from the first fall to beyond the turn, as somebody would who has just got the game. See "Quarter, the second depth" |
| `--drop=1200` | Fix every distance in the air, 1200 to 6000 m. Without it the first is 1200, later ones are sometimes longer. `facts.dives` reports each complete crossing and `facts.flight` the one in progress |
| `--landings=10` | End a timed run on this many actual contacts with the ground after a dive, or at `--seconds` if sooner. Check the count. The first arrival counts for nothing. The fourth launch in `sg export` uses this with 1, since deliberately clearing memory continuously varies the time to get there enormously |
| `--watch` | On stage, writes `watch.csv` beside the report. Every second of engine time, even in the pause, it records the frame, book time, writes, landings, distance still to fall (−1 on foot), position, weight, what the hands do, pause and memory in bytes. `after_gc` is the occupied heap at the last collection. No collection is forced. For long timed runs, percentiles, parts and examples use a uniform sample of up to 8,192 frames. Frame count, worst time, counts over budget and late preparations still cover every frame. Ordinary timings keep every frame. |
| `--hints` | Shows the hints in pictures too. They are off there, and on in `sg run` |
| `--near=x,z,turn,distance,rise/...` | The distance the game is played at: looks at that place on the ground from that direction (degrees), with the figure standing there. Several places take turns of half a second. `--nobody` leaves the figure out |
| `--do="pour:x,z,radius,m³/s@from-to; draw:x,z,reach,m³/s@from-to; press:x,z,radius,metres@from-to"` | Timed actions, in seconds of the land's own clock |
| `--pots="x,z,radius,height,holds,full; ..."` | Puts vessels on a land made from a number, wherever they are needed for a picture. `--pots=28,-21.9,1.1,1.7,40,0.95` is a full one that stands |
| `--load=NAME` | Starts from a stored land: a path, or a name in `captures` without `.land` |
| `--strand=NAME`, `--on=3` | Begins with the lands that a bot has tied (`sg strand --save=NAME`), standing on the fourth of them. Needs `--record=N` |
| `--ahead=72` | Opens the book of `--record=N` as if so many hours more had gone by since it was closed. Parts of an hour and less than 0 will do as well. See "While nobody is there" |
| `--hide=RimFalls,SiltView` | Leaves out whatever the nodes of these classes draw. With `sg run` it says what they cost, and with `sg capture` which of them draws the thing that should not be there |
| `--land=voyage` (the usual one) | One land after another, as in play. `--seed=4` is another voyage. Without any option at all the number comes from the clock |
| `--land=stair` or any other `Form`, `--land=made`, `--seed=4` | One land only, of this form or of whichever the number makes. What a voyage came to is in `report.json` under `lands`, with form and number, so each of them can be looked at alone |
| `--land=toys`, `hollow`, `hill`, `dam` or `ragged`, `--cells=192`, `--set="Name=value;Name=value"` | The lands for trying things out, another grid, or settings from `FlowSettings`. `ragged` is the smallest one with an edge that runs anywhere |
| `--quality=high`, `middle` or `low` | How much is drawn (`Quality.cs`) |
| `--near-from=4.5` | When several places take turns, the first stays until half a second after this |
| `--unseen` | Makes every shader of ours new to the graphics driver, as on a machine that starts the program for the first time. The first picture then comes after 7 to 9 s, and after 9.3 to 10.4 s in the exported program if its settings are new as well |
| `--unseen=WORD` | Does so only for the shaders with that word in their name, to find out what one of them costs a first start: see "the first picture" in the list of what loading took. It is 0.2 s if all are known. Do not begin the word with a slash, or Git Bash makes a path of it |
| `--collect` | Clears rubbish away all the time while it is played, so that whatever is let go of too early fails at once. It proves something only in the exported program, and makes every picture slow. See "Handing things to the engine" |
| `--fov=42` | How wide the camera sees, in degrees |
| `--crop=left,top,width,height` | Keeps only that part of each picture |
| `--slit=x0,y0,x1,y1` | Stacks this one line of every frame into `slit.png`, time going down. The only way to see motion in a still: what glides is a smooth line, what hops is a staircase, what stands still is upright, and every pulse is a stripe |

**Playing by a script** (`Fingers.cs`). It sends the engine the same events that a keyboard or a controller would, so whatever works for it works for hands. Entries are parted by `;`, times are seconds since the start, and the names are those of `Act`: `move:right,up`, `eye:right,up`, `jump`, `slip`, `strike`, `heavy`, `focus`, `gear`, `depths`, `pour`, `draw`, `pause`. How hard goes after a colon. `key:P`, `button:3` and `axis:5+` press something that is not bound to anything. Windows allows 8191 characters on a command line: a longer script goes in a file, `--act=@C:/whole/path`. `--act=random:7` keeps making up the next ten seconds for as long as the run lasts, always the same for the same number, and presses things in the pause as well. It never chooses to leave. A press that begins and ends between two pictures is held for one of them, or it would be lost: with rubbish cleared all the time a picture takes 90 ms. **Run it on three lands after every larger change** (25 s):

```
for i in 1 2 3; do set -- toys hollow dam; ./sg.cmd capture soak-$i --built --land=${!i} --hints --act=random:$i --by=$([ $i = 2 ] && echo pad || echo keys) --size=960x540 --columns=6 --frames=600:330:18 & done; wait
```

`report.json` of a capture holds `facts`: what was done, whether it is paused, where the body is, its weight, which way the eye looks, and for each foe what it is about and how full it is. `facts.diary` has a line for every land of a voyage, and `where` the depth and form of the land on which each picture was taken.

**To look at how a foe winds up,** stand it awake before whoever is played, and take a picture every six frames at the distance of play: `--at=-3,-16,0.1,0 "--foes=ewer:-3,-12.8,0.55,1,180" --frames=60:6:16 --size=1920x1080 --crop=560,240,800,600`. For the second blow of the Toller let it stand with its back to them: `"--foes=toller:-3,-13.6,0.85,1,0" --frames=30:9:20`.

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
| `core/` | The simulation and rules. Plain .NET, no engine types. `Flow/` is the fluid, the ground, their files and what is to be drawn of them. `Figure/` is whoever moves about: body, eye, posture. `Lands/` makes lands. `Play/` is what somebody does to a land, whether played or a bot, and what they do to each other. `Hands/` is what keys and controllers mean, the hints and the pause. `Bots/` plays and fights. `Look/` makes patterns, shapes and letters for the eye. `Util/` is seeded randomness, noise, checksums, the helper thread and a stopwatch |
| `game/` | The engine project. `src/Harness/` unattended runs and measuring, `src/World/` the land and the sky, `src/Play/` whoever is played and all that is drawn flat, `shaders/`. The first lines of every shader say what it is and what to include before it |
| `tests/` | xUnit tests for `core`. `data/` holds files written by older versions, which must open for ever |
| `tools/` | `sg.ps1` all commands, `setup.ps1`, `env.ps1` paths and versions, `check.ps1`, `kit/` the private stage and its typist, machine state, benchmark, lab, walk, tinker, spar |
| `.local/` | Ignored. Tools, package cache, settings and saves of staged runs |
| `captures/`, `build/` | Ignored. Pictures and reports, the exported program |

`game/src/Main.cs` reads the options after a bare `--` and starts the right thing. With no options the program simply plays, in full screen. `PlayScene` is the one scene there is: one land after another, and somebody on it.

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
- The game starts in full screen, so every staged run passes `--windowed`. The last start of `sg export` does not, and proves that it works.
- Keys can be pressed there too: `Stage --press "W@8-9.5 SPACE@8.6-8.8"` posts the messages Windows would send (`Typist.cs`). With `--after ready` the times count from when whoever is played has stood somewhere for a moment, for that is when the program says this word. Loading takes twice as long on a busy machine. They go to the window whose class is "Engine" and to no other: Windows adds windows of its own to a program, some of them visible, and what is sent there is lost. Holding a real controller there is not possible.
- Staged runs use the silent audio driver and keep settings and saves in `.local\stage-home`, never in the player's profile.
- **Display sync must stay off in staged runs.** Nothing refreshes a private desktop, so with sync on each frame waits about 46 ms, and about half a second when the display is off. `sg` turns it off. The game itself keeps it on for the player.
- If the first back end cannot draw, `sg capture` retries with the second. Force one with `--driver=d3d12`.
- Not tested: a locked session. The private desktop is never the active one anyway, so locking should change nothing.

## Budgets

Target: 60 frames a second at 1920x1080, which is 16.7 ms.

| | Budget | Session 02 | Session 03 | Session 04 | Session 05 | Session 06 | Session 07 |
|---|---|---|---|---|---|---|---|
| Graphics chip, usual | 10 ms | 4.1 ms | 4.0 to 5.7 ms | 3.1 to 5.2 ms in play | 6.1 to 6.3 ms on the toy land | 6.4 to 7.0 ms on the toy land, 7.4 as exported. 14 foes asleep are 0.5 of it | 4.3 to 5.0 ms on lands that were made, 6.7 on the toy land |
| Graphics chip, worst scene | 13 ms | | 7.3 ms, close to a pour that goes over the rim | not measured again | not measured again | not measured again | not measured again |
| Simulation, usual | 1 ms a step | 0.41 ms at 256x256 | 0.45 ms, on a thread of its own | 0.4 to 0.9 ms | 1.1 to 1.2 ms on the toy land | 1.1 to 1.2 ms on the toy land | 0.5 to 0.7 ms on lands that were made, 1.15 on the toy land |
| Simulation, worst | 3 ms a step | 1.6 ms with every cell 30 m deep | 1.8 ms | not measured again | not measured again | not measured again | 1.6 ms |
| What follows the land for the eye, on the same thread | 10 ms a step | | 1.3 to 1.6 ms, and 2.5 to 4 ms to write its pictures | 1.1 to 1.5 ms, and 3.4 to 4 ms | 1.5 ms, and 3.1 to 3.3 ms | 1.5 to 1.6 ms, and 2.9 to 3.3 ms | 1.3 to 1.4 ms, and 2.9 ms |
| Everything else on the main thread | 5 ms | under 0.5 ms | 0.5 to 1.5 ms | 0.5 to 2 ms, of which whoever is played takes 0.07 | whoever is played takes 0.08 | whoever is played and 14 foes take 0.25 to 0.28, and in a fight with six 0.22 | whoever is played and 3 to 12 foes take 0.15. When one land gives way to another, up to 7.8 ms of a frame, for 8 to 11 frames |
| Whole frame, 99 in 100, and the slowest | 16.7 ms | | about 10 ms, and 15 ms | 9.4 to 9.8 ms, and 10 to 14 ms after the very first (15 to 27 ms) | 10.0 to 10.2 ms, and 11 to 20 ms after the very first (29 to 35 ms). Once 44 | 10.0 to 11.9 ms, and 14 to 21 ms after the very first (25 to 60 ms). As exported 9.8 to 13.3, and 11 to 15 (11 to 22). See "Traps" on the first time | over seven lands 10.0 ms, and 16.6 after the very first (42 ms). As exported 10.1, and 15.6 with the very first |
| Process memory | 3 GB | 0.7 GB | 0.9 GB | 0.9 to 1.0 GB | 0.94 GB, 1.0 to 1.15 as exported | 0.91 to 0.94 GB, 0.9 to 1.13 as exported | 1.14 GB, 1.06 to 1.2 as exported |
| Video memory | 2.5 GB of 4 | 0.2 GB | 0.33 GB | 0.31 GB | 0.29 to 0.31 GB | 0.31 GB | 0.32 GB |
| Launch to first picture | 10 s to playing | 3.5 to 5.7 s first ever, 2.0 to 2.5 s after | 8.0 s if the graphics driver has never seen the program, 1.9 to 2.6 s after | 8.8 to 9.0 s if the graphics driver has never seen the program, 2.7 to 3.3 s after | 8.4 to 8.9 s if the graphics driver has never seen the program, 3.3 to 4.7 s after | 8.1 to 9.3 s if the graphics driver has never seen the program, 2.5 to 5.7 s after | 8.2 to 8.7 s if the graphics driver has never seen the program, 6.6 to 6.8 at the next start, about 3.6 after |
| Managed rubbish per frame | near 0 | 1.5 KB | 0.3 KB | 0.4 KB | 0.4 KB, 1.45 in random play | 0.4 KB, 1.4 to 1.7 in random play | 0.6 KB, 3.0 with a bot that thinks |

The slowest steps are not slow work. They come in bursts of a few milliseconds, at different steps every time, while the thread runs without a break: Windows has moved it to a core that is still at a low clock. Expect any code to take five times as long now and then. On a thread that wakes thirty times a second this happens to about one step in a hundred, which then takes 10 to 20 ms. That is why the land has a thread of its own.

Handing a 1080p frame from the NVIDIA chip to the panel costs about 6 ms, but overlaps with drawing the next one. So a light scene never beats 7 ms a frame, and a heavy one costs only 1 to 2 ms more than its graphics time.

### Checking the budget on the first bank

Time the descent and the bank together with a fresh number. Run each quality alone, for example `.\sg run --built --exported --record=117 --seconds=55 --bot=new --seed=1 --taste=0 --watch --quality=low`. Use `--land=toys` alone for the older comparison. In Session 11 the 1080p output with low quality had a 9.37 ms p99 and one frame over budget out of 8,858. At high the bank exceeded budget even though the descent looked fast. The unchanged toy comparison in 10 and 11 was within 0.06 ms on the same day, both much slower than the earlier measurements above. Check the current baseline under the same conditions before attributing a change to a new feature.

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
| `Land.cs` | One land: the grid, springs, drains, all that can be done to it, and totals of everything that came and went |
| `FlowGrid.cs` | The state, and what others may do to it, in cells |
| `FlowGrid.Motion.cs`, `FlowGrid.Wear.cs` | One step: moving the fluid, then wearing the ground |
| `FlowSettings.cs` | Every constant, with what it does. `--set` and `--ways` change them by name |
| `Layers.cs` | What rock lies at which height |
| `LandFile.cs` | A whole land as bytes, and back, exactly |
| `LandPicture.cs` | What a renderer needs, and the height of the ground as it is drawn |
| `Sinkers.cs`, `Flights.cs` | Things that hold weight, and fluid that is in the air. See below |
| `Brink.cs`, `FlowGrid.Brink.cs` | Where a land ends, and what is different for the grid there. See below |
| `LandScript.cs`, `TestLand.cs`, `ToyLand.cs` | Timed actions as text, stand-in lands, and the toy land: a dozen small machines that run into one another |

### What can be done to a land

| Call | Does |
|---|---|
| `Pour(x, y, radius, units)` | Adds exactly that much in a soft round patch |
| `Draw(x, y, reach, units)` | Takes up to that much from the inner third of its reach, and calls in the rest from all of it, uphill if need be. It calls less the more has gathered, so a lake sinks smoothly while a film on a slope comes running. Call it once a step for as long as it goes on. Returns what was taken |
| `Press(x, y, radius, metres)` | For the next step only, the fluid feels the ground raised (it is pushed away) or lowered (it runs in). Gives and takes nothing. Meant for slams, heavy steps and wind |
| `Flights.Throw(from, speed, radius, units)` | Fluid leaves a place in the air, falls at 22 m/s² (`Pull`), and comes down on the land or in a sinker that is in the way. This is how somebody pours. `Pour` puts it straight on the ground |
| `Dent(x, y, radius, metres)` | Beats a bowl into the ground, that deep in soft earth and less in rock, and heaps what was in it up all round, out to 1.8 times the radius. What falls into fluid is stirred up in it as silt. Within 5 m of an edge rock breaks more easily, right at it four times (`Gives`). What would be heaped up beyond the edge is counted in `RimSiltUnits` and falls on whatever hangs below. Returns the units that were moved |
| `Strike(x, y, radius, speed, units)` | So much fluid has come down there so fast. It wears the ground like any other fall. `Flights` calls it, so a pour digs itself a pool in anything but rock |
| `Stand(x, y, radius, top)` | For the next step only, something stands in the fluid there, which has to go round it or over it. `Sinkers` calls it |
| `GroundAt`, `DepthAt`, `Has` | Answers, for whoever is on the land's own thread. Everybody else asks `SeenLand` |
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

### Things that hold weight

A sinker is a lump of fired clay with a hole in it. `Sinkers.Add(x, z, radius, tall, holds, full)` puts one down, and `Pair` hangs two from the ends of one line. What is in it decides what it does, and whoever or whatever stands on it counts as if it were in it:

| Full | It |
|---|---|
| less than 0.25 | hangs in the air, at most 5 m above what is below it (`High`), and lower the more is in it |
| 0.25 to 0.5 | floats and is carried along. Without fluid it sits on the ground |
| more | stands, sinks, and is a wall to the fluid. Where it falls it breaks the ground |

- `Fill` and `Empty` return what really went in or came out. What does not fit in runs over the edge as real fluid (`Flights.Over`).
- `Push` takes m/s times `Sinker.Mass`: 0.3 for an empty one of middle size, 2.3 for a full one. Whoever is played has the same measure, 0.15 to 3.35 (`Somebody.Mass`).
- One that stands on a drain stops it, also if it only stands because another one lies on top of it.
- Nothing hangs higher than 5 m, because the eye shows nothing that is far above the head of whoever is played.
- Each keeps its number for ever. One that has fallen off the land is `Gone`, and what was in it is in `LostUnits`.
- `Sinkers.News` and `Flights.News` say what happened in the last step, for whoever shows it.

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

### Where a land ends

A land without a `Brink` fills its whole grid and is square. One with it ends wherever that says, may have holes, and may be in several pieces.

- `Brink` holds for every cell how far inside the edge it is, in metres, below zero beyond it. **The edge is where the smooth surface through these distances crosses zero,** the same surface as in `LandPicture.Smooth`. Shaders draw it there, feet end there (`Land.Inside`, `Land.Has`), and fluid falls there.
- Cells without land take part in every pass like all others. The first row of them, the **lips**, lies one cell lower than the land beside it while fluid moves, and is emptied after every part of a step: what was in it goes into `RimUnits`. At all other times it is level with the land, and so is the row behind it, so that whoever looks between two cells at the edge sees no cliff there. A pass over the grid need not know of the edge. Something that lays down ground there has to call `FlowGrid.Settled` afterwards.
- **The edge is always known in 1024 places** (`Verge`), evenly far apart on closed lines, one after the other. `RimNow`, `Overflow`, the falls and the broken stone all count in these. `Verge.Along` goes along a line and round to its beginning.
- **What is not land is not drawn because its corners are no number.** `end_at_edge` in `state.gdshaderinc` pulls corners that lie a little beyond the edge back onto it, and makes NaN of those further out, which takes every triangle with it that touches one. How far inside a place is stands in the fourth channel of the slow picture.
- A picture that would show what is not there beyond the edge, such as height for the shadows, has to go on past it: `FlowGrid.CarryOn` does it.
- The broken stone below (`BrokenStone`) is one sheet, a column for each of the 1024 places. It is a picture of where its corners are, so another land is another picture and not another mesh. From far below one sees a lighter patch where many columns meet.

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

`LandFile.Write` and `Read`. A land that was saved and loaded goes on to the last bit like one that was not. 215 to 265 KB for a busy 256 x 256 land, 320 KB for the toy land after two minutes of play, 18 ms to write and 12 ms to read (measured in Session 02). That is longer than a frame: copy the arrays on the main thread, and pack them on another.

The file has a version and a checksum. Version 2 holds sinkers and fluid in the air as well, version 3 where the land ends and version 4 the clay with its pose, bearing and birth step. Version 5 adds the owner's ten bits to each site. Earlier sites wear the original shape, with no sites at all before version 4. Version 7 adds the 38 bits of `Patina` in a 64-bit word for each site. Older sites have none. Version 6 introduced outstanding pressure and displacement for the next ground step. In particular a sinker can strike after the grid has stepped. Copy these lists into the detached buffer too, even when empty. When the body changes, raise `Version`, keep a reader for the old one, and add a file written by the old one to `tests/data` with a test like `Version_1_still_opens`. Tuning is omitted, so old lands follow new settings.

### Saving a traveller

- `RunOptions.Book` opens `user://0` on an ordinary start. Only the first start needs a seed from the clock. `Preferences` still has its own file. Tools with options are independent unless given `--record=N` on a voyage with a player. Use 1 to 999999. Staging keeps those directories inside `.local/stage-home/Roaming/secret-game`. **Export clears that test home** to try a completely fresh start. Use fresh numbers when repeating an experiment. `--load` still takes a single land.
- `Crossing` saves at the end of a completed frame. Every 0.65 s of play, `TravelBook` takes a detached copy on the main thread as soon as the land worker and preceding writer permit. The writer packs it, flushes a neighbouring `.new` and renames it over the oldest of four slots. Departure queues a separate immutable visit first. A clean exit freezes play, waits for pending work and writes the last moment even if the previous save was just a frame ago. Exit while waiting for the first playable frame leaves the previous save alone. Once steering is live the first fall saves as a place with an origin.
- `core/Saving/Journal.cs` reads the serial and CRC of each numbered file, newest valid generation first. It ignores unfinished writes. A newer format or no intact generation stops opening and leaves the files alone. A generation references old visits by unique id. Keep these files immutable while any generation can name them. Opening checks their presence. Reading a visit checks its checksum and identity. The four slots share this history. A disk failure that destroys a shared visit can therefore affect more than one slot.
- `JourneyFile` envelopes for a journey and a place are version 9 (at the end of this list). This is how they got to 5: Version 4 added the hill. Version 3 kept the practice and fittings. It is still readable. Version 2 introduced the separate optional `Origin` block before the player. The embedded land in a place carries the sites. Versions 1 and 2 are still readable for both. A traveller from before version 2 starts with default measures, without a second opening. Existing clay or an outstanding loss pins its first loss to the default body. Both envelopes include their header in the CRC. Place includes shard metadata, land and occupants. `Fields` writes and reads the same ordered lists in `FigureState`, `PlayState` and `Player.State`. A value added to those lists changes the format. Capture old fixtures for both envelopes, keep a version branch for the old layout and test the migration, including in flight and after a catch. Remember that a saved dive regenerates the stones from a seed and the three offers depend on the voyage rules.
- The travelling cast starts with -5. This adds the outstanding rush and the inner water just after the old hand. On a visit neither travels into the place. Keep the -4, -3 and nonnegative branches, including for the player in free air. A pre-4 traveller starts with no inner water and takes the journey seed. Pending older orders can still pay on settlement. Check the version 3 journey, visit, free and caught fixtures and the version 7 land in `tests/data` before changing the layout.
- Always capture `Fray` with its exchanges. Create every foe before resolving the numbered recipients of queued work. While a completed step waits for display, the live grid is ahead of the traveller. `FootingTime` keeps the two older pictures of depth, motion, heights and footholds, the step count, fractional clock, blend and pending flag. Restore those first. `LandView.Again` can make the waiting picture with zero more steps. Dust, transient trails and the phase of the procedural sound start afresh.
- While flying, `Journey.Player` holds the frozen departure and `Journey.Air` the advancing dive. The live land can already be the destination. The side, phase and actual place left matter. Rebuild the three offers before steering resumes. If caught, hold the clocks while the chosen surface comes in. Only `Dive.Arrive` pays what is on the thread to `Flights`. After that frame the new land and its cast are authoritative.

Version 9 adds how far somebody has got (`Progress`: how many guardians are broken, from which departure the next one is offered, since when lands of the lower depth are met, and whether anybody has been seen to live somewhere). Depths are numbers now and no longer yes or no. The land (9) keeps how much weight leans on it. The cast (-9) keeps what the foes of Quarter and its guardian are about, and which households have looked up. **Whatever is new in a cast compares with a constant of its own, here `Fray.WithDepths`, and never with `Fray.Layout`,** or books of this version cannot be read once the next number comes. Books of version 8 in which the first guardian is broken open with `Peopled` set, for whoever plays them has met people already: they keep them, and miss the turn. Fixtures: `journey-v8.land`, `visit-v8.land`, `free-v8.land`, `caught-v8.land`.

Version 8 adds what time it is on the lands: the hour of the journey, the hour at which each visit was written, and the moment by the clock on the wall when the book was last written, in UTC. In the cast (-8) each household has how much they have had time for and what they have made of it. Books of version 7 open as if they had been closed just then, and grow from there on. Fixtures: `journey-v7.land`, `visit-v7.land`.

Version 5 adds the earliest departure on which the guardian may be offered, whether the way has opened, the depth of the place underfoot (of the departure in flight) and the depth of each visit. The first offer normally comes at departure 5. An older journey in the air keeps its original three offers until the following departure. Both envelopes are at 5. The sole change to a place is a new Kind with its own KeepOwn. Keep the version 4 fixtures in tests/data. Land 7 and cast -5 stay current.

### Trying a loss and a return

Use a fresh 101. The first run leaves a body. The second opens the same book, goes on once and comes back on the left. To go much farther before returning use `--route=11121110 --landings=8 --seconds=650` and extend the last frame past 13000. In a fixed capture `--landings` or `--until` can finish early. Give a last frame well beyond that time as a backstop.

```powershell
.\sg capture loss --record=101 --at=0,0,0.01,0 --weight=0 "--foes=toller:0,3,0.8,1,180" "--act=strike@0.32-0.46;strike@1.2-1.32;strike@2-2.1" --until=9 --frames=75,140,175,224,282,322,368,409,460,512,3300
.\sg capture back --built --record=101 --bot=diver --route=10 --drop=1200 --landings=2 --seconds=250 --frames=20,1300,2100,2400,2600,2750,2850,2950,3050,3150,3250,4800
```

`--until` counts total seconds in a numbered book. These two should agree all the way through contact. Compare at the same fixed rate and the same controls. Script times are relative to each start. `--pulse` checks the restored fields before accepting input and writes a line per completed tick for the interruption tool. Leave it off when measuring frame time.

```powershell
.\sg capture through --record=102 --until=34 --frames=3300 --at=53,0,2,90 --weight=1 "--act=pour@4-4.7;draw@6-6.2"
.\sg capture before --built --record=103 --until=10 --frames=3300 --at=53,0,2,90 --weight=1 "--act=pour@4-4.7;draw@6-6.2"
.\sg capture caught --built --record=103 --until=25 --pulse --frames=3300
.\sg capture after --built --record=103 --until=34 --pulse --frames=3300
.\sg match 102 103 --built
```

`sg interrupt` uses a new private home for each invocation. It terminates only the staged Windows job after a seeded 1050 to 4000 ms from its first tick. It measures **play seconds** lost against the final tick in the pipe, checks each completed generation, reads every visit it names, checks the fluid balance on foot and verifies the next actual load. The last start quits normally. For mixed coverage run `--mode=walk --count=50 --seed=9` and `--mode=travel --count=50 --seed=19`. Add `--mode=edge --seed=1` for two deliberate cuts just before and just after handing over a paid-out thread. Keep the program and kit fixed for a whole run.

### Drawing

`LandPicture.Write` gives ground, depth, silt and speed for each cell, and `LandView` hands them to the shaders as a texture. Three things to know:

- **What is drawn is a smooth surface through the cells,** not the cells. `smooth_state` in `state.gdshaderinc`, `LandPicture.Smooth` and `SeenLand` in `core` are the same formula. Whatever stands on the ground must ask `LandView.Seen`, or it will float or sink: by a centimetre on open ground, by up to 0.6 m at ledges.
- **The depth is the one to draw, not the true one.** Films too thin to see are damp ground. Beside fluid the depth goes on below zero, and where it crosses zero is the edge. For play, ask the grid.
- **Pictures are late,** by 17 ms and up to one step: 50 ms at most. The shaders blend between the last two steps, which makes 30 steps a second look like 60 or 144.

The surfaces are cut into 8 x 8 tiles, so that what is out of sight costs nothing, and dry tiles have no fluid drawn. Two squares to a cell put a corner wherever the smooth surface bends.

**The edge of fluid** (`LandPicture.cs`) is what the eye judges most. Two rules pull against each other. A still lake must end in a smooth line, so where the ground rises, the level surface is carried on under it. A front must glide and not hop from cell to cell, so there the *root* of the depth is carried on, which runs straight through a front because fluid tapers off like the square of the way. How much the ground rises from the last wet cell to the first dry one decides between them. `LandPictureTests.A_front_glides` guards the second: the worst jump is 1.3 times the usual way, and was 23 times before.

## Lands that are made

All in `core/Lands`. `LandMaker.Make(seed, form)` gives a `Shard`: the land, where one begins and which way one looks, its machines, and who lies where. The same number always gives the same one. It takes 0.5 to 0.8 s if nothing else is going on.

| File | Holds |
|---|---|
| `Forms.cs`, `Plan.cs` | The thirteen forms of Half (`Form`). The seven of Quarter are in `Forms.Quarter.cs`, their machines in `Works.Quarter.cs`. Each is a function that decides what a land of this form is like, before any of it is made: where there is land, how high, which rock, which rivers, lakes and wells, which machines fit, and the one thing that one sees from anywhere |
| `Shapes.cs`, `Rock.cs` | Small sums to put forms together from, and beds of rock. Beds show in the shape of the ground: hard ones stand out as steps |
| `Canvas.cs` | A land while it is made, as plain numbers for each cell. Carves river beds, fills hollows |
| `Works.cs` | The small machines (`Work`), each of which looks for room, presses its shape into the ground and says what stands there |
| `Reach.cs` | Where somebody of some weight gets to, and from where they get back: slope, step, jump and depth from the body's own numbers, for every second cell |
| `Judge.cs` | Whether it is any good |
| `Lairs.cs` | Who lies where. The rules stand at the top of it. `Own` says who belongs to a form of Quarter, `Shuns` how far from fluid somebody has to sleep there |
| `Voyage.cs`, `Progress.cs` | In which order lands come, and which depth they belong to |

**How one is made** (`LandMaker.Try`): the form decides, along p and across q, and `Frame` turns and mirrors that. Then ground, rivers, machines and hard edges, 14 s of running, a place to begin (dry, level, away from edges, in the open, and nobody slides off it who comes down there, however heavy: `Slides`), and the check. If that is passed: the first sinker 4.6 m in front of whoever comes, in the direction of the thing that is there to be noticed, and those who lie in the ground. If anything is wrong, all of it once more with other chances, eight times at most.

**What it has to pass:** 97% of all ground that one can stand on is within reach there and back for weight 0 and 0.5, and 92% for 1, not counting tops of pillars. Between 3% and `Plan.Wet` (0.3 usually) is under fluid, and at least 30 m² of that runs. Nothing is deeper than 5 m. What is there to be noticed is at least 3.5 m high. There are two kinds of machines or more, no more than 40 things that can be moved (`Sinkers.Most`) and 16 others (`Fray.Most`), and nothing is wrong with who lies where (`Lairs.Wrong`).

- **To add a form:** an entry at the end of `Form` (files know them by number), a function in `Forms`, a line in `Forms.Of`, and its place in `LandMaker.Quarter` and `DepthOf` if it does not belong to Half. Look at it with `.\sg lands try --form=mine --seeds=24`, and then from where one plays: `.\sg capture mine --land=mine --seed=5 --frames=50,260 --columns=2`. Then `--deep=60`. Everything else, such as tests and the voyage, finds it by itself.
- **To add a machine:** an entry in `Work`, a line in `Works.Put` and its method, `Plan.Fits` for the forms that suit it, and a way to work it in `Handiwork`. Then `.\sg tinker --made=39 --only=Mine`.
- **Fluid is what goes wrong first.** A river needs a bed as deep as `River.Stands` says, or it runs over after a minute and drowns everything. Whatever runs out of a machine needs a bed to a river or an edge (`Works.Drain`). Loose matter beside running fluid ends up in the next bed and stops it. A land that looks right after 14 s may be drowned after 60, so only `--deep` counts.
- **Variety is measured** in `--deep`: every land in small, 25 squares each way, against every other, however turned and mirrored. 0 is the same and about 1 nothing in common. Under 0.12 two are too much alike.
- `Fighter` and `Handiwork` find their way with a `Scout`, which asks `Reach` anew every few seconds, because the land changes under them.

## The thread of the land

A step with everything around it takes 4 to 7 ms, and now and then 20 or more. So `LandView` does all of it on a thread of its own (`core/Util/Helper.cs`), while the main thread draws.

- **While a step is under way nobody else may touch the land.** The hooks are the only doors:

| To | Use |
|---|---|
| know where the ground is, how it slopes, how deep and fast the fluid is | `LandView.Seen` (`SeenLand`), at any moment. It answers with what is on the screen |
| pour, draw or press | `BeforeStep`. Called on the land's thread before every step. It must not touch the scene |
| hand over what a step needs from the scene, such as where somebody stands | `BeforeWork`. Called on the main thread before one or more steps begin |
| let somebody pour, draw, beat or push | An `Exchange` of their own: `HandOver` in `BeforeWork`, `Act` in `BeforeStep`. See "Somebody and the land" |
| show a pour from above that nobody makes | `LandView.Pour(from, speed, flow, lands)` inside `BeforeStep`, together with `Land.Pour` for the fluid itself |
| save the land, or change it at once | `Settle()` first. Until the next frame the land then belongs to the main thread |

- **The main thread never waits.** If a step is late, the last picture stays for another frame. If steps take longer than they stand for, the land runs slower and the frame rate stays.
- **`Exact` is for captures:** it waits, so that frame N is the same picture on every run.
- `Ahead.Practice` runs 40 steps on a tiny land while loading. Otherwise the first steps are compiled as they run, and hold up the land for 40 ms.
- **What appears for the first time in play holds up a frame** on a machine that has never seen it: 1.8 s for a plain engine material in a test. So make everything while loading, and have `Rehearse` draw it in the first picture, even if it shows nothing yet. The last line of `sg run` names each frame that had to prepare something new, and is missing if none did. It goes by the engine's own count, so it is right even where the driver knows the material and the frame was quick.
- `sg run` prints where the time goes: "waiting" and "handing over" are the main thread's, "aside" is the land's.

## The first descent

Ordinary play starts here only when there is no journey. Existing stage scripts keep the short arrival. On a voyage add `--opening` or use `--bot=new`. Choose a fresh record number and run from the repository root.

```powershell
.\sg capture first --bot=new --seed=5 --taste=4 --record=115 --rise --watch --frames=156,465,1900,2070,2250,2420,3300,8200,21600,43200 --seconds=360
.\sg capture change --built --opening --record=116 --by=pad --until=45 --frames=156,1900,2440,2650,6000 "--act=draw@37-52;pour@37-52;move:1,0@40-42"
.\sg capture changed --built --opening --record=116 --pulse --by=pad --until=53 --frames=34,78,118,250,6000 "--act=draw@0-1.5;pour@0-1.5"
```

- `Origin` runs at 120 Hz. Five rows pass in 6 s each, then a close view for 2.5 s. Steer sideways with the usual movement. In each row the nearest of three is taken at step 565. The order comes from the land seed. `Imprint` stores the choice itself, two bits apiece, low pair first. Zero means the old shape. Keep the ordinary 62 m drop after the last row. The land sleeps during these choices. The closing book saves the row clock, course, partial body, the land and the main eye together.
- At rest with no awake foe within 20 m, hold both hands fully open for 1.5 s. Hold through the rows to be changed. After a whole pass, release before asking again. Release either to return to the same ground with the changes so far. The original and first loss stay fixed. `Origin.Echo` prefers the first loss. The same body and joints serve the descent, a dive, a husk and the sites. `Trimmings` adds cloth and rings during loading. The spare fourth index of a marked vertex selects its cut and has no weight. Rehearse all of it before the player takes over.
- `Origin.Bank` starts a 375 m³ spring at first contact. `HandOver` accounts for the actual deposits as sprung fluid. Pulses reach the high place and the nearer trickle. A successful exchange calls more down. Hold the first sleepers under until the spring is spent and a clear spot can be seen. The first Ewer keeps its vessel. The others stay down eight seconds longer. Walking over a rim early is allowed and leaves the unused spring behind.
- `Stranger` steers with the same wishes as the player. `--taste=0` to `242` permutes all 243 tastes. Supply visible offers and sideways displacement in the air. On foot give it strokes at half opacity, stance, fullness to fifths and offsets to visible marks in approximate body lengths. Check the camera frustum and sample the line of sight through the ground, fluid and sinkers. These are observations of the scene, without pixel recognition. No map, known route, seed, goal position or spring clock goes to it. A staged restart begins with a fresh observer.
- `--rise` stops a capture 116 body steps after the turn. Give a frame well beyond the expected time. Look for `turn > 0`, `saw_rise`, `poured`, `drew` and only one rising in `others`. Inspect `last.png`. `elapsed` is total play time in a numbered book. `bank` is seconds from contact until the turn, which freezes that counter. `first` is the tick of the opening, 3900 on foot. `first_pour` and `first_draw` count observations on foot, beginning above the landing.

## Quarter, the second depth

`Depth` says how far down a land lies (`core/Lands/Progress.cs`), and every form belongs to one (`LandMaker.DepthOf`). Each depth has a light, forms, machines and foes of its own, and **one physical rule that is another than above**. Half has none of what follows. Everything new asks for `Land.Leans > 0` or `Lodes.Any` first, and `LeanTests` prove that nothing in Half has changed, to the bit. Do the same for the next depth.

### Weight leans towards weight

Two things near each other are drawn together, and the lighter one comes. `Land.Leans` is 1 on all lands of Quarter and 0 elsewhere. The land keeps it (version 9).

| Where | Does |
|---|---|
| `core/Flow/FlowGrid.Lean.cs` | For the fluid: near much weight the ground feels lower. Worked out for blocks of 4 x 4 cells before every part of a step, from the fluid itself and from what is held in one place (`Weigh`: vessels, foes, whoever is played). All of it together has to give back less than it took (`Gain` below 1), or a wide lake falls into its own middle. 0.22 ms a step more on a busy land |
| `core/Flow/Leaning.cs` | For everything else: `Force`, `Draws` (full for whoever is coming, about half for whoever is leaving, nothing for whoever is as fast as that already, so it pays to fly past), `Bend` for what flies |
| `core/Play/Lodes.cs` | Who is heavy on a land in this step: whoever is played, foes (those who sleep as well), vessels (numbers from `Lodes.Vessels` on). `On` is the pull on somebody, `Drift` how somebody who stands is moved by it, `Heaviest` and `Of` ask for one of them. Found anew before every step, so there is nothing to save |
| `Aim.cs` | What is poured bends towards the vessel it is meant for, and aim is wider for it (`Aside`). `Swerves` and `Passes` see to it that what flies round something heavy is not promised to somebody behind it. `Lump.Bent` and the third row of `stream.gdshader` draw the same curve |
| `Filings.cs`, `filings.gdshader` | The only thing that ever explains the rule: iron dust that points to whatever is heavy and stands up near it. One mesh with a number for each sliver, and everything else is worked out in the shader from two small pictures. It leaves a clear patch about whoever is played, who would be lost among slivers of the same size. Half as many at low quality |
| `Body.Draws`, `Plumb.cs`, `Cord.cs` | The bob at the hip and the rope hang aslant before anybody feels anything |
| `sky_bends` | 1 down there: the drapes of the sky bend together far below, as iron does round a pole, with ink between them |

- A lake that is drawn stands higher where something heavy is. So **fluid can get to places that no slope leads to**, and `Canvas.Ways` does not know of them. Whoever is heavy is put far from fluid (`Lairs.Shuns`), and still one in fifty draws a lake to where they sleep, and gets up. `sg lands --depth=quarter --deep=60` allows for that.
- A filled vessel draws the light ones, and one on a slope holds a pool above it (`Work.Held`). Take the vessel away and the pool comes down.

### Its lands

Seven forms in `Forms.Quarter.cs`: Rings, Poles, Pocks, Anvil, Rift, Knolls, Whorl. Above, a land has the shape that fluid gave it. Here it has the shape that something heavy gave it, which still stands there (`Plan.Anchors`). `Voyage.Lower` has their order. There are only seven, so each three are laid out in the way in which the form on every side is longest ago, and the easiest of the first three lies in the middle. `LandMaker.In(Depth)` names the forms of a depth.

`Moons.cs` makes the land of the guardian (`Form.Orbit`). Like the Bowl of the Sounder it is outside the order. A ring ditch lies about its floor, and what wells up in it runs out where a slab of the wall is missing (`Cut`, `Falls`, `Flow`). Without that way out the ditch stood half a metre over the floor after ten minutes, and the place where one comes down was the first to go under.

Every form has a foe that belongs to it and is the first that one meets there (`Lairs.Own`). Those of Quarter are dipped in a dark slip (`FoeView.Iron`, `dipped` in `figure.gdshader`, 1 for everybody else): whoever is played is pale, and was lost among pale blades. Fullness still shows, for the damp part is darker than any slip.

### How far somebody has got

`Progress` in the journey: how many guardians are broken, from which departure the next one is offered (five lands later at least), since when lands of the lower depth are met, and whether anybody has been seen to live somewhere (`Peopled`). **Whoever builds the next depth has to extend `Progress.Depth` and `Turns`**, for after the turn the lands below are those of Quarter again.

While a fight with a guardian goes on nobody knows which lands come next. So `Crossing` begins with those for the case that one leaves without a victory, and starts a second batch on victory (`_for`, `Expects`).

### The turn

Once the second guardian is broken all three lands below are old ones of Half, in their old light, and the very first land of the book lies in the middle (`Destinations.Back`). People get up only now, for the first time in the game. At least 400 hours have gone by there (`Away.Ages`).

- `Tide.Wake` is `Tide.Age` for a land where nobody has lived yet. The first of them settle some 11 m in front of where one comes down, nobody within 5 m of that place (`Silts.Free`), and whoever would fight goes to sleep 26 m away or more (`Town.Hush`, `Foe.Rest`).
- `Shard.FaceMost` turns whoever comes down to where most houses can be seen.
- **The first time anybody comes near a house, all who live there stop what they do, one after the other, and look at them for about four seconds** (`House.Gazes`, `Silts.Gaze`). Then they show the gesture that was made there before anybody lived there. This is all there is: no shot, no pause, and one can walk about meanwhile. Only the hints for keys wait until it is over.
- From then on people get up wherever it is quiet, also on lands of Quarter.

`.\sg turn` plays the first minutes of sixteen voyages, leaves, lets the hours go by, comes down again and does nothing: who is there, who can be seen, who looks up, who shows what was done. With `--depth=quarter` on lands of that depth. With `--rain=1.5,3,7` it lets so many m³/s come down on lands of both depths where people live, for three days, and compares what they make of their ground.

### The guardian with the moons

`core/Play/Orrery.cs`, `OrreryGuise.cs`, `Moons.cs`. Hoops, and in them a sun of weight. Six light vessels go round it, because down here the lighter one comes. They are ordinary sinkers that fly on their own account (`Moon`): struck back they fly at it (`Great.Batted`, `Flung`), filled they fall out of their way (to hit one as it flies past takes much of what one has, and the one that it is about to throw hangs there for 0.6 to 0.9 s, which is less than a pour takes to get up there), and whoever holds more than the sun has them (`Player.Circles`). It slings them, bursts, shuts, and when it has none left it rolls. Under 2 m³ it breaks, and stays lying there.

- **Whoever draws from it holds a line, and a line runs both ways** (`Tied`). Struck while they draw, they lose all that the blow takes along it, back into the hoops. So to draw is half of what it takes, and to let go in time is the other half. Somebody who draws for longer than half a second from close by is answered with what hits there (`Picks`), and never with a burst, which flies over their head.
- **What somebody has hold of does not fall on anybody** (`Fray.Held`). Whatever comes down from above is the hardest blow there is, and that was asked of its own moons as well: thrown at somebody right beside it they came down on its own head, held up its clock for a quarter of a second and passed without a blow. In the first version 7 of 27 throws from close by found anybody, now 30 of 44, and every balance before that was wrong.

`Great` is what the two guardians have in common: `Spares`, `Batted`, `Grasps`, `Flung`, all of them about things that fly. `Fray.Great` is whichever is there, and `Air.Listen` takes it for the sound.

`.\sg orbits` lets every bot and every habit fight it, and says who wins. `--only=skilled --fights=8` for one of them, four of these side by side take a third of the time. To change its figures use `--fights=8` for the average, the skilled and the one who only draws (40 s side by side), and the whole of it with `--fights=6` at the end (92 s). `--bot=drains` with `--land=moons` shows the one who only draws.

### Trying it

| For | Use |
|---|---|
| a journey that begins down there | `--below`, or `--below=1` and `2` for how many guardians are broken |
| one land | `--land=rift --seed=2`, `--land=moons --seed=3` for the guardian |
| maps, and how lands hold up | `.\sg lands NAME --depth=quarter`, `--deep=60` with it |
| machines | `.\sg tinker --made=14 --depth=quarter` |
| fights | `.\sg spar --depth=quarter`, 16 fights for a reliable verdict, `.\sg spar --made=21 --depth=quarter` |
| vessels where there are none | `--pots="x,z,radius,height,holds,full; ..."` |
| the whole way | `.\sg capture way --bot=through --seed=7 --stay=60 --record=900 --landings=14 --quality=low --size=960x540 --frames=3600:3600:40 --seconds=560` |

**To tell two depths apart by a number** take all of a picture that is not silver (silver is bright and has hardly any colour), and there the mean of red minus green as a share of the brightest of the three. On the 145 pictures of four voyages (90 different ones) Half lies between -0.32 and +0.04, and Quarter between +0.11 and +0.35. Two showed nothing but silver, and nothing tells those apart. Red minus blue over the whole picture does not do it, for much silver makes everything grey.

**`--bot=through` plays the game as somebody would who has just got it** (`core/Bots/Traveller.cs`): the first fall, the first land, and then from land to land with the same hands, fights, leaves over a rim, breaks the guardians, and stands still to look where somebody lives. `through-average` and `through-careless` are less able. It gets no help from any option for the stage. `facts.diary` has a line for every land, and `where` says for every picture on which land it was taken. The whole way takes 4 to 6 minutes, and two can run side by side.

## The Inner Slope

After the opening, stand out of reach of a fight with some earned water. Tab, touchpad or Back (`Depths`) opens and closes the inside. Directions there belong to the screen. The first quiet rest with 1.5 m³ ready can suggest the button. Pour into the selected head. Strike changes the dam. Draw brings back that course, starting at its outer end. Hold Heavy for 156 body ticks to wash the whole bed back to its first shape. Gear and the two-hand alteration stay outside. The land and both foothold pictures wait while the traveller looks inside. Return consumes the closing press and holds off either trigger until released.

`Exchange.Settle` takes the increase after each local cap. One share for ordinary use, 1.25 for a pot, 1.5 for draining a foe and two for the rush from a broken bell. Settle that last part before the ordinary draw. A line, a spill or a transfer refused for lack of room earns nothing. With credit E the inner reserve is the whole units in 32 E / (110 + E) m³. There are 1,048,576 units per m³ at this cell size. This budget is separate from all playable weight. The world never receives it.

`Watershed` regenerates the same rock and eight winding forks from the journey and the original body. Keep this generator stable for version 4 saves. The 128 by 128 closed grid runs at 30 Hz through `Slope.Step`, including for up to ten seconds after the last change. Only a moving stream can cut through the 0.48 m of glaze. A cup wakes at 1 m³ in the neck, 2.4 in an arm, and sleeps below 88 percent. `Gift` is ordered in triples. The marks of one, two and three cuts on the clay match the relief to its right. The second ring means awake.

For a direct look on a fresh land after building, in PowerShell

```
.\sg slope --built --short
.\sg capture within --built --hints --quality=low --seed=1 --foes=none "--practice=$((Resolve-Path captures/practice-1.bin).Path)" "--act=depths@3.7-3.85;pour@4-7.6;strike@10.2-10.35;pour@10.4-14;depths@16-16.2" --frames=168,288,415,527,653,905,990
```

Use an unused `--record` to test a quit. Check `facts.inside`, `earned`, `available`, `spent` (grid units), `river`, `awake` and `hill`. Compare the complete books with `sg match`. The hill mark by itself does not cover the orders or body. The tests in `SlopeTests` also take the same actions with `Tinker` before and after a quit on three generated lands.

## Practice and the three fittings

The first gift hangs near a landmark once the first bank has finished waking. A new land has one. `Find.On` uses reachable standing places, avoids sinkers and prefers a dry spot away from the start. The preparation worker chooses it before the crossing. The old place keeps its own choice, including absence.

Stop within 3.6 m of it. Hold Gear (H or left shoulder by default) with pour for 48 body ticks to replace just its slot. Hold Gear with draw to work it into the body and the current fitting of that slot instead. Let both go. Either way removes the gift. A known form keeps its practice if fitted again. There is no reserve of objects. On the opening bank, `Origin.Alone` keeps a find out of sight and out of reach at the same time.

| Where | How to use it |
|---|---|
| Hand, hold Gear with pour | Fork splits one order into two arcs. Spout drops the stream vertically from the moving wrist. |
| Hand, hold Gear with draw | Wick takes from behind. Auger bites a hollow where liquid was actually drawn from the ground. |
| Back | Sail drives a hanging pour forward. Keel cuts a furrow in a slip. Hold jump through a slam for Spring to spend 1.2 m³ on another leap. Stand still drawing from a foe for Yoke to drag its feet. |
| Line, tap Gear alone | Fan casts a ring. Well digs ahead and sends the payment after it. Hook hauls you towards a body or sinker in front. Knot leaves a point in the air, then pulls you back to it on the next tap in range. Each spends 2.4 m³ except the return. |

`Practice` lives on `Somebody`. The ten accounts in `Use` are in the order of the pairs of bits in `Patina`. Physical signs at 12, 100 and 600. Each improves one movement or exchange smoothly above 12. Each piece adds a second and third part at 8 and 40 uses, counted in its own units. The sign bits are followed by three groups of six bits, four for the piece and two for its stage. Keep `Fittings.Sew`, `Figurine.Dress` and `figure.gdshader` in step. All the pieces already belong to the skin in the first picture. The same marks dress a loss, fixed at the blow before the next land step. For the echo use `Origin.Echo` and `Practice.FirstLoss.GetValueOrDefault()`. A loss from before Session 12 has no marks.

`Exchange.Act` measures actual transfers on the worker. Read them only when the worker is through, in `Exchange.Settle` before the next handover replaces the order. The same order supplies the speed and split to the reflection. Body practice changes capacity by 2 m³ at totals of 500, 4000, 16000 and 48000. Keep the integer contents when the size changes. A save at a threshold can carry the previous capacity and an unsettled receipt. Load that exact size before checking the carried units or opening the dive.

On each land each of 10 actions and 12 pieces has four units to earn in each 10 m square, indexed on an 11 by 11 grid with the edges clamped. This spent allowance and the unclaimed piece travel with the visit. Fit, growth, current gesture, knot and transfer receipts belong to the traveller. `Fray.Keep` distinguishes the two layouts even in flight, where the cast precedes the camera. Nonnegative first word means the old foe count, −3 was the body alone, −4 includes fittings. Do not infer the embedded cast version from the outer envelope. A new write can still refer to visits made before the change.

Use the following commands for a short fixed capture at the real bindings and the two core checks.

```
.\sg capture take --built --land=toys --find=Fork --hints --at=-3,-16,0.1,0 --foes=none --size=1152x648 --frames=54,109,146,166,242,336,422,507 --columns=3 "--act=gear@2.1-3;pour@2.2-2.9;gear@5-7;pour@5.1-6.8;pause@7.8-7.9"
.\sg test FittingTests --built
.\sg practice --built
```

For a carried gesture across a fixed capture, align script frames, not just the book clock. In Session 12 a fresh 4 s quit ended on picture 253. A further 2.5 s after loading used 159 pictures. The four extra frames of preparation on a fresh start also count in the script. Keep the held buttons down from frame one on re-entry. Use `--pulse` to compare the restored state and `sg match` at equal book time.

## From one land to the next

`game/src/Play/Crossing.cs`. On arrival a single thread at the lowest priority makes the next three lands in succession, including the work for the eye (`Staged`). `Voyage.Below(departure, side, went)` names the fresh offers, by how far somebody has got. The first departure is 0, sides are 0 through 2 from left to right. `Voyage.Air` takes the seed of the land one left. In an empty scene with no traveller, `--stay` still walks the old list in order.

On the last blow `Fray` hands the land a `Remnant` in the actual pose. It dents the ground, draws the spill in, gives for 270 steps through `SprungUnits` and remains solid. `Player.Sites` draws the nearest twelve. On waking `Bank` looks for a dry place facing the newest one. `Journey.Return` can replace the left offer with an earlier land that holds clay. Its loose end in the distance starts at `Outcrop.Cut`. Read an independent copy of that visit, let it grow by the hours that have gone by since (`Tide.Age`, 900 steps), and call `Shard.FaceLastSite` before drawing the offer. Every departure lets a day go by, so a land that one comes back to has always grown.

While a guardian is fought the three lands below are those for somebody who leaves without having broken it. Once it breaks, `Crossing` starts over with those of the next depth (`Expects`). Whoever jumps at once waits for them in the air, which is what the longer way down to 646 m is for.

1. After 1.3 s past the rim the land sleeps. `Player.Leave` borrows the figure, tether, veil and camera. The three `Outcrop` meshes take actual height, depth, shore, colour, facing and starting place from the finished lands. Nothing in the air requires the old land to run.
2. `core/Play/Dive.cs` steps at 120 Hz, taking the same `Wish` as on foot. Move across or ahead, hang on jump, pour to brake or draw to fall faster. The bob points to the nearest of three centres, 123 m apart. At 286 m left the thread catches there. Swing until the thread shortens. In case preparation is exceptionally late the air continues at 646 m until all three can be offered, or at 140 m until the view has changed. `steps held` in the report counts every such step. Steering and the sound go on.
3. While the thread shortens, `LandView.Change` puts the chosen land in place over several frames. `Descent` turns the air and eye together to match it. At 110 m left, through thin cloud, the live surface takes over from its likeness. At zero, 62 m over the starting place, `Player.Arrive` hands the actual speed and line back to ordinary play. `Onlooker.Begin` matches the last angle, distance and speed. One can still move before touching down.

**It begins the same way.** Before there is any land there is `Staged.Nowhere`: a small round piece of rock with one sinker over it and one foe of each kind on it (`PlayScene.Others`), which has one of everything that will ever be drawn. The first pictures are drawn there with the haze closed, while the graphics driver prepares everything, and that takes so long that the first land is made meanwhile. After three pictures it is entered like any other. So nobody waits for the first land, whoever is played always comes out of the haze, and what would be drawn or run for the first time in play is done with. **Something new that is drawn on lands belongs on `Nowhere` too.**

- **Nothing is built and nothing is taken apart.** All lands are drawn by the same shapes and materials. So there is no need for `Rubbish.Wait` here, and nothing new for the graphics driver.
- **There is room from the start for the most there can be:** 40 sinkers, 16 others and all nine kinds of their shapes. What is not needed is not shown. `LandMaker` makes no land with more.
- **Whatever is new and belongs to a land** needs the same: room for the most of it made while loading, and a `Take()` that shows those of the land that is seen now. Call it in the function that `PlayScene` gives to `Crossing`. That runs while nobody works on any land, with `LandView.Seen` already the new one. What only remembers something of the old land needs a `Forget()`.
- What somebody carries goes with them, to the unit. On foot, `Exchange` owns it. In flight, `Dive.Carried + Thread + Rain + Lost` stays equal to the starting amount plus one vessel. Draw takes back the thread first. At handover `Dive.Arrive` settles the new balance in `Exchange` and sends the thread into the new land's `Flights`. Save before or after the handover. Counting both copies doubles the weight. `Playing.Arrive` still lets bots test the last 62 m alone.
- `report.json` has the lands that a run went through, how long each took to make, at which try it was good, and how long going over to it took.
- Pictures (`Exact`) wait for the new lands to be made before stepping, so the same frame gives the same picture. Use `sg run` to measure time. `timing.frame_ms` subtracts the thinking time of the bot on foot. The two fields ending in `including_bot_ms` and `including_bot` measure the full interval between render callbacks. The last PNG is encoded after the last measured frame.

## The strand, and the many

Lands that are kept hang on one strand, top to bottom, at most 12. Each can be pushed 42 m to either side. What goes over the rim of one comes down on the next below that it meets, drawn in towards the strand on the way.

| File | Holds |
|---|---|
| `core/Lands/Strand.cs` | `Mooring`, one tied land, which never changes once made: number, weight of the knot, slide, outline of 32 x 32 bits, what it lets go of. `Strand` has the list, tie, loosen, swap, push and lead, and `On(which)`: what comes down there, from everything above |
| `core/Flow/Fall.cs`, `Outfall.cs` | A fall on a land (`Land.Falls`): place, radius, units and silt in 300 steps, spread exactly and thrown as real lumps through `Flights`, never faster than 13 m/s. And what each of the 128 stretches of a rim let go of in the last 300 steps |
| `core/Lands/Tide.cs` | The slow pass. From the first land that is due downwards: open the visit, give it what falls on it, run land and banks for 1200 steps, measure the last 300, write a new visit. Pots that went over a rim come down one further on. What people make of their ground meanwhile goes by the hours that have gone by: see "While nobody is there" |
| `core/Play/Tackle.cs`, `Fray.Strand.cs` | The hands in the view: choose, push, tie and let go (held for 0.8 s), swap, lead. The land underfoot stands in the list as a guest until it is tied |
| `core/Play/Choir.cs` | The many: how far they can be heard (81 x 81 places, one row a tick, goes along with the fluid), the beat of 156 ticks that all of them share, what they ask for, what the answers were, and the hands of whoever is one of them. A blow takes the voice out of the fluid around (`Silence`) and from the banks in reach (`Hushes`) |
| `core/Look/Vista.cs`, `game/src/World/Isle.cs`, `Play/Vistas.cs` | A land seen from afar: every other cell with the sun already on it, and a `Hearth` for everybody who lives there. Painted on a thread of the lowest priority |
| `game/src/Play/StrandView.cs`, `strand.gdshader` | The view. The land underfoot is the real one, held still. Everything else is one MultiMesh of bent ribbons and discs (`Put`). `lives`: 1 is an eye, dark with a bright rim, -1 a light, bright with a dark rim |
| `game/src/World/Cataracts.cs`, `cataract.gdshader` | The falls from above as they look on a land. Room for 16: 8 that run and 8 that are ending |
| `game/src/Play/SiltView.Choir.cs` | The many as they look on a land |
| `core/Bots/Wayfarer.cs`, `Rigger.cs`, `Keeper.cs` | A voyage without the engine, the hands of a bot in the view, and the three that want different things. `Cantor` gives the right answers, `Chorister` lets be, holds them back or joins. `Delver` finds the place where a few blows open a rim: it tries up to 56 of them on copies, from every lake and stream, and counts all that goes over |

- **Only the land underfoot runs.** All others are as the slow pass left them. It takes 1.5 to 2.5 s for each land, on a thread of the lowest priority, so it goes in pieces (`Crossing.Work`, `facts.turns`). `Next`: after a departure, and only if the land on the left hangs on the strand, from the first land that hands have changed something for down to that one. What is not reached 806 m before the end of the fall waits, and the land on the left then grows by itself. So no fall is held up. `Rest`: whenever there is nothing better to do, in the air after that and on the ground once the next three lands are made, all others. Somebody on a tied land is let be: only those below it go on, and only until a hand changes the strand.
- **What was on its way when a piece ended** is handed to the next one (`Tide.Burst`, `_wave`): what went over a rim all at once and was not meant for the very next land. It is only in memory. Nobody stops while one of somebody's pots is falling.
- A land whose file cannot be read stays as it is, and the others go on without it (`Crossing.Opened`, `_gone`). It is not offered any more, and a new land takes its place in the fall. To try it: cut the long-named files of a copied book short and run it without `--strict`.
- **Who may change the strand:** the main thread, between steps (`Fray.Strand`, `HandOver`). The slow pass works on a copy, and `Strand.Renew` takes what it found, except for lands that were changed meanwhile.
- **A visit is written before a journey that names it.** `Journal.Sweep` removes files only if none of the four slots, the present list or a pending store names them, and removes nothing if a slot cannot be read.
- `Strand.Changes` counts every change, for whoever has worked something out from it. It has no part in play, and two quits that are otherwise the same may differ in it. `sg match` leaves it out.
- Formats: land 8, journey and visit 8, cast -8. Their predecessors are among the fixtures in `tests/data`.
- **A sixteenth of what a land lets go of runs down along the thread** to whatever hangs there next (`Strand.Clings`), and comes down beside its knot. So no tied land is left without any, however far it was pushed aside.
- **The height of the eye counts here:** threads thinner than a pixel and a half are drawn that wide, so a thicker one only shows from about 0.3 m on. What is to be told apart at 300 m has to differ in light or shape.

### Trying it

```
.\sg strand --seed=1 --save=first                   a bot ties six lands, writes captures\first.strand, says what each gets and lets go of
.\sg strand --built --ways --seed=1 --voyages=3  three bots that want different things, compared. --same sends all of them over the same lands. --tell, --save=NAME
.\sg strand --built --rim --seed=2 --tell          the same voyage twice. In one of them a bot cuts through a rim, in the other it only stands there for as long. 0 if more than 2% of a land further down differs by over 0.15 m. --save=NAME keeps both
.\sg strand --built --grow=72 --save=first --tell    the same strand three days later: how wet, how high, who lives how. --only=1,2, --near=KIND, --draw=NAME for maps before and after, --write=NAME to keep it. A hint in seconds of what the long comparison says in an hour
.\sg choir --built --seed=1                      twelve real lands on which the many begin. Let be, held back and joined, each written and read twice. --tell says every five seconds which bank is one of them (+), silent (o) or itself (.), how high its pool stands, how deep its home lies and how loud the others are there
.\sg capture view --built --strand=first --record=1700 --seed=77 --hints --at=0,0,0.01,0 "--act=depths@4-4.1;move:0,1@7-7.1" --frames=390,530 --columns=2
```

- `--strand=NAME` begins a staged voyage with what a bot has tied. It needs `--record=N`, and together with `--view` or `--near` also `--at`. `--on=3` stands on the fourth land of it. `--nobody` is refused.
- Such a start builds the scene while it reads all those lands: 304 to 405 MB instead of 190 to 196, so memory is cleared 2 to 5 times while building (`cleared_too_early`). Ordinary starts and returns to a numbered book ask for 159 to 207 MB. One of some thirty cleared once all the same, so there is more room now ("Handing things to the engine"). `sg export` starts without it.
- `--land=trough` is a small land with two basins and a bank in each. The nearer one begins to sing when it has lain under 0.4 m of fluid for ten seconds, so something has to be poured there first. `--bot=sings` then gives the right answers: `.\sg capture sings --built --land=trough --bot=sings --at=-5,-5.4,0.01,0 --weight=1 "--do=pour:-5,-2.1,1.5,2@22-31" --frames=2400:120:16 --columns=4`. To see them silenced, leave the bot out and add `"--act=jump@44-44.3;heavy@44.4-44.5;jump@54-54.3;heavy@54.4-54.5"`. If a blow is what they are asking for they only nod, but they never begin with that.
- `--bot=ties` ties every land that it comes to, pushes each to another place, moves every third one to the top, and goes on.
- To compare a quit with a run that went on, every act of the script has to be over before the cut. A key that is still down at the quit is not down after it.

## While nobody is there

Nothing on a land stands still while nobody is there. Somebody who closes the book, or falls to another land, comes back to the same place with everything they had, and people have gone on with their lives.

| File | Holds |
|---|---|
| `core/Lands/Away.cs` | How time goes by. A day for every departure, and the hours between two openings of the book. 0 if the clock was set back, a year at most if it was set far forward. After 29 hours two thirds of all that can grow has, after three days 92 %, and then it is flat |
| `game/src/Play/TravelBook.cs` | The only place that looks at a clock (`Closed`, `Hour`). `--ahead=72` opens a staged book as if three days had gone by, `--ahead=-1` an hour before it was closed |
| `core/Lands/Homecoming.cs` | Opens the land that somebody stands on, hours later. Null within ten minutes, in the first fall, during a fight with the guardian and while falling off an edge: then it is an exact resume. Otherwise what was in the air comes down, foes go home, people have their time, and it says what has changed and how much of that can be seen |
| `core/Lands/Lapse.cs` | The same hours once more for the eye: the land as it was left, run through the same 900 steps under `LandView.Hasty` a picture. It ends up the same to the last bit, and `facts.lapsed` says so |
| `core/Play/Greeting.cs` | The one shot before one has control again: it looks at the best change for 3.5 s while the hours go by there, and comes back in 1.2 s. Any press ends it in 0.5 s. If loading took long it looks for 2.2 s at least, so that it is over 9.2 s after the program was started (`Within`, `Crossing.Soon`). In captures it always takes as long |
| `core/Lands/Tide.cs`, `Town` | 900 steps of a land by itself (`Age`), 1200 in the slow pass. `Wake` is the same for a land on which nobody has lived yet. In the first 576 the ground is laid in 48 bits, one household after the other, so that the fluid can follow. An eighth is left over for whoever comes back to see |
| `core/Play/Soil.cs` | What a land is like: firm up to 2.5 m³/s that come down on it, soaked from 3.5 on. Soaked, it either stands (13 % of it under still fluid) or runs through (from 6 m³/s) |
| `core/Play/Groundwork.cs` | What a household makes of its ground, by where it lives: a well with steps, a race, beds, a hill, and on a soaked land a field under a film or a hollow with a cut. Planned once, laid bit by bit, and only ever from the ground that is there |
| `core/Play/Silts.cs` | `Ripen` gives them the hours, `Plan` and `Lay` the work, `Mend` lifts a hollow that has run full, `HandOver` finishes the last bit under one's eyes |
| `core/Flow/FlowGrid.Laying.cs` | Moves ground by wishes: every cell in a square says how high it wants to be, between what and what, and what is dug fits what is heaped to the unit |
| `tools/kit/Gaps.cs` | `sg away` |

- **Four ways of life, and three sorts of land.** On firm ground every household ends up on a mound that overlooks the land, with beds in all shallows, so it gets high and dry. Where much comes down and stays there are wide fields under a film. Where much runs through they dig themselves in and lead it over the edge. This is what makes the strands of three bots differ (`sg strand --ways`).
- **Nobody's home ever moves,** and nothing that somebody built disappears. What lies within 1.4 m of a home, around a body that was left behind, under a pot or under whoever stands there keeps its height (`Spare`).
- **The ground is only changed while nobody is there,** except for the rest of what was begun. So nothing rises under the feet of whoever plays.
- After 72 hours the first foes wait up to 0.8 s longer before every blow, and only one of them comes at a time (`Fray.Ease`). That wears off over 100 s of fighting, or by a quarter with every foe that is beaten, and never by itself. Hints come back once for everything that is not done by itself (`Hinting.Remind`).
- What grows on beds (`Groundwork.Grows`, `SiltView.Plants`) is for the eye only, and nothing of it is kept.
- During the shot one hears from where one looks (`Player.Ears`), and the hours that go by sound like a fall (`Greeting.Rush`).
- If any of this goes wrong, `Crossing.Come` opens the book exactly as it was closed, and writes "nothing has gone on" as an error, which fails every staged run.

### Trying it

```
.\sg run --built --record=1755 --seconds=20                          a book to come back to. Any numbered book will do once the turn has been
.\sg capture back --built --record=1755 --ahead=72 --frames=6,50,90,130,170,215,250,290,330 --columns=3
.\sg run --exported --record=1755 --ahead=72 --seconds=14 --quality=middle      facts: closed, came, returned (seconds from the start until one has control), changed, lapsed, turns
.\sg away --built --seed=1
.\sg strand --built --grow=72 --save=first --tell
```

- **Before the turn nobody lives anywhere,** so a return is quiet, without a shot. The turn comes once the second guardian is broken. See "Quarter, the second depth".
- **People make the same of their ground in Quarter.** `sg turn --rain` found them in deep fluid on 3 % of lands at most, no more often than above, though weight leans there. So the numbers in `Soil` hold for both.
- Every run with `--ahead` writes the book again unless it ends during the shot. Keep a copy of the numbered folder in `.local/stage-home/Roaming/secret-game` and put it back before the next try. **`sg export` empties that whole folder.**
- `--near` and `--side` film the same land while the shot goes on. With `--near-from=6.6` the places come after it.
- From the start to control without a press: 9.2 s in the exported program at middle quality, of which 3.6 to 4.3 are until the first picture. What has become of the land is known after 4.3 to 5 s (`facts.came`), and the shot takes the rest. After a press 0.4 s go by, 5.9 and 6.4 s from the start when pressed 1.3 s after the first picture. All of these count from when Windows made the process (`Report.SinceLaunch`).

## Air and sound

- `FallField` uses three multimeshes and the cloud shader. Stones are the very ones in `Dive.Stones`. The rims, distant falls, passing dust, droplets at the hand, chips from a blow and the great weight are drawn in the traveller's frame of reference. `Descent` and all three `Outcrop` nodes are already present for the first pictures at `Nowhere`, and hide after four of them if nobody is in the air. **That used to be left to the first arrival, and a start that goes on with a book on a land has none.** From Session 09 to 16 every such start had the sky of the air behind the land, and three flat squares in the colour of the haze under it. Every staged run that ends like that now fails (`Descent.Stray`).
- `core/Sound/Air.cs` writes stereo in blocks of 96 samples at 24 kHz. `Breath` keeps one generator playing across all lands. Speed changes the loudness and rate of descent of six overlapping tones an octave apart. Wind shifts the noise to one side. Drawing and impacts change its colour. Pause stops the stream with the scene.
- `core/Sound/Many.cs` is the voice of the many, mixed in by `Air` while there are any: six throats behind one mouth of two tones (`Tone`). It swells on their beat, and what they do with their hands bends the note by a fixed interval. `Breath.Hear` says how near they are and on which side, as heard from `Player.Ears`. Where nobody sings every sample is as it was. **Nobody has ever listened to it**, only the samples were measured (`ManyTests`).
- `sg test AirTests` exercises the actual samples. `sg run` uses the dummy audio driver. Inspect `facts.audio_frames` and `audio_skips`. The 0.13 s buffer leaves room for the driver's large mix periods. Forced collections can overwhelm it. Fixed-step captures omit the stream because their clock jumps over most pictures and stops to write the others.
- At shutdown, stop the land worker before `Rubbish.Wait` or it may wait forever for `Rubbish.Quiet`. `Main.Finish` stops the sound and allows the mixer a quarter second to let go before quitting. Querying a disposed playback by id can create another binding as the last one is being freed. The fourth launch in `sg export` caught this.

## How it looks

The brief's rule is that only weight is bright. Everything else keeps to a narrow, dull palette (`Palette.cs`, one record for each depth, handed to every shader as global values by `Apply`; `Palette.At(Depth)`).

| File | Does |
|---|---|
| `core/Look/Swatch.cs` | Two 1024 x 1024 pictures of patterns that repeat without a seam: `silk` for fluid, `matter` for all else. Every shader looks them up at several sizes. Cheaper than noise for each pixel, and they blur correctly far away |
| `core/Flow/Drift.cs` | For every cell, where the fluid now in it was some time ago. The shader draws the pattern of that place, so it is carried, stretched and folded like the fluid, and as sharp as you like. Two pairs of layers begin anew by turns: every 3 s for fast fluid, every 18 s for lakes |
| `silver.gdshaderinc` | The one bright stuff: flakes that lie along the currents, under a clear surface that mirrors. Shared by pools (`fluid`), sheets over the rim (`falls`), drops (`rim_drop`, `droplet`, `bead`) and pours (`stream`), so that all are visibly one thing. In `fluid` all light goes into EMISSION and `light()`, and ALBEDO is black. The others are `unshaded` and add the sun themselves with `silver_lit()`. `sky_shed()` in `look.gdshaderinc` is the light of the sky for small things without a shine. Why: see "Starting and ending" |
| `mirror.gdshaderinc` | Calm fluid marches a ray over the heights in ten steps. Wild fluid takes a rough guess instead: a sharp picture in it looks like agate, and costs more |
| `sky.gdshaderinc` | `sky_at(direction)`: the background and everything that mirrors it agree. `soft_sky` in `silver` is the same without shapes, and without a point overhead, which would show as a star in every fold |
| `FarShapes.cs` | The five far shapes, drawn once into a picture |
| `rock.gdshaderinc` | Beds from the simulation's real layers, leaves within them, cracks in hard ones |
| `core/Flow/Shade.cs` | The land's shadow on itself, for ground, fluid and things alike, in one sweep over the grid. **It needs a sun that stands more over y than over x,** at most 1.5 to 1. The engine's sun shadow is only for things that stand on the land |
| `core/Flow/Surroundings.cs` | A coarse map: the light that fluid casts on what is near it, and how open a place is. Takes the place of SSAO |
| `core/Look/BrokenStone.cs` | The broken sides and the underside. Facets slope into one another over a strip: a sheer step lies between two rows of corners and shows as a black slit |
| `core/Flow/Overflow.cs`, `RimFalls.cs` | What falls past the rim. It is not simulated: the record of when and how it left is enough to know where it is. A piece of rim that is more than 26 m from the eye has a fifth of the corners |
| `core/Flow/Spray.cs`, `SprayView.cs` | Droplets where fluid lands hard, thrown once and worked out from then on |
| `Stream.cs` | Ropes of fluid in the air: one that is poured, one drawn into each hand, one that runs over a full sinker, and one for a script (`LandView._ropes`). They swing after the hand, cast no shadow in the engine, and stir the pool that they fall into |
| `SinkerView.cs`, `core/Look/LoomWeight.cs`, `Tow.cs` | Sinkers: their shape, what is left of their line (`Tow`, drawn like the cord of a figure), and how each darkens what is below it (`under.gdshader`), so that one sees how high it hangs. The clay is dark with damp as far up as it is full, like a body |
| `game/src/Play/Clods.cs` | Pieces of ground that fly when something heavy comes down, with drops of silver among them if it was full |
| `Filings.cs`, `filings.gdshader` | The iron dust of Quarter, 52,000 slivers near the eye and 34,000 all over, in four meshes of which low quality shows two. Where they point and how far they stand up is worked out in the shader, from the 16 heaviest things about and the shape of the ground. Nothing of it is drawn above |
| `outcrop.gdshader` | The lands below as one falls to them, in three colours that come from the palette of their own depth: soft rock, hard rock, and what lies where it is level |
| `Quality.cs` | Three levels. First sharpness goes, then the mirror, then glow and shadows. The land runs the same at all of them |

None of it changes the simulation, and none of it is saved.

## Whoever is played

Everything that decides anything is in `core` and runs without the engine, 120 steps a second whatever the picture rate. `game/src/Play` hears the hands, draws, and rumbles. What is drawn lies between the last two steps.

One step, in `Player._Process`: the hands' `Wish`, then `Somebody.Step`, which bots use too (`Body`, `Bearing` for the posture, hands, aim, and what all that does to the land), then what is only for the eye: `Cord`, `Plumb`, `Traces`, and `Onlooker`, the eye itself. `sg run` prints what that takes.

### The body (`core/Figure`)

| File | Holds |
|---|---|
| `Wish.cs` | What whoever plays wants now. Hands and bots both end up as this and nothing else |
| `Body.cs` | Moves by the wish and the ground: `Stance` (stand, air, slip, glide, slam), and `Tidings`, what has just happened, for all who show it |
| `BodyTuning.cs` | Every number of how moving feels. Those that go by weight have three values: empty, half full, full (`ByWeight`) |
| `Vessel.cs` | Starting capacity 42 m³, pour 13 m³/s and draw 15 before practice. Use the current `Exchange.Most` in play |
| `IGround.cs` | What it has to know of a place. `SeenLand` is the real one, tests make their own (`tests/Place.cs`) |

- **The rule behind the numbers:** light is quick, high and slippery, heavy is slow, low and sure. Light goes over things, heavy goes up them. Neither may be stuck, and neither may be better at everything. After changing a number run `sg walk`, and read its table next to the one in the log of Session 04.
- **It stands on the ground as legs would even it out,** `Stride` to every side, so a step lower than a leg is only a slope. What is steeper than its `Grip` it runs up as long as its `Breath` lasts, and then slides down.
- **Forgiving, and nobody should notice:** a jump still counts 0.11 s after the edge, or while no higher than 0.7 m above the ground, and 0.14 s too early. A press answers in the very step in which it is heard. Only the very heavy bend their knees first (0.055 s).
- **In fluid** weight is depth: whoever is empty stands on it, whoever is full walks on the bed. Fluid that runs takes along whoever floats, and those who wade the more the nearer they are to floating (`Carried`, `Swept`). Whatever one stands on takes one along too, and whoever jumps off keeps its speed.
- **Whoever slams stands like a post,** unless they hold the slip. Then all of it turns into speed.
- **Past the rim** nothing ends. `Player.Fall` lets it fall for 1.3 s into haze and brings it back from high above the last place where it stood well.

### The eye (`Onlooker.cs`)

It never has to be aimed. It is pulled round behind whoever goes sideways, looks lower where the land rises and steeper where it falls away, climbs over whatever would hide the body before it does, and goes round to where there is more room. If it cannot see the body at all, as right under the wall of a gorge, it looks for the nearest side from which it can (`Best`), and goes there within a second. It never enters the ground (0.7 m at least). `sg walk` measures how long the body was hidden and how fast it turned. Up on the stick is away from the eye, and stays so while the stick is held still (`Meant`).

At a stop the lead decays with a time constant of 0.22 s. When a hand has something near to work on, the eye comes up to 4.2 m closer and gives the hands a little side view. A run, a long throw or a crowd opens the view out again. Even the best view can put a sinker and its ropes right between the eye and the chest. In `shade.gdshaderinc` both materials give up just that part of the picture. Shadows stay whole.

### Posture (`Bearing.cs`, `Cord.cs`, `Plumb.cs`)

There are no recorded movements. A posture is a few dozen numbers on springs, and feet that stand stay where they are until it is their turn. The legs are then bent to reach them. `Reaching` and `Stooping` let the arms and the back do something else, such as pour. `Pose` has 21 joints and 16 bones, and `Build` its measures: other builds only need other numbers. `Idol` makes the skin for them once, while loading, and `figure.gdshader` bends it.

The cord stands straight up over whoever carries less than a third of what they could, even in full run, as if somebody above still held it. With more it gives up and hangs, and at last lies on the back. **It must never stream behind:** that made a scarf of it, and the whole figure looked like one from a well-known game.

To see a movement, film it from the side: `--side=90,5.2,6 --fov=32 --frames=112:4:16 --columns=8 --size=480x480`.

### What it leaves behind (`Traces.cs`)

Prints, cracks, dust and droplets are `Swarm`s: many small things of one kind that a shader works out from twelve numbers and the time, so they cost nothing once they have begun. They are only drawn, and fluid takes them away. What really happens to the ground is the business of `Somebody`. Shaking and rumbling are asked for here too, and nowhere else.

The fluid knows of the body through one small picture (`Likeness`, `likeness.gdshaderinc`): 30 round limbs from `Outline`, what it pours, and where it last trod. With it the pool mirrors the body and shows it under the surface. A global value, `standing`, darkens the ground below it, which is all there is at low quality.

### Somebody and the land (`core/Play`)

Whoever is played and every bot are a `Somebody`, with the same hands, reach and mistakes. Foes are not: see "Fighting".

| File | Does |
|---|---|
| `Somebody.cs` | One step of it all, and what that does: `Marks`, `Tread` and `Plough` (bowls, deep steps, furrows), `Shake` (what stands near is thrown up), `Meet` (sinkers are in the way), `Hang` and `Tie` (the cord), `Arms`, `Hands` |
| `Footing.cs` | The ground as this one knows it: the land, and the tops of all sinkers no more than half a metre above their feet. Everybody needs one of their own |
| `Aim.cs` | Where a pour goes and what a draw comes from |
| `Exchange.cs` | What they want of the land. The land runs on its own thread, so wishes are set down (`Want`, `Press`, `Dent`, `Push`, `Splash`), handed over between two steps (`HandOver`), and carried out before each (`Act`). What they carry is counted in the land's own units, so nothing is lost on the way |
| `Fray.cs` and what belongs to it | Everybody else. See "Fighting" |
| `IShows.cs` | What an `Exchange` tells whoever draws: ropes and splashes. `LandView` is one, and bots have none |
| `Playing.cs` | A land with somebody on it and no engine, for bots and tests. Foes are added to its `Fray`. `Everything` changes only by springs, drains and rims |

- **Nobody aims.** How hard is how far, 2.6 to 10.5 m. A key is either down or not, so a pour begins at 0.35 of its strength and swells for 0.8 s. It goes into the sinker that is most in front if there is one, and else 2.5 m beyond a crest that is near, or it would run back round one's feet. Drawing takes the sinker in front, or the deepest fluid within 8 m.
- **Everybody hangs from above.** Whoever lets go of weight in the air is hoisted, the more the less is left of them, and whoever takes some on is dragged down (`Hang`). While something runs out of a sinker into somebody's hands, the two are drawn together, and the lighter one comes (`Tie`).
- **Bots:** `Crosser` finds a way to a place, and `Tinker` goes about and does things: `Go`, `Face`, `Pour`, `Draw`, `Slam`, `Glide`, `Push`, `Leap`. It keeps a diary of where it was and when. One more thing to do on the toy land is one more `Change` in `Tinker.Changes`.

## Fighting

One rule for everybody, whoever is played included. What a blow does goes by how much is behind it, against how much there is in whoever it finds (`FightTuning.Bites`). What it knocks out is real fluid that flies and lies there for anybody. Whoever is light is thrown, whoever is heavy hardly notices. Whoever has nothing left is **cast off** and falls upwards. Whoever is over 0.92 full when something heavy finds them **breaks**, if 0.7 of what they hold is behind it, and all of it runs out. So everything can be ended by emptying and by filling, and pour and draw are both weapons.

### In `core/Play`

| File | Does |
|---|---|
| `FightTuning.cs` | Every number of it, in one place, and the only place. What goes by weight has three values: empty, half full, full |
| `Fray.cs` | Everybody on a land, one step after the other, and what they do to each other. `News` (`Tale`, `What`) says what happened in the last step, for whoever shows it. Number -1 is whoever is played, -2 is nobody or a sinker, and foes count from 0. With no foe on the land it does nothing of its own |
| `Swing.cs` | The bob on its line, when somebody strikes with it: `Sweep` says which way, `Stage` how far. Where the bob is decides whom it finds |
| `Foe.cs` | What all foes have in common: `Mood`, getting up, being struck, hanging helplessly, falling off. `Think` is what one kind does, `Hold` where that is with which it strikes (`Tip`) |
| `Ewer.cs`, `Toller.cs`, `Moult.cs` | The three ordinary kinds of Half. Each says in its first lines what it teaches |
| `Swarf.cs`, `Gemel.cs`, `Ladle.cs`, `Quern.cs` | The four of Quarter, the same way. Each is an answer to who is heaviest. Swarf goes to whatever that is, and sticks to a full vessel. Gemel runs along its own line, and has nothing in either end meanwhile. Ladle gives instead of taking. Quern draws everything to it, and stops if something hard gets between its stones |
| `Toller.Loose` | Draw from this one within 4.1 m as the bell comes up (the last 28% of the high wind-up). Pull at least 0.65 and leave room for 8 m³. It falls open. The rush goes through `Exchange.Lose` and its ordinary waiting orders. A low sweep still needs another answer. See the four `Bell` settings in `FightTuning`. |
| `Bulk.cs` | How a foe moves. Foes neither jump nor slip, so they are no `Body` and no `Somebody`, but they share `Exchange`, `Footing` and all rules |
| `Other.cs` | All that `Aim` and a strike have to know of somebody |
| `Haunts.cs` | Who lies where on the toy land: seven places, 14 foes. Goes when the toy land goes |

- **Order of a step:** whoever is played is told who is there; they step; the foes step; whoever is drained is tied to whoever drains them (`Tie`); nobody stands in anybody (`Apart`); sweeps and slams; what the foes strike with; sinkers that come down.
- **On the land's thread** the `Exchange`s of all take their turns in the same order every time, so what goes from one to another is never lost, and a fight is the same to the last bit every time.
- **What was asked for while everything stands still counts afterwards** (`Somebody.Halts`, `_kept`). A press still answers in the step in which it is heard.
- **A slip leaves 0.6 m³ behind.** A blow that comes within 0.22 s goes into that, and whoever struck stands open for 1.5 s and loses some. While somebody stands open or hangs helplessly, all of any blow goes in, however heavy they are.
- **They want weight, not blood.** Whoever carries under 5% is let be, unless they strike. When whoever is played is cast off, all is forgotten, so whoever comes back empty has a chance.
- Not more than two wind up at once, and 0.3 s apart. Their blows find each other too.
- **Whoever is beyond the edge falls,** foes as well (`Foe.Drops`): they go on wanting, but can do nothing until they are gone, with whatever they carried.
- **What a kind may say about itself** (`Foe`, all with a harmless answer of their own): `Bare` a blow finds nothing that holds it up now, `Opens` how much a blow that finds the right place knocks out at least, `Yields` how much of it is there to be knocked out, `Minds` whether a blow stops it, `Found` what follows, `Fooled` whether a slip cheats it, `Hits` whether what it strikes with touches somebody, `Blow` what is behind that, `Lands` that it has come down, `Slack` how readily one can draw from it, `Draws` how much harder than by its weight it draws, `Firm` that nothing draws it away, `Flying` how long its blow takes, `Break` how it ends.
- **What is seen is what is so.** What strikes is worked out in `core` and drawn there. Do not add a movement for the eye that is not in `Tip` or `Swing.Bob`.

### What they look like

`core/Look/Guise.cs` turns what a foe says about itself into joints, 120 times a second, without the engine. `Mould` is what a kind is made in: pose at rest, bones, shape, and how far from its feet any part of it may ever be (`Around`). That is the box for the engine, and `GuiseTests` holds the shapes to it. `EwerGuise`, `TollerGuise` and `MoultGuise` are the three of Half, `SwarfGuise`, `GemelGuise`, `LadleGuise` and `QuernGuise` the four of Quarter. `FoeView` draws all of them with `figure.gdshader`, from one picture with three numbers for each bone of everybody.

| In `game/src/Play` | Shows |
|---|---|
| `Wakes.cs`, `wake.gdshader` | the way that what strikes has just gone, for a sixth of a second |
| `Drops.cs` | what was knocked out of somebody, while it flies |
| `Clods.cs` | pieces of clay when somebody breaks |
| `Traces.cs` | everything else that follows from `Fray.News`: shaking, rumbling, dust, prints |
| `Player.cs` | `Minds` tells the eye whom to have in the picture, and how much goes on. `_husk` is what a slip leaves behind |

- `Turnings.cs` makes what comes off a wheel or runs along a line: thin ribbons, hoops, stones with an edge. `Solid` would need far too many small cells for those.
- `Gleams` are weight itself, to be seen in a foe or on its way from it: up to so many drops, each with a place, a length and a width, all drawn at once with `bead.gdshader`. `Fullness` is how far up its clay is dark if that is not simply how full it is, `Shades` is false for one that is in many places, and `Anew` says that parts which look the same have just changed places, so that nothing glides across.
- Whoever is played has darker edges than all others (`inked`), or a pale body would be lost among pale ones and before bright fluid.
- **Nothing marks a foe,** and there is no bar. How full one is shows in its clay, as on whoever is played. What is about to happen shows in its posture for 0.5 to 1.1 s, and in the silver that stirs in its cracks.
- The eye stays further away and looks down more, the more goes on (`Onlooker.Throng`). If somebody has turned to one foe, it goes round until both are in the picture (`Holds`).

### A new foe

1. A `Kind`, a `FoeTuning`, a class with `Think` and `Hold`, and its entry in `Fray.Add`.
2. A `Guise` with its `Mould`, and entries in `Guise.Of`, `Mould.Of` and `Ahead`. Its shape is made once while loading, 0.1 s on another thread. Dress it in `figure`.
3. Rows in `GuiseTests`, `FrayTests` (everybody can see its blow coming for half a second) and `Bout.Encounters`, or `Bout.Below` if it lives further down. Then `sg spar`. 8 fights each only brush the limits, 16 give a verdict that stays.
   In `Lairs`, where it belongs (`Own`) and how far from fluid it sleeps (`Shuns`).
4. Look at every way in which it strikes, at the distance of play. See "Taking pictures".

It should teach one idea about weight, have one thing about it that is wrong, and there should be something that does not work on it.

**What they cost:** 14 that only lie there take 0.5 ms on the graphics chip, 0.3 to prepare for it and 0.12 of our own. Their shapes have 24 (`Moult`), 40 (`Ewer`) and 48 (`Toller`) thousand triangles, and are drawn three times, twice of that for shadows. Leaving out the work for those who lie still was tried, and saved 0.05 ms. A coarser second shape for afar would save the most, and has not been tried.

### Bots that fight

`core/Bots/Fighter.cs` sees no more than a person could, and learns of a blow only after a while (`Skill`). `Habit` makes it do one thing over and over. `Bout` sets up and judges one fight. On a level yard a bot walks straight at whoever it means. On a land with walls and holes in it, it is given a `Scout`, and then goes by whatever way there is (`Bout.Tour`).

| Bot | Is for |
|---|---|
| `Scout.cs`, `Guide.cs` | Knowing the way. A `Scout` looks at the land again every few seconds with `Reach`, a `Guide` leads along one way. Any bot that has to get somewhere on a land that was made needs one |
| `Crosser.cs` | Walking from place to place, straight on or by a `Guide`. `sg walk` and `sg lands --deep` |
| `Tinker.cs`, `Handiwork.cs` | Changing a land: the toy land with one list of things to do, a land that was made with what each of its machines is for. `sg tinker` |
| `Fighter.cs` | Fighting, and with a `Scout` going from one place to the next until nobody is left, or leaving the land (`Leaves`). `sg spar`, and `--bot` in the engine |
| `Diver.cs` | `Leave` heads for an open rim on foot. `Decide` steers for the selected land, goes round stones and can draw. They go through `Wish` just as the hands do |
| `Traveller.cs` | Playing all of it, from the first fall on. It has the others do what they can, and only decides when: wake, pour and draw as the first land asks for it, fight, leave, break the guardians, look at people |

## The Sounder

Use `.\sg capture over --land=sounding --bot=heavy --weight=0.88 --frames=178,250,420,760,1180`. Try `--bot=light --weight=0.22` over a minute and `--bot=hasty` for blind timing. A new Kind in the same Fray, with an anchored foot. The two holes and the stream belong to a special Bowl outside the shuffle. Judge still checks travel, relief and water. This encounter takes the place of the machines. The core handoff, aiming cones, transfers, practice receipts, dents, slips, mercy and the last blow are shared with the other fights.

At departure five, the sixth departure, `Destinations` offers the same twice-pierced Bowl in the middle on every descent except out of itself. A visit there waits even if there is no clay to call one back. It cannot also turn up on the left. Keep preparing the ordinary three beneath it. Only on leaving it with the foot gone does `Crossing` open the way down for good. Any new land is now below. Old visits including the Bowl itself keep their own light. The three little models use their destination's shade even before the thread catches. After that the sky changes with the pull of the thread. Resume it by the saved flight distance. Below the threshold lie the lands of Quarter.

The weights in FightTuning mark the changes. Below eight the cup lifts. At 36 the foot gives. Down to two again frees it, or break it full. An overhead hit takes the spill back, and the sweep cuts the land. The actual point does the striking. A shadow below it, a thread that drops, the tightening of the ribs, dust and the climbing rasp give warning. Look through the ribs as through hanging pots. The shape is one skin. The air goes on under two seconds of silence when the foot parts.

Use `sg sounding` for the full test. A careful hand remembers the number of ticks from the first movement until contact or impact for each stroke it has seen. Only between attempts can it copy those intervals. Each attempt begins from a fresh copy of the same land. Compare wins, hits and losses at 72 seconds. Require at least nine of twelve last attempts won, improvement in all three measures, no careless win and at least 80 percent won mostly at each intended weight across the three histories. The latter hands know the intervals already. Count the body's actual weight only while engaged. Check the cause, half-second warning, contact and conservation. Report departures separately. The ordinary five sparring encounters keep their old membership for comparisons.

## Hands, hints and the pause

| File | Does |
|---|---|
| `core/Hands/Act.cs`, `Bindings.cs` | What can be asked for, and which key, button or stick asks for it. Keys go by where they are, not by what is printed on them. None can end up without: whoever takes a button hands the old one over |
| `core/Hands/Holding.cs`, `game/src/Play/Controls.cs` | What is held now. It does not use the engine's input map. A tap that is over before the next picture still counts, and what was used last is known |
| `core/Hands/Hinting.cs`, `Hints.cs` | Which act to hint at, and when: only what the player has not done of their own accord for a while though they could have. What was done once is never hinted at again (`Preferences.Known`) |
| `core/Hands/Choosing.cs`, `Pausing.cs` | The pause: a row of figures that each do one act over its button, where buttons are changed, and a row of six words. Arrows, enter and escape, and their like on a controller, always work there |
| `core/Play/Showing.cs`, `Sketch.cs` | The little figures. They are the real body, played on a small level place while loading, 30 pictures a second. `Alone` is for acts that need nobody else, `Meet` has a second one in the picture. `Presses` says when the button goes down in it |
| `core/Look/Letters.cs`, `Signs.cs` | Our own letters, and the keys and buttons of each make of controller. There is no font in the game |
| `Pen.cs`, `Ink.cs`, `Sheet.cs` | Strokes, first with a dark edge and then with chalk, so that they can be read on anything. `Ink` hands all of them to the engine at once. **Never draw with the engine's own calls for lines there:** each takes 13 microseconds, and a page of them took 40 to 60 ms |
| `core/Hands/Preferences.cs` | Shake, rumble, quality, bindings, what is known. One small `settings.json` in the player's folder. Nothing is read or written in staged runs |

**To add an act that works:** give it a scene in `Showing` (and `Presses`) and `Sketch`, a column in `Choosing.Deeds`, a place in `Hinting.Told` with a `Could` and a `Patience` if it needs a hint, a line in `Hints.Watch` that learns it, and an entry in `$EveryAct` and `$must` in `sg.ps1`. `Gear` has a pair of moving drawings in `Hints.Take` and `Sketch.Fitting` because it takes two buttons and can do either of two things. `Depths` opens the inner slope and has a moving drawing in `Sketch`. Check the pause for width before adding another column.

During the first quiet stretch only movement, jump, pour and draw are suggested. The moving player gets a second chance by the trickle. No drawing competes with the first rise. The two existing hands together have a separate export trial, `forms`. No new binding.

**Hints when somebody is near** (`Doings.Near`): with a foe within 9 m only what helps against it is shown, and any other hint goes at once. `Focus` comes last, after 7 s near somebody, and only to those who have struck and slipped.

`Aim.Invites` looks through the same cones as a first press without taking aim. For an unlearned hand with a useful target, `Hinting` lets a drawing of that exchange come first after 1.45 s facing a sinker or 0.48 s facing somebody. `Sketch` shows the receiving end as well. The binding, pause and learned acts are shared with ordinary hints. `Stream` carries a swelling towards the receiving end. `SinkerView` remembers the last few levels to light the moving edge, and forgets them on a change of land. `Traces` gives one stir and a short rumble when a draw finds a source but the vessel is full.

**How soon a press shows** (`sg react`): 14 to 16 ms after the key message until a finished picture shows it at 60 pictures a second, 25 at worst in 20 presses, and 6 more for the graphics chip. At 30 pictures a second 31 to 33, 48, and 10 more. About 8 (16) of that is waiting for the next picture to begin. It was 2 to 3 less in Session 05. 14 foes who only lie there are 1 to 1.7 of that, because at 60 pictures a second the processor runs at a low clock. The numbers of two runs differ by up to 1.5 ms. The way to the screen comes on top and cannot be measured on a private desktop: with display sync at 60 Hz it is at most two pictures that wait and one that is being shown.

## Starting and ending

`sg run` and `sg export` print what each part of loading took (`Loading.Done("...")` ends one). In seconds, at the end of Session 07:

| | The engine | The sky | The little scenes | Waiting for the land | Its look | What stands on it | Whoever is played | The first picture | All |
|---|---|---|---|---|---|---|---|---|---|
| Usual | 1.8 to 2.7 | 0.8 to 1.1 | 0.2 | 0 | 0.3 | 0.1 | 0.5 to 1.0 | 0.5 | 4.1 to 5.5 |
| With `--unseen` | 2.4 | 0.9 | 0.2 | 0 | 0.4 | 0.1 | 0.7 | 3.9 | 8.4 |
| First start of the exported program | 2.6 to 3.1 | 0.6 | 0.1 | 0 | 0.3 | 0.1 | 0.3 to 0.4 | 4.2 | 8.2 to 8.7 |
| The second | 1.8 | 0.6 | 0.1 | 0 | 0.3 | 0.1 | 0.3 to 0.5 | 3.4 | 6.6 to 6.8 |
| A later one | 1.7 | 0.6 | 0.1 | 0 | 0.2 | 0.1 | 0.5 | 0.4 | 3.6 |

The first picture shows haze and nothing else. The land comes out of it half a second later, and one stands on it after three (see "From one land to the next").

- **The first land is made beside all of that,** in 1.0 to 1.4 s, and is always there before the first picture. With a named land (`--land=toys`) loading waits for it as before.
- **Loops are compiled well at once** (`TieredCompilationQuickJitForLoops` is off in `secret-game.csproj`, and `DOTNET_TC_QuickJitForLoops` in `env.ps1`, for the engine heeds the first only in an exported program). Otherwise the runtime compiles everything in a hurry first, and well only when it has run for a while. Making the first land is nothing but loops that run for the first time. While loading still waited for it, that took 0.9 s, and 0.35 with this. The simulation is as fast as before. Doing without the hurried compiling altogether saved no more.
- **Whatever is called often is compiled well at once, too** (`System.Runtime.TieredCompilation.CallCountingDelayMs` = 0, in `secret-game.csproj`). The runtime only begins with that when nothing new has been run for 0.1 s, and while loading that moment never comes. It saves 0.4 s until the first picture of the exported program.
- **At a first start the graphics driver prepares every material, and that is the first picture.** One that the engine lights takes it 1.5 s if it is the only new one, and an `unshaded` one 0.2 to 0.4 s. They are prepared side by side, so they do not simply add up: seven that went over from one kind to the other saved 3 s. Only `land`, `land_side`, `fluid`, `figure` and `clay` are still lit by the engine. They are large, and have to receive the shadows of things.
- **The engine's own help with that does not help here.** Its "shader baker" was tried in Session 06. It only works if the export runs without `--headless`, and only finds a shader of ours if a material file in the project uses it. With all of that a first start took 7.7 and 8.0 s instead of 8.1 and 8.2, for 12 MB more. The first picture did not come a tenth of a second sooner: that time is the driver's, and the baker saves the engine's.
- **What needs nothing of the engine begins at once, side by side,** in `Ahead.cs`: patterns, shapes, practice. Whoever needs one asks for its `Result`. Put new slow things there.
- Code that runs tens of millions of times while loading, and never again, gains from `[MethodImpl(MethodImplOptions.AggressiveOptimization)]`: it is compiled well the first time (`Noise.cs`, a third faster). It has not been tried for code that runs in play.
- **The engine never ends if it is told to stop while more materials wait than it prepares at a time.** That happens in the first seconds of a first start, and the window stays there for ever. So `Main._ExitTree` puts a task of its own at the end of the engine's queue and waits for it. If that takes longer than 50 ms, the window is minimised meanwhile. Do not take it out. To test it: `.\sg run --built --unseen --seconds=1`.

## Handing things to the engine

The engine's C# layer passes on where a thing is, and then forgets the thing. It keeps hold only of the object whose method is called. If the runtime clears rubbish away at that moment, on another thread, the engine reads what is no longer there. Of 90 starts of the exported program one crashed that way (`0xC0000005` in `ArrayMesh.AddSurfaceFromArrays`), and one ended with "Handle is not initialized". `sg run` and `sg capture` have never shown it: a development build keeps every local to the end of its method.

- **Nothing is cleared while a scene is built or taken apart.** `Rubbish.Wait()` before, `Rubbish.Clear()` after. `Main` does so for the one scene there is, and for the end of the program. Another land builds nothing (see "From one land to the next"). Whoever does build or free nodes, meshes or materials later on, such as for another depth, has to do the same: taking a node apart while the runtime lets go of its mesh is a fault of its own, and the message is "Disconnecting nonexistent signal ''".
- `Wait` sets aside 240 MB for large things and 112 MB for small ones. Building the scene asked for 172 to 178 MB in all in Session 07, and for 130 to 160 of that in large things. Since Session 16 it is 189 to 207 in all. If it is not enough, rubbish is cleared after all. `sg run` says so then, and `sg export` and `sg starts` fail. Raise the numbers in `Rubbish.cs`. `building_asked_for_mb` in `report.json` says how much it was.
- **What another thread asks for meanwhile counts as well.** The first land is made while the scene is built. One try takes 28 MB and is reckoned with. More tries, and all that is worked out for the eye after them, wait until the scene stands (`Rubbish.Quiet`).
- **Shapes and pictures go through `Handing`** (`Take`, `Picture`), which holds on to them. That is what counts for anything made in play, and if there is too little memory for `Wait`.
- For any other call with a list, a dictionary, an image or an input event that nobody else refers to: `GC.KeepAlive(it)` on the next line.
- **Whatever is made in play has to be tried with `--collect`,** on the exported program. I put such a fault into every frame on purpose: with the option three of three runs failed within a few pictures, and without it three of three passed. `sg export` does it with every act that `$EveryAct` in `sg.ps1` names, so add new acts there. Without a number there is no pause between, and a picture takes half a second. `--collect=10` leaves 10 ms, except while a land is made ready for the eye or entered (`Crossing.Hands`): that is how `sg export` gets from one land to the next with it.
- To find where a crash happened: the runtime writes the call stack to the log (`build\smoke.log`) and to the Windows application log. With `DOTNET_DbgEnableMiniDump=1`, `DOTNET_DbgMiniDumpType=2` and `DOTNET_DbgMiniDumpName` it leaves a dump. If the address is in the runtime's `ProcessCLRException`, the fault happened in the engine.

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
- A runtime setting that is tried as a `DOTNET_...` variable does nothing in an exported run: `--exported` takes all of these out of the environment (`stage --bare`), so that nothing of the tools can help the program along. Put it in `secret-game.csproj` as a `RuntimeHostConfigurationOption` and look for it in the exported `.runtimeconfig.json`.
- In shaders, `E`, `PI` and `TAU` are already names, and every `uniform` and `varying` needs a line of its own.
- `pow()` of a slightly negative number is NaN. One such pixel shows as a black speck in a huge white bloom. Clamp first.
- SSAO makes the engine draw everything a second time. So does anything else that needs normals before the picture.
- Patterns placed by the direction of a face jump from one triangle to the next. Look them up along x and along z, and mix (`turned_to_x`).
- What moves an edge must not even do that. On a face at 45 degrees to the grid the direction flickers from cell to cell, so a mix goes back and forth between two patterns, and the edges of the beds were saws there. Add the two up instead (`ragged` in `rock_at`).
- A cell on a steep face may hold loose matter that is on its way down. Drawn like any other, it is a smear over the whole height of the face. `land.gdshader` leaves it out where it is steep.
- Slopes worked out from the screen (`dFdx`, `dFdy`) give each triangle a shade of its own, which shows as fine stripes on dense meshes. Give the mesh proper normals.
- A shape that closes on itself needs its last corner to be its first to the last bit, or the sky shines through the seam.
- Loose matter stands at a slope of 0.65. A dam that is steeper sinks by itself within a minute, and a gentler one never bursts, however full the lake: it is only worn down slowly, to 10 or 20 m³/s. A dam that is to burst has to stand too steep from the start, or be held by something that lets go.
- The engine runs in its own folder, so paths given to it must be absolute. `sg` does this for `--load`.
- An exception in `_Ready` does not end the engine. It carries on with an empty scene.
- `string.Normalize` does nothing here, because the program carries no language data. `Letters` has its own table of accents.
- `Enum.HasFlag` makes an object each time until the compiler has warmed to it. Compare bits.
- A property called `Name` on anything that is a node hides the engine's.
- What is drawn at least so many pixels wide throws a giant shadow, because the picture for the shadow has another scale. `cord.gdshader` knows that picture by its projection, which has no depth to it (`PROJECTION_MATRIX[3][3] > 0.5`).
- Bindings of the engine often exist twice, for arrays and for spans, and the one for spans has no default values. If a span is refused, write out all arguments. Their order is in `GodotSharp.xml` under `.local/nuget`.
- Code that runs for the first time in play takes 10 to 30 ms. `Sheet` has everybody draw once unseen while loading, and `Sketch` plays all its scenes then.
- **Most of that is only so in a development build,** which compiles each piece of code when it is first used. The exported program is compiled ahead. In a fight against six, `sg run` showed one frame of 18 to 21 ms every time, when several things happened for the first time at once, and a first picture of 44 to 60 ms. The exported program did the same without a frame over 13.8 ms. So before repairing such a hitch, look whether it is there with `sg run --exported`.
- **Before believing that something has become slower, look whether the machine is busy.** The player may use it for other things. In Session 07 something with a dozen processes took all cores for a while, and everything was two to three times slower, `sg bench` as well (256 x 256 with wear takes 0.4 ms if the machine is free). What measures time says CAREFUL then. Never stop what is not yours: do something else first and measure later.
- **A check has to go in by the same door as whoever plays.** `sg lands --deep` put somebody down from 12 m, half full, and 36 of 500 slid a few metres, which looked like a trifle. In play one falls 62 m with any weight, and there it was half of all lands, and once 57 m. If something starts, falls or loads in a way of its own in a check, ask what that hides.
- What a bot thinks is no part of the game, and may take 400 ms when it looks for a way. `sg run` leaves it out of the length of a frame and tells it by itself (`FrameLog.Apart`).
- Slow pictures hide where nobody looks. The pause took 38 ms a picture for a whole session, and only a random run that happened to stay in it showed that. Time every state, not only play.
- What carries ground away is limited by how much fluid there is, and falls off steeply for thin streams. So a gap in a wall grows by itself only if it is about 1 m deep below the level and 3 m wide from the start, and one that a slam leaves has a rim of its own that shuts it again. A wall that somebody is to open at a moment of their choosing needs a gate (`ToyLand.Gate`), not wear.
- A test that adds up only the ground after something was beaten into it will miss what went into the fluid as silt. Add both.
- **Look at a picture after a restart as well as before it.** `sg match` compares what is known, not what is seen. A wrong sky after every restart went unseen for eight sessions, because every picture ever looked at came from a fresh start.
- What is about as wide as a pixel shows its bright side in one and its dark side in the next, and a line becomes a row of beads. Widening it does not help. `silt.gdshader` gives it the side that one sees on the whole, as soon as its direction changes too fast from pixel to pixel (`thin`).
- A build that fails leaves the old program, and everything with `--built` then runs that one without a word. Wait for "Build ready".
- A cost that stays when the picture is made small (`--size=640x360`) is one of corners, and one that goes is one of pixels. What falls from the rims took 2.8 ms of the graphics time in the wettest scene at either size.
- `GD.Print` is lost if the engine is killed. To find out where something hangs, write with `Console.Error`.
- The engine with `_console` in its name only starts the real one. Its child has the window, so keys sent to its own process never arrive.
- A pattern looked up along x and along z shows on one side of a round thing as the mirror of the next, and a mirrored pattern looks like a face. `clay_at` rolls it round instead, a whole number of times, and takes the slope from before the roll (`textureGrad`), or a seam shows.
- A change to a shader that "cannot be seen" is quickly proven: the same captures before and after, and the greatest difference of any pixel as a number.
- A `varying` that is the same at all corners is not exactly the same in between. Compare with `round()` or a threshold.
- A MultiMesh whose matrices hold plain numbers and not a place needs `skip_vertex_transform`, and then the shader has to end with `VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;`.
- A bot that is washed over an edge goes on thinking, far below and on no land at all. Ask whether it still stands on something before counting what it did.
- What compares bots is fixed before the first comparison, and judged on numbers that none of them has seen. In Session 16 the three sets used for tuning came out 1 short of what was asked, and the first twelve that nobody had seen 9 short.
- A spring of a guise goes at 120 Hz and is worked out half ahead. Above 13 or 14 Hz with a damping of 0.8 it flies apart. For something faster hand it the speed of what it follows along with the place.
- In `Turnings`, going on along a surface, round it and out of it have to lie to each other as y, x and z do, or all of it is inside out and shows its dark side.
- In shaders a `uvec4` takes no plain number: write `uvec4(7u)`, on both sides of an operation.
- A comparison with the newest number of a format (`Fray.Layout`) is right today and wrong at the next one. Give each addition a constant of its own.
- **Something heavy that sleeps near fluid gets up by itself, minutes later,** because its own weight draws the fluid to it. The ground beside it is dry when the land is made, and stays dry without it. Only `--deep` shows that.
- A bot starts to think afresh whenever a book is opened. To compare a run that was closed and opened again with one that was not, take a stretch in which nobody steers.
