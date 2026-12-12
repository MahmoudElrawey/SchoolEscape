# LEVEL UPDATE – STAGE 3 HANDOFF (automatic progression + final integration)

## The actual problem
`LoadLevel()` existed and was correct (it clears the obstacles, rebuilds them from the level data, applies start positions and supervisor speed; `SchoolScene.Draw` draws from `game.Level`), **but nothing in normal play ever called it for Level 2 or 3.** It was called only (a) once in the `GameManager` constructor with index 0 and (b) by the temporary test keys 1/2/3. Reaching the exit just set `State = Won` ("YOU ESCAPED!") and Space restarted the SAME level, so a normal run always showed Level 1 only. There was no overwrite or stale-obstacle bug in the loader itself.

Checked against your list: level number/config are loaded and the data is used by drawing, collision, start positions and supervisor speed; the exit is the same fixed door in all levels (no per-level exit data needed); obstacles are cleared at the start of `BuildObstacles()` so nothing accumulates; the blocking factor was the missing trigger (win → Won state).

## The fix (all in `SchoolEscape/Program.cs`)
- `GameManager.Update`: when the student reaches the exit and `LevelIndex < 2`, it calls `LoadLevel(LevelIndex + 1)` at once (no pause, no key). Both characters return to their start positions in the same call, so the exit check cannot trigger twice, and the code returns through the same `if` branch (no skipping a level). After Level 3 (`LevelIndex == 2`) it sets `GameState.Won` = final victory. There is no Level 4 and no loop back to Level 1.
- New in `GameManager`: `LevelIndex`, `BannerTimer`, `CompletedLevel`, `TotalTime` (sum of finished level times + current; failed attempts are not counted).
- Short "LEVEL n COMPLETED" banner (2.5 s, fades) drawn at the top of the next level while it is already running; no input needed.
- Final victory screen (`DrawHud`): "YOU ESCAPED THE SCHOOL!", "ALL 3 LEVELS COMPLETED", "TOTAL TIME x S"; no restart prompt, nothing restarts automatically.
- Losing: "CAUGHT!" + level number + survival time + "PRESS SPACE TO RESTART LEVEL". `Reset()` reloads the CURRENT level's data (position, supervisor speed, stamina, timer, animation/AI state, banner) and never changes `LevelIndex`. Space does nothing after the final victory and nothing between levels.
- Removed the temporary 1/2/3 test keys (`GameInput.LevelKey`).
- Docs: README (levels, progression, controls, rules), checklists.

## Files changed
`SchoolEscape/Program.cs`, `README.md`, `docs/IMPLEMENTATION_CHECKLIST.md`, `docs/CREATIVITY_AND_BONUS_CHECKLIST.md`, `docs/LEVELS_STAGE3_HANDOFF.md` (new), `docs/School_Escape_Project_Report.pdf` (regenerated). Shaders and the `.csproj` are unchanged.

## Preserved
Student/Supervisor/Obstacle classes, all drawing functions and primitives, vertex colours and shaders, transformation matrices, deltaTime animation, keyboard controls, collision, sprint/stamina, chase AI, timer, game states, the three level configurations (unchanged).

## Testing status (honest)
- **Not built or run** by the author of this change: no .NET SDK or GPU in the authoring environment. The user reported running the previous stages, which is how the missing-progression problem was noticed; this Stage 3 code has not been run by anyone yet.
- Done by reading: brace balance, no remaining references to the removed test keys, the progression/restart flow traced by hand (Level 1 → 2 → 3 → Won; Lost → `Reset()` of the same level).
- Earlier Python geometry/balance checks of the three layouts (see `docs/tools/`) are still valid (layouts unchanged), but they do not test the C# code.

## Things to verify when you run it
1. Reaching the exit in Level 1 immediately shows Level 2's layout (more desks, zig-zag gates), HUD "LEVEL 2", and the "LEVEL 1 COMPLETED" banner; same for Level 3.
2. Being caught in Level 2/3 and pressing Space restarts that same level.
3. Finishing Level 3 shows the final screen and nothing restarts.
4. Level 3 balance (supervisor speed 250, start (560,470)) may need tuning after real play (values are in `LevelConfig`).
