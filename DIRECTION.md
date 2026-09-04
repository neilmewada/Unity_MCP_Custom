# Project Direction

**Pitch title (verbal, not the report title):** Agentic Workflow & Systems for Game Developers

## Problem

LLM agents are unreliable at spatial/tool-use tasks when tools expose only raw geometry
(position, size) instead of relational meaning (how a piece connects/faces/aligns). The agent
guesses and guesses wrong — same grounding failure seen in computer-use and GUI agents. That
defeats the point of automation if a human has to keep correcting it.

## Technical Contribution

Map the fix onto the standard agent loop — this is the actual scope of the build:

| Stage | Currently | Contribution |
|---|---|---|
| Plan | Text reasoning from asset bounds | unchanged |
| Act | Generic tools force the agent to guess rotation/orientation | Semantic tool schema (sockets for modular kits, relational constraints — facing/clearance/alignment — for freeform assets) |
| Observe | A screenshot the agent visually judges | Structured validator output (pass/fail + location, not a picture) |
| Decide | Nothing — errors go unnoticed or get manually fixed | Autonomous self-correction: re-act on flagged failures, re-check |
| Memory | None — same mistake every session | Persist agent corrections; reuse on future attempts |

## Scope

Level design / spatial placement is the **demonstration domain**, not the limit of the title.
The loop above is domain-agnostic in principle; only spatial placement is built and evaluated
here. Other agentic game-dev tasks (code gen, balancing, testing) are future work, not deliverables.

## Evaluation

Three arms, same fixed task suite:

1. Manual (human baseline)
2. AI + generic tools (current pipeline)
3. AI + semantic tools + validator + memory (contribution)

- **Primary**: 2 vs. 3 — placement/connectivity accuracy, corrections needed, tool-calls per success. Isolates the contribution.
- **Secondary/motivating**: 3 vs. 1 — speed and quality vs. manual. The payoff, not the proof.
- **Generality check**: run 2 vs. 3 on two structurally different task types — a modular tile kit (sockets) and a freeform asset set (relational constraints) — not two games.
- **Memory check**: error rate across repeated attempts/sessions, with vs. without persisted corrections — a learning curve, not just a bar chart.

## Related work anchors

- Wave Function Collapse / constraint-based tile synthesis — the deterministic matching problem is known; the contribution is agent-directed + self-verifying, not the algorithm itself.
- Voyager — LLM agent with a persistent skill/memory library, same shape as the Memory row above.
- Computer-use / GUI-agent benchmarks (WebArena, OSWorld) — same grounding-failure category, different domain.

## Timeline (8 two-week deliverables)

| # | Weeks | Deliverable |
|---|---|---|
| 1 | 1–2 | Problem + related work + finalized evaluation design (this doc, advisor-reviewed) |
| 2 | 3–4 | Baseline data: current pipeline instrumented, run on tile-path task |
| 3 | 5–6 | Socket schema + docking-based resolver tool (task 1, size-agnostic) |
| 4 | 7–8 | Validator + self-repair loop; first ablation result (task 1) |
| 5 | 9–10 | Relational-constraint schema + resolver for freeform asset set (task 2) |
| 6 | 11–12 | Validator + ablation result (task 2); cross-task comparison |
| 7 | 13–14 | Manual baseline run; full 3-arm dataset across both tasks |
| 8 | 15–16 | Write-up, results, limitations/future work, presentation |
