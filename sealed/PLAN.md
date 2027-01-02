# Plan

Thirty sessions, each an unattended run of an hour or more. Read `BRIEF.md` first. This plan is a route, not a promise: rewrite later sessions when the evidence calls for it, and log why. Keep the critique sessions (10, 19, 28) and the last two, whatever else moves.

## Rules for every session

- **Leave it playable.** From Session 04 on, the game must launch and play at the end of every session.
- **Weight first.** Prefer deepening pour and draw to adding a system.
- **Test in proportion.** While working, run only the affected tests. Run the full suite once at the end.
- **Look at it.** Any visual change needs captured frames that you have actually viewed.
- **Let a bot prove it.** Whatever a session adds for the player to do becomes something that a bot does with the same hands (`Tinker.Changes`), on several lands, and that is still so after loading.
- **Spend a fifth of the session on polish** of what already exists.
- **Keep the budgets** for frame time, memory, words and load time in `BRIEF.md`.
- **Nothing new to the graphics driver in play.** Whatever a session adds is made while loading and drawn in the first picture (`LandView.Rehearse`). `sg run` names what came too late.
- **The very first start ever is at its limit:** 9.3 to 10.4 s of 10 since Session 16. Whoever adds a material that the engine lights takes one away, or makes room some other way. `sg export` prints it as "first ever launch".
- **Hold on to what the engine is given,** and build and take apart only between `Rubbish.Wait` and `Rubbish.Clear`. A new act goes into `$EveryAct` in `sg.ps1`, so that `sg export` plays it under the conditions in which a mistake of this kind shows. `TECH.md`, "Handing things to the engine".
- **Watch the sameness.** Before finishing, ask what a player would compare it to. If the answer comes quickly, change something.
- **Keep files current.** `TECH.md` (from Session 01) says how to build and run everything.

## If time runs short

Cut in this order: extra gear and events (27), land forms, one of the two middle depths (merge 20 into 21), depths beneath the ground (26). Never cut the fluid, the dive, the Silts, the Landing or the tower.

## Part one: the substance

### Session 01: Ground truth

- Record CPU, RAM, graphics chip, driver, display, free disk and power behaviour. Find any existing Godot and Blender.
- Install or fetch Godot 4.8 .NET, the matching .NET SDK and export templates. Keep the player's own Godot untouched.
- Create `core`, `game`, `tests` and `tools`, with one command each for build, test, run, capture and export. Name everything visible `secret-game`.
- Prove unattended work: render to an image and read it back with the lid closed or display off, on this machine. Find a fallback if the display goes away.
- Spike a 192 x 192 fluid grid in C# and measure it. Confirm or replace the engine choice.

**Done when**

- [ ] All five commands work from a clean clone, following `sealed/TECH.md`.
- [ ] A captured image shows a lit scene, and an exported Windows build starts and exits cleanly.
- [ ] The fluid spike's timing and the frame budget for this graphics chip are recorded.

### Session 02: Weight

*Session 01 went further than planned and left a working core in `core/Flow`: flow, overflow counted at the rim, wear, silt, sliding ground, exact conservation, determinism, and stability to 45 m of depth, with 25 tests. Read "The fluid" in `TECH.md` first. Do not rebuild it. Spend the session on behaviour.*

- Finish it as a thing to play with: draw as well as pour, both exact to the unit, both with a reach and a rate. Springs, drains, and overflow reported per stretch of rim, because the cascade in Session 16 needs to know where it fell.
- Give the ground depth: layers of different hardness under the surface, so that a cut reveals ledges, undercuts itself and makes falls. At present hardness is one number per column.
- Make channels that last. Wear and silt are first guesses: tune them until a hill grows a few strong rivers with banks and a delta, not many equal trickles, and until still pools clear.
- Choose the grid. 192 costs 0.15 ms and 384 costs 1.1 ms, so choose by looking at captures from play distance, not by speed.
- Save and load the whole state exactly, small on disk, with a version number.

**Done when**

- [ ] Property tests prove volume is conserved (including overflow), nothing goes negative or explodes, and equal seeds give equal results.
- [ ] It meets the time budget in `BRIEF.md`.
- [ ] A time-lapse capture shows a poured hill growing believable channels and a delta.

### Session 03: Making it beautiful to watch

- Write the weight material: silver, slow currents, glow, foam at rims, droplets, falling sheets over edges.
- Write the land material: strata, wetness, cut faces, dust.
- Build sky, light and the first palette. Put the five far shapes in the sky from today.
- Tune flow speed and viscosity until watching is a pleasure.
- *From Sessions 01 and 02.* The scene takes 4 ms of graphics time, so there are about 6 to spend, and `TECH.md` lists what each feature costs. Shores are smooth lines now, rock shows its layers wherever it is cut, and the land has broken sides. What is weak, worst first:
  1. From play distance the fluid still reads as pale blue water, because it only mirrors an even sky.
  2. A steady stream looks frozen. Surges a fifth of its depth high run down it and cannot be seen. The material must show speed, direction and thickness. `FlowGrid` knows the velocity in every cell, but `LandPicture` passes on only its size.
  3. Small bright beads hang along slanting banks, and dotted bright lines at the lips of falls: normals flip where thin fluid passes from cell to cell. A silver material will make them louder. Where fluid is thin, try a normal taken from a smoother surface.
  4. A height grid cannot overhang, so falls are steep sheets. The lip, the sheet and the spray have to be drawn on top. Nothing falls past the rim yet either: `Grid.RimUnits` and `Grid.StretchAt` say how much and where.
  5. Land and fluid meet without a contact line.
- Keep the heavy, round fronts with a bright crest. They are what already looks right.

**Done when**

- [ ] Captures of pour, pool, breach and overflow are clear and handsome from the play camera.
- [ ] The scene holds 60 frames a second at 1080p, or the quality setting reaches it.
- [ ] An honest written answer: is this worth watching for five minutes? If not, keep going.

### Session 04: A body

- Build the character controller: run, jump, hang, slip, slam, land, with everything varying continuously by weight.
- Build the camera that never needs aiming, and keeps terrain shape readable.
- Procedural animation: lean, stretch, trailing cloth, prints, landing.
- Controller and keyboard input, rebinding and device-aware prompts.
- *From Session 02:* hard layers make ledges with drops of 1 to 4 m on every slope that was ever flooded, so choose the jump and the step with those in view.
- *From Session 03:* feet must ask `LandView.Seen` for the height and slope of the ground, never the land itself, which another thread may be working on. The fluid is drawn up to 50 ms late. The body must not be. At low quality things cast no shadow, so the body needs a simple dark patch under it there, or it will float. The figure in the captures is a placeholder: a plain dark capsule 1.8 m tall. It reads well against silver and badly against rock in shadow, so give the body a bright edge or something that catches the light. The captures were taken from 17 to 20 m away, 22 to 28 degrees up, seeing 42 degrees, which shows the shape of the land well. Fluid looks best with the sun to one side, and loses its shape when a calm pool is seen towards it. In `TECH.md`, "The thread of the land" and "How it looks" are new.

