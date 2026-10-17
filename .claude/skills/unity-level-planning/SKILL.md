---
name: unity-level-planning
description: Use when about to build or substantially modify something in a Unity scene or project — a level, a system, a set of objects — before making any scene changes.
---

# Unity Level Planning

## Overview

Understand intent, propose a design, get approval, then write a concrete build spec — in that
order. Nothing gets placed in the scene until the design is approved and the spec has no
placeholders.

## When to Use

- Building a new level, scene, or system in Unity
- Adding a non-trivial set of objects or changes to an existing scene

**Not for**: a single one-line tweak ("move this light," "rename that object") — just do it.

## The Process

1. **Explore context first — memory, then the project.** Read `docs/memory/tools.md`, and the
   kit file for the asset folder the task names: `docs/memory/kits/<folder with "/" replaced by
   "__">.md` (e.g. `Assets/Demo/Models` → `Assets__Demo__Models.md`). If no kit file exists,
   say so and continue — the build will create one. Memory holds verified facts about the kit
   (orientations, pivots, heights, naming quirks); a bullet marked *assumed* is a hypothesis,
   not a fact. Before relying on any fact, confirm the asset it names still resolves in
   `unity_find_assets` — a stale fact is flagged, not used. Then `unity_find_assets` (what's
   available, with `includeSize=True` for anything you'll place — scoped to that folder, not
   the whole project), `unity_list_gameobjects` / `unity_hierarchy_tree` (what already
   exists). Never propose a design blind to what's actually in the project. While exploring,
   note whether the kit offers visual variants (e.g. multiple themes of the same tiles) — if it
   does, that's a question for step 2, not a choice you make silently.
2. **Clarify intent — as a level designer would, before touching a layout.** This is a separate
   step from proposing layouts, not the same question. The list below is a *lens for deciding
   what's genuinely open*, not a checklist to walk through — most requests leave only a few of
   these unresolved. **A typical level needs 1-3 questions; past ~4 you're interrogating.** For
   anything low-stakes the request didn't specify, don't ask — make a reasonable default and
   state the assumption alongside the approaches in step 3, so the user can correct it there in
   one place. Reserve actual questions for what would change the layout itself:
   - **Player experience & difficulty** — what should it feel like, how hard, is it early-game or
     late-game
   - **Theme / setting / visual variant** — mood, biome; if step 1 found the kit has variants, ask
     which
   - **Scale & pacing** — how big, how long to play, where the tension and breathers go
   - **Flow & structure** — linear or branching, where it starts and ends, how the player is
     guided through it
   - **Focal point** — is there a set-piece or landmark the level is built around
   - **Hard constraints** — required features, forbidden ones, asset kit, size limits
   - **Genre-specific mechanics** — whatever the genre's equivalent of spawn/exit placement,
     chokepoints, objectives is
   - **Success criteria** — how you'll both know it's done

   Ask one question at a time. Prefer multiple choice over open-ended. Don't interrogate — if
   the request already pinned something down, don't re-ask it.
3. **Propose 2-3 approaches in chat, with tradeoffs.** Structure, not coordinates — zones, shape,
   focal point, whatever the task's equivalent is. Lead with your recommendation and why. Scale
   the length to the complexity: a few sentences per approach for something simple, a short
   paragraph each for something involved. **If the layout can be drawn as a 2D grid, draw each
   approach as an ASCII diagram** (mark spawn, exit, path, obstacles, key zones) — a spatial
   layout described only in prose is hard to evaluate. If the level genuinely can't be captured
   that way (complex 3D, non-grid, organic layouts), say so and describe it structurally
   instead — don't force a diagram that misrepresents it.
4. **STOP for approval on which approach to take.** Do not compute a spec or touch the scene
   until your human partner picks one. Presenting the approaches and continuing in the same
   breath skips the gate — wait for an explicit choice. One approval checkpoint covers all the
   approaches together — don't seek approval section-by-section. **If they request changes
   instead of picking one:** revise the approaches (or add one) based on the feedback and
   re-present — don't move to step 5 until an approach is actually picked.
