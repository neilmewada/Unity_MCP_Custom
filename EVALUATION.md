# Evaluation

**Question:** Does the agentic workflow (validator + self-correction + memory) build correct
levels faster and with less human effort than the agent without it, and than a person by hand?

- **RQ1** — Does the workflow produce correct levels more often than the same agent without it?
- **RQ2** — Does it reduce developer interventions and time to a finished level?
- **RQ3** — How does it compare with a developer building the same level by hand?

## Conditions

| | What runs |
|---|---|
| **A** — agent, no workflow | Same model, same MCP tools. No planning skill, no approval gates, no independent review, no validator-driven correction, no memory. The validator tool exists but the agent is not told about it. |
| **B** — agent, full workflow | `unity-level-planning` + `unity-level-execution`, `unity_validate_path`, bounded self-correction, project memory. |
| **C** — manual | One person builds the level by hand in the Unity editor, timed. |

**Condition A setup.** The project as it was at commit `30ecdae`, before the validator and
skills existed. Its CLAUDE.md is frozen at `docs/eval/CLAUDE.baseline.md`. For an A run, all
three must be true, or the run is contaminated:

1. `CLAUDE.md` is replaced by `docs/eval/CLAUDE.baseline.md`
2. `.claude/skills/` is absent (skills auto-trigger regardless of CLAUDE.md)
3. `docs/memory/` is absent

Restore all three before any B run.

## Tasks

Three briefs, same text for every condition. A brief is what a designer would hand over —
size, theme, spawn/exit count, one or two constraints — not a spec.

| Task | Brief | Exercises |
|---|---|---|
| **L1** | Small path level, 9×9, one spawn, one exit, grass theme | straights, corners, start/end |
| **L2** | Branching route with a raised platform, 12×12, one spawn, one exit, the path must climb onto and off a plateau | junctions, ramps, elevation corners — the validator's mesh-grounded checks |
| **L3** | Larger mixed level, 16×14, snow theme, two spawns merging into one exit, plateau with ramps, river with bridge, mounted towers, props, fog and full lighting | everything |

## Runs

- A × 3 tasks × 2 repeats = 6
- B × 3 tasks × 2 repeats = 6
- C × 3 tasks × 1 = 3
- **Memory check:** B on L2 once more with `docs/memory/` hidden (build 1, empty memory),
  then once with it restored (build 2, populated) — does build 2 need fewer corrections?

**17 runs total.** Agent run order doesn't matter (fresh context each time). Do each manual
build *before* watching the agent build the same brief, so the layout isn't copied.

## Metrics

### Recorded per run, by hand (the run sheet)

1. **Correct** — `unity_validate_path` passes on the final scene **and** a human eye-check of
   the path passes. Both recorded; "correct" means both. (The validator can't catch a
   systematically mislabelled kit; a person can.)
2. **Time** — wall-clock, brief handed over → "done" declared. For B this includes the gates;
   the time spent waiting at the two gates is also noted separately.
3. **Interventions** — every developer action beyond the two planned approvals: a rejection
   or revision request at a gate, a corrective prompt, a manual fix afterwards, a re-request.
   An approval is a gate, not an intervention. n/a for C.

Plus one line of honest notes on how the level looks.

### Derived afterwards, from the transcript and the spec's `## Deviations` section

4. **First-pass validation rate** — share of runs where the first `unity_validate_path` passed
5. **Corrections per level** — rotate/replace actions on *path tiles* in response to a
   validator failure (= path-related Deviations lines). Rotation/scale flags on standalone
   props (`detail-*`) are intentional variation and are **not** corrections.
6. **Fixed within 3 attempts** — share of correctable failures that were
7. **Structural stops** — times the loop correctly halted for the developer
8. **Tool calls per level** — counted from the Claude Code transcript (`~/.claude/projects/…/*.jsonl`)

Nothing in the skills records anything; keep every run's transcript path, final screenshot,
and validator output.

## Run sheet

| Run | Cond | Task | Rep | Start | End | Min | Gate wait | Validator | Eye-check | Interventions | Notes |
|---|---|---|---|---|---|---|---|---|---|---|---|

## Results tables (report §7.5)

**Overall, per condition** — correct %, first-pass %, mean time, mean interventions, tool calls.
Report mean and range (two repeats — no standard deviation).

**Per task** — same columns by L1/L2/L3, so the manual-vs-workflow gap can be compared across
level size.

**Correction loop, per task (B only)** — first-pass %, corrections per level, fixed within 3,
structural stops.

**Memory** — build 1 (empty) vs build 2 (populated): first-pass, corrections, repeated mistakes.

## Limitations (state these in the report)

- Small n: 17 runs, one human builder, one asset kit, one genre.
- The validator is both the correction signal and the scoring tool; the eye-check on every
  run reduces this but does not remove it.
- Model output is nondeterministic; two repeats show variance, not a distribution.
- Validation covers structure only — not fun, difficulty, mood or composition.