**Done when**

- [ ] A bot crosses rough terrain light, medium and heavy without getting stuck.
- [ ] Measured input response is within 80 ms.
- [ ] Every action can be done on keyboard alone and on controller alone.

### Session 05: Pour, draw and play

- Join body and fluid: aim assistance without a mouse, analogue pour and draw, carrying, wading, floating, being swept.
- Show weight on the body so clearly that no bar is needed.
- Slams crater, heavy steps mark, floods push.
- Make a small toy land with ten interesting things to do and no goals.
- *From Session 03:* pour, draw and press inside `LandView.BeforeStep`, and show a pour with `LandView.Pour`. The rope of a pour swings after whoever pours, and stirs what it falls into. (Since Session 04 the pool mirrors what the player pours, but not the pour of a `--do` script.)
- *From Session 02:* `Land.Pour`, `Draw` and `Press` are ready and exact. `Press` is made for slams, heavy steps and wind. A surprise worth keeping: whoever draws hard at a lake bed digs a hole, heaps a cone of silt around it, and the fluid then climbs that cone to reach them. Silt stays behind when fluid is drawn.
- *From Session 04:* pour and draw already work in a plain form, by key and by trigger, and are exact (`Exchange`, `Player.Arms`). A body holds 42 m³, which it pours in 3 s and draws in 3. Weight changes everything about how it moves, and shows in its colour, its cord, its stoop and its pace. Read "Whoever is played" in `TECH.md`. What is missing, most needed first:
  1. **Drawing has no picture.** The body stoops and its hands go down, and that is all. A rope that rises from the fluid into the hands is the obvious one. Only one rope can be shown at a time now, so `Stream` has to become able to show several.
  2. **The ground does not feel anybody.** Slams and stamps push the fluid away but leave no crater, and prints are only drawn. `Tidings.Slammed` with `Impact` is where a crater begins.
  3. **Fluid does not push anybody.** `IGround` only says how deep it is. `SeenLand` also knows how fast it runs, but not which way (`LandPicture` hands over only the size, `FlowGrid` knows both). Hand the way over as well and give it to `Body`. Light ones should feel it first.
  4. **There is no aim.** A pour falls an arm's length and a bit ahead. Pouring uphill therefore runs back round one's feet, which is funny once. Let it reach further with the speed one has, and lean towards what is worth hitting.
  5. The dust and droplets of the body are quiet. Whoever is full should leave the place looking different.
- Worth building on: whoever pours while standing in it rises, and whoever draws sinks. Whoever is too heavy for a gorge gets out of it by pouring. Gliding pulls the more the heavier one is, so filling up on a hill and emptying at its foot is a way to travel.

**Done when**

- [ ] Three captured body states can be told apart instantly at play distance.
- [ ] A bot changes a land in five distinct ways, and all of them survive save and load.
- [ ] The log lists surprises that came out of the systems unplanned. If there are none, add interactions.

## Part two: the danger

### Session 06: Fighting

- Strikes, heavy strikes, combos, slip timing, focus, hit freeze, stagger, launch and pin.
- Being hit spills weight as real fluid that can be drawn back.
- Three Unmoored families, each teaching one idea: one that drinks, one that is too heavy, one that is almost not there.
- Put all tuning in one data file.
- *From Session 04:* `Strike`, `Focus` and `Gear` have their keys and buttons already and do nothing yet. `TECH.md`, "To add an act that works", lists the five places that have to know of a new one. `Body` is not only for the player: anybody can be one, with a tuning of their own, and wishes from a bot. But bodies do not know of each other yet, the fluid mirrors only one of them (`Likeness`), and `Traces` belongs to the player alone. A press answers within 12 ms: keep that when hit freeze comes, and let presses made during it count afterwards, as early jumps do.
- *From Session 05:* `Somebody` (`core/Play`) is ready for enemies: a body, hands, reach, and what they do to the land. `ToyLand` is a yard full of toys until something wants what is in it, and a good place for the first fights. What is missing:
  1. Bodies still do not know of each other. `Somebody.Meet` is how sinkers are in the way, and can be the pattern.
  2. **A sinker that comes down on somebody only shoves them aside.** It ought to be the best weapon in the land. Its shadow on the ground is the tell, and is there already.
  3. A pour pushes sinkers a little, and people not at all. Drench and drain are an exchange between two bodies, and `Tie` already draws two things together while something runs from one to the other.
  4. The cord hoists whoever loses weight in the air. So being hit in the air will lift them. Decide whether that is wanted.
  5. A first start has one second left. Dress enemies in `figure` or `clay`, not in a new material that the engine lights.

**Done when**

- [ ] Every attack has a tell that can be read in captured frames.
- [ ] Skilled, average and careless bots get clearly different results.
- [ ] No single repeated tactic wins every encounter.

### Session 07: Many lands

- Generate shards from a seed: at least eight forms with different rock, springs, rims, ledges and hazards.
- Check each one can be crossed, gives fluid somewhere to go, and has something worth noticing.
- Encounter and landmark placement with quiet stretches built in.
- *From Session 02:* give every land cells of 100/256 m, since the physics was tuned at that size, and make the outer few metres of rock several times tougher, as `TestLand` does, or every river saws through the rim and drains its lake. One spring of 5 to 7 m³/s makes one strong river in about ten minutes, and it needs a hollow at its foot to build a delta. A land takes 20 to 55 ms to make, so make it on another thread.
- *From Session 03:* the straight, square outline of the land is the least believable thing in the picture, so give lands ragged rims. That touches the grid's edge (`FlowGrid` counts what leaves by cells of a rectangle), `BrokenStone` (which takes a rectangle) and `Overflow`. The cheapest way may be columns that are simply not there, with fluid leaving at their edge. The sun must stand more over y than over x (`Shade`). A dam that bursts is a fine thing to come across: `TestLand.Dam` shows how, and what does not work.
- *From Session 04:* `sg walk` and `Crosser` already judge whether a land can be crossed. They take any saved land (`--load`), at five weights, 900 journeys in 2 s, and also say how often the eye loses sight of the body, which is the best measure so far of a land that is too narrow. Gorges with walls over 3 m are where heavy bodies are slow, and where the eye had to be taught to go round (Session 06, before that it was blind for up to 1.7 s). Bots count as arrived if they had to let go of weight on the way, and that number is printed too: keep it rare.
- *From Session 05:* `ToyLand` is a dozen small machines made of ground, fluid and sinkers. Make them pieces that the generator can place, each with a check that a bot can work it. So far one scene is built once and never taken apart. As soon as one land gives way to another, that belongs between `Rubbish.Wait` and `Rubbish.Clear`, or it crashes once in a long while.
  - What worked: the gate, the plug and its rafts, the pair on one line, the one on the needle, the stair of hanging ones, the gorge that can be stopped up. What did not: a wall that wear is to open, and the edges of basins, which close themselves again with silt.
  - Put the first sinker in the way where one lands, so that it is found by running into it. Nothing else says what they are good for.
  - Nothing may hang higher than 5 m above the ground, for the eye shows nothing up there.
  - A gorge with a river in it and walls of 5 m holds a full body for half a minute if it falls short. Give the far side a way up.
  - The land's step takes 1.1 to 1.2 ms on the toy land, against a usual budget of 1.
