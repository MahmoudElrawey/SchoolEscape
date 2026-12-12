# LEVEL UPDATE – STAGE 1 HANDOFF (Level 2 added)

## Starting point
The finished single-level School Escape game (Stage 4 of the original project, `SchoolEscape_Stage4_Final.zip`). Level 1 layout and behaviour are unchanged.

## What was changed (all in `SchoolEscape/Program.cs`)
1. **New class `LevelConfig`** (data only): `Number`, `StudentStart`, `SupervisorStart`, `SupervisorSpeed`, and `Vector2[]` lists `Desks`, `TrashBins`, `RecyclingBins`, `Benches`, `WetFloorSigns`. `LevelConfig.All` = array of levels. Level 1 holds exactly the values that used to be hard-coded; Level 2 is new.
2. **`GameManager`**: new property `Level`, `LoadLevel(int index)` (loads a config, rebuilds obstacles, resets), `Reset()` now restarts the CURRENT level using `Level.StudentStart`, `Level.SupervisorStart`, `Level.SupervisorSpeed`. `BuildObstacles()` now builds the collision boxes from the level data (fixed lockers/plants + loops over the level lists) – it replaced the hard-coded lists.
3. **`Player.Reset(Vector2 start)` / `Supervisor.Reset(Vector2 start)`**: start position is a parameter now.
4. **`SchoolScene.Draw`**: desks, bins, bench and wet-floor signs are drawn with `foreach` loops over the level data, using the existing `DrawDeskWithChair`, `DrawTrashBin`, `DrawBench`, `DrawWetFloorSign` (no new drawing functions).
5. **HUD**: shows "LEVEL n"; the controls hint moved right to make room.
6. **TEMPORARY test keys**: `GameInput.LevelKey`, keys **1** / **2** call `LoadLevel`. Marked `TEMPORARY` in the code; Stage 3 should replace them with real progression and remove them.

## Level 2 design
- 6 desks in three vertical "gates" (x = 400, 780, 1120) with ~100-unit gaps, plus one desk at (1300, 590).
- Extra obstacles from existing types: 2 wet-floor signs (600,250) and (950,470), 1 extra grey bin (1280,420). Bench and other bins as Level 1.
- Supervisor: speed 240 (Level 1: 225), starts at (330, 600) (closer to the student than in Level 1). Student start unchanged (165, 235) because the START zone is a fixed drawing.
- Fairness checks (see below): exit mat free, every gap ≥ 56 units (supervisor needs 42), exit reachable for both circle sizes.

## Code duplication avoided
No new classes except the data class `LevelConfig`. No per-level Student/Supervisor/Obstacle/draw/collision/movement code. Net effect: Level 1 data now lives in one place (previously duplicated in the draw code and the collision code).

## Preserved
All previous features: primitives, DrawLine/DrawCircle/DrawEllipse, vertex colours and shaders (unchanged files), transformation matrices, deltaTime animation, controls, collision, sprint/stamina, chase AI, timer, game states, restart (Space), HUD. Shader files were not touched.

## Testing / verification actually performed
- **NOT built or run**: no .NET SDK or GPU in the authoring environment. The C# was reviewed by reading (brace balance, call sites of the changed `Reset` signatures, no leftover hard-coded level data).
- **Geometry check (Python, `docs/tools/check_levels.py`)**, using the same box sizes/radii as the C# code: both levels have free start positions, no overlapping obstacles, the exit mat is free, and the exit is reachable (shortest path ≈ 1432 units in Level 1, ≈ 1441 in Level 2, for both radii 18 and 21).
- **Balance estimate (Python port of the chase logic, NOT the C# code)**: a bot walking the shortest path wins both levels, but the closest the supervisor gets is ≈ 307 units in Level 1 versus ≈ 89 units in Level 2 (catch distance ≈ 33) when never sprinting, so Level 2 is clearly tighter yet still winnable; sprinting widens the margin. A human taking a less perfect route can be caught. Real play-testing is still required.

## Remaining
- **Stage 2:** Level 3 (config data only: harder layout, supervisor a bit faster, possibly adjusted stamina balance).
- **Stage 3:** level progression (Space to continue after "LEVEL n COMPLETED", final "YOU ESCAPED THE SCHOOL!" screen, restart current level after losing, remove temporary keys), final review, README/report/checklist updates, final ZIP, screenshots if possible.

Approval phrase for the next step: **"Start Stage 2"**.
