# Agentic Workflow Design

The full loop: **Plan → Act → Observe → Decide → Memory**.

## Plan

Before touching the scene:
- Discover available tile assets and their bounds/declared edges (`unity_find_assets`).
- Check what's already in the scene (`unity_list_gameobjects`).
- Reason in text about the overall structure — grid size, path shape, zones, focal point.
- Check memory for any tile's already-known correct rotation.
- Compute the full position+rotation list mathematically before issuing any placement call.

Plan mostly happens once per task, except the memory-lookup step, which effectively re-runs in
miniature every time Decide triggers a retry on a specific tile.

## Act

Place things. Unchanged from day one — the agent still reasons/guesses at rotation itself, using
the existing generic tools (`unity_batch_instantiate`, `unity_instantiate_prefab`,
`unity_set_transform`). No deterministic resolver, no hand-authored rules — that was deliberately
dropped early in the project.

## Observe — built and battle-tested

`unity_validate_path`. Checks structural correctness, not appearance:
- Edge-to-edge connectivity via real bounds (not a fixed grid size assumption).
- Non-90° rotation, flagged directly.
- Non-1:1:1 scale, flagged directly.
- Reachability from every spawn to some exit; orphaned exits caught too.
- Ignores anything without a real prefab link (background/decoration never produces false
  positives) — a structural check, not name matching.

Returns structured pass/fail, not a screenshot.

## Decide — not built yet (Deliverable #2)

When Observe flags something, the agent should autonomously retry just the flagged tile(s) and
re-check. Every fix so far has been done by a human spotting the problem and correcting it by
hand — that manual loop is what Decide needs to automate.

## Memory — not built yet (Deliverable #3)

A persistent `{prefab, desired edges} → correct rotation` lookup, written whenever a placement is
validated correct, checked during Plan before the agent guesses again.

## Where things stand

Plan and Act already existed in some form before this project. Observe is the one fully new,
proven piece. Decide and Memory are what's still missing before this is genuinely an autonomous
agentic workflow rather than a good validator operated by hand.

## Related work

The loop mirrors a sibling project's (same team) **Read → Act → Verify → Fix** loop for a
context-aware Unity coding agent — same pattern (act, then check against real structure, then
correct), applied here to spatial tile placement instead of code compilation.
