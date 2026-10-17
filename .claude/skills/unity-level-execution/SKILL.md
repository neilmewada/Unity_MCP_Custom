---
name: unity-level-execution
description: Use when a level build spec in docs/level-plans/ has been approved and it's time to build it in the Unity scene.
---

# Unity Level Execution

## Overview

Build exactly what the approved spec says, check the result against real scene state, fix what
the check flags, and stop when you can't. The spec is the design — this skill never redesigns.

## When to Use

- An approved spec exists in `docs/level-plans/` and your human partner said to build it

**Not for**: building without a spec (use `unity-level-planning` first), or editing the design —
if the spec is wrong at the layout level, stop and go back to planning.

## The Process

1. **Read the spec.** Every row needs an asset path, position, rotation, and scale, and the file
   needs an execution order. Anything missing → stop and say what — don't fill it in yourself.
2. **Build in the spec's execution order**, one `unity_batch_instantiate` per group, parented
   under that group. Any existing object the spec refers to by name (a light, the camera) →
   look it up **now** with `unity_list_gameobjects(name=..., match="exact")` for its current
   instanceId. Never use an instanceId written in the spec file — they don't survive a domain
   reload.
3. **After the path group, and before placing anything else:** run `unity_validate_path` on
   the path group (check the spec's asset names before choosing `spawnNamePattern` /
   `exitNamePattern`). If it fails, for each flagged tile:
   - rotate it in 90° steps until its open edges face its path neighbours — one step will
     match if the tile type is right;
   - if no rotation works, the cell has the wrong tile type — pick the tile whose suffix has
     the needed edge set, destroy and replace;
   - if the failure names no tile (spawn can't reach any exit, orphaned exit, ambiguous
     neighbour) → structural; stop immediately.

   Re-validate. **Three attempts, then stop** and print the last failure list verbatim.
   Nothing after the path is placed until `passed: true`.
4. **After every other group:** `unity_hierarchy_tree` on the group — child count must equal
   the spec's count for that section. Short → place the missing rows from the spec. Then run
   `unity_validate_path` on that group too: it declares no edges, but it still catches any tile
   at a non-90° rotation or non-unit scale.
5. **Finish:** `unity_validate_path` on the path group once more, one screenshot for the
   artistic check, then ask your human partner to save the scene — the bridge can't. Report
   what was built, what was corrected, and the final validator result.

## Corrections go in the spec

Any tile you changed in step 3 or 4: update its row in the spec file to the value now in the
scene, and add one line under a `## Deviations` heading at the bottom, e.g.
`cell (5,2): rotY 180 → 90 — validator: E edge dangling`. The spec must describe what was
actually built. Do not `git add`, commit, or push — saving to disk is as far as this goes.

## Memory — write what the kit taught you

After the Deviations are recorded, go through them once more and ask of each: *is this a fact
about the kit, or about this level?* "cell (5,2) rotY → 90" is about the level — it stays in the
spec. "`tile-corner-square-N_W` actually opens N and W" is about the kit — it goes in
`docs/memory/kits/<asset folder with "/" → "__">.md` (create the file if it doesn't exist).
One bullet per fact, stating what is true at rotY 0, how it was verified (validator,
eye-check, user-confirmed) and today's date. Update the existing bullet if one covers the same
fact; delete one the run contradicted; flip an *assumed* bullet to verified if the run proved
it. Anything a tool did that surprised you goes in `docs/memory/tools.md` the same way. Never
write instance IDs, layouts, or unverified guesses — a wrong memory is worse than none.

## Stop, don't improvise

Stop and report — never substitute or guess — when:
- the spec pre-read finds a missing value
- `unity_find_assets` can't find an asset path the spec uses
- `unity_batch_instantiate` returns errors for any rows
- the validator reports a structural failure, or three fix attempts are used up

## Common Mistakes

| Mistake | Why it's wrong |
|---|---|
| Placing decoration/fill/towers before the path validates | A path problem found after 144 tiles is worse than after 29. The path gate is the whole point. |
| Trusting your own `batch_instantiate` calls as proof the scene is right | Tool history isn't scene state. Steps 3–5 read the scene back; that's the only evidence that counts. |
| Screenshot to check the path | Screenshots can't show whether two edges truly match. `unity_validate_path` is the check. |
| Using an instanceId from the spec file | Session-scoped; stale after any domain reload. Resolve by name at execution time. |
| Guessing a rotation fix instead of computing it | Rotate in 90° steps until the edges match the neighbours. There's exactly one answer. |
| Fixing the tile in the scene but not in the spec | Spec and scene now disagree, and the correction is lost for the next build. |
| Writing a level fact into memory ("cell (5,2) → 90") | Memory is for the kit. A cell fix is worthless on the next level and clutters the file. |
| Writing an unverified guess into memory | The next planner will trust it. Mark it *assumed* or don't write it. |
| "This tile is wrong, I'll redesign this corner" | That's planning. Stop and go back — this skill never changes the layout. |
| Keeping going after a batch error, with a substitute asset | Silent drift from the spec. Report the rows and stop. |

## Output

The level built in the scene as the spec describes it, the spec file updated with any
corrections under `## Deviations`, a passing `unity_validate_path` result on the path group,
and a scene the user has been asked to save.
