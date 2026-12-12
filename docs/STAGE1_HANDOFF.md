# STAGE 1 HANDOFF – School Escape

## Decisions made (keep these in later stages)
- Solution: `SchoolEscape.sln` + `SchoolEscape/SchoolEscape.csproj` (net8.0, OpenTK 4.8.2, ImplicitUsings on, Nullable off, root namespace `SchoolEscape`).
- ALL C# code is in `SchoolEscape/Program.cs`. Shaders are separate files in `SchoolEscape/Shaders/` (`basic.vert`, `basic.frag`), copied to the output folder by the .csproj (`None Update="Shaders\**\*"`), loaded from `AppContext.BaseDirectory/Shaders`.
- World space: 1600×900 units, origin bottom-left, **y up**. Orthographic projection `CreateOrthographicOffCenter(0,1600,0,900,-1,1)` uploaded as `uProjection`. Window is letterboxed each frame in `OnRenderFrame` (viewport computed from `FramebufferSize`), so resizing never distorts.
- Layout: floor x 80..1520, y 60..780; top wall y 780..900; exit opening on right wall x 1520..1600, y 330..510 (green mat x 1410..1520, y 330..510); student start zone x 92..242, y 150..350; supervisor start approx (240,600).
- Obstacle positions (for Stage 4 collision): desks 120×64 centred at (380,560) (380,250) (760,350) (1080,560) (1080,250); chairs 42×42 centred 62 units below each desk centre; locker rows y 690..780 at x 150..750 (10 lockers, 60 each) and x 870..1350 (8); bins r=24 at (680,105) (738,105) (1440,640); bench x 950..1150, y 70..108; plants r≈30 at the four floor corners (112,748) (1486,748) (112,100) (1486,100); wet-floor sign ≈ (520,430) (decor, may be made an obstacle); ceiling fan at (800,560) is overhead (NOT an obstacle).
- Draw order matters (painter's algorithm): floor → walls → decorations → start/exit → lockers → floor objects → desks/chairs → characters → ceiling fan.
- Renderer: one VAO + one VBO (`StreamDraw`), every `Draw...` call uploads vertices and sets `uColor`. Vertex layout currently only `location 0 = vec2 aPosition`.
- Wide GL lines are avoided; thickness uses `DrawThickLine` (TriangleStrip quad).
- Character drawing: `DrawStudent(cx,cy,s)` / `DrawSupervisor(cx,cy,s)` use local `X(d)=cx+d*s`, `Y(d)=cy+d*s` helpers (CPU-side translate+scale). Origin ≈ body centre, feet ≈ −44·s, head top ≈ +60·s.
- Static front-facing characters. No ForwardCompatible flag set (Windows target). 4x MSAA requested.

## Implemented in Stage 1
Window, OpenGL 3.3 Core, basic shaders, VAO/VBO, reusable shapes (`DrawLine`, `DrawCircle`, `DrawEllipse` + helpers), all 7 primitive types, full static scene (floor, walls, exit, desks, chairs, lockers, trash bins, ceiling fan, decorations), student and supervisor characters, README, .gitignore, .sln.

## NOT implemented (intentionally)
Movement, controls, AI, collision, sprint/stamina, win/lose, timer, vertex colours, transformation matrices, animation.

## Testing performed
**None by execution.** No .NET SDK in the authoring environment, so the project was not built or run. Only manual code review was done. Expect that the first Visual Studio build may reveal small compile errors; fix them before Stage 2.

## For Stage 2 (when approved: "Start Stage 2")
- Add `layout(location=1) in vec4 aColor` to `basic.vert`, pass as `out vec4 vColor` to `basic.frag` (remove `uColor`).
- Change `Renderer.Draw` vertex layout to interleaved x,y,r,g,b,a (stride 6 floats) and add attribute 1.
- Add colour-per-vertex overloads (gradients) to the Draw functions; keep current signatures working by expanding one colour to all vertices where flat colour is intended, but use real gradients for floor, walls, lockers, desks, characters, fan, exit glow.
- Keep the scene layout unchanged.

## Oral-discussion notes (Stage 1)
- **VBO**: GPU buffer holding vertex data. **VAO**: stores how the buffer is interpreted (2 floats per vertex → attribute 0).
- **Shaders**: vertex shader multiplies the position by the projection matrix; fragment shader outputs a colour.
- **Orthographic projection**: converts our 1600×900 world to screen coordinates – a 2D camera.
- **Primitives**: see README map (all 7 types).
- **DrawCircle/DrawEllipse**: points on the parametric ellipse x=cx+rx·cos a, y=cy+ry·sin a, drawn as a TriangleFan around the centre.
- **Letterboxing**: viewport keeps 16:9 aspect on resize.