- *From Session 06:* foes lie in the ground asleep until weight comes within 11 m of them or fluid runs over them. `Haunts` puts 14 of them in seven places on the toy land. What made those places work, and could be the generator's rules (`HauntTests` checks the first four):
  1. Dry ground, no more than 1.7 m uneven within 1.6 m of anybody.
  2. 16.5 m from anybody in one place to anybody in the next, so that nobody wakes two places at once.
  3. Nobody within 12.5 m of where one comes down.
  4. The nearest is alone, and an `Ewer`: it is beaten in 4 s, and shows what being struck and being drunk from means.
  5. One idea for each place: whoever is almost not there where nothing lies about to give them, whoever drinks beside a pond, whoever is too heavy where weight is. All three together only at the far end.
  - Let the first ones come late. The brief wants a quiet land where something gets up at last, and now the first lies 14 m from where one lands.
  - `sg spar --toys` lets bots visit every place, and says which ones they do not win. The same for every generated land would tell too hard from too easy. But `Fighter` knows no way round anything: join it to `Crosser` first.
  - `FoeView` and `Wakes` are made for the foes that are there when they are made. Another land needs new ones, between `Rubbish.Wait` and `Rubbish.Clear`.
  - A `Moult` over a gorge hangs near the eye. It comes down to whoever is below it, and the eye goes round until it sees both. `sg walk` still says best which land is too narrow for the eye: more than 0.1% hidden, or more than 0.2 s at a time, is news.

**Done when**

- [ ] 500 seeds pass automatic checks for access, flow and variety.
- [ ] A contact sheet of 24 lands shows differences visible at thumbnail size.
- [ ] Generation never causes a visible hitch.

### Session 08: The dive

- Free fall with steering, weight-controlled speed, debris, air currents and distant lands.
- Seamless leaving and landing, with loading hidden inside.
- Choice of destination made by where you fall. A little danger, plenty of calm.
- Sound of air, and the endless falling tone in its first form.
- *From Session 04:* past the rim a body falls for 1.3 s into haze and comes back from above (`Player.Fall`, `Veil`, `Onlooker.LookAfter`). That is where the dive begins, and the haze can hide the loading. In play one already begins 45 m up, falling. The heaviest fall at 60 m/s and the lightest at 12, or 2.3 while they hang.
- *From Session 05:* whoever lets go of weight in the air is hoisted by the cord (`Somebody.Hang`), in a long fall too. What that does to a dive has not been looked at. It could be its brake.
- *From Session 07:* going from land to land works already, without a dive: over the edge, 1.3 s of falling, haze, 62 m above the next one (`TECH.md`, "From one land to the next"). **The dive belongs between `Player.Away` and `Player.Arrive`.** Neither the old land nor the new one is needed in there, and `Crossing` has the next one ready about a second after one has arrived on the last.
  - **To choose by where one falls,** several lands have to be known before any is made. Form, number and shade cost nothing (`Voyage`, `Palette.Tint`), and `BrokenStone` with a coarse top would do for something seen from afar. Only the one that is chosen needs to be made, which takes a second at the lowest priority. A dive of 20 s leaves plenty of time for that.
  - `BrokenStone` was made to be seen from above and from the side. The dive will show undersides for the first time: from far below there is a lighter patch where many columns meet.
  - `Voyage` is a plain order now. With a choice it becomes several at a time, and none of them should be like the one that was left.
  - Whoever is cast off still comes back to the same land. Session 09 settles that.
  - `Player.Arrive` begins at the fastest speed of falling, which is 60 m/s for the heaviest. So a dive can hand over at that speed without a jolt.
  - The program begins in haze as well, before there is any land (`Staged.Nowhere`). What is drawn in the dive has to be drawn there once, or the first dive has a hitch on a machine that has never seen it.
  - **Leaving costs nothing and says nothing now.** One can step off the nearest edge as soon as one has landed. The dive should make it a decision: what one carries, how one falls, where one looks.

**Done when**

- [ ] Ten dives in a row have no loading screen and no frame longer than 50 ms.
- [ ] Both a 20-second and a four-minute dive hold up in captures.
- [ ] Falling light and falling heavy are clearly different.

### Session 09: Dying and remembering

- The body that stays, the weight that carves, waking above, going back.
- Save system: continuous, atomic, versioned, with backups and migration.
- Resume at the exact moment.
- *From Session 08:* the air can take minutes. Save the voyage seed, actual land number and form, departure count and chosen side along with the crossing phase. `Voyage.Below` offers three at once. A departure count alone no longer says where somebody came down. Rebuild unvisited lands and their distant likenesses from those numbers.
  - Before putting the old land aside, take the copy that is to remain. `Crossing` replaces it **while still falling**. Until `Player.Arrive`, the authoritative purse is `Dive`, including the paid-out thread, rain still available and whatever a blow scattered. On arrival what is on the thread enters `Flights` exactly once. Test killing the process on either side of that handover.
  - Keep step count and fractional step, position and velocity, steering, speed, hanging, pour and draw, rock index and last blow, catch point and swing. Restore the actual eye and cord too. Compare the same hands all the way past the first contact with the ground, including a save after the thread catches. `DiveTests` already checks the lands before and after a crossing through `LandFile`. It cannot yet save a traveller.
