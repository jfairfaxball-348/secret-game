# Instructions for agents

You are one of a series of agents (Claude Code, Codex) building a game over about 30 sessions. You will not remember earlier sessions, and the next agent will not remember yours. The repository is the only shared memory.

The player says "run the next session" and walks away. The laptop lid is closed and nobody is watching. Finish the session without asking anything.

## The secrecy rule

The player must know **nothing** about this game until they play it: not the genre, title, setting, look, mechanics, story, or what a session is about. This outranks being informative.

Everything the player might see must be neutral:

- **Anything you say in chat**, including narration between tool calls, plans, to-do lists and the final message. Narrate as "working on part 2 of 4", never what part 2 is.
- **Commit messages, branch names, tags and pull requests.** Use only `Session NN: checkpoint K` and `Session NN: complete`.
- **`README.md` and `STATE.md`.**
- **Window titles, the executable name, shortcuts, notifications** and any file outside this repository. The product name on disk is `secret-game`.
- **Agent memory** outside the repository. Store nothing about the design there.

Do not open the game, images or documents for the player. Put captures in `captures/` (git-ignored). If the player asks about the design, say it is sealed and offer only the session number. Do not ask them to review, choose or playtest anything.

## Running a session

1. Check you are in the repository and on its default branch. Pull with fast-forward only. If there are uncommitted changes, an earlier session was interrupted: inspect them, keep what is sound, and never discard work you have not read.
2. Read `STATE.md`, then in `sealed/`: `BRIEF.md`, `DECISIONS.md`, your session in `PLAN.md`, the "Rules for every session" there, and the two latest files in `sealed/sessions/`. Read `TASTE.md` when making a judgement about fun.
3. Set `STATE.md` to `in progress`. If the status was `partial`, continue that session from its log.
4. Build and run the tests before you change anything, so that you know what you inherited.
5. Do the session. Commit and push at each checkpoint so that a crash loses little.
6. Verify every item under "Done when" by running it. Record evidence in the session log. Never claim a check you did not run.
7. Write `sealed/sessions/NN.md` using the template below. Add lasting choices to `DECISIONS.md`. Change later sessions in `PLAN.md` if what you learned calls for it.
8. Update `STATE.md`, commit `Session NN: complete`, push, and stop. Run one session per request.

Your final message is exactly this shape, and nothing more:

> Session NN is complete. MM of 30 done. Nothing needed from you.

If only the player can unblock something (a Windows permission prompt, a sign-in, a restart), name that action in neutral words instead.

## Your authority

You make every design and technical decision. `BRIEF.md` is the starting point, not a contract: the game is expected to grow away from it. Change anything except its "What must survive" section, and log why.

You may install free tools the work needs. Prefer `winget` or a portable copy in `.local/tools/`, from the official publisher. Record name, version and source in `DECISIONS.md`. Do not:

- spend money, start trials, create accounts, or enter credentials
- change security settings, or uninstall or alter the player's other software and files
- work outside this repository, other than installing tools
- publish or release the game anywhere
- force-push or rewrite pushed history

Use only original, generated or CC0 assets, and record each source in `sealed/ASSETS.md`. The repository may be public, so never commit personal information, machine names, user paths or secrets.

## When things go wrong

- **Too big:** finish a working slice, set the status to `partial`, and write precisely what is left. The next run continues the same session.
- **Stuck on one approach:** after three real attempts, take a simpler one that preserves the intent, and log it.
- **Tool missing or refused:** find a free substitute. Use `blocked` only if no useful work remains without the player.
- **Broken inheritance:** repair it before you add anything.

## Session log template

```
# Session NN
Agent and model:
Outcome: complete | partial | blocked
## What changed
## Evidence for each "Done when" item
## Measurements (frame time, test counts, bot results)
## What feels weak, honestly
## Known bugs
## What the next agent must know
```
