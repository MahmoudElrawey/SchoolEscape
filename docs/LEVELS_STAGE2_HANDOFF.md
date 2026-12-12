# LEVEL UPDATE – STAGE 2 HANDOFF (Level 3 added)

Read `docs/LEVELS_STAGE1_HANDOFF.md` first (LevelConfig, GameManager.LoadLevel, etc.). Everything described there is unchanged.

## What was changed in Stage 2 (all in `SchoolEscape/Program.cs` unless noted)
1. **`LevelConfig.All`** got a third entry, **Level 3** (data only):
   - Desks (7): (360,470) (360,280) (700,590) (700,380) (1040,500) (1040,310) (1260,440)
   - Trash bins: (1440,640) (1150,600) (560,320); recycling bins: none
   - Benches: (300,70) (500,70) (1000,70); wet-floor signs: (540,230) (860,470) (880,250)
   - Student start (165,235) (fixed START zone); supervisor start **(560,470)**; supervisor speed **250**
2. **TEMPORARY test key 3** loads Level 3 (`GameInput.LevelKey`, one extra ternary in `OnUpdateFrame`). Keys 1/2/3 are to be removed in Stage 3.
3. README: level table extended with Level 3. `docs/tools/` updated (`lvl_lib.py`, `eval_levels.py`; run `python eval_levels.py`) to include Level 3.
No new classes, no new drawing/collision/movement code, no shader changes. Sprint/stamina code and constants are unchanged (see "Stamina balance").

## Level 3 vs Level 2
| | Level 2 | Level 3 |
|---|---|---|
| Desks / benches / bins / signs | 6 / 1 / 4 / 2 | 7 / 3 / 3 / 3 |
| Desk gates | ~100-unit gaps | 70-90-unit gaps, plus a desk 70 units in front of the exit mat (detour for the last stretch) |
| Supervisor speed | 240 | 250 |
| Supervisor start | (330,600), behind/above the student | (560,470), in the middle of the corridor, cutting the route |
| Needs sprint? | No (a bot that never sprints still wins, closest approach ≈ 89) | Yes (a bot that never sprints is caught after ≈ 4.6 s; sprinting wins) |

## Fairness checks (Python, same box sizes/radii as the C# code; `docs/tools/`)
- Start positions are free, no obstacle boxes overlap, the exit mat is free, the exit is reachable for radius 18 (student) and 21 (supervisor): shortest path ≈ 1461 units.
- Every gap between obstacles is ≥ 46 units (supervisor needs 42, student 36); the only tighter pair is the existing corner plant / locker pair, which is closed in every level.
- Chase estimate with a bot that follows the shortest route (Python port of the AI, NOT the C# code):
  - never sprint → caught at ≈ 4.6 s
  - sprint only when the supervisor is within 250 units → wins, closest approach ≈ 124
  - sprint only within 180 → wins, closest ≈ 115
  - always sprint → wins, closest ≈ 204 (finishes ≈ 5.0 s)
  The margin means the level needs sprinting but is not impossible; a human on a less perfect route has less margin, so **real play-testing is needed**. If it feels too hard, lower `SupervisorSpeed` (e.g. 245; a bot still wins at 255) or move `SupervisorStart` back, e.g. to (500,470)→(440,470) region; if too easy, raise the speed.
- Honest note: a wide route still exists in Level 3 (the bot's best route keeps ≥ 48 units of clearance, about the same as Level 2), so the extra difficulty comes mainly from the supervisor's position/speed and the extra obstacles rather than from a single very narrow corridor.

## Stamina balance
No change was needed: sprint lasts ≈ 3.3 s from full stamina (enough for the critical stretch in the bot test) and recovery is 18/s. If play-testing shows Level 3 is too hard, a per-level stamina setting could be added to `LevelConfig`, but it was not added to keep the code minimal.

## Testing / verification actually performed
- **Not built or run** (no .NET SDK / GPU in the authoring environment). C# reviewed by reading (brace balance, 3 levels present).
- Geometry and balance checks as listed above (Python only).

## Preserved
Level 1 and Level 2 data unchanged; all original features (primitives, shapes, vertex colours/shaders, matrices, deltaTime animation, controls, collision, sprint/stamina, chase AI, timer, states, restart, HUD).

## Remaining (Stage 3)
Level progression: after a win show "LEVEL n COMPLETED" and Space loads the next level; after Level 3 show "YOU ESCAPED THE SCHOOL!"; Space after losing restarts the CURRENT level (already the behaviour of `Reset()`); remove the temporary 1/2/3 keys; final review, README/report/checklist updates, final ZIP, screenshots only if the game can be run.

Approval phrase for the next step: **"Start Stage 3"**.
