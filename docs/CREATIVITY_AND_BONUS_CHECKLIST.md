# Creativity and Bonus Checklist

Categories are kept separate. A feature is listed once (as creativity OR bonus) – the sprint system and chase AI count as the two **required creativity features**; the bonus list only contains the remaining items and clearly notes where they overlap with them.

## A. Original creativity features (Requirement 9)
| Feature | Status | Where |
|---|---|---|
| Sprint and Stamina system | Implemented | `Player.Update` (speed 210 → 330, drain 30/s, recovery 18/s, lock-out until 25 after exhaustion); stamina bar with colour gradient in `SchoolScene.DrawHud` |
| Dynamic Supervisor Chase AI | Implemented | `Supervisor.Update` (direction to the student's current position each frame, catch-up speed bonus when far, stuck detection + side-step, start delay) |

## B. Bonus features (Section 7) – listed with their relation to the above
| Bonus item | Status | Notes |
|---|---|---|
| A. Collision detection | Implemented | student/supervisor vs obstacles & walls, student–supervisor, student–exit |
| B. Smooth animation | Implemented | running limbs, body bob, fan, clock, plants, exit arrows/glow; all deltaTime based |
| C. Supervisor AI | Implemented – *same feature as creativity #2* (not claimed twice if the course forbids it) |
| D. Sprint / stamina | Implemented – *same feature as creativity #1* |
| E. Game states | Implemented | `GameState` Playing / Won / Lost |
| F. Timer / score | Implemented | escape time on win, survival time on loss; no scoring system |

## C. Additional gameplay content (supplementary task)
Three levels (data-driven `LevelConfig`) with automatic progression and a final victory screen; a total-time display on the final screen.

## D. Mandatory requirements
See `docs/IMPLEMENTATION_CHECKLIST.md`.