- *From Session 02:* `LandFile` saves a land exactly, with a version and a checksum. It takes 18 ms, so copy the arrays on the main thread and pack them on another. `Version_1_still_opens` in the tests is the pattern for every later format.
- *From Session 04:* the settings are a small file of their own (`Preferences`), written when the pause closes and when the program ends. They must stay readable when saves change.
- *From Session 05:* a land's file is version 2 and holds sinkers and fluid in the air, 320 KB for the toy land. Whoever is played is in no file yet: what they carry (`Exchange.Carried`), body, posture, eye.
- *From Session 07:* a land that one leaves is forgotten. Its number and form are enough to make it again as it was at first (0.5 to 0.8 s), and `LandFile` (version 3, 145 to 240 KB for a land that was made) to have it as it was left. A land in the file does not know its `Shard`: where one begins, its machines and who lies where. A death site many lands later needs one or the other.
- *From Session 06:* whoever is struck with nothing left is **cast off**: they fall *upwards* into haze, and come back out of it above the last place where they stood well, 2.3 s later and empty. The brief says that the body stays where it fell, heavy as stone. Both can be true if what rises is whoever was in it, and what stays is the clay: `Player._husk` already stands there for a moment after every slip, in the pose of that moment, and `Traces` already lets pieces of clay fly when somebody breaks. Settle this first, for everything else about dying hangs on it.
  - At that moment all is spilled already, blow by blow, so there is little left that could carve the land. Perhaps the clay goes on giving.
  - Foes are in no file yet either: kind, home, where, mood, what they carry, and that they are gone. What they carry belongs to the books of the land (`Fray.Carried`).

**Done when**

- [x] Killing the process at 100 random moments never loses more than two seconds or corrupts a save.
- [x] A death site is still there, changed, many lands later.
- [x] Quit and resume restores position, fluid, enemies and speed.

### Session 10: First critique

- Before reading code, watch a full captured play-through and write the ten weakest things.
- Fix the worst five. Cut what does not earn its place.
- Tune movement, camera and combat against the feel numbers.
- Rewrite sessions 11 to 14 if the evidence calls for it.
- *From Session 09.* Watch a loss and a return as well as a win. Can you follow the two bodies as they part, see what the clay did to the land, and recognise the way back from high up? Try an unprompted draw by the old feet. For the long bot run use a fresh `--record=N` on a voyage so it includes continuous saving. The first two commands under “Trying a loss and a return” in `TECH.md` make a short repeatable case.
- *From Session 04:* `sg walk --feel` prints how moving feels as a table. Compare with the one in the log of Session 04 before changing anything. For the 30 minutes, `--act=random:N` plays by itself, in the pause too.
- *From Session 05:* a random run never leaves any more, so 30 minutes of one are possible. Three questions to begin with: does anybody find out that a sinker can be ridden or filled, does a pour go where one meant it to, and is there a reason to do any of it?
- *From Session 06:* there is a reason now, but nobody's hands have felt a fight. Bots with one habit show that no single one wins everywhere, not that changing between them is fun. Look at these first: does anybody think of pouring on a foe without being told? Is it a pleasure to drain a `Toller`, or a wait? Is `Focus` ever needed? Does it matter that a sinker which hangs close to the eye is neither avoided nor seen through? `--bot=average` with `sg capture` shows whole fights as pictures.
- *From Session 07:* there are many lands now, and they look different. Whether they *play* differently is not proven: `sg spar --made` and `sg tinker --made` show that everything on them works, not that one wants to do it. Ask of each form: what does one do here that one does nowhere else? If there is no answer, change the form or cut it. Second, nothing calls one further in. What stands out can be seen from anywhere, but there is nothing at its foot. Third, on 36 of 500 lands whoever only stands where one begins is carried off by a few metres in a minute.

**Done when**

- [x] Before and after captures show the improvement.
- [x] A 30-minute bot run has no errors, stuck states or memory growth.
- [x] The log answers: is pour and draw actually fun, and what is the proof?

## Part three: the self

### Session 11: The opening

- Replace any title or menu: the program starts falling.
- Create the character by what you steer into: build, proportions, material, cloth, one strange feature. Give a quiet way to alter it later.
- First landing, and first pour taught without a tutorial.
- *From Session 10.* Let the first body come to rest facing the first sinker. Leave enough peace to fill it and take it back. Try going straight on, too. A walker misses the invitation in 1.45 s and can push the thing away. Give the moving player another chance in the path of the first trickle. The bot for this session must use what shows in the world and in the drawings. `JourneyTests` proves the reach of the first pair of gestures on three banks. It says nothing about finding them unaided. Give the high place a reason to draw us in before the turn.
- *From Session 09.* Only a new book gets the opening. A traveller can be back on the first land with no departures. Persist the chosen measures and the appearance at the first death. Match the clay to its owner. The journey and visit formats are both at 1. Keep fixtures before changing either.
- *From Session 08:* the very first arrival still begins 62 m over one land. `Descent` provides the air, `DivePose` the body and `Onlooker.Begin` the move into play. Change that first departure separately from subsequent choices. Rehearse all shapes in the first picture.
- The turn: something gets up.
- *From Session 04:* the program already starts with a fall, without a menu, and hints without words exist (`Hinting`, `Hints`). They cost nothing of the ten words. The body is made from measures (`Build`) and given its skin while loading (`Idol`, about 0.3 s each, so make it on another thread). The pause shows its six words only to whoever opens it.
- *From Session 06:* getting up out of the ground is there (`Mood.Rises`, 1.25 s), with earth that flies and a shake that can be felt. The first one to do so should have the whole picture to itself. On the toy land one may be looking elsewhere.
- *From Session 07:* the first picture is haze, whoever is played falls out of it, and the first land is ready 1.0 to 1.4 s after the engine is, which is long before that picture. So falling through haze can last as long as making a character takes, and nothing has to load behind it. The first land is one of four that one understands at a glance (`Voyage`), and the first of those who lie there is alone, an `Ewer`, and at least 27 m off on foot (`Lairs`). Nobody lies within 13 m of the machine that comes first, so that can be tried out in peace. The first sinker hangs 4.6 m in front of whoever comes down, in the direction of the thing that stands out.

**Done when**

- [x] A first-time bot that only follows visible cues reaches the turn in 6 to 12 minutes.
- [x] The opening uses no more than ten words, counting control prompts.
- [x] Twenty generated characters all look deliberate and different.

### Session 12: Everything levels

