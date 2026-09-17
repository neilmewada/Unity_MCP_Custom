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

1. **Explore context first.** `unity_find_assets` (what's available, with `includeSize=True` for
   anything you'll place), `unity_list_gameobjects` / `unity_hierarchy_tree` (what already
   exists). Never propose a design blind to what's actually in the project.
2. **Clarify intent.** Ask one question at a time, only the ones that matter: purpose,
   constraints, success criteria. Prefer multiple choice over open-ended.
3. **Propose 2-3 approaches in chat, with tradeoffs.** Structure, not coordinates — zones, shape,
   focal point, whatever the task's equivalent is. Lead with your recommendation and why. Scale
   the length to the complexity: a few sentences per approach for something simple, a short
   paragraph each for something involved.
4. **STOP for approval on which approach to take.** Do not compute a spec or touch the scene
   until your human partner picks one. Presenting the approaches and continuing in the same
   breath skips the gate — wait for an explicit choice. One approval checkpoint covers all the
   approaches together — don't seek approval section-by-section. **If they request changes
   instead of picking one:** revise the approaches (or add one) based on the feedback and
   re-present — don't move to step 5 until an approach is actually picked.
5. **Write and save the concrete build spec** for the approved approach to
   `docs/level-plans/YYYY-MM-DD-<name>.md` — exact positions, rotations, and asset paths,
   computed mathematically from the bounds gathered in step 1 — never guessed. See No
   Placeholders below. **Do not `git add`, commit, or push this file** — saving it to disk is as
   far as this skill goes; committing is a separate, explicit decision for your human partner to
   make.
6. **Dispatch a fresh subagent to review the saved file**, not a self-review. Give it the
   approved approach and the saved spec; have it check the same things a self-review would (every
   element of the approach present in the spec, no placeholders, no vague steps) with no memory
   of having written it — the same principle as `unity_validate_path` itself: an independent
   check catches what self-consistency can't. Fix any issues it reports, in place in the saved
   file.
7. **STOP — present the reviewed, saved spec and get a second, separate approval.** This is not
   the same gate as step 4: step 4 approved the *approach*, before any spec existed; this approves
   the *concrete spec* itself — the actual positions/rotations/assets about to be executed.
   Nothing executes until this second yes. **If they request changes:** revise the spec in place,
   re-run the subagent review (step 6), and present again — don't consider the skill done until
   an explicit yes is given on the current version of the file. The skill's job ends here.

## No Placeholders

Every item in the spec needs its actual transform. These are spec failures — never write them:
- "TBD", "place appropriately", "adjust as needed"
- "Similar to the one above" (write the actual values — the executor may not read in order)
- A position or rotation without a number behind it

## Common Mistakes

| Mistake | Why it's wrong |
|---|---|
| "This is simple, I'll just build it" | Simple means a short design, not no design — still stop for approval. |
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
