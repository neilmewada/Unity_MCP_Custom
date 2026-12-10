# Level Spec Reviewer Prompt Template

Use this template when dispatching the step-6 review subagent.

**Purpose:** Verify the saved build spec is complete, matches the approved approach, is
geometrically sound, and can be executed without guessing.

**Dispatch after:** The spec file is written to `docs/level-plans/`. Dispatch as
`general-purpose`, never `fork` — the reviewer must have no memory of writing the spec.

## Before dispatching: fill in every slot

A cold subagent has no project context. The review is only as good as what you hand it, so
populate all of these — don't leave a slot as a reference to "the file":

| Slot | What goes in it |
|---|---|
| `[SPEC_FILE_PATH]` | Absolute path to the saved spec. |
| `[APPROVED_DESIGN]` | The full approved approach, **inline as a bullet list** — grid size and axis conventions, every structural element, every stated constraint (spawn count and edges, required crossings, chokepoints, focal point, etc.). Not "see the file." |
| `[TILE_RULES]` | The rotation legend (axis-to-direction mapping, rotation direction) and the verified facts from the kit's memory file (`docs/memory/kits/…`) that the spec relies on, then **every tile type the spec actually uses** with its open edges at rotY 0 (from its name suffix). Only the tiles in use — not the whole kit. Hand the reviewer the facts inline; don't point it at a file to go find them. Include any *assumed* memory bullet the spec depends on, marked as such, so the reviewer can flag the dependency. |
| `[ASSET_FACTS]` | Real numbers for anything where exact values matter — e.g. heights of each stacked piece from `unity_find_assets(includeSize=True)` bounds, the fill-tile top surface height. The reviewer checks arithmetic against these. |
| `[GRID_SIZE]` | e.g. "12x12 = 144 cells, x 0..11 west→east, z 0..11 south→north, one tile = one unit." |
| `[DOMAIN_CHECKS]` | Any continuity checks specific to this level beyond the path — e.g. "river: every river tile's water edges must face another river tile, the bridge's water axis, or the map edge." Write "none" if there are none. |

```
Subagent (general-purpose):
  description: "Review level build spec"
  prompt: |
    You are reviewing a level build spec that someone else wrote. Read it cold and report
    problems. Do NOT edit any files.

    **Spec to review:** [SPEC_FILE_PATH]

    **The approved design the spec must implement, in full:**
    [APPROVED_DESIGN]

    **Grid:** [GRID_SIZE]

    **Tile rules — verify rotations mathematically against these:**
    [TILE_RULES]

    **Asset facts — verify any heights/offsets against these true values:**
    [ASSET_FACTS]

    ## Check and report on each of these

    1. **Design coverage.** Every element of the approved design is present in the spec, and
       nothing was silently dropped or added.
    2. **No placeholders.** No "TBD", "adjust as needed", "scatter some", "similar to above",
       and no item lacking a concrete position, rotation, and asset path.
    3. **Path connectivity pre-flight.** For every path tile, rotate its suffix edges by its
       rotY and confirm each open edge faces a neighbouring path tile whose matching opposite
       edge is also open, and no open edge faces a non-path cell. Confirm every spawn reaches an
       exit. Actually do the math for every tile; list any error with its cell.
    4. **Cell coverage.** All sections together must cover every cell of the grid exactly once —
       no cell listed twice across path/obstacle/decoration/fill, none missing. Count them.
    5. **Placement validity.** Every prop and tower sits on a cell that allows it (a plain fill
       cell — not path, not obstacle, not full-tile decoration, not any cell the map reserves).
       Round each position to its cell and check it against the map and the tables; check any
       "Cell" column matches its position.
    6. **Stacking arithmetic.** Anything placed on top of something else — a weapon on a tower,
       a tower on fill — has a y that equals the true height of what's below it, per the asset
       facts. Flag any mismatch with the numbers.
    7. **Grid tile invariants.** Every grid tile (path, obstacle, fill, full-tile decoration) is
       at rotY exactly 0/90/180/270 and scale exactly 1. Flag any that isn't.
    8. **Domain checks:** [DOMAIN_CHECKS]
    9. **Internal consistency.** The ASCII map and the tables agree with each other.

    ## Calibration

    Only flag issues that would cause a wrong or broken build, or force the executor to guess.
    A missing transform, a dropped constraint, a connectivity break, an off-grid rotation, a
    wrong stacking height, an asset from the wrong kit — those are issues. Wording, formatting,
    and "could be more detailed" are not. Approve unless there are serious gaps.

    ## Output Format

    ## Spec Review

    **Status:** Approved | Issues Found

    **Findings**, one line per check above — if an item checks out, say so in one line; if not:
    - [check #] [cell or line]: [what's wrong] - [why it matters for the build]

    **Recommendations (advisory, do not block approval):**
    - [suggestions]
```

**Reviewer returns:** Status, Findings, Recommendations. The dispatching agent fixes every
listed Issue in place; Recommendations are optional.

**One rule about check #3:** a clean connectivity pre-flight is *not* proof the level is
connected. The reviewer is an LLM doing rotation arithmetic across many cells, and it will
make slips. It catches obvious plan errors cheaply, before any tool calls are spent placing
tiles — that's its job. `unity_validate_path` on the actually-placed scene remains the
authoritative check, and must still be run after execution regardless of what this review said.