5. **Write and save the concrete build spec** for the approved approach to
   `docs/level-plans/YYYY-MM-DD-<name>.md` — exact positions, rotations, and asset paths,
   computed mathematically from the bounds gathered in step 1 — never guessed. See No
   Placeholders below. Include a short "Conventions" section listing the memory facts the spec
   relies on (so the executor and reviewer check against the same facts), and refer to any
   existing scene object by name, never by instanceId — IDs don't survive a domain reload. **Do not `git add`, commit, or push this file** — saving it to disk is as
   far as this skill goes; committing is a separate, explicit decision for your human partner to
   make.
6. **Dispatch a fresh subagent to review the saved file**, not a self-review. Use the fixed
   prompt in `spec-reviewer-prompt.md` (this skill's directory) — **fill in every slot it
   lists** (the approved design inline, the tile rules for the tiles actually used, real asset
   heights, grid size, any domain checks) and dispatch as `general-purpose`, never `fork`, so
   the reviewer has no memory of having written the spec. A cold subagent knows nothing about
   the project; the review is only as rigorous as the context you hand it. Don't improvise the
   prompt; the template's checks, calibration, and output format are what make the review
   consistent run to run. This is the same principle
   as `unity_validate_path` itself: an independent check catches what self-consistency can't.
   Fix every listed Issue in place in the saved file; Recommendations are advisory. **One review pass, not a loop** — don't re-dispatch a subagent to re-check your own
   fixes. The human gate at step 7 is what confirms the fix actually landed; a second automated
   pass would check the same file a person is about to look at anyway.
7. **STOP — present the reviewed, saved spec and get a second, separate approval.** This is not
   the same gate as step 4: step 4 approved the *approach*, before any spec existed; this approves
   the *concrete spec* itself — the actual positions/rotations/assets about to be executed.
   Nothing executes until this second yes. **If they request changes:** revise the spec in place,
   re-run the subagent review (step 6), and present again — don't consider the skill done until
   an explicit yes is given on the current version of the file. The skill's job ends here —
   building the approved spec is `unity-level-execution`'s job.

## No Placeholders

Every item in the spec needs its actual transform. These are spec failures — never write them:
- "TBD", "place appropriately", "adjust as needed"
- "Similar to the one above" (write the actual values — the executor may not read in order)
- A position or rotation without a number behind it

## Common Mistakes

| Mistake | Why it's wrong |
|---|---|
| "This is simple, I'll just build it" | Simple means a short design, not no design — still stop for approval. |
| Jumping straight to "pick a layout" as the only question | That's step 3, not step 2. Theme, difficulty, flow, constraints are separate questions a designer settles *before* laying anything out. Collapsing them means you designed on unstated assumptions. |
| Choosing a theme/variant silently because the kit had several | If step 1 found variants, that's the user's call. Ask. |
| Walking the step-2 list as a questionnaire | It's a lens, not a script. 1-3 questions is normal; 8 is an interrogation. Assume the low-stakes ones and state the assumptions with the approaches instead. |
| Describing a grid layout in prose only | Draw it. An ASCII grid takes seconds and is the only way a layout is actually evaluable in chat. Only skip it when the level genuinely isn't 2D-representable. |
| Presenting the design and placing objects in the same turn | Skips the approval gate. Wait for the yes. |
| Guessing a position instead of querying bounds first | Bounds come from `unity_find_assets`/`unity_get_transform_and_bounds` — never estimated. |
| A spec item like "scatter some trees around" | Not a spec — no executor can act on it. Write actual positions. |
| Committing or pushing the saved plan file | This skill only saves to disk. Committing is a separate, explicit decision — never do it as part of this flow. |
| Treating step 4's approval as covering the final spec too | Step 4 approved an idea with no numbers behind it yet. The concrete spec needs its own, separate yes at step 7. |
| Executing right after saving the file | Saving isn't approval, and neither is the subagent review passing. Wait for step 7's explicit yes before anything is built. |
| Reviewing the spec yourself instead of dispatching a fresh subagent | You wrote it — you'll miss the same things you missed while writing it. The review has to come from a context that never authored the spec. |

## Output

A file at `docs/level-plans/YYYY-MM-DD-<name>.md` containing the approved approach's rationale
and a build spec with no placeholders — saved to disk, not committed, reviewed by a fresh
subagent, and approved a second time (step 7) before it's ready to execute.
