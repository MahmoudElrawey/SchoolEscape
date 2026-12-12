# Implementation Checklist – Mandatory Requirements

"Implemented" means the code is present in `SchoolEscape/Program.cs` (verified by reading). **None of it has been compiled or executed by the author** (no .NET SDK available); runtime behaviour must be confirmed in Visual Studio.

| # | Requirement | Status | How / where |
|---|---|---|---|
| 1 | At least 4 (prefer 6) OpenGL primitive types | Implemented – all 7 | `Renderer`: `DrawPoint` (Points), `DrawLine` (Lines), `DrawLineStrip` (LineStrip), `DrawLineLoop` / `DrawRectOutline` / `DrawEllipseOutline` (LineLoop), `DrawTriangle` (Triangles), `DrawRect` / `DrawThickLine` (TriangleStrip), `DrawEllipseSector` / `DrawPolygon` (TriangleFan). Mapping table in README. |
| 2 | Reusable `DrawLine`, `DrawCircle`, `DrawEllipse` | Implemented | `Renderer.DrawLine`, `DrawCircle` (calls `DrawEllipseSector` with rx = ry), `DrawEllipse`; used throughout `SchoolScene`. |
| 3 | Vertex colours, vertex shader, fragment shader | Implemented | `Renderer` ctor: attribute 0 = position, attribute 1 = colour (stride 6 floats). `Shaders/basic.vert` passes `aColor` → `vColor`; `basic.frag` outputs it. Gradients: `DrawRect` (4 corners), `DrawRectV/H`, `DrawEllipse/DrawCircle` (centre→edge), `DrawThickLine` (start→end), `DrawTriangle` (3 colours), floor lighting in `SchoolScene.FloorLight`. |
| 4 | Translation, Rotation, Scaling, Reflection with matrices applied in the vertex shader | Implemented | `Xf.Translate/Rotate/Scale/ReflectX` (OpenTK `Matrix4`); `Renderer.PushTransform/PopTransform` upload `uModel`; `basic.vert`: `uProjection * uModel * vec4(aPosition,0,1)`. Translation: character placement/bobbing, exit arrows. Rotation: `DrawLeg`, `DrawArm`, `DrawCeilingFan`, clock hands, plants. Scaling: `DrawStudent/DrawSupervisor` size + squash, exit glow pulse (`DrawExit`). Reflection: `Xf.ReflectX()` when a character faces left. |
| 5 | Smooth deltaTime animation | Implemented | `SchoolEscapeWindow.OnUpdateFrame` passes `dt` (seconds, capped at 0.05) to `GameManager.Update` and `SchoolScene.Update`; movement = speed × dt, stamina drain/recovery × dt, animation phase += rate × dt, fan angle = time × 200°. |
| 6 | ≥ 3 keyboard commands | Implemented (6 controls) | `OnUpdateFrame` builds `GameInput`: W/A/S/D + arrows, Shift (sprint), Space (restart). |
| 7 | ≥ 6 scene objects, ≥ 3 moving | Implemented | Objects: student, supervisor, desks, chairs, lockers, bins, bench, plants, windows, clock, notice board, exit, ceiling fan. Moving: student (input), supervisor (AI), ceiling fan (`DrawCeilingFan`), also clock hands, plants, exit arrows/glow. Running animation of both characters via rotated limbs. |
| 8 | Organised code in `Program.cs` using classes/functions | Implemented | Classes listed in README (`SchoolEscapeWindow`, `Player`, `Supervisor`, `Obstacle`, `GameManager`, `ShaderProgram`, `Renderer`, …). Shaders are separate files. |
| 9 | ≥ 2 creative features (sprint/stamina, dynamic chase AI) | Implemented | See `docs/CREATIVITY_AND_BONUS_CHECKLIST.md`. |
| 10 | GitHub preparation | Prepared (repository NOT created by the author) | `.gitignore`, README, `docs/GITHUB_GUIDE.md` with upload steps and commit plan. |

## Other gameplay requirements
| Item | Status | Where |
|---|---|---|
| Top-down fixed level, resizable window | Implemented | `OnRenderFrame` letterbox viewport, 1600×900 world |
| Student/obstacle/boundary collision | Implemented | `Obstacle.ResolveCircle`, `Character.MoveWithCollisions`, `KeepInsideCorridor` |
| Supervisor/obstacle collision | Implemented | same code in `Supervisor.Update` |
| Student–supervisor collision | Implemented | `Supervisor.Catches` (circle vs circle) |
| Student–exit collision | Implemented | `GameManager.StudentAtExit` (doorway rectangle) |
| Sprint + stamina bar | Implemented | `Player.Update`, `SchoolScene.DrawHud` |
| Game states, win/lose messages, restart | Implemented | `GameState` (Playing / Won = all levels finished / Lost), `GameManager.Update/Reset`, `DrawHud` overlays ("YOU ESCAPED THE SCHOOL!" / "CAUGHT!"); Space restarts the current level after losing |
| Three levels with automatic progression | Implemented | `LevelConfig.All` (data), `GameManager.LoadLevel`, progression in `GameManager.Update`, "LEVEL n" HUD label and "LEVEL n COMPLETED" banner in `DrawHud` |
| Timer | Implemented | `GameManager.ElapsedTime`, HUD "TIME", shown on end screen |

## Not verified
- Build success, runtime behaviour, frame rate, game balance (speeds in `Player` / `Supervisor` constants may need tuning after the first play-test), screenshots.
