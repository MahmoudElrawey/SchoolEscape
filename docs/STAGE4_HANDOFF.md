# STAGE 4 HANDOFF – School Escape (final gameplay)

## What was implemented
Keyboard input (`GameInput`, built in `OnUpdateFrame`), `Player` movement with sprint/stamina, `Obstacle` + circle-vs-box collision, boundary clamp with exit opening, `Supervisor` chase AI (direction to the student, catch-up speed, stuck detection with side-step, 1 s start delay), student–supervisor and student–exit collisions, `GameManager` (state Playing/Won/Lost, timer, `Reset()` on Space), `LineFont` stroke font, HUD (stamina bar, timer, controls hint) and win/lose overlay in `SchoolScene.DrawHud`. The Stage 3 pacing demo was removed. `DrawStudent/DrawSupervisor` take an extra `amount` (0..1) that scales the running animation.

## Tuning constants (not play-tested!)
`Player`: WalkSpeed 210, SprintSpeed 330, drain 30/s, recovery 18/s, resume threshold 25, Radius 18. `Supervisor`: ChaseSpeed 225, CatchUpBonus 25 beyond 350 units, StartDelay 1.0 s, Radius 21, start (360,640). Student start (165,235). If the game is too easy/hard change these first.

## Testing performed
**None by execution** (no .NET SDK / GPU in the authoring environment). Only reading-based review: brace balance, Push/Pop pairing, overload calls and the requirement checklist. Known risks: a first-build compile error is possible; AI/collision/balance untested; screenshots could not be produced.

## Deliverables
README, `docs/IMPLEMENTATION_CHECKLIST.md`, `docs/CREATIVITY_AND_BONUS_CHECKLIST.md`, `docs/TEAM_CONTRIBUTIONS.md` (template), `docs/GITHUB_GUIDE.md`, `docs/SCREENSHOTS.md`, `docs/DEMO_VIDEO_PLAN.md`, `docs/ORAL_DISCUSSION_GUIDE.md`, `docs/School_Escape_Project_Report.pdf` (screenshot slots are placeholders).