- Use-based growth for the body, with small physical signs.
- Three gear slots, twelve distinct pieces, growth through use, changes of form at milestones.
- Fit or absorb on the spot. No inventory.
- *From Session 11.* Fit the gear to `Origin.Now.Measures` and keep the three cloth cuts and three sets of rings readable. Test the broadest mantle and the long arms. An alteration by both hands must preserve growth. Keep the old appearance at each loss and `Origin.Echo` intact. The journey and visit envelopes are at 2, the land at 6. Save fixtures before changing them. Retest the first bank on all four forms with `--bot=new --rise` if capacity or use changes. Success at either hand accelerates the spring.
- *From Session 10.* Keep the decision to make room for the high bell. At every capacity try it both full and just after pouring. The rush needs 8 m³ free today. Check the take against the vessel after a quit with the rush still due. Let a first piece reward going somewhere interesting on the land.
- *From Session 09.* Save changes to capacity and measures before restoring a vessel. The loader checks the capacity that was in force when the dive began. Test a restart with the thread paid out.
- *From Session 04:* small signs on the body are cheap through `figure.gdshader`, which knows for every point of the skin where it lies on the resting body and how full it is. Other measures (`Build`) are other bodies with the same movements.
- *From Session 06:* a piece for the hand can be another set of `SweepTuning`s, and what grows a changed copy of `FightTuning` (`with { ... }`): every `Fray` takes one. `sg spar` then says at once whether it makes any habit win everywhere.

**Done when**

- [x] Simulated 1, 5 and 15 hour characters feel stronger without making skill irrelevant.
- [x] Repeating one action in a safe corner is never the best way to grow.
- [x] Every piece changes how you play, not just a number.

### Session 13: The Inner Slope

- Generate a slope for each character and run the real fluid on it.
- At least 24 abilities waking in basins, with combinations worth steering toward.
- Channels that deepen, dams, and rain to start over.
- *From Session 12.* Read the real transfer receipts in `Exchange.Settle` before they are cleared, when the land worker has stopped. Keep the new slope with the traveller, including in the air. Leave spent practice and the find with the place. The current journey and place are version 3, land 7. Take fixtures before changing them. Test different capacities and hands, including a fork (one payment), a wick, a still draw with a yoke, and a quit between the bell and its rush. Keep fitting and alteration chords free.
- *From Session 10.* Count what the exchange actually did. Test how the slope grows for somebody who drains a high bell, somebody who raises a step and somebody who pours and draws the same puddle all day. A hand held against a full vessel can mean no transfer at all.
- *From Session 02:* a 128 x 128 grid costs 0.1 ms a step, so the slope can really run beside a land.

**Done when**

- [x] Different pouring habits lead bots to clearly different builds.
- [x] It can be understood from watching, with labels of five words or fewer.
- [x] No build is unbeatable or hopeless in simulation.

### Session 14: The first great thing

- Build the guardian of Half: three phases, played on land that the fight reshapes.
- Its arena, arrival, sound and silence, and what happens to the place afterwards.
- The way down to Quarter.
- *From Session 13.* Try the guardian with a dry slope, with several small pours and with one deep course. `sg slope` and `Tinker.Feed` make real examples. Keep the same practice history and encounter when comparing. Make a guardian under way count as a danger for `Fray.CanLook` even when the two are far apart. If a phase can be drained, account for the actual transfer in the existing settlement.
- *From Session 10.* Give each phase a change that can be seen at both ends of the stream. Try the fight with the eye behind a raised limb and at the foot of a wall. A close draw that brings a lifted weight down is already a pleasure on the Toller. Give this one its own answer.
- *From Session 06:* "A new foe" in `TECH.md` lists what one consists of. All of them are one mesh on bones, dressed in `figure`. Something ten times as large needs feet that are ground to stand on (`Footing` knows the tops of sinkers, which is the pattern), and its shape takes longer than 0.1 s to make. Weight is what decides fights here, so its phases could be how full it is.
- *From Session 07:* its arena can be a form like the others (`Forms`), which then passes the same check, with `Lairs` told to leave it empty. `Voyage` decides when it comes.

**Done when**

- [x] The careful bot improves over repeated attempts, and the careless one does not get through by luck.
- [x] Every death can be traced to a readable cause.
- [x] It can be beaten both mostly light and mostly heavy.

## Part four: the others

### Session 15: People of the silt

- Silts form where weight has rested, then walk, gather, build and react.
- Four ways of life that come from land shape.
- Structures grown from simple parts, which change how a land plays.
- They imitate things the player has done there.
- *From Session 05:* a `Somebody` takes about 0.05 ms a step, and there are 120 steps a second. Ten or twenty can be that, hundreds cannot. Most Silts need something much simpler that only looks the same, and becomes a `Somebody` when the player comes near.
- *From Session 06:* a foe is simpler than a `Somebody` (`Bulk` instead of `Body`), and `FoeView` draws everybody from one picture of bones. A crowd wants one mesh drawn many times instead, but the picture of bones can stay.
- *From Session 07:* `Reach` and `Scout` know where anybody of some weight gets to and by which way, but when the land has changed they have to work it out anew. A `Scout` takes 60 to 410 ms for that, far too long for a frame, so do it on another thread or a little at a time. `Shard` knows the form and the machines, which is most of what "comes from land shape" needs.

**Done when**

- [x] The same land shaped four ways produces four visibly different peoples.
- [x] Hundreds of Silts fit in the frame budget.
- [x] Nobody asks the player for anything.

### Session 16: The cascade

- Moor lands, let overflow feed those below, and rearrange them.
- The view into the depths: a wordless vertical map that is lovely to look at.
- *From Session 13.* Tab or the touchpad (`Depths`) opens the Inner Slope at rest. Give the map its own way in, perhaps a change of view from inside. Keep the direct way back, both-hand alteration and Gear. Test an old traveller with no inner water and a quit in each view.
- Benefits and tensions that travel downstream.
- The Chorus: spreading, efficient and eerie.
- *From Session 15.* A visit has the bank as it was, including work and local habits, in the cast (`Fray.Silts`). Keep a way to reach a populated land with no clay. The last five households are normally near somebody. Consider a downstream arrival in its own right. Let one of the four lives persist underneath any change the Chorus makes, so that something can be left behind.
- *From Session 09.* `Journey.Past` has the latest immutable visit per seed. `Here` takes precedence over an earlier visit to the same place. At present only places with a body are offered again. Keep a way back by the cut thread. When reclaiming space account for every one of the four generations and the writer in progress.
- *From Session 02:* overflow is counted exactly, fluid and silt apart, for every stretch of 8 cells of rim (`Grid.RimUnits`, `RimSiltUnits`, `StretchAt`).
- *From Session 07:* the rim runs anywhere now, and is always 1024 places along closed lines (`Verge`), 128 stretches of 8. Where one lies is still in `StretchAt`.
- *From Session 05:* what falls off in the air or inside a sinker is counted apart from the rim (`Flights.LostUnits`, `Sinkers.LostUnits`). A sinker that is pushed over the rim is `Gone`. It ought to come down on the land below.

