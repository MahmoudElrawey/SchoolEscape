# STAGE 3 HANDOFF – School Escape (Transformations + Animation)

Read STAGE1_HANDOFF.md (layout coordinates, obstacle list) and STAGE2_HANDOFF.md (vertex colours) first; they remain valid.

## What changed in Stage 3
- **basic.vert**: added `uniform mat4 uModel;` → `gl_Position = uProjection * uModel * vec4(aPosition,0,1);` (colour attribute unchanged).
- **class Xf** (new): `Translate(x,y)`, `Rotate(deg)`, `Scale(sx,sy)`, `ReflectX()`, `ReflectY()` returning OpenTK `Matrix4`. OpenTK is row-vector: `A * B` = apply A first, then B. Matrices are uploaded with `GL.UniformMatrix4(loc, false, ref m)` (same convention as the projection that already worked).
- **Renderer**: `_model` + `Stack<Matrix4>`; `Begin()` resets to identity; `PushTransform(Matrix4 local)` sets `_model = local * _model` and uploads `uModel`; `PopTransform()` restores. Nesting works.
- **Window**: `VSync = VSyncMode.On`; new `OnUpdateFrame` calls `_scene.Update((float)args.Time)` (deltaTime).
- **SchoolScene**: `_time` accumulated in `Update(dt)`. Animated elements:
  - Ceiling fan blades: `Rotate(_time*200°) * Translate(800,560)` (one blade lighter so rotation is visible).
  - Clock: minute hand (-0.1°/s) and second hand (-6°/s) rotated about the clock centre.
  - Exit: arrows slide with `Translate`, glow pulses with `Scale` about (1590,420).
  - Plants: sway with small `Rotate` about their centre (`DrawPlant(x, y, phase)`).
  - Characters: `DrawStudent/DrawSupervisor(x, y, scale, facingRight, phase)` are now drawn in LOCAL coordinates around (0,0) (no more `X()/Y()` helpers). Placement matrix = `Scale(s, s*squash) * [ReflectX if facing left] * Translate(x,y)`. `DrawLeg` / `DrawArm` rotate limbs about hip/shoulder pivots by `sin(phase)*35°`; upper body bobs with `Translate(0, |sin(phase)|*3)`. Backpack/badge/clipboard are asymmetric so the reflection is visible.
- **TEMPORARY DEMO in `SchoolScene.Draw()`** (marked in the code): student paces `x = 175 + 45*sin(0.9t)` at y=240, supervisor `x = 240 + 40*sin(0.7t+1.2)` at y=600; facing = sign of cos (reflection when turning). **Remove/replace in Stage 4** with real Player/Supervisor objects. Positions/size factors: student scale 0.9, supervisor 1.05.

## Useful facts for Stage 4
- Character local geometry (before scale): feet at about y = -38 − 5, head top ≈ +60, half-width ≈ 19–31 (arms/clipboard). Use the scaled bounding circle/box (e.g. radius ≈ 22·scale) for collision; collision boxes for obstacles are listed in STAGE1_HANDOFF.md.
- `DrawStudent/DrawSupervisor` already take position, facing and a running `phase`; Stage 4 can pass the real position, `facingRight` from the last horizontal move direction, and a phase that advances only while moving (faster while sprinting).
- Rendering is not tied to input yet; add `KeyboardState` handling in `OnUpdateFrame` (use `args.Time`). Controls: W/A/S/D + arrows, Shift = sprint, Space = restart.
- Text on screen (timer, "YOU ESCAPED!", "CAUGHT!") has no font system yet; the EXIT sign uses line-drawn letters (`DrawLetterE/X/I/T`). Stage 4 will need a small line/rect-based glyph set for digits and the message letters (keep it simple; no textures required).
- Stamina bar can be drawn with `DrawRectV` (gradient) + `DrawRectOutline`.

## NOT implemented (intentionally)
Keyboard controls, player movement from input, supervisor chase AI, collision, sprint/stamina, timer, win/lose/restart.

## Testing performed
**None by execution.** No .NET SDK in the authoring environment; only code review by reading (brace balance, Push/Pop pairing and overload resolution were checked by hand). The user has not yet reported build results for Stages 1–3. Fix any compile errors first.

## Oral-discussion notes (Stage 3)
- **Why matrices?** One 4x4 matrix can hold translation, rotation, scale and reflection; matrices multiply to combine transformations. The GPU applies `uModel` to every vertex in the vertex shader, so we do not recompute vertex coordinates on the CPU.
- **Order matters**: rotating then translating is not the same as translating then rotating. Limbs are drawn at the origin, rotated about it (= about the joint), and only then moved to the joint.
- **Reflection** = scale by (-1, 1): x → −x. We use it to turn characters around without drawing a second set of shapes.
- **deltaTime**: `_time += dt` each frame; position/angle are formulas of `_time`, so 30 fps and 144 fps show the same speed.
- **Push/Pop** (a matrix stack) lets us nest transformations: arm inside character inside world.
