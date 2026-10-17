---
kit: Assets/Synty/PolygonCity/Prefabs
updated: 2026-10-16
---

# Synty PolygonCity

## Conventions
- 5 m grid unit — verified 2026-09-05
- Standard corner pivot: local bounds X∈[−5N,0], Z∈[−5N,0] for an N-cell object (pivot at the max-X/max-Z corner). Applies to roads, sidewalks, plaza panels, Shop_*, Apartment_*, Office* base/tower/roof — verified 2026-09-05, bounds
- Building front (door/overhang) is the local Z=0 face — verified 2026-09-05
- Always check `bounds.min/max` on a *new* prefab family before batch-placing; do not extrapolate the standard pivot — learned 2026-09-05 (Grass)

## Placement formula (footprint corner at (X0,Z0), N cells)
- yaw 0 (front +Z): pos = (X0+5N, y, Z0+5N)
- yaw 90 (front +X): pos = (X0+5N, y, Z0)
- yaw 180 (front −Z): pos = (X0, y, Z0)
- yaw 270 (front −X): pos = (X0, y, Z0+5N)
— verified 2026-09-05

## Exceptions
- `SM_Env_Grass_01`: bounds X∈[0,5], Z∈[−5,0] (mixed corner). At yaw 0 position X = X0, not X0+5N; Z still Z0+5N. Standard formula shifts every tile one cell east — verified 2026-09-05, 26 instances patched

## Scene
- `Environments/Custom/SM_Env_Skyline_01` is a ~476 m silhouette ring with no ground; pair with a large dark ground plane and set a skybox explicitly (project has none by default) — verified 2026-09-05
