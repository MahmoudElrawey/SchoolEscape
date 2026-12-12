# Oral Discussion Preparation Guide

Short, simple explanations. Code names refer to `SchoolEscape/Program.cs`.

## OpenGL primitives
Primitives are the basic shapes the GPU draws from vertices: Points, Lines, Line Strip, Line Loop, Triangles, Triangle Strip, Triangle Fan. We use all seven (table in README). Example: floor tiles = Triangle Strip (4 vertices), heads = Triangle Fan, outlines = Line Loop.

## DrawLine, DrawCircle, DrawEllipse
Reusable functions in `Renderer`. `DrawLine` sends 2 vertices as `Lines`. `DrawEllipse` builds points on x = cx + rx·cos a, y = cy + ry·sin a and draws them as a Triangle Fan around the centre. `DrawCircle` is an ellipse with rx = ry.

## VAO and VBO
VBO = GPU buffer holding vertex data (x, y, r, g, b, a). VAO = remembers how to read the buffer (attribute 0 = 2 floats position, attribute 1 = 4 floats colour). Each draw call fills the VBO and calls `glDrawArrays`.

## Vertex colours
Each vertex has its own colour. The GPU interpolates between vertices, so different corner colours give a gradient (e.g. floor lighting, sky, shaded clothes). A fan with a bright centre and dark rim gives a round, lit look.

## Vertex shader
Runs once per vertex. Computes `gl_Position = uProjection * uModel * vec4(aPosition, 0, 1)` and passes the colour on (`vColor`).

## Fragment shader
Runs once per pixel. Receives the interpolated `vColor` and outputs it.

## Transformation matrices
A 4×4 matrix describes a transformation; multiplying matrices combines them. We build them with OpenTK `Matrix4` (class `Xf`) and send `uModel` to the vertex shader (`PushTransform`). In OpenTK `A * B` = apply A first. Order matters: limbs are drawn at the origin, rotated, then translated to the joint.

- **Translation:** moving characters, bobbing, sliding exit arrows.
- **Rotation:** running arms/legs, fan blades, clock hands.
- **Scaling:** character size, squash/stretch, pulsing exit glow.
- **Reflection:** scale by (−1, 1): mirrors the character when it turns left (backpack/clipboard switch sides).

## deltaTime
Time in seconds since the previous frame. Movement = speed × deltaTime, so the game runs at the same speed on slow and fast computers. Also used for stamina, animation phase and the timer.

## Animation
Running: each limb angle = sin(phase) × 35°, phase grows with deltaTime; legs opposite each other, arms opposite the leg on the same side; body bobs. Fan angle = time × 200°.

## Keyboard interaction
`OnUpdateFrame` reads `KeyboardState` into a `GameInput` struct (WASD/arrows, Shift, Space). `GameManager` uses it.

## Collision detection
- Characters are **circles**, obstacles are **boxes**. Closest point on the box to the circle centre; if closer than the radius, push the circle out → sliding along surfaces (`Obstacle.ResolveCircle`).
- **Boundaries:** clamp the position to the floor rectangle; the exit opening is the only gap (`KeepInsideCorridor`).
- **Student–supervisor:** two circles overlap (distance < sum of radii) (`Supervisor.Catches`).
- **Student–exit:** student centre inside the doorway rectangle (`StudentAtExit`).

## Supervisor AI
Every frame: direction = normalised (student position − supervisor position); move along it at speed × deltaTime (slightly faster when far away). Collisions push him around obstacles. If he moves much less than expected for 0.25 s he is stuck, so he side-steps for 0.6 s and chases again. No A* needed.

## Sprint and stamina
Shift + moving + stamina > 0 → speed 330 instead of 210 and stamina −30/s; otherwise stamina +18/s. At 0 the sprint is locked until stamina ≥ 25. The bar shows `stamina / 100` with a colour gradient.

## Game states
`GameState` = Playing, Won, Lost. Only Playing updates the timer, student and supervisor. Won/Lost show an overlay and wait for Space, which calls `GameManager.Reset()`.

## Win and lose conditions
Win: student reaches the exit zone ("YOU ESCAPED!" + time). Lose: supervisor catches the student ("CAUGHT!" + time). Win is checked first if both happen in the same frame.
