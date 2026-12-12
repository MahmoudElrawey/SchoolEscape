# School Escape – A Student Escape Game

A top-down 2D game made for a university **Computer Graphics** course. A student must run through a school corridor and reach the exit gate before the school supervisor catches him. Everything is drawn with OpenGL primitives (no images, no game engine).

- **Language / platform:** C#, .NET 8, OpenTK 4.8.2, OpenGL 3.3 Core Profile
- **IDE:** Visual Studio Community 2022 (the project is a standard SDK-style `.csproj`)
- **Three levels that follow each other automatically:** reach the exit of Level 1 and Level 2 starts at once, reach the exit of Level 2 and Level 3 starts at once, reach the exit of Level 3 and the final victory screen appears. Lose = the supervisor catches you; **Space** restarts the level you are in.

> **Testing note (honest):** the code was written and reviewed in an environment without the .NET SDK or a GPU, so it was **not compiled or run by its author** before delivery. Build it in Visual Studio and report any error message. Screenshots are therefore not included – see `docs/SCREENSHOTS.md` for how to capture them.

## Requirements
- Windows with a GPU/driver supporting **OpenGL 3.3** or newer
- Visual Studio Community 2022 with the **".NET desktop development"** workload
- **.NET 8 SDK** (included with current Visual Studio 2022 updates, or https://dotnet.microsoft.com)

## How to run (Visual Studio Community)
1. Open `SchoolEscape.sln` (or `SchoolEscape/SchoolEscape.csproj`).
2. Visual Studio restores the NuGet package **OpenTK 4.8.2** automatically (internet needed the first time). If not: right-click the solution → *Restore NuGet Packages*.
3. Press **F5** (or Ctrl+F5) to build and run.

A console window opens next to the game; it prints the OpenGL version (useful for debugging).
Troubleshooting only (optional terminal): `dotnet build` then `dotnet run --project SchoolEscape`.

### NuGet dependency
| Package | Version |
|---|---|
| OpenTK | 4.8.2 (declared in `SchoolEscape/SchoolEscape.csproj`) |

No other library or asset is needed. The two shader files are copied next to the `.exe` automatically.

## Controls
| Key | Action |
|---|---|
| W / ↑ | Move up |
| S / ↓ | Move down |
| A / ← | Move left |
| D / → | Move right |
| Shift | Sprint (uses stamina) |
| Space | Restart the CURRENT level after being caught (not needed between levels) |

## Gameplay rules
- Guide the student from the blue **START** zone on the left to the green **EXIT** door on the right wall.
- The supervisor chases you. After a 1-second head start for you, he follows your position and cannot be out-walked for long: use **Shift** to sprint.
- Sprinting is faster but drains the **stamina bar** (bottom left). Stamina recovers when you are not sprinting. If it reaches zero you cannot sprint again until it has recovered a little.
- Desks, chairs, lockers, bins, the bench, plants and the wet-floor sign are solid. The corridor walls are solid too.
- **Complete a level:** reach the exit door. The next level starts **automatically** (no key, no pause); a short "LEVEL n COMPLETED" banner is shown at the top while you keep playing.
- **Win the game:** reach the exit of Level 3 – "YOU ESCAPED THE SCHOOL!", "ALL 3 LEVELS COMPLETED" and the total time are shown. The game stays on this screen (close the window to quit).
- **Lose:** the supervisor touches you – "CAUGHT!", the level number and your survival time are shown.
- **Restart:** press **Space** after "CAUGHT!". The CURRENT level is restarted (Level 2 restarts Level 2, Level 3 restarts Level 3, never Level 1): positions, stamina, timer, animation and AI state are reset from that level's data.
- The **timer** (bottom right) counts the seconds of the current level; the HUD shows "LEVEL n" at the bottom.

## Levels and automatic progression
Levels are pure **configuration data** (`LevelConfig` in `Program.cs`): start positions, supervisor speed and the positions of desks, bins, benches and wet-floor signs. The same `Player`, `Supervisor`, `Obstacle`, `GameManager` and drawing functions run every level; the walls, lockers, corner plants, exit door and ceiling fan are identical in all levels, so the exit is always at the right wall.

| Level | Layout | Supervisor |
|---|---|---|
| 1 (original, unchanged) | 5 desks, 3 bins + 1 recycling bin, bench, 1 wet-floor sign; wide corridor | speed 225, starts at (360, 640) |
| 2 (intermediate) | 6 desks arranged as three "gates" with ~100-unit gaps (zig-zag route), 2 wet-floor signs, 1 extra bin | speed 240, starts closer at (330, 600) |
| 3 (final, hardest) | 7 desks in three tighter gates (70-90 units) plus a desk in front of the exit mat (detour), 3 benches, 3 bins, 3 wet-floor signs | speed 250, starts in the middle of the corridor at (560, 470): sprinting is required |

Sprint and stamina values are the same in all levels (speed 210 / 330, stamina 100, drain 30/s, recovery 18/s).

**How progression works (`GameManager.Update`):** when the student reaches the exit, `LoadLevel(LevelIndex + 1)` is called immediately. It clears the old obstacles, builds the new ones from the level data, puts both characters on their start positions, applies the supervisor speed and resets timer, stamina, animation and AI state. Because the characters are moved back to the start, the exit test cannot fire twice. Level 3 is the last entry of `LevelConfig.All`, so finishing it sets `GameState.Won` (final victory) instead of loading another level.
`GameManager.Reset()` (Space after being caught) reloads the data of the current level only.

## Project structure
```
SchoolEscape.sln
README.md
.gitignore
SchoolEscape/
  SchoolEscape.csproj        net8.0 + OpenTK 4.8.2, copies Shaders/ to the output folder
  Program.cs                 all C# code (classes listed below)
  Shaders/
    basic.vert               vertex shader  (position + vertex colour in; uModel and uProjection matrices)
    basic.frag               fragment shader (outputs the interpolated vertex colour)
docs/                        checklists, report (PDF), GitHub guide, oral-discussion guide, handoffs
```

### Classes in `Program.cs`
| Class | Purpose |
|---|---|
| `Program` | Entry point, window settings (OpenGL 3.3 Core, 4x MSAA) |
| `SchoolEscapeWindow` | Window: OpenGL setup, keyboard input, update/render loop, letterbox resize |
| `ShaderProgram` | Loads, compiles and links the shader files |
| `Col` | Colour helpers (`Rgb`, `Shade`, `Mix`) and named colours |
| `Xf` | Builds transformation matrices (translate, rotate, scale, reflect) |
| `Renderer` | VAO/VBO, model-matrix stack, all reusable drawing functions |
| `LineFont` | Tiny stroke font for the timer and messages (lines only) |
| `Obstacle` | A solid box + circle-vs-box collision |
| `Character`, `Player`, `Supervisor` | Shared movement/collision; student (input, sprint, stamina); chase AI |
| `GameManager` | Game state (Playing/Won/Lost), timer, obstacles, restart |
| `SchoolScene` | Draws the corridor, objects, characters, HUD and end screens |

## OpenGL primitives → where they are used (all 7)
| Primitive | Function | Used for |
|---|---|---|
| Points | `DrawPoint` | eyes, clock ticks, locker handles, notice-board pins |
| Lines | `DrawLine` | wall lines, locker vents, clock hands, bench slats |
| Line Strip | `DrawLineStrip` | smiles/frowns, whistle chain |
| Line Loop | `DrawLineLoop`, `DrawRectOutline`, `DrawEllipseOutline` | outlines, glasses, warning sign |
| Triangles | `DrawTriangle` | ties, collars, plant leaves, arrows, warning sign |
| Triangle Strip | `DrawRect`, `DrawThickLine` | floor tiles, walls, desks, lockers, limbs, text strokes |
| Triangle Fan | `DrawEllipseSector` → `DrawEllipse`, `DrawCircle`, `DrawPolygon` | heads, hair, hands, bins, clock, fan |

Required shape functions: `DrawLine`, `DrawCircle`, `DrawEllipse` (class `Renderer`).

## Implemented mandatory requirements (summary)
Details with code references: `docs/IMPLEMENTATION_CHECKLIST.md`.
1. OpenGL primitives (7 types) ✔  2. DrawLine / DrawCircle / DrawEllipse ✔  3. Vertex colours + vertex & fragment shaders ✔
4. Translation, Rotation, Scaling, Reflection with matrices applied in the vertex shader ✔  5. deltaTime animation ✔
6. Keyboard interaction (WASD/arrows, Shift, Space) ✔  7. ≥ 6 scene objects, ≥ 3 moving (student, supervisor, ceiling fan, plus clock/plants/exit arrows) ✔
8. Organised code (classes in `Program.cs`) ✔  9. Creativity ✔  10. GitHub preparation ✔

## Original creativity features
1. **Sprint and stamina system** – `Player.Update`, stamina bar in `SchoolScene.DrawHud`.
2. **Dynamic supervisor chase AI** – `Supervisor.Update` (follows the student's current position, catch-up speed, side-step when stuck).

## Bonus features
Collision detection (student, supervisor, obstacles, boundaries, exit) · smooth running animation · simple chase AI · sprint/stamina · Playing/Won/Lost game states · escape timer (shows escape or survival time).
(See `docs/CREATIVITY_AND_BONUS_CHECKLIST.md` for how these are separated from the mandatory list.)

## Team members and actual contributions
_To be completed by the team. Do not invent contributions._ A template is in `docs/TEAM_CONTRIBUTIONS.md`.

## GitHub
Suggested repository name: `school-escape-opengl`
Suggested description: *Top-down 2D School Escape game made with C#, OpenTK and OpenGL 3.3 (Computer Graphics course project).*
Repository link: _to be added after the team creates it._ Upload instructions and commit plan: `docs/GITHUB_GUIDE.md`.

## Window resizing
The world is a fixed 1600×900 area fitted into the window with the correct aspect ratio (black bars if needed), so resizing never distorts the scene.
