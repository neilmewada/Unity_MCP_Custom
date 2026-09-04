# Project Direction — Unity MCP Custom

Working notes from an advisor-framing discussion (2026-09-03). Advisor knows AI/agentic
systems, not Unity/gaming, and evaluates master's projects on: **(1) problem, (2) technical
contribution, (3) evaluation/validation**. Current project was assessed as bachelor's-level —
this doc reframes it to hit that bar without abandoning the existing Unity/MCP infrastructure.

## Why the current framing reads as bachelor's-level

"Hook an LLM agent up to Unity via MCP and have it place assets to build a level" demonstrates
that something *works*. It doesn't state an open problem, doesn't produce a reusable method, and
has no evaluation against a baseline. That's the gap to close.

The concrete symptom that exposed this: Claude, acting as the agent, mis-rotates tile-kit
prefabs (e.g. path corner tiles) because the only tools available are generic, reflection-style
primitives (`set_transform`, `find_assets` + AABB bounds). Bounding boxes describe size, not
orientation semantics — a corner tile's bounds are identical at 0°/90°/180°/270°, so the agent
has no way to determine or verify which way a socket/opening faces. That's a diagnosable
instance of a known problem, not a one-off bug.

## Problem statement

LLM agents reliably fail at tasks requiring precise, continuous spatial/geometric reasoning
when given only generic, reflection-style action APIs. This is the same grounding failure
documented in computer-use agents (misclicking screen coordinates), GUI agents, and robotic
manipulation agents (misjudging grasp pose) — but there is comparatively little work on **how
tool/API design itself affects grounding reliability** for spatially-embodied agents, as opposed
to just scaling the underlying model. Game-engine level editing is a cheap, fully-instrumented,
ground-truth-checkable testbed for studying this.

## Technical contribution

Not "a tower defense level" — a **tool-abstraction methodology**, implemented as reusable MCP
tools, that:

1. **Moves precise geometric computation out of the LLM and into deterministic code.**
   Semantic/relational primitives (socket-aware placement, grid-based layout tools) replace raw
   transform setters, so the agent expresses *intent* ("path goes N, N, E, E, S") and the bridge
   computes the correct prefab + rotation from authored socket metadata.
2. **Closes the feedback loop.** A `validate_connectivity`-style tool gives the agent a
   structured pass/fail + error location, enabling autonomous self-correction instead of relying
   on a human eyeballing a screenshot. This is the part that is "agentic" in the strict sense:
   perceive → act → observe → repair, without a human in the per-action loop.

The contribution is the *design pattern and its implementation* — something transferable to
other agent-in-environment setups, not just this scene.

## Evaluation plan

Controlled comparison on a fixed suite of level-design tasks:

- **Baseline**: generic tools only (current `set_transform`, `find_assets`+bounds).
- **Treatment**: semantic/socket tools + closed-loop verification.
- **Metrics**: placement/connectivity accuracy, tool-calls or tokens per successful task, rate
  of autonomous self-correction vs. required human intervention.

Without this comparison the project is an artifact; with it, it's a result.

## Positioning / related work

Frame as extending, not duplicating:

- **Voyager** (LLM agent autonomously building skills in Minecraft) — agent-in-a-rich-environment
  precedent.
- **Computer-use / GUI-agent benchmarks** (WebArena, OSWorld) — same grounding-failure category
  (imprecise action in continuous space), different domain.
- This project's niche: 3D spatial tool-design for embodied agents, a narrower and less
  picked-over corner of that space.

## Immediate next steps

1. Author socket/connector metadata on tile prefabs (one-time, human or scripted pass) —
   direction empty children or a small enum component per tile.
2. Add `unity_place_path` / `unity_place_grid` tool(s): C#-side socket resolution computes
   prefab + rotation; Claude supplies only grid/direction intent.
3. Add `unity_validate_connectivity` (or similar) returning structured mismatch data.
4. Define the fixed task suite and metrics before building more levels, so baseline numbers can
   be captured on the *current* generic-tool pipeline for comparison.
5. Draft the problem/contribution/evaluation framing above into the actual project proposal /
   thesis document once the advisor confirms this direction.

## Open question

Whether to keep tower defense as the demonstration genre or pick a task suite independent of
any specific game genre. Current lean: keep tower defense — it's grid-shaped by nature and the
existing tile-kit failure case is already a concrete, reproducible instance of the problem — but
this isn't load-bearing for the research framing above, which is genre-agnostic.
