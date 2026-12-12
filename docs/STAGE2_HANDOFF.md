# STAGE 2 HANDOFF – School Escape (Vertex Colors + Shaders)

Read `docs/STAGE1_HANDOFF.md` first for layout coordinates and project decisions; they are unchanged.

## What changed in Stage 2
- **basic.vert**: `layout(location=0) in vec2 aPosition; layout(location=1) in vec4 aColor; uniform mat4 uProjection; out vec4 vColor;` → `gl_Position = uProjection * vec4(aPosition,0,1); vColor = aColor;`
- **basic.frag**: `in vec4 vColor; out vec4 FragColor;` → `FragColor = vColor;` (the `uColor` uniform was removed).
- **Renderer**: interleaved vertex format `x,y,r,g,b,a` (stride 6 floats). Attribute 0 = position (offset 0), attribute 1 = colour (offset 2 floats). Core method `Draw(PrimitiveType, float[] positions, Color4[] colorsPerVertex)`; the single-colour overload simply repeats one colour for every vertex.
- **New / extended drawing functions** (old single-colour signatures still work):
  - `DrawRect(x,y,w,h, bl,br,tl,tr)`, `DrawRectV(…, bottom, top)`, `DrawRectH(…, left, right)`
  - `DrawEllipse/DrawCircle(…, centerColor, edgeColor)`, `DrawEllipseSector(…, centerColor, edgeColor)`
  - `DrawThickLine(…, thickness, startColor, endColor)`, `DrawLine(…, startColor, endColor)`
  - `DrawTriangle(…, c1, c2, c3)`, `DrawPolygon(pts, centerColor, edgeColor)` (still unused by the scene)
- **Col**: added `Shade(c,k)` (lighten/darken), `Mix(a,b,t)`, `ShadowSoft`, `ShadowClear`.
- **SchoolScene**: same layout and draw order; surfaces now use gradients (floor lighting via `FloorLight(x,y)` per tile corner, walls, wall shadows, sky, lockers, desks, chairs, bins, plants, bench, fan, exit glow/mat, characters). `SoftShadow()` draws radial alpha shadows. Helpers `Lit()` / `Dim()`.
- Window title now "School Escape - Stage 2 (vertex colours)".

## Still true
- All 7 primitive types are used (see README map). Required shapes `DrawLine`, `DrawCircle`, `DrawEllipse` exist and are used everywhere.
- Character geometry still uses CPU-side `X(d)/Y(d)` scaling/translation; Stage 3 should replace it with matrices.
- Alpha blending is enabled in `OnLoad` (needed for soft shadows).

## NOT implemented (intentionally)
Transformation matrices, animation, movement, controls, AI, collision, sprint/stamina, win/lose, timer.

## Testing performed
**None by execution.** No .NET SDK in the authoring environment; only code review by reading. Possible first-build compile errors should be fixed before Stage 3. (Stage 1 was also not executed by the author; the user has not yet reported results.)

## For Stage 3 (when approved: "Start Stage 3")
- Add `uniform mat4 uModel;` to `basic.vert`: `gl_Position = uProjection * uModel * vec4(aPosition,0,1);`. In `Renderer` add `SetModel(Matrix4)` (default `Matrix4.Identity`) and a push/pop style helper so the scene can wrap groups of draws.
- Build matrices with OpenTK: `Matrix4.CreateTranslation`, `CreateRotationZ`, `CreateScale` (Reflection = `CreateScale(-1,1,1)` around the character's centre). OpenTK uses row-vector convention: combine as `scale * rotation * translation` (apply left to right).
- Rewrite `DrawStudent/DrawSupervisor` to draw around the origin and then place them with a model matrix; draw arms/legs as separate parts rotated about shoulder/hip pivots with `sin(time)` (deltaTime-accumulated time) for the running animation.
- Rotate the ceiling fan blades (draw blades around origin, apply `CreateRotationZ(angle)` then translate to (800,560)); use `OnUpdateFrame(FrameEventArgs e)` with `e.Time` as deltaTime.
- Demonstrate Reflection (e.g. supervisor mirrored with scale x = -1) and Scaling (e.g. gentle breathing/pulse on a sign or exit glow).
- Do NOT add gameplay, collision, sprint or AI.

## Oral-discussion notes (Stage 2)
- **Vertex colour**: each vertex carries its own colour as a second attribute (location 1).
- **Pipeline**: CPU packs x,y,r,g,b,a → VBO → vertex shader (position × projection, colour passed on) → rasteriser **interpolates** colour between vertices → fragment shader writes it.
- **Gradients come for free** from interpolation: different corner colours on a rectangle blend smoothly; a fan with centre colour ≠ rim colour gives a radial gradient.
- **Alpha** in vertex colours + blending gives soft shadows (alpha fades 0.38 → 0).