**Done when**

- [x] A change to an upper rim visibly alters a lower land. On 2 of 6 voyages one cut changed 3.5 and 7.0% of a lower land against a copy of the same voyage without it, and on a third 1.1%. With the final code it is 3.4, 7.0 and 0.2%. On the other three nothing a few blows can reach sends the fluid anywhere else.
- [x] Bots following three strategies end up with three different and viable cascades. **Not met here, moved to Session 17** (decision 152), **and met there**: on voyages nobody had seen all 36 strands were viable, but only 32 of 36 pairs apart where I had asked for 33.
- [x] The Chorus can be encouraged, contained or joined, with no message saying which is right. On 16 lands nobody had seen: spread on 16, held back on 13, joined on 15. With a bot that comes back after a fall, as in play, 15 and 16, and with the final code 16 and 15.

### Session 17: While you were gone

- Growth over real time with fast early gain and a flat tail. Handle clock changes safely.
- Choose the single most interesting change and show it wordlessly.
- *From Session 09.* Presently a restart costs zero steps. A chosen visit advances the land 160 steps while approaching. Keep a precise resume for brief interruptions, especially after the thread catches. Decide how to age the other lands once without modifying any file a backup names.
- The gentle return after a long absence.
- *From Session 15.* Take growth from the copy of the local cast, including partly carried loads. A bank that changes its way keeps its work. The animated raising and wheel angle are for the eye only. Give the opening shot time to show an almost finished change as it finishes.
- *From Session 02:* the full simulation covers 100 seconds of one land in about one second. It can fill in a few minutes, but not days.
- *From Session 16, which left one of its three items open.* The tied lands already change once after each departure, from top to bottom (`Tide`, 1200 steps each, real banks). That is the place for growth. Let each of the four ways of life change the ground it lives on while nobody is there, for instance wells deepen, mills cut, reeds silt up and lookouts raise, so that a high and dry strand becomes something the other two are not. Keeping fluid and letting it run are two clearly different ways to have a strand now. Living high is not, because nothing is better up there (decision 152). Change the lands for this, not the bots.

**Done when**

- [x] Simulated gaps of 5 minutes, 1 day, 3 days, 3 weeks and 1 year all return to something good, with nothing lost.
- [x] Moving the clock backwards or far forwards does no harm.
- [x] Control returns within ten seconds. 9.2 s after the program was started if nobody does anything, and 0.4 s after any press.
- [x] *Moved here from Session 16.* Bots following three strategies end up with three different and viable cascades. Judge once on voyages 43 to 54, which nobody has seen: `sg strand --built --ways --seed=N --voyages=1` for each, at least 33 of 36 pairs apart and all 36 strands viable. Session 16 had 32 and 36 at last, and its log has the measures. **Judged once: 34 of 36, and all 36.**

### Session 18: Quarter

- The second depth: palette, land forms, its changed physical rule, four new Unmoored behaviours.
- Its guardian.
- The turn: returning to an old land and finding it inhabited.
- *From Session 17.* The turn has most of what it needs: `Tide.Age` lets a land go on by any number of hours with its people, `Homecoming` finds what has changed and `Greeting` shows the best of it, without a word. Who has moved in is worth most there (`Sight.Worth`). What people make of their ground goes by how much comes down on a land in m³/s (`Soil`: firm to 2.5, soaked from 3.5, rushing from 6) and by slopes that hold under Half's weight. Where fluid behaves by another rule, look at these figures again with `sg strand --grow`.
- *From Sessions 07 and 14.* The thread already takes the sky through to rust and ink, with three shades for the ground. `Crossing` and `Destinations` remember which lands are below. Keep their old light on returns. `Forms`, `Lairs` and `Voyage` still use Half's tables everywhere. Preserve their numbers and the three lands offered in a saved flight. The maker starts work before a fight ends, so prepare for either outcome or start a second batch on victory.

**Done when**

- [x] A capture from Quarter is never mistaken for Half. 145 pictures of whole voyages, one a minute: none by eye, and one number tells all of them apart but two that show nothing but silver.
- [x] A bot plays from a new game through Quarter without help from debugging tools. Two seeds, two bots, other choices: 16 and 20 landings, both guardians, and on beyond the turn.
- [x] The turn happens in play, not in a cutscene. The hands stay free, and the book can be closed in the middle of it.

### Session 19: Second critique

- Fresh-eyes review of the first two depths, using the method from Session 10.
- Pacing: measure time between new events and close the dead stretches.
- Balance growth, difficulty and the length of a trip.
- Prototype joining twelve saved lands into one country, to retire the biggest risk early.
- *From Session 16,* which nobody has played either: the many may begin too rarely (a bot that wanted them could not on 16 of 48 lands) and then go too fast (on 9 of the other 32 one spill had taken eight to ten banks after 100 s). Asking three times may read as a quiz. If so, take the count away first. The second view is found by an entry that blinks and by a hint nobody has seen come up yet. And nothing shows beforehand where a cut in a rim pays off.
- *From Session 17,* which nobody has played: does the shot on coming back make one want to go there, or does one press it away? On lands that have been aged many times there is little left to show in it. Are the mounds and fields read as something that people have made, or as hills and puddles? Larger figures look better and make the lands more alike (decision 157). The first return of all comes after the first guardian at the earliest, and until then nothing shows that the game goes on without the player.
- *From Session 18,* which nobody has played: does anybody notice that they are drawn before they see it in the filings, and do they ever use it? People now come only after the second guardian, so everything that Sessions 15 to 17 made of them lies ten lands or more away from the start. Measure when that is for somebody who plays, and whether the way there has enough in it. Whoever draws from the guardian with the moons and does not let go in time has it run back along the line: does a player understand that the first time, or does it look like bad luck? The first guardian lets go after 13 s with the skilled bot that plays all of it, and after 19 s with the average one. And there are only seven forms in Quarter against thirteen in Half. `Voyage.Lay` keeps the same form away as long as it can on each side, but whoever changes sides can come down on two of them in turns, five times in a row (`way-b` in the log of Session 18). The cure: of the four forms that were not on offer last time leave out the one that they really came down on before that. Then exactly three are left, and none ever comes back in fewer than three landings. It has to know what was chosen, so that belongs into the journey and makes it version 10. The guardian with the moons looks for most of the fight like the great foe with balls round it that hundreds of games have: its moons go to whoever holds more, and with the bots nobody does before the last 1 to 7 seconds. Let each moon go by what pulls harder where it is just then, what somebody holds over the square of how far off they are (`Orrery`, where `_yields` decides for all six at once). Then whoever steps close can have one from the start, which is the very rule of this depth. Balance it again afterwards with the whole of `sg orbits`.
- *From Session 07:* a land ends anywhere now, as distances to its edge (`Brink`). Two that meet are the larger of the two distances at each place, so joining them needs no other rule. What does not exist yet is a picture of more than one grid.

