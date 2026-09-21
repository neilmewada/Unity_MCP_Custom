# Evaluation

**Question:** Does the agentic workflow (validator + self-correction + memory) build correct
levels faster and with less human effort than the agent without it, and than a person by hand?

## Conditions

| | What runs |
|---|---|
| **A0** — agent, no workflow | Plain Claude + MCP tools, CLAUDE.md, screenshot-based checking. The "before". |
| **A2** — agent, full workflow | `unity-level-planning` + `unity-level-execution`, `unity_validate_path`, self-correction. |
| **M** — manual | One person builds the level by hand in the Unity editor, timed. |

**A0 setup.** The "before" is the project as it was at commit `30ecdae`, before the validator
and skills existed. Its CLAUDE.md is frozen at `docs/eval/CLAUDE.baseline.md`. For an A0 run,
both of these must be true, or the run is contaminated:

1. `CLAUDE.md` is replaced by `docs/eval/CLAUDE.baseline.md`
2. `.claude/skills/` is absent (skills auto-trigger regardless of CLAUDE.md)

The bridge and MCP tools are unchanged — A0 simply isn't told the validator exists. Restore
both before any A2 run.

## Tasks

Three briefs, same input for every condition. A brief is what a designer would hand over: size,
theme, spawn/exit count, one or two constraints — not a spec.

| Task | Brief |
|---|---|
| **T1** small | 9×9, one spawn, one exit, grass theme |
| **T2** medium | 12×12, two spawns merging into one exit |
| **T3** large | 12×12, one spawn, path must cross a river via a bridge |

## Runs

- A0 × 3 tasks × 2 repeats = 6
- A2 × 3 tasks × 2 repeats = 6
- M × 3 tasks × 1 = 3
- **Memory check:** after the memory system exists, rerun A2 on T2 once — does the second run
  need fewer corrections than the first?

**16 runs total.**

## Metrics (per run)

1. **Correct** — final scene passes `unity_validate_path` *and* a human eye-check of the path
   (the validator cannot catch a systematically mislabeled kit; a person can). Yes/no.
2. **Time** — wall-clock, brief handed over → "done" declared.
3. **Interventions** — number of times a human had to step in: escalations, answers to
   questions beyond the planning gates, manual fixes made afterwards.

Plus one line of honest notes on how the level looks. No rating panel.

## Run sheet

One row per run:

| Run | Condition | Task | Repeat | Start | End | Time (min) | Validator pass | Eye-check pass | Interventions | Notes |
|---|---|---|---|---|---|---|---|---|---|---|

Filled in by hand. The skills record nothing themselves.

## Headline result

> With the workflow: X/6 correct, avg Y min, Z interventions.
> Without: X/6 correct, avg Y min, Z interventions.
> By hand: X/3 correct, avg Y min.

## Limitations (state these in the report)

- Small n: 16 runs, one human builder.
- One tile kit, one genre (tower defence).
- The validator checks self-consistency against tile labels, not ground truth — hence the
  eye-check.
- Model output is nondeterministic; two repeats show variance, not a distribution.
