---
kit: Assets/Demo/KayKit_City_Builder/Assets/fbx
updated: 2026-10-16
---

# KayKit City Builder

## Buildings
- `building_A`..`building_H` (and `_withoutBase`): front/entrance faces local +Z at rotY 0. Face +Z → 0, −Z → 180, −X → 270 — verified 2026-09-04, user eye-check on a 5×5 block
- Face +X → rotY 90 — assumed by the clockwise rule, not yet confirmed on a known-good lot

## Roads
- All road tiles (`road_straight`, `road_junction`, …) are 2×2 units, top surface y≈0.1 — verified 2026-09-04
- `road_straight` runs along local Z (N–S) at rotY 0; rotate 90 for E–W — verified 2026-09-04