**Done when**

- [ ] The ten weakest things are listed, and at least six are fixed.
- [ ] The joined-world prototype can be walked across at an acceptable frame rate, or a revised design is logged.
- [ ] A 20 to 40 minute sitting reliably contains something new.

## Part five: the strangeness

### Session 20: Eighth

- The third depth, where weight can run upward and up trades places with down.
- Camera, movement and fluid that stay comfortable and readable in both directions.
- New land forms and behaviours that use the reversal, and its guardian.
- *From Session 18.* "Quarter, the second depth" in `TECH.md` says where a depth shows: `Progress.Depth` and `Turns` (after the turn the lands below are those of Quarter, and have to become those of Eighth at some time), `LandMaker.In` and `DepthOf`, `Palette.At`, `Voyage.Lower`, `Great`, `Lairs.Own` and `Shuns`, `Guise.Kinds`, `Nowhere`, and `Destinations.Back`, which only ever leads to Half. Save fixtures of version 9 before anything else. Hang the new rule on one number of the land that is 0 everywhere above, and have a test that proves to the bit that nothing above has changed (`LeanTests` does that for this one). The very first start has hardly any room left for another material.

**Done when**

- [ ] Fluid conservation tests pass in both directions.
- [ ] Bots cross the depth without getting lost at transitions.
- [ ] The first reversal comes as a surprise, and makes sense in hindsight.

### Session 21: Sixteenth

- The fourth depth, where time thins and each step takes longer than the last.
- Selective slowness: the player, droplets, threats and sound at different rates.
- Fights you move through like sculpture, and its guardian.
- *From Session 18.* Fights in Quarter take 37, 19 and 15 s for the careless, the average and the skilled bot, and its guardian 50 s for the average and 23 to 31 s for the skilled one. `Bout.Below` and `sg orbits` measure them. Whoever does nothing but draw still beats it in 4 fights of 16. And the obvious answer does not work yet: nobody can fill the moon that it is about to throw (24 tries of a bot, not one in time). It hangs there for 0.6 to 0.9 s, and a pour needs half a second to grow strong and as long again to get there. If players try that, let it hang for longer or need less, for it ought to work.

**Done when**

- [ ] Slowness is a tactic, not a delay: average fight length stays within 25 percent of Quarter's.
- [ ] Input still responds within 80 ms.
- [ ] Captured frames are the most striking in the game so far.

### Session 22: The voice of it

- The endless tone, complete, with its resolution ready.
- Music generated from flow, depth and basins, changing with each depth and in fights.
- Full sound pass on weight, body, land, creatures and Silts. Mix and volume settings.
- *From Session 08:* `Air` already sounds continuously beneath the land, in flight and through arrival, with wind, passing blows and the first falling tone. Keep its phase. `Breath` sends one stream to the mixer. The private desktop uses dummy audio. Test the signal and the transitions as well as counting buffer misses.
- *From Session 04:* nothing sounds yet. `Traces` is the one place that hears of every step, landing, slam, skid and splash, with how hard it was, and it already asks for shaking and rumbling there. The volume becomes another word in the pause (`Choosing.Words`).
- *From Session 05:* `Sinkers.News` and `Flights.News` say what came down where and how hard, and `Exchange.Came` how much is being drawn.
- *From Session 06:* `Fray.News` says everything that happens in a fight, with how hard it was. The brief wants every blow that is coming to be heard as well: `Foe.Mood` becomes `Gathers` when one begins, and `Foe.Tell` says how far it is.
- *From Session 17:* while the days go by in the shot on coming back, air rushes (`Greeting.Rush`) and one hears from where one looks (`Player.Ears`). Only measured. What grows on the beds makes no sound when somebody walks through it, and neither does any of their work.
- *From Session 18:* the guardian with the moons hums, higher the closer everything goes round it, and rings when it is stopped (`Air.Listen`). Only measured. The four foes of Quarter have no sound of their own, the filings none when they turn, and nothing is heard when a whole house looks up, which may be just right.
- *From Session 16:* the many have a voice (`core/Sound/Many.cs`, mixed in by `Air`), and nobody has ever listened to it. Its samples were measured (`ManyTests`), nothing more. What falls from above and the whole second view are silent. The voice breaks off at once when somebody silences them (`Breath.Hear`), which may need a sound of its own.

**Done when**

- [ ] Rendered audio is analysed for clipping, loudness, gaps and repetition.
- [ ] Two different cascades produce recognisably different music.
- [ ] Everything can still be read with the sound off.

### Session 23: What is never said

- Place the slow story through all depths: falling objects, carvings, behaviour, light, the five shapes.
- The First Faller glimpsed at a distance, three times.
- Write and trim every line. Try a free offline voice only if it is truly good.
- The Vow.

**Done when**

- [ ] Story text totals no more than 600 words, and no line exceeds 12.
- [ ] A fresh reading of captures alone supports the story, without any single one giving it away.
- [ ] Under the Vow, death ends the character and keeps the world.

## Part six: the ground

### Session 24: The Remainder

- The last sliver: white, almost empty, tiny in distance and endless in time.
- The duel with the one who looks like you, using what this player does most.
- The choice to let go, made with a verb the player already knows.

**Done when**

- [ ] The opponent adapts to at least four different builds.
- [ ] Nobody can get stuck for lack of understanding: the world nudges, without words, after a while.
- [ ] Save, quit and resume work at every point.

### Session 25: The Landing

- The longest dive, with every kept land falling alongside.
- The hand, seen whole. The tone, resolved. The impact that is not a breaking.
- Join the lands into one country, carrying over the Silts, bodies, scars and structures. *From Session 17:* lands that are not on the strand are as old as the last visit (`Visit.Hour`). Let all of them grow up to the same hour with `Tide.Age` before they are joined, 1 to 2 s each. What people have laid out goes by places relative to the middle of their land (`Groundwork.At`). *From Session 16:* at most 12 lands hang on the strand, in an order and with a place beside it that the player chose (`Strand`). All others that were visited are in `Journey.Past`.

