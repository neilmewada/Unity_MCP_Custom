# Evaluation briefs

The exact text handed over in every run, for every condition. Paste it verbatim; don't add
hints. For the manual condition, read the same text and build it yourself.

Asset kit for all three: `Assets/Demo/Models`.

---

## L1 — Small path level

> Build a small tower-defence level in the open scene using only assets from
> `Assets/Demo/Models`. 9×9 grid, grass theme. One enemy spawn on the west edge, one exit on
> the east edge, connected by a single winding path with at least two turns. Fill the rest
> with ground, a few trees and rocks, and two tower spots. Add basic lighting.

---

## L2 — Branching route with a raised platform

> Build a tower-defence level in the open scene using only assets from `Assets/Demo/Models`.
> 12×12 grid, grass theme. One spawn on the south edge, one exit on the north edge. The path
> must split into two branches that rejoin before the exit, and one branch must climb onto a
> raised plateau and come back down. Include at least two chokepoints, three tower spots, and
> enough decoration that it doesn't look empty. Add lighting with a warm key light.

---

## L3 — Larger mixed level

> Build a complete tower-defence level in the open scene using only assets from
> `Assets/Demo/Models`. 16×14 grid, snow theme. Two spawns on different edges merging into
> one path that reaches a single exit. Include a raised area with ramps, a river crossed by a
> bridge, at least two chokepoints, four tower spots with weapons mounted, props clustered in
> groups, a focal landmark near the exit, fog and a full lighting setup. It should look
> finished enough to screenshot for a portfolio.

---

## Rules that apply to every run

- Same brief text, same kit, same Unity version, same machine.
- Empty scene (default `Main Camera` + `Directional Light` only) at the start of every run.
- Clock starts when the brief is sent (or when you start building, for manual); stops when
  the agent says it's done (or you do).
- Condition B: answer the planning questions honestly and briefly; approve the first
  reasonable approach and the first clean spec unless something is actually wrong. A
  rejection counts as an intervention.
- Afterwards: run `unity_validate_path` on the path group, eye-check the path, fill the run
  sheet row, save the transcript path and the final screenshot.
