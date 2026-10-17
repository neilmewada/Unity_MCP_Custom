# Tower Defense Guidelines

Genre-specific guidance for tower-defense levels. Read this only when the level being built is
a tower-defense level; it does not apply to other genres.

- **Path first, towers second.** Always lay the enemy path before placing anything else — everything else is designed around it
- **Validate before proceeding.** After placing (or correcting) path tiles, call `unity_validate_path` on the path group and get `passed: true` before placing towers, props, or anything else. Do not rely on a screenshot to judge connectivity.
- **Tower placement zones** should have clear sightlines to multiple path segments — use bounds to verify coverage
- **Enemy spawn and exit points** must be visually distinct from the rest of the level (different material, landmark prop)
- **Chokepoints** (narrow path segments) are the most interesting tower placement spots — design at least 2 per level
- **Elevation advantage** — towers on raised platforms feel more powerful and look more interesting than flat placement
- **Leave breathing room** — players need to read the path clearly at a glance. Don't clutter the path edges with tall props