**Done when**

- [ ] It works with 3, 12 and 40 kept lands.
- [ ] Everything the player made can be found again on the ground.
- [ ] There is no frame longer than 100 ms, and no message, credits or score.

### Session 26: After

- The country: horizon, weather, days, full colour, peoples meeting each other.
- Growth: raising the seed's shoots from the ground to beyond the sky, and the long way down.
- New depths beneath, harder without limit.
- Wanderers, rare events and remade guardians.

**Done when**

- [ ] A bot raises a tower to the top of the sky and falls for more than two minutes into a lake, at an acceptable frame rate.
- [ ] Ten hours of simulated play after the Landing still gives new events.
- [ ] Nothing remarks on the tower.

## Part seven: finishing

### Session 27: More

- Widen what is good: gear to at least 30 pieces, more behaviours, land forms, rare events and structures.
- *From Session 12.* Before the thirteenth piece, revisit the four per slot in `Patina.Place`, the twelve practice accounts and the discovery cycle. The skin and sites store four bits of identity per slot today. Keep a reader for old marks and fired clay. Check the silhouette with a mantle, long arms and all three slots worn.
- At least twelve unmentioned moments, recorded in `sealed/MOMENTS.md`.
- Three encounters that break the rules the player has come to trust.
- *From Session 05:* `sealed/MOMENTS.md` has its first entry.

**Done when**

- [ ] Each addition passes the test: does it use weight, and does it change what the player does?
- [ ] Variety checks across 1,000 seeds show no common repeats.
- [ ] All earlier tests and budgets still hold.

### Session 28: Third critique

- Fresh-eyes review of the whole game from new save to After, by a different agent from Session 27 if possible.
- Fix the worst problems of feel, clarity and sameness.
- Balance the full journey. Compare every depth against the disappointment sentence in `TASTE.md`.

**Done when**

- [ ] The ten weakest things are listed, and at least seven are fixed.
- [ ] Full-game bot runs finish in 12 to 20 estimated hours.
- [ ] No capture can fairly be captioned as a copy of a known game.

### Session 29: Hardening

- Long soak runs, save migration from every earlier version, controller disconnection, sleep and wake, window changes, low battery.
- *From Session 11.* Measure the first bank as well as the air when selecting quality. Both 10 and 11 ran the same scene at about 28.6 ms on high here on a later day. The first air alone would have suggested high. The 1080p output on low had a 9.37 ms p99 across the descent and bank. See 11 for the comparison.
- *From Session 17:* how long a book was closed comes from the clock of Windows, and from nowhere else (`TravelBook`). A laptop that sleeps with the game open counts as away for the other lands, not for the one underfoot. That was never tried with a real sleep. A damaged file of a land that was left costs that land and nothing else (tried with a book in which all of them were). The shot on coming back takes as much of the first 9.2 s as loading leaves of them, at least 3.4 s. So everything that makes loading slower makes it shorter. **The very first start ever takes 9.3 to 10.4 s to its first picture,** measured eight times, and the program of Session 16 was no better beside it (9.6 to 10.3, three times). That is at the limit of the budget. More than half of it is the graphics driver preparing materials, so nothing lit by the engine may be added without taking something else away, and showing a simple picture first would help most.
- Performance on battery and mains. Quality chosen automatically. *From Session 03:* `Quality` has three levels. The graphics time of the first seconds is enough to choose by. The very first launch took 8 s to its first picture then, most of it spent preparing shaders, and every new material adds to that. The budget is 10 s. The engine can prepare part of it at export ("shader baker"). *From Session 06:* tried, and it saves next to nothing here (`TECH.md`, "Starting and ending"). A picture that needs few materials, shown while the others are prepared, would help more.
- Settings: bindings, volume, camera shake, text size, contrast, hold or toggle. *From Session 04:* bindings, shake, rumble and quality are there, in the pause. No mouse is needed for any of it.
- *From Session 04:* starting takes 2.7 to 3.3 s, of which the engine takes 1.7 to 2.6, the sky 0.6, the land 0.35 and the figure 0.3. The first start ever takes 8.8 to 9.0 s, so little is left of the 10. Only on the player's own screen can these be judged: whether two waiting pictures are enough (`rendering/rendering_device/vsync/swapchain_image_count`, a press then shows one refresh sooner), and real controllers, which were only ever tested as events of the engine.
- *From Session 05:* a first start takes 8.2 to 8.9 s, a later one 2.6 to 4.7. `TECH.md`, "Starting and ending", says what each part takes and what helps. Not looked into: one frame of 19 to 20 ms half a second after the start, and the 1 KB of rubbish a frame that random play makes on top of the usual 0.4. Leave `Main._ExitTree` as it is, or closing the program in the first seconds of a first start hangs it. One start in 90 crashed, through a hole in the engine's C# layer that is closed now ("Handing things to the engine"). Start the exported program a few hundred times here again: `sg starts --count=300`.
- *From Session 16,* exported, alone, 1080p at middle quality, which is where play begins: a wet land with falls from above and eleven banks of the many has a median of 13.2 ms, 18.9 at 99%, and 115 of 2,980 pictures over 16.7. Graphics take 11.6 of it. An ordinary land has 9.7 to 10.8 and 15.1 to 15.5, the second view 8.0 and 12.4. The command: `sg run --exported --record=N --strand=NAME --on=3 --seed=77 --at=0,0,0.01,0 --quality=middle --bot=average --seconds=40`, with a strand written by `sg strand --built --rim --seed=1 --save=NAME`. The first start ever takes 9.5 s, so each new material now counts.
- Remove debugging paths and dead code.

**Done when**

- [ ] An eight-hour soak has no crash, no leak and no save damage.
- [ ] There are no known bugs that lose progress or stop play.
- [ ] The frame budget holds in the worst scene of every depth, or the exceptions are justified.

### Session 30: Handing it over

- Play the exported build from a fresh Windows profile or clean folder, not from the editor.
- Final pass on the first 15 minutes, which decide everything.
- Make a neutral shortcut named `secret-game` on the desktop. Confirm the first launch is a new game.
- Write the plan for sessions 31 onward in `PLAN.md`, honestly, from what is weakest.

**Done when**

- [ ] The exported build runs with no development tools on the path and starts in under 10 seconds.
- [ ] All tests and full-game bot runs pass on the exact build delivered.
- [ ] `STATE.md` says ready to play, with how to start it and nothing about what it is.
