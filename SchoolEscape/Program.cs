// =====================================================================================
//  SCHOOL ESCAPE  -  Computer Graphics course project (C# / OpenTK 4.8.2 / OpenGL 3.3 Core)
//  STAGE 4 (FINAL): complete single-level game = Stage 1 scene + Stage 2 vertex colours +
//           Stage 3 transformations/animation + gameplay (controls, collision, chase AI,
//           sprint/stamina, timer, Playing/Won/Lost states, restart).
//
//  Contents of this file (kept in ONE file on purpose, split into small classes):
//    1. Program            - entry point, creates the window
//    2. SchoolEscapeWindow - OpenGL window: setup, resize handling, render loop
//    3. ShaderProgram      - loads / compiles / links the shader files
//    4. Col                - colour helpers (Rgb, Shade, Mix) + named colours
//    4b. Xf                - builds transformation matrices (Translate, Rotate, Scale, ReflectX)
//    4c. LineFont          - tiny stroke font (timer / messages drawn with lines)
//    5b. Obstacle, Character, Player, Supervisor, GameManager, GameState, GameInput - game logic
//    5. Renderer           - VAO/VBO + reusable drawing functions (DrawLine, DrawCircle, ...)
//    6. SchoolScene        - draws the school corridor, objects and the two characters
//
//  VERTEX COLORS (Stage 2) - how it works:
//    * Every vertex sent to the GPU is now 6 floats:  x, y,  r, g, b, a.
//    * The VAO describes two attributes:  location 0 = position, location 1 = colour.
//    * The vertex shader passes the colour to the fragment shader, and the GPU blends
//      (interpolates) the vertex colours across the triangle -> smooth gradients.
//    * Gradient helpers: DrawRect (4 corner colours), DrawRectV / DrawRectH (2 colours),
//      DrawEllipse / DrawCircle (centre colour + edge colour = radial gradient),
//      DrawThickLine / DrawLine (start colour + end colour), DrawTriangle (3 colours).
//
//  TRANSFORMATIONS (Stage 3) - how it works:
//    * Objects are drawn in LOCAL coordinates around (0,0). Renderer.PushTransform(matrix)
//      sends the matrix to the vertex shader (uniform uModel); everything drawn until
//      Renderer.PopTransform() is transformed ON THE GPU:  gl_Position = uProjection * uModel * vertex.
//    * Matrices are built with OpenTK's Matrix4 (see class Xf). OpenTK uses the ROW-VECTOR
//      convention, so in C#  A * B  means "apply A first, then B".
//        Translation : characters walking, body bobbing, exit arrows sliding, character placement
//        Rotation    : ceiling fan blades, running arms/legs, clock hands, plant sway
//        Scaling     : character size + squash/stretch while running, pulsing exit glow
//        Reflection  : Xf.ReflectX() mirrors a character when it turns to face the other way
//    * Animation uses deltaTime: OnUpdateFrame passes the seconds since the last frame to
//      SchoolScene.Update(), which accumulates time. All motion is a function of that time,
//      so speed does not depend on the frame rate.
//
//  GAMEPLAY (Stage 4):
//    Controls  : W/A/S/D or arrow keys = move, Shift = sprint, Space = restart (after win/lose)
//    Collision : circle-vs-box (characters vs obstacles), boundary clamp (corridor walls),
//                circle-vs-circle (student caught), point-in-rectangle (student reaches exit)
//    Chase AI  : direction to the student each frame + simple side-step when stuck
//    Sprint    : faster movement while stamina > 0; stamina drains while sprinting, recovers otherwise
//    States    : GameState.Playing / Won / Lost, managed by GameManager (Reset() restarts the CURRENT level)
//    Levels    : LevelConfig data (3 levels). Reaching the exit loads the next level AUTOMATICALLY
//                (GameManager.Update -> LoadLevel); after level 3 the final victory screen is shown (Won).
//
//  OpenGL primitive types used (where):
//    Points         -> Renderer.DrawPoint        (eyes, clock ticks, locker handles, pins)
//    Lines          -> Renderer.DrawLine         (wall lines, locker vents, clock hands)
//    LineStrip      -> Renderer.DrawLineStrip    (smiles / frowns, supervisor whistle chain)
//    LineLoop       -> Renderer.DrawRectOutline / DrawEllipseOutline (outlines, glasses)
//    Triangles      -> Renderer.DrawTriangle     (ties, plant leaves, arrows, warning sign)
//    TriangleStrip  -> Renderer.DrawRect / DrawThickLine (floor tiles, walls, limbs)
//    TriangleFan    -> Renderer.DrawEllipseSector / DrawEllipse / DrawCircle (heads, hair, bins)
// =====================================================================================

using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System.Globalization;

namespace SchoolEscape
{
    // ---------------------------------------------------------------------------------
    //  1. ENTRY POINT
    // ---------------------------------------------------------------------------------
    internal static class Program
    {
        private static void Main()
        {
            var gameSettings = GameWindowSettings.Default;

            var nativeSettings = new NativeWindowSettings
            {
                ClientSize = new Vector2i(1280, 720),   // normal desktop window, 16:9
                Title = "School Escape",
                APIVersion = new Version(3, 3),         // OpenGL 3.3
                Profile = ContextProfile.Core,          // Core profile (no old fixed pipeline)
                NumberOfSamples = 4                     // 4x MSAA = smoother edges
            };

            using var window = new SchoolEscapeWindow(gameSettings, nativeSettings);
            window.Run();
        }
    }

    // ---------------------------------------------------------------------------------
    //  2. WINDOW
    // ---------------------------------------------------------------------------------
    internal class SchoolEscapeWindow : GameWindow
    {
        private ShaderProgram _shader;
        private Renderer _renderer;
        private SchoolScene _scene;
        private GameManager _game;

        public SchoolEscapeWindow(GameWindowSettings g, NativeWindowSettings n) : base(g, n) { }

        protected override void OnLoad()
        {
            base.OnLoad();

            Console.WriteLine("OpenGL: " + GL.GetString(StringName.Version));
            Console.WriteLine("GLSL  : " + GL.GetString(StringName.ShadingLanguageVersion));

            VSync = VSyncMode.On;   // limit to the monitor refresh rate (animation still uses deltaTime)
            GL.ClearColor(0f, 0f, 0f, 1f);

            // Alpha blending: lets us draw soft semi-transparent shadows and glows.
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            // Shader files are copied next to the .exe (see the .csproj).
            string shaderDir = Path.Combine(AppContext.BaseDirectory, "Shaders");
            _shader = new ShaderProgram(Path.Combine(shaderDir, "basic.vert"),
                                        Path.Combine(shaderDir, "basic.frag"));

            _renderer = new Renderer(_shader);
            _scene = new SchoolScene(_renderer);
            _game = new GameManager();
        }

        // UPDATE: called every frame. args.Time = deltaTime = seconds since the previous update.
        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            // deltaTime in seconds (limited so a window drag / freeze cannot cause a huge jump).
            float dt = Math.Min((float)args.Time, 0.05f);

            // Read the keyboard (W/A/S/D or arrows, Shift, Space).
            KeyboardState k = KeyboardState;
            var input = new GameInput
            {
                Up = k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up),
                Down = k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down),
                Left = k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left),
                Right = k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right),
                Sprint = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift),
                Restart = k.IsKeyPressed(Keys.Space)
            };

            _game.Update(dt, input);   // game rules, movement, AI, collisions, states
            _scene.Update(dt);         // decorative animations (fan, clock, ...)
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            base.OnRenderFrame(args);

            // Clear the WHOLE window (black bars if the window is not 16:9).
            Vector2i fb = FramebufferSize;
            GL.Viewport(0, 0, fb.X, fb.Y);
            GL.Clear(ClearBufferMask.ColorBufferBit);

            // RESIZE HANDLING: the world is a fixed 1600x900 area. We fit it inside the
            // window keeping the aspect ratio (letterbox), so resizing never distorts the scene.
            float scale = Math.Min(fb.X / Renderer.WorldWidth, fb.Y / Renderer.WorldHeight);
            int vw = (int)(Renderer.WorldWidth * scale);
            int vh = (int)(Renderer.WorldHeight * scale);
            GL.Viewport((fb.X - vw) / 2, (fb.Y - vh) / 2, vw, vh);

            _renderer.Begin();
            _scene.Draw(_game);

            SwapBuffers();
        }

        protected override void OnUnload()
        {
            _renderer?.Dispose();
            _shader?.Dispose();
            base.OnUnload();
        }
    }

    // ---------------------------------------------------------------------------------
    //  3. SHADER PROGRAM  (loads .vert / .frag text files, compiles and links them)
    // ---------------------------------------------------------------------------------
    internal class ShaderProgram : IDisposable
    {
        public int Handle { get; }

        public ShaderProgram(string vertexPath, string fragmentPath)
        {
            int vs = Compile(ShaderType.VertexShader, File.ReadAllText(vertexPath));
            int fs = Compile(ShaderType.FragmentShader, File.ReadAllText(fragmentPath));

            Handle = GL.CreateProgram();
            GL.AttachShader(Handle, vs);
            GL.AttachShader(Handle, fs);
            GL.LinkProgram(Handle);

            GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out int ok);
            if (ok == 0)
                throw new Exception("Shader program link error:\n" + GL.GetProgramInfoLog(Handle));

            // The individual shader objects are no longer needed after linking.
            GL.DetachShader(Handle, vs);
            GL.DetachShader(Handle, fs);
            GL.DeleteShader(vs);
            GL.DeleteShader(fs);
        }

        private static int Compile(ShaderType type, string source)
        {
            int shader = GL.CreateShader(type);
            GL.ShaderSource(shader, source);
            GL.CompileShader(shader);

            GL.GetShader(shader, ShaderParameter.CompileStatus, out int ok);
            if (ok == 0)
                throw new Exception(type + " compile error:\n" + GL.GetShaderInfoLog(shader));
            return shader;
        }

        public void Use() => GL.UseProgram(Handle);
        public int GetUniformLocation(string name) => GL.GetUniformLocation(Handle, name);
        public void Dispose() => GL.DeleteProgram(Handle);
    }

    // ---------------------------------------------------------------------------------
    //  4. COLOURS
    // ---------------------------------------------------------------------------------
    internal static class Col
    {
        public static Color4 Rgb(int r, int g, int b, float a = 1f) => new Color4(r / 255f, g / 255f, b / 255f, a);

        /// <summary>Makes a colour lighter (k &gt; 1) or darker (k &lt; 1). Alpha is kept.
        /// Used to build gradients from one base colour.</summary>
        public static Color4 Shade(Color4 c, float k)
            => new Color4(Math.Min(c.R * k, 1f), Math.Min(c.G * k, 1f), Math.Min(c.B * k, 1f), c.A);

        /// <summary>Linear blend between two colours (t = 0 gives a, t = 1 gives b).</summary>
        public static Color4 Mix(Color4 a, Color4 b, float t)
            => new Color4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);

        public static readonly Color4 Shadow = Rgb(0, 0, 0, 0.25f);
        public static readonly Color4 ShadowSoft = Rgb(0, 0, 0, 0.38f);   // centre of a soft shadow
        public static readonly Color4 ShadowClear = Rgb(0, 0, 0, 0f);     // edge of a soft shadow (fully transparent)
        public static readonly Color4 Skin = Rgb(246, 205, 165);
        public static readonly Color4 Black = Rgb(25, 25, 30);
        public static readonly Color4 White = Rgb(250, 250, 250);
        public static readonly Color4 Wood = Rgb(176, 124, 72);
        public static readonly Color4 WoodDark = Rgb(120, 78, 40);
        public static readonly Color4 Gold = Rgb(240, 190, 40);
    }

    // ---------------------------------------------------------------------------------
    //  4b. TRANSFORMATION MATRICES
    //  Each function returns a 4x4 matrix. OpenTK uses the row-vector convention, so
    //  combining with the * operator applies the LEFT matrix FIRST:
    //      Xf.Scale(2,2) * Xf.Translate(100,50)   = scale first, then move.
    //  Matrices used (homogeneous coordinates, 2D part):
    //      Translation [1 0 tx; 0 1 ty]     Rotation [cos -sin; sin cos]
    //      Scaling     [sx 0; 0 sy]         Reflection = scaling by -1 on one axis
    // ---------------------------------------------------------------------------------
    internal static class Xf
    {
        /// <summary>TRANSLATION: moves everything by (x, y).</summary>
        public static Matrix4 Translate(float x, float y) => Matrix4.CreateTranslation(x, y, 0f);

        /// <summary>ROTATION around the origin (0,0), angle in degrees, counter-clockwise.</summary>
        public static Matrix4 Rotate(float degrees) => Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(degrees));

        /// <summary>SCALING around the origin: sx stretches x, sy stretches y.</summary>
        public static Matrix4 Scale(float sx, float sy) => Matrix4.CreateScale(sx, sy, 1f);

        /// <summary>REFLECTION across the vertical (y) axis: x becomes -x. Mirrors left &lt;-&gt; right.</summary>
        public static Matrix4 ReflectX() => Matrix4.CreateScale(-1f, 1f, 1f);

        /// <summary>REFLECTION across the horizontal (x) axis: y becomes -y (not used yet, shown for completeness).</summary>
        public static Matrix4 ReflectY() => Matrix4.CreateScale(1f, -1f, 1f);
    }

    // ---------------------------------------------------------------------------------
    //  5. RENDERER  -  one VAO + one VBO + reusable drawing functions.
    //
    //  HOW IT WORKS (for the oral discussion):
    //   * VBO (Vertex Buffer Object) = GPU memory that holds the vertex data.
    //   * VAO (Vertex Array Object)  = remembers HOW to read that buffer:
    //        attribute 0 = 2 floats (x, y)          -> position
    //        attribute 1 = 4 floats (r, g, b, a)    -> vertex colour
    //     Both attributes are INTERLEAVED: x y r g b a | x y r g b a | ...  (stride = 6 floats)
    //   * Every Draw...() call: build vertices (position + colour per vertex) on the CPU ->
    //     upload them to the VBO -> call glDrawArrays with a primitive type.
    //   * World coordinates: x = 0..1600 (left to right), y = 0..900 (BOTTOM to top).
    // ---------------------------------------------------------------------------------
    internal class Renderer : IDisposable
    {
        public const float WorldWidth = 1600f;
        public const float WorldHeight = 900f;

        private const int FloatsPerVertex = 6;   // x, y, r, g, b, a

        private readonly ShaderProgram _shader;
        private readonly int _projectionLoc;
        private readonly int _modelLoc;
        private Matrix4 _model = Matrix4.Identity;                 // current model matrix
        private readonly Stack<Matrix4> _modelStack = new Stack<Matrix4>();
        private readonly int _vao;
        private readonly int _vbo;

        public Renderer(ShaderProgram shader)
        {
            _shader = shader;
            _projectionLoc = shader.GetUniformLocation("uProjection");
            _modelLoc = shader.GetUniformLocation("uModel");

            // --- VAO / VBO setup ---
            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            GL.BindVertexArray(_vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);

            int stride = FloatsPerVertex * sizeof(float);

            // Attribute 0 = position: 2 floats, starts at byte 0 of every vertex.
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, 0);
            GL.EnableVertexAttribArray(0);

            // Attribute 1 = VERTEX COLOUR: 4 floats (r,g,b,a), starts after the 2 position floats.
            GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, stride, 2 * sizeof(float));
            GL.EnableVertexAttribArray(1);
        }

        /// <summary>Call once per frame before drawing: activates the shader and projection.</summary>
        public void Begin()
        {
            _shader.Use();
            GL.BindVertexArray(_vao);

            // Orthographic projection: maps world (0..1600, 0..900) to the screen.
            Matrix4 projection = Matrix4.CreateOrthographicOffCenter(0f, WorldWidth, 0f, WorldHeight, -1f, 1f);
            GL.UniformMatrix4(_projectionLoc, false, ref projection);

            // Start every frame with no transformation (identity matrix).
            _modelStack.Clear();
            _model = Matrix4.Identity;
            UploadModel();
        }

        // ---- MODEL MATRIX (transformations) ----
        private void UploadModel() => GL.UniformMatrix4(_modelLoc, false, ref _model);

        /// <summary>Applies a transformation to everything drawn until PopTransform().
        /// 'local' is applied FIRST, then the transformation that was already active
        /// (so nested groups work: e.g. an arm inside a character inside the world).
        /// The matrix is sent to the vertex shader as uniform uModel.</summary>
        public void PushTransform(Matrix4 local)
        {
            _modelStack.Push(_model);
            _model = local * _model;
            UploadModel();
        }

        /// <summary>Restores the transformation that was active before the matching PushTransform().</summary>
        public void PopTransform()
        {
            _model = _modelStack.Pop();
            UploadModel();
        }

        // ---- Low-level: interleave position + colour per vertex, upload, draw ----
        // positions = x0,y0,x1,y1,...   colors = one Color4 PER VERTEX (same count as vertices)
        private void Draw(PrimitiveType type, float[] positions, Color4[] colors)
        {
            int count = colors.Length;
            var data = new float[count * FloatsPerVertex];
            for (int i = 0; i < count; i++)
            {
                data[i * 6 + 0] = positions[2 * i];
                data[i * 6 + 1] = positions[2 * i + 1];
                data[i * 6 + 2] = colors[i].R;
                data[i * 6 + 3] = colors[i].G;
                data[i * 6 + 4] = colors[i].B;
                data[i * 6 + 5] = colors[i].A;
            }
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float), data, BufferUsageHint.StreamDraw);
            GL.DrawArrays(type, 0, count);
        }

        // Convenience: the same colour for every vertex (used for outlines, points, tiny details).
        private void Draw(PrimitiveType type, float[] positions, Color4 color)
        {
            int count = positions.Length / 2;
            var colors = new Color4[count];
            for (int i = 0; i < count; i++) colors[i] = color;
            Draw(type, positions, colors);
        }

        // =============================== BASIC SHAPES ===============================

        /// <summary>REQUIRED SHAPE: DrawLine (one colour). Primitive: Lines.</summary>
        public void DrawLine(float x1, float y1, float x2, float y2, Color4 color)
            => Draw(PrimitiveType.Lines, new[] { x1, y1, x2, y2 }, color);

        /// <summary>DrawLine with a colour gradient from the start point to the end point.</summary>
        public void DrawLine(float x1, float y1, float x2, float y2, Color4 startColor, Color4 endColor)
            => Draw(PrimitiveType.Lines, new[] { x1, y1, x2, y2 }, new[] { startColor, endColor });

        /// <summary>Thick line drawn as a rotated quad (TriangleStrip), gradient start -> end.
        /// (Wide GL lines are not reliable in Core profile, so thickness is built from triangles.)</summary>
        public void DrawThickLine(float x1, float y1, float x2, float y2, float thickness, Color4 startColor, Color4 endColor)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.0001f) return;
            float nx = -dy / len * thickness * 0.5f;   // normal vector scaled to half thickness
            float ny = dx / len * thickness * 0.5f;
            Draw(PrimitiveType.TriangleStrip, new[]
            {
                x1 + nx, y1 + ny,
                x1 - nx, y1 - ny,
                x2 + nx, y2 + ny,
                x2 - nx, y2 - ny
            }, new[] { startColor, startColor, endColor, endColor });
        }

        public void DrawThickLine(float x1, float y1, float x2, float y2, float thickness, Color4 color)
            => DrawThickLine(x1, y1, x2, y2, thickness, color, color);

        /// <summary>Connected line segments. Primitive: LineStrip. pts = x0,y0,x1,y1,...</summary>
        public void DrawLineStrip(float[] pts, Color4 color) => Draw(PrimitiveType.LineStrip, pts, color);

        /// <summary>Closed outline of any polygon. Primitive: LineLoop.</summary>
        public void DrawLineLoop(float[] pts, Color4 color) => Draw(PrimitiveType.LineLoop, pts, color);

        /// <summary>A single point. Primitive: Points. Size is in screen pixels.</summary>
        public void DrawPoint(float x, float y, float size, Color4 color)
        {
            GL.PointSize(size);
            Draw(PrimitiveType.Points, new[] { x, y }, color);
        }

        /// <summary>Filled triangle, one colour per corner (colours blend across the triangle). Primitive: Triangles.</summary>
        public void DrawTriangle(float x1, float y1, float x2, float y2, float x3, float y3, Color4 c1, Color4 c2, Color4 c3)
            => Draw(PrimitiveType.Triangles, new[] { x1, y1, x2, y2, x3, y3 }, new[] { c1, c2, c3 });

        public void DrawTriangle(float x1, float y1, float x2, float y2, float x3, float y3, Color4 color)
            => DrawTriangle(x1, y1, x2, y2, x3, y3, color, color, color);

        /// <summary>Filled rectangle (x,y = bottom-left corner) with a colour for EACH corner.
        /// Primitive: TriangleStrip. Corner order: bottom-left, bottom-right, top-left, top-right.</summary>
        public void DrawRect(float x, float y, float w, float h, Color4 bl, Color4 br, Color4 tl, Color4 tr)
            => Draw(PrimitiveType.TriangleStrip, new[] { x, y, x + w, y, x, y + h, x + w, y + h }, new[] { bl, br, tl, tr });

        public void DrawRect(float x, float y, float w, float h, Color4 color)
            => DrawRect(x, y, w, h, color, color, color, color);

        /// <summary>Rectangle with a VERTICAL gradient (bottom colour -> top colour).</summary>
        public void DrawRectV(float x, float y, float w, float h, Color4 bottom, Color4 top)
            => DrawRect(x, y, w, h, bottom, bottom, top, top);

        /// <summary>Rectangle with a HORIZONTAL gradient (left colour -> right colour).</summary>
        public void DrawRectH(float x, float y, float w, float h, Color4 left, Color4 right)
            => DrawRect(x, y, w, h, left, right, left, right);

        /// <summary>Rectangle outline. Primitive: LineLoop.</summary>
        public void DrawRectOutline(float x, float y, float w, float h, Color4 color)
            => Draw(PrimitiveType.LineLoop, new[] { x, y, x + w, y, x + w, y + h, x, y + h }, color);

        /// <summary>Filled convex polygon: centre colour fades to edge colour. Primitive: TriangleFan.</summary>
        public void DrawPolygon(float[] pts, Color4 centerColor, Color4 edgeColor)
        {
            // TriangleFan needs a centre point first: use the average of the corners.
            int n = pts.Length / 2;
            float cx = 0f, cy = 0f;
            for (int i = 0; i < n; i++) { cx += pts[2 * i]; cy += pts[2 * i + 1]; }
            cx /= n; cy /= n;

            var v = new float[(n + 2) * 2];
            var c = new Color4[n + 2];
            v[0] = cx; v[1] = cy; c[0] = centerColor;
            for (int i = 0; i <= n; i++)                       // repeat first corner to close the fan
            {
                v[2 + 2 * i] = pts[2 * (i % n)];
                v[3 + 2 * i] = pts[2 * (i % n) + 1];
                c[1 + i] = edgeColor;
            }
            Draw(PrimitiveType.TriangleFan, v, c);
        }

        public void DrawPolygon(float[] pts, Color4 color) => DrawPolygon(pts, color, color);

        /// <summary>Filled part of an ellipse between two angles (degrees, 0 = right, 90 = up).
        /// Primitive: TriangleFan. The fan centre gets centerColor and the rim gets edgeColor,
        /// so the GPU interpolates a RADIAL GRADIENT (e.g. a lit, rounded look).
        /// DrawEllipse / DrawCircle are built on top of this function.</summary>
        public void DrawEllipseSector(float cx, float cy, float rx, float ry, float startDeg, float endDeg,
                                      Color4 centerColor, Color4 edgeColor, int segments = 40)
        {
            var v = new float[(segments + 2) * 2];
            var c = new Color4[segments + 2];
            v[0] = cx; v[1] = cy; c[0] = centerColor;          // fan centre
            for (int i = 0; i <= segments; i++)
            {
                float a = MathHelper.DegreesToRadians(startDeg + (endDeg - startDeg) * i / segments);
                v[2 + 2 * i] = cx + MathF.Cos(a) * rx;         // parametric ellipse equation
                v[3 + 2 * i] = cy + MathF.Sin(a) * ry;
                c[1 + i] = edgeColor;
            }
            Draw(PrimitiveType.TriangleFan, v, c);
        }

        public void DrawEllipseSector(float cx, float cy, float rx, float ry, float startDeg, float endDeg, Color4 color, int segments = 40)
            => DrawEllipseSector(cx, cy, rx, ry, startDeg, endDeg, color, color, segments);

        /// <summary>REQUIRED SHAPE: DrawEllipse (filled, radial gradient centre -> edge). Primitive: TriangleFan.</summary>
        public void DrawEllipse(float cx, float cy, float rx, float ry, Color4 centerColor, Color4 edgeColor, int segments = 40)
            => DrawEllipseSector(cx, cy, rx, ry, 0f, 360f, centerColor, edgeColor, segments);

        public void DrawEllipse(float cx, float cy, float rx, float ry, Color4 color, int segments = 40)
            => DrawEllipseSector(cx, cy, rx, ry, 0f, 360f, color, color, segments);

        /// <summary>REQUIRED SHAPE: DrawCircle (filled). A circle is an ellipse with rx = ry.</summary>
        public void DrawCircle(float cx, float cy, float r, Color4 centerColor, Color4 edgeColor, int segments = 40)
            => DrawEllipseSector(cx, cy, r, r, 0f, 360f, centerColor, edgeColor, segments);

        public void DrawCircle(float cx, float cy, float r, Color4 color, int segments = 40)
            => DrawEllipseSector(cx, cy, r, r, 0f, 360f, color, color, segments);

        /// <summary>Ellipse outline. Primitive: LineLoop.</summary>
        public void DrawEllipseOutline(float cx, float cy, float rx, float ry, Color4 color, int segments = 40)
        {
            var v = new float[segments * 2];
            for (int i = 0; i < segments; i++)
            {
                float a = MathHelper.TwoPi * i / segments;
                v[2 * i] = cx + MathF.Cos(a) * rx;
                v[2 * i + 1] = cy + MathF.Sin(a) * ry;
            }
            Draw(PrimitiveType.LineLoop, v, color);
        }

        public void DrawCircleOutline(float cx, float cy, float r, Color4 color, int segments = 40)
            => DrawEllipseOutline(cx, cy, r, r, color, segments);

        public void Dispose()
        {
            GL.DeleteBuffer(_vbo);
            GL.DeleteVertexArray(_vao);
        }
    }

    // ---------------------------------------------------------------------------------
    //  4c. LINE FONT  -  a tiny stroke font so we can show text (timer, messages) using only
    //  line segments (no textures, no font files). Each glyph is a list of segments on a
    //  4 x 6 grid (x to the right, y up). Segments are drawn with DrawThickLine.
    // ---------------------------------------------------------------------------------
    internal static class LineFont
    {
        private static readonly Dictionary<char, float[]> Glyphs = Build();

        private static Dictionary<char, float[]> Build()
        {
            var d = new Dictionary<char, float[]>();
            void Add(char c, string segments)
            {
                var list = new List<float>();
                foreach (string seg in segments.Split(';'))
                    foreach (string n in seg.Split(','))
                        list.Add(float.Parse(n, CultureInfo.InvariantCulture));
                d[c] = list.ToArray();
            }

            // letters
            Add('A', "0,0,0,4;0,4,2,6;2,6,4,4;4,4,4,0;0,3,4,3");
            Add('C', "4,6,0,6;0,6,0,0;0,0,4,0");
            Add('D', "0,0,0,6;0,6,3,6;3,6,4,5;4,5,4,1;4,1,3,0;3,0,0,0");
            Add('E', "4,6,0,6;0,6,0,0;0,0,4,0;0,3,3,3");
            Add('F', "0,0,0,6;0,6,4,6;0,3,3,3");
            Add('G', "4,6,0,6;0,6,0,0;0,0,4,0;4,0,4,3;4,3,2,3");
            Add('H', "0,0,0,6;4,0,4,6;0,3,4,3");
            Add('I', "1,6,3,6;2,6,2,0;1,0,3,0");
            Add('L', "0,6,0,0;0,0,4,0");
            Add('M', "0,0,0,6;0,6,2,3;2,3,4,6;4,6,4,0");
            Add('N', "0,0,0,6;0,6,4,0;4,0,4,6");
            Add('O', "0,0,0,6;0,6,4,6;4,6,4,0;4,0,0,0");
            Add('P', "0,0,0,6;0,6,4,6;4,6,4,3;4,3,0,3");
            Add('R', "0,0,0,6;0,6,4,6;4,6,4,3;4,3,0,3;1,3,4,0");
            Add('S', "4,6,0,6;0,6,0,3;0,3,4,3;4,3,4,0;4,0,0,0");
            Add('T', "0,6,4,6;2,6,2,0");
            Add('U', "0,6,0,0;0,0,4,0;4,0,4,6");
            Add('V', "0,6,2,0;2,0,4,6");
            Add('W', "0,6,1,0;1,0,2,3;2,3,3,0;3,0,4,6");
            Add('Y', "0,6,2,3;4,6,2,3;2,3,2,0");
            // digits
            Add('0', "0,0,0,6;0,6,4,6;4,6,4,0;4,0,0,0");
            Add('1', "1,5,2,6;2,6,2,0;1,0,3,0");
            Add('2', "0,6,4,6;4,6,4,3;4,3,0,3;0,3,0,0;0,0,4,0");
            Add('3', "0,6,4,6;4,6,4,0;4,0,0,0;0,3,4,3");
            Add('4', "0,6,0,3;0,3,4,3;4,6,4,0");
            Add('5', "4,6,0,6;0,6,0,3;0,3,4,3;4,3,4,0;4,0,0,0");
            Add('6', "4,6,0,6;0,6,0,0;0,0,4,0;4,0,4,3;4,3,0,3");
            Add('7', "0,6,4,6;4,6,4,0");
            Add('8', "0,0,0,6;0,6,4,6;4,6,4,0;4,0,0,0;0,3,4,3");
            Add('9', "0,3,0,6;0,6,4,6;4,6,4,0;0,3,4,3;4,0,0,0");
            // punctuation
            Add('.', "2,0,2,0.5");
            Add(':', "2,1.2,2,1.7;2,4.2,2,4.7");
            Add('!', "2,6,2,2;2,0,2,0.5");
            return d;
        }

        /// <summary>Width of the text in world units when drawn with the given height.</summary>
        public static float Measure(string text, float height) => text.Length * height - height / 3f;

        /// <summary>Draws text with its bottom-left corner at (x, y). Each character is 4 units wide
        /// plus a 2-unit gap, where 1 unit = height / 6.</summary>
        public static void Draw(Renderer r, string text, float x, float y, float height, Color4 color)
        {
            float u = height / 6f;
            float thickness = height * 0.13f;
            foreach (char raw in text)
            {
                char c = char.ToUpperInvariant(raw);
                if (Glyphs.TryGetValue(c, out float[] g))
                {
                    for (int i = 0; i + 3 < g.Length; i += 4)
                        r.DrawThickLine(x + g[i] * u, y + g[i + 1] * u, x + g[i + 2] * u, y + g[i + 3] * u, thickness, color);
                }
                x += 6f * u;   // advance to the next character (space has no glyph, only the advance)
            }
        }

        /// <summary>Text with a dark drop shadow so it stays readable on any background.</summary>
        public static void DrawShadowed(Renderer r, string text, float x, float y, float height, Color4 color)
        {
            float o = Math.Max(1.5f, height * 0.07f);
            Draw(r, text, x + o, y - o, height, Col.Rgb(0, 0, 0, 0.6f));
            Draw(r, text, x, y, height, color);
        }

        /// <summary>Draws the text horizontally centred on centerX.</summary>
        public static void DrawCentered(Renderer r, string text, float centerX, float y, float height, Color4 color)
            => DrawShadowed(r, text, centerX - Measure(text, height) / 2f, y, height, color);
    }

    // ---------------------------------------------------------------------------------
    //  7. GAME LOGIC CLASSES
    // ---------------------------------------------------------------------------------

    /// <summary>The three game states.</summary>
    internal enum GameState { Playing, Won, Lost }

    /// <summary>Keyboard snapshot for one frame (filled by the window, used by GameManager).</summary>
    internal struct GameInput
    {
        public bool Up, Down, Left, Right, Sprint, Restart;
    }

    /// <summary>
    /// A solid rectangle (desk, chair, locker, bin, ...). Axis-aligned box: x,y = bottom-left corner.
    /// COLLISION (circle vs box): characters are circles. We find the point of the box that is closest
    /// to the circle centre; if it is closer than the radius the circle overlaps the box and we push the
    /// circle out along the line between those two points. Because the push is perpendicular to the
    /// surface, a character slides along walls instead of sticking.
    /// </summary>
    internal class Obstacle
    {
        public readonly string Name;
        public readonly float X, Y, W, H;

        public Obstacle(string name, float x, float y, float w, float h)
        {
            Name = name; X = x; Y = y; W = w; H = h;
        }

        /// <summary>Pushes the circle (centre p, radius) out of this box. Returns true if it was overlapping.</summary>
        public bool ResolveCircle(ref Vector2 p, float radius)
        {
            float nx = Math.Clamp(p.X, X, X + W);       // closest point on the box
            float ny = Math.Clamp(p.Y, Y, Y + H);
            float dx = p.X - nx, dy = p.Y - ny;
            float d2 = dx * dx + dy * dy;
            if (d2 >= radius * radius) return false;    // no overlap

            if (d2 > 0.000001f)
            {
                float d = MathF.Sqrt(d2);
                float push = radius - d;
                p.X += dx / d * push;
                p.Y += dy / d * push;
            }
            else
            {
                // The centre is inside the box: push out through the nearest side.
                float left = p.X - X, right = X + W - p.X, bottom = p.Y - Y, top = Y + H - p.Y;
                float m = Math.Min(Math.Min(left, right), Math.Min(bottom, top));
                if (m == left) p.X = X - radius;
                else if (m == right) p.X = X + W + radius;
                else if (m == bottom) p.Y = Y - radius;
                else p.Y = Y + H + radius;
            }
            return true;
        }
    }

    /// <summary>Common data/movement for the student and the supervisor.
    /// Pos is the centre of the circular collider (about hip height). The drawing is placed
    /// slightly above it (VisualY) because the character's drawing origin is its body centre.</summary>
    internal abstract class Character
    {
        public Vector2 Pos;
        public float Radius;          // collision circle radius
        public float Scale;           // drawing size factor
        public bool FacingRight = true;
        public float Phase;           // running-animation phase (radians), advanced with deltaTime
        public float MoveAmount;      // 0 = standing, 1 = full running animation (smoothed)

        public float VisualY => Pos.Y + 18f * Scale;

        /// <summary>Moves by 'delta', then resolves obstacle collisions and the corridor boundary.</summary>
        protected void MoveWithCollisions(Vector2 delta, List<Obstacle> obstacles, bool canUseExit)
        {
            Pos += delta;
            for (int pass = 0; pass < 3; pass++)                  // a few passes handle corners
                foreach (Obstacle o in obstacles)
                    o.ResolveCircle(ref Pos, Radius);
            KeepInsideCorridor(canUseExit);
        }

        /// <summary>BOUNDARY collision: keep the circle inside the floor area
        /// (x 80..1520, y 60..780). Only the student may pass through the exit opening
        /// in the right wall (y 330..510).</summary>
        private void KeepInsideCorridor(bool canUseExit)
        {
            float minX = 80f + Radius, maxX = 1520f - Radius;
            float minY = 60f + Radius, maxY = 780f - Radius;
            bool inDoorway = canUseExit && MathF.Abs(Pos.Y - 420f) <= 90f - Radius * 0.5f;

            if (Pos.X < minX) Pos.X = minX;
            if (Pos.X > maxX && !inDoorway) Pos.X = maxX;
            if (Pos.X > 1580f) Pos.X = 1580f;
            if (Pos.Y < minY) Pos.Y = minY;
            if (Pos.Y > maxY) Pos.Y = maxY;
        }

        /// <summary>Smoothly fades the running animation in/out.</summary>
        protected void UpdateAnimationAmount(float dt, bool moving)
        {
            float target = moving ? 1f : 0f;
            MoveAmount += (target - MoveAmount) * Math.Min(1f, dt * 12f);
        }
    }

    /// <summary>The student, controlled with the keyboard. Includes the SPRINT + STAMINA system.</summary>
    internal class Player : Character
    {
        // ---- tuning values (units per second) ----
        public const float WalkSpeed = 210f;
        public const float SprintSpeed = 330f;

        // ---- stamina ----
        public const float MaxStamina = 100f;
        private const float DrainPerSecond = 30f;      // while sprinting (about 3.3 s of sprint from full)
        private const float RecoverPerSecond = 18f;    // while not sprinting
        private const float ResumeThreshold = 25f;     // after running out, sprint is locked until stamina reaches this

        public float Stamina = MaxStamina;
        public bool Exhausted;                         // true after stamina hit 0 (until ResumeThreshold)
        public bool IsSprinting;

        public Player()
        {
            Radius = 18f;
            Scale = 0.9f;
            Reset(new Vector2(165f, 235f));
        }

        public void Reset(Vector2 start)
        {
            Pos = start;                               // start position comes from the level data
            FacingRight = true;
            Phase = 0f; MoveAmount = 0f;
            Stamina = MaxStamina; Exhausted = false; IsSprinting = false;
        }

        public void Update(float dt, GameInput input, List<Obstacle> obstacles)
        {
            // 1) Direction from the keys (4 directions, diagonals allowed).
            float dx = 0f, dy = 0f;
            if (input.Right) dx += 1f;
            if (input.Left) dx -= 1f;
            if (input.Up) dy += 1f;
            if (input.Down) dy -= 1f;
            bool moving = dx != 0f || dy != 0f;
            if (moving)
            {
                float len = MathF.Sqrt(dx * dx + dy * dy);   // normalise so diagonals are not faster
                dx /= len; dy /= len;
            }

            // 2) Sprint / stamina (all values scaled by deltaTime).
            if (Exhausted && Stamina >= ResumeThreshold) Exhausted = false;
            IsSprinting = input.Sprint && moving && !Exhausted && Stamina > 0f;
            if (IsSprinting)
            {
                Stamina -= DrainPerSecond * dt;
                if (Stamina <= 0f) { Stamina = 0f; Exhausted = true; IsSprinting = false; }
            }
            else
            {
                Stamina = Math.Min(MaxStamina, Stamina + RecoverPerSecond * dt);
            }

            // 3) Movement: distance = speed * deltaTime.
            float speed = IsSprinting ? SprintSpeed : WalkSpeed;
            if (moving)
                MoveWithCollisions(new Vector2(dx * speed * dt, dy * speed * dt), obstacles, true);

            // 4) Animation state.
            if (dx > 0f) FacingRight = true;
            else if (dx < 0f) FacingRight = false;
            if (moving) Phase += dt * (IsSprinting ? 18f : 11f);
            UpdateAnimationAmount(dt, moving);
        }

        /// <summary>Used when the game is over: stop moving, fade out the running animation.</summary>
        public void Idle(float dt) => UpdateAnimationAmount(dt, false);
    }

    /// <summary>
    /// The school supervisor. SIMPLE CHASE AI (no pathfinding):
    ///   1. every frame compute the direction from the supervisor to the student's CURRENT position;
    ///   2. move that way at 'ChaseSpeed' * deltaTime (a little faster when far away, "catch-up");
    ///   3. obstacles/walls push him out (same collision code as the student), so he slides along them;
    ///   4. if he made much less progress than expected for a short time he is STUCK behind an obstacle:
    ///      he side-steps (perpendicular direction, towards the middle of the corridor) for a moment,
    ///      then chases again.
    /// </summary>
    internal class Supervisor : Character
    {
        // ---- configurable values ----
        public float ChaseSpeed = 225f;               // base speed (student walks at 210, sprints at 330)
        public float CatchUpBonus = 25f;              // extra speed when far from the student
        public float CatchUpDistance = 350f;
        public float StartDelay = 1.0f;               // seconds he waits at the start (fair start)

        private float _delay;
        private float _stuckTime;
        private float _sidestepTimer;
        private float _sidestepSign = 1f;

        public Supervisor()
        {
            Radius = 21f;
            Scale = 1.05f;
            Reset(new Vector2(360f, 640f));
        }

        public void Reset(Vector2 start)
        {
            Pos = start;
            FacingRight = true;
            Phase = 0f; MoveAmount = 0f;
            _delay = StartDelay; _stuckTime = 0f; _sidestepTimer = 0f; _sidestepSign = 1f;
        }

        public void Update(float dt, Vector2 target, List<Obstacle> obstacles)
        {
            if (_delay > 0f)
            {
                _delay -= dt;
                UpdateAnimationAmount(dt, false);
                return;
            }

            // 1) Direction towards the student.
            float dx = target.X - Pos.X, dy = target.Y - Pos.Y;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist < 0.001f) return;
            dx /= dist; dy /= dist;

            // 2) Obstacle avoidance: while side-stepping, move perpendicular (plus a little forward).
            if (_sidestepTimer > 0f)
            {
                _sidestepTimer -= dt;
                float px = -dy * _sidestepSign, py = dx * _sidestepSign;
                float mx = px + dx * 0.35f, my = py + dy * 0.35f;
                float ml = MathF.Sqrt(mx * mx + my * my);
                dx = mx / ml; dy = my / ml;
            }

            // 3) Move with collisions.
            float speed = ChaseSpeed + (dist > CatchUpDistance ? CatchUpBonus : 0f);
            Vector2 before = Pos;
            MoveWithCollisions(new Vector2(dx * speed * dt, dy * speed * dt), obstacles, false);

            // 4) Stuck detection: did we move much less than we wanted to?
            float movedX = Pos.X - before.X, movedY = Pos.Y - before.Y;
            float moved = MathF.Sqrt(movedX * movedX + movedY * movedY);
            if (moved < speed * dt * 0.4f && _sidestepTimer <= 0f)
            {
                _stuckTime += dt;
                if (_stuckTime > 0.25f)
                {
                    _stuckTime = 0f;
                    _sidestepTimer = 0.6f;
                    // Side-step towards the middle of the corridor (y = 420).
                    float perpY = dx;                                   // y component of the perpendicular (-dy, dx)
                    float towardsMiddle = (420f - Pos.Y) * perpY;
                    _sidestepSign = towardsMiddle >= 0f ? 1f : -1f;
                }
            }
            else if (moved >= speed * dt * 0.4f)
            {
                _stuckTime = 0f;
            }

            // 5) Animation state.
            if (movedX > 0.01f) FacingRight = true;
            else if (movedX < -0.01f) FacingRight = false;
            Phase += dt * 10f;
            UpdateAnimationAmount(dt, true);
        }

        /// <summary>COLLISION student-supervisor: circle vs circle. Caught when the circles overlap
        /// (we use 85% of the radii so the catch looks fair).</summary>
        public bool Catches(Player p)
        {
            float dx = p.Pos.X - Pos.X, dy = p.Pos.Y - Pos.Y;
            float reach = (p.Radius + Radius) * 0.85f;
            return dx * dx + dy * dy < reach * reach;
        }

        public void Idle(float dt) => UpdateAnimationAmount(dt, false);
    }

    /// <summary>
    /// LEVEL DATA. A level is only configuration: start positions, supervisor speed and the
    /// positions of the movable objects. The SAME classes (Player, Supervisor, Obstacle, GameManager)
    /// and the SAME drawing functions are used for every level. The fixed parts of the school
    /// (walls, lockers, corner plants, exit door, ceiling fan) are identical in all levels.
    /// Both the collision boxes (GameManager.BuildObstacles) and the drawing (SchoolScene.Draw)
    /// read this data, so what you see is exactly what you collide with.
    /// </summary>
    internal class LevelConfig
    {
        public int Number;
        public Vector2 StudentStart, SupervisorStart;   // centres of the collision circles
        public float SupervisorSpeed;                   // units per second (student walks 210, sprints 330)
        public Vector2[] Desks;                         // desk centres (a chair is added below each desk)
        public Vector2[] TrashBins, RecyclingBins;      // bin centres
        public Vector2[] Benches;                       // bench bottom-left corners (200 x 38)
        public Vector2[] WetFloorSigns;                 // sign centres

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        public static readonly LevelConfig[] All =
        {
            // ---------------- LEVEL 1: the original level (unchanged) ----------------
            new LevelConfig
            {
                Number = 1,
                StudentStart = V(165f, 235f),
                SupervisorStart = V(360f, 640f),
                SupervisorSpeed = 225f,
                Desks = new[] { V(380f, 560f), V(380f, 250f), V(760f, 350f), V(1080f, 560f), V(1080f, 250f) },
                TrashBins = new[] { V(680f, 105f), V(1440f, 640f) },
                RecyclingBins = new[] { V(738f, 105f) },
                Benches = new[] { V(950f, 70f) },
                WetFloorSigns = new[] { V(520f, 430f) }
            },

            // ---------------- LEVEL 2: intermediate ----------------
            // Desks are arranged in three "gates" (x = 400, 780, 1120) with gaps of only ~100 units,
            // so the route to the exit zig-zags. Two extra wet-floor signs and one extra bin
            // narrow the way further, a sixth desk fills the upper right. The supervisor starts
            // closer to the student and is a little faster (240 instead of 225).
            // Every gap is at least 56 units wide (the supervisor needs 42, the student 36),
            // and the exit mat (x 1410..1520, y 330..510) is completely free.
            new LevelConfig
            {
                Number = 2,
                StudentStart = V(165f, 235f),
                SupervisorStart = V(330f, 600f),
                SupervisorSpeed = 240f,
                Desks = new[] { V(400f, 520f), V(400f, 300f), V(780f, 400f), V(1120f, 540f), V(1120f, 300f), V(1300f, 590f) },
                TrashBins = new[] { V(680f, 105f), V(1280f, 420f), V(1440f, 640f) },
                RecyclingBins = new[] { V(738f, 105f) },
                Benches = new[] { V(950f, 70f) },
                WetFloorSigns = new[] { V(600f, 250f), V(950f, 470f) }
            },

            // ---------------- LEVEL 3: final, hardest ----------------
            // 7 desks in three gates (x = 360, 700, 1040) with gaps of 70-90 units, one more desk
            // (1260, 440) in front of the exit mat so the last stretch needs a detour, three benches
            // along the bottom wall, three bins and three wet-floor signs. The supervisor is faster
            // (250) and starts in the middle of the corridor (560, 470), so he cuts the student off:
            // walking the whole way is not enough, the player has to SPRINT at the right moment.
            // All gaps between obstacles are at least 46 units wide (supervisor 42, student 36),
            // and the exit mat (x 1410..1520, y 330..510) is completely free.
            new LevelConfig
            {
                Number = 3,
                StudentStart = V(165f, 235f),
                SupervisorStart = V(560f, 470f),
                SupervisorSpeed = 250f,
                Desks = new[] { V(360f, 470f), V(360f, 280f), V(700f, 590f), V(700f, 380f), V(1040f, 500f), V(1040f, 310f), V(1260f, 440f) },
                TrashBins = new[] { V(1440f, 640f), V(1150f, 600f), V(560f, 320f) },
                RecyclingBins = new Vector2[0],
                Benches = new[] { V(300f, 70f), V(500f, 70f), V(1000f, 70f) },
                WetFloorSigns = new[] { V(540f, 230f), V(860f, 470f), V(880f, 250f) }
            }
        };
    }

    /// <summary>Owns the whole game: current level, state (Playing / Won / Lost), timer, characters,
    /// obstacles and restart. Levels are loaded from LevelConfig data; no code is duplicated per level.</summary>
    internal class GameManager
    {
        public GameState State { get; private set; }
        public float ElapsedTime { get; private set; }      // escape / survival time in seconds
        public LevelConfig Level { get; private set; }      // data of the level being played
        public int LevelIndex { get; private set; }         // 0, 1 or 2
        public float BannerTimer { get; private set; }      // seconds left to show "LEVEL n COMPLETED" (gameplay is NOT paused)
        public int CompletedLevel { get; private set; }     // number shown in that banner
        public float TotalTime => _completedTime + ElapsedTime;   // time over all levels (failed attempts are not counted)
        private float _completedTime;                       // sum of the times of the levels already finished
        public readonly Player Student = new Player();
        public readonly Supervisor Chaser = new Supervisor();
        public readonly List<Obstacle> Obstacles = new List<Obstacle>();

        public GameManager()
        {
            NewGame();
        }

        /// <summary>Starts a completely new game: total time back to 0 and Level 1 loaded
        /// (LoadLevel -> Reset resets obstacles, positions, stamina, timer, banner and state).</summary>
        public void NewGame()
        {
            _completedTime = 0f;
            LoadLevel(0);
        }

        /// <summary>Loads a level from its configuration (index 0 = Level 1) and starts it.</summary>
        public void LoadLevel(int index)
        {
            LevelIndex = index;
            Level = LevelConfig.All[index];
            BuildObstacles();      // clears the old obstacles first, then builds this level's boxes
            Reset();               // positions, supervisor speed, stamina, timer, state = Playing
        }

        /// <summary>Restarts the CURRENT level (never goes back to Level 1): state, timer, positions, stamina,
        /// supervisor speed and animation/AI state are reset from the current level's data.</summary>
        public void Reset()
        {
            State = GameState.Playing;
            ElapsedTime = 0f;
            BannerTimer = 0f;
            CompletedLevel = 0;
            Chaser.ChaseSpeed = Level.SupervisorSpeed;
            Student.Reset(Level.StudentStart);
            Chaser.Reset(Level.SupervisorStart);
        }

        public void Update(float dt, GameInput input)
        {
            if (State == GameState.Playing)
            {
                ElapsedTime += dt;
                BannerTimer = Math.Max(0f, BannerTimer - dt);
                Student.Update(dt, input, Obstacles);
                Chaser.Update(dt, Student.Pos, Obstacles);

                if (StudentAtExit())                                  // WIN is checked first
                {
                    if (LevelIndex < LevelConfig.All.Length - 1)
                    {
                        // AUTOMATIC PROGRESSION: no pause, no key. LoadLevel moves both characters back to
                        // their start positions, so the exit test cannot fire a second time.
                        int finished = Level.Number;
                        _completedTime += ElapsedTime;
                        LoadLevel(LevelIndex + 1);
                        CompletedLevel = finished;                    // short "LEVEL n COMPLETED" banner,
                        BannerTimer = 2.5f;                           // the next level is already running
                    }
                    else
                    {
                        State = GameState.Won;                        // Level 3 finished: final victory
                    }
                }
                else if (Chaser.Catches(Student))
                {
                    State = GameState.Lost;
                }
            }
            else
            {
                // Lost or final victory: no more chase, characters stop.
                Student.Idle(dt);
                Chaser.Idle(dt);
                // SPACE after losing restarts the CURRENT level; SPACE after the final victory starts a NEW GAME (Level 1).
                if (input.Restart)
                {
                    if (State == GameState.Lost) Reset();
                    else NewGame();
                }
            }
        }

        /// <summary>COLLISION student-exit: the student's centre has entered the doorway rectangle
        /// (x 1520..1600, y 330..510).</summary>
        private bool StudentAtExit()
            => Student.Pos.X >= 1530f && Student.Pos.Y >= 330f && Student.Pos.Y <= 510f;

        /// <summary>Collision boxes. They match the drawings in SchoolScene (same data, same sizes).</summary>
        private void BuildObstacles()
        {
            Obstacles.Clear();

            // Fixed parts of the school (same in every level): lockers and corner plants.
            Obstacles.Add(new Obstacle("Lockers left", 150f, 690f, 600f, 90f));
            Obstacles.Add(new Obstacle("Lockers right", 870f, 690f, 480f, 90f));
            Obstacles.Add(new Obstacle("Plant TL", 90f, 726f, 44f, 44f));
            Obstacles.Add(new Obstacle("Plant TR", 1464f, 726f, 44f, 44f));
            Obstacles.Add(new Obstacle("Plant BL", 90f, 78f, 44f, 44f));
            Obstacles.Add(new Obstacle("Plant BR", 1464f, 78f, 44f, 44f));

            // Level-specific objects. Desk = 120 x 64, chair = 42 x 50 below the desk.
            foreach (Vector2 d in Level.Desks)
            {
                Obstacles.Add(new Obstacle("Desk", d.X - 60f, d.Y - 32f, 120f, 64f));
                Obstacles.Add(new Obstacle("Chair", d.X - 21f, d.Y - 89f, 42f, 50f));
            }
            foreach (Vector2 b in Level.TrashBins) Obstacles.Add(new Obstacle("Trash bin", b.X - 24f, b.Y - 24f, 48f, 48f));
            foreach (Vector2 b in Level.RecyclingBins) Obstacles.Add(new Obstacle("Recycling bin", b.X - 24f, b.Y - 24f, 48f, 48f));
            foreach (Vector2 b in Level.Benches) Obstacles.Add(new Obstacle("Bench", b.X, b.Y, 200f, 38f));
            foreach (Vector2 s in Level.WetFloorSigns) Obstacles.Add(new Obstacle("Wet floor sign", s.X - 20f, s.Y - 20f, 40f, 40f));
        }
    }

    // ---------------------------------------------------------------------------------
    //  6. SCHOOL SCENE  -  draws everything in a fixed order (painter's algorithm:
    //     what is drawn later appears on top of what was drawn earlier).
    //
    //  Layout (world units, y grows upward) - UNCHANGED from Stage 1:
    //    Floor area   : x 80..1520, y 60..780
    //    Top wall     : y 780..900  (lockers stand in front of it, windows/clock on it)
    //    Exit         : right wall, opening y 330..510, green mat in front of it
    //    Student start: left side   (inside the blue START zone)
    //    Supervisor   : upper-left, facing the student
    //
    //  Stage 2 changes: every large surface now uses vertex-colour gradients
    //  (floor lighting, walls, sky, lockers, desks, bins, fan, characters, exit glow,
    //  soft shadows).
    // ---------------------------------------------------------------------------------
    internal class SchoolScene
    {
        private readonly Renderer r;

        private float _time;   // seconds since start, accumulated from deltaTime

        public SchoolScene(Renderer renderer) { r = renderer; }

        /// <summary>Called every frame with deltaTime (seconds). All animation is driven by _time.</summary>
        public void Update(float deltaTime)
        {
            _time += deltaTime;
        }

        // Small helpers to derive lighter / darker versions of a colour for gradients.
        private static Color4 Lit(Color4 c) => Col.Shade(c, 1.2f);
        private static Color4 Dim(Color4 c) => Col.Shade(c, 0.78f);

        /// <summary>Soft shadow: dark in the middle, fully transparent at the rim (radial vertex-colour gradient).</summary>
        private void SoftShadow(float cx, float cy, float rx, float ry)
            => r.DrawEllipse(cx, cy, rx, ry, Col.ShadowSoft, Col.ShadowClear);

        public void Draw(GameManager game)
        {
            DrawFloor();
            DrawWalls();
            DrawWallDecorations();
            DrawStartZone();
            DrawExit();

            DrawLockerRow(150f, 10);
            DrawLockerRow(870f, 8);

            // Corner plants are fixed (same in every level).
            DrawPlant(112f, 748f, 0f);
            DrawPlant(1486f, 748f, 1.5f);
            DrawPlant(112f, 100f, 3f);
            DrawPlant(1486f, 100f, 4.5f);

            // Level-specific objects: the same drawing functions, positions come from the level data.
            LevelConfig level = game.Level;
            foreach (Vector2 p in level.Benches) DrawBench(p.X, p.Y);
            foreach (Vector2 p in level.TrashBins) DrawTrashBin(p.X, p.Y, Col.Rgb(95, 100, 108));      // grey bins
            foreach (Vector2 p in level.RecyclingBins) DrawTrashBin(p.X, p.Y, Col.Rgb(50, 140, 80));   // green bins
            foreach (Vector2 p in level.WetFloorSigns) DrawWetFloorSign(p.X, p.Y);

            // Desks with chairs (chairs are placed in front/below each desk).
            foreach (Vector2 p in level.Desks) DrawDeskWithChair(p.X, p.Y);

            // Characters: position, facing and running phase come from the game logic.
            Supervisor sup = game.Chaser;
            DrawSupervisor(sup.Pos.X, sup.VisualY, sup.Scale, sup.FacingRight, sup.Phase, sup.MoveAmount);
            Player stu = game.Student;
            DrawStudent(stu.Pos.X, stu.VisualY, stu.Scale, stu.FacingRight, stu.Phase, stu.MoveAmount);

            // Ceiling fan is drawn after the characters because it hangs above everything else.
            DrawCeilingFan(800f, 560f);

            // HUD (stamina bar, timer) and the win / lose screen are drawn on top of everything.
            DrawHud(game);
        }

        // ============================ FLOOR / WALLS ============================

        private void DrawFloor()
        {
            // Checkered tile floor: 18 x 9 tiles of 80x80.
            // Each tile corner gets its own colour from FloorLight(x,y): bright in the middle of the
            // corridor, darker toward the walls. Because neighbouring tiles share the same corner
            // values, the lighting blends smoothly across the whole floor (vertex colour gradient).
            Color4 tileA = Col.Rgb(240, 230, 202);
            Color4 tileB = Col.Rgb(214, 202, 170);
            for (int i = 0; i < 18; i++)
            {
                for (int j = 0; j < 9; j++)
                {
                    float x = 80f + i * 80f, y = 60f + j * 80f;
                    Color4 baseColor = (i + j) % 2 == 0 ? tileA : tileB;
                    r.DrawRect(x, y, 80f, 80f,
                        Col.Shade(baseColor, FloorLight(x, y)),
                        Col.Shade(baseColor, FloorLight(x + 80f, y)),
                        Col.Shade(baseColor, FloorLight(x, y + 80f)),
                        Col.Shade(baseColor, FloorLight(x + 80f, y + 80f)));
                }
            }
        }

        /// <summary>Brightness factor for the floor: 1.08 at the centre, about 0.80 at the far corners.</summary>
        private static float FloorLight(float x, float y)
        {
            float dx = (x - 800f) / 720f;
            float dy = (y - 420f) / 360f;
            float d = Math.Min(MathF.Sqrt(dx * dx + dy * dy) / 1.4f, 1f);
            return 1.08f - 0.28f * d;
        }

        private void DrawWalls()
        {
            Color4 brickLine = Col.Rgb(95, 105, 128);

            // Top wall: cream paint fading lighter upward + teal lower panel with a vertical gradient.
            r.DrawRectV(0f, 780f, 1600f, 120f, Col.Rgb(222, 212, 186), Col.Rgb(250, 245, 228));
            r.DrawRectV(0f, 780f, 1600f, 36f, Col.Rgb(48, 108, 118), Col.Rgb(80, 150, 160));
            r.DrawThickLine(0f, 817f, 1600f, 817f, 5f, Col.Rgb(40, 85, 95));
            r.DrawLine(0f, 850f, 1600f, 850f, Col.Rgb(205, 195, 168));   // faint panel lines (Lines)
            r.DrawLine(0f, 880f, 1600f, 880f, Col.Rgb(205, 195, 168));

            // Left, right and bottom walls: horizontal/vertical gradients (darker at the outer edge).
            r.DrawRectH(0f, 0f, 80f, 900f, Col.Rgb(104, 114, 138), Col.Rgb(146, 156, 178));
            r.DrawRectH(1520f, 0f, 80f, 900f, Col.Rgb(146, 156, 178), Col.Rgb(104, 114, 138));
            r.DrawRectV(0f, 0f, 1600f, 60f, Col.Rgb(104, 114, 138), Col.Rgb(146, 156, 178));
            for (float y = 15f; y < 900f; y += 30f)
            {
                r.DrawLine(0f, y, 80f, y, brickLine);
                r.DrawLine(1520f, y, 1600f, y, brickLine);
            }
            for (float x = 80f; x < 1520f; x += 60f)
                r.DrawLine(x, 0f, x, 60f, brickLine);
            r.DrawLine(0f, 30f, 1600f, 30f, brickLine);

            // Dark trim where the walls meet the floor.
            r.DrawThickLine(80f, 60f, 1520f, 60f, 6f, Col.Rgb(70, 78, 98));
            r.DrawThickLine(80f, 60f, 80f, 780f, 6f, Col.Rgb(70, 78, 98));
            r.DrawThickLine(1520f, 60f, 1520f, 780f, 6f, Col.Rgb(70, 78, 98));
            r.DrawRectOutline(80f, 60f, 1440f, 720f, Col.Rgb(50, 56, 72));

            // Soft shadows cast by the walls onto the floor: alpha fades from 0.35 to 0 (gradients).
            Color4 sh = Col.Rgb(0, 0, 0, 0.35f), clear = Col.ShadowClear;
            r.DrawRectV(83f, 740f, 1434f, 40f, clear, sh);        // under the top wall
            r.DrawRectH(83f, 63f, 26f, 714f, sh, clear);          // along the left wall
            r.DrawRectH(1491f, 63f, 26f, 714f, clear, sh);        // along the right wall
            r.DrawRectV(83f, 63f, 1434f, 26f, sh, clear);         // along the bottom wall
        }

        private void DrawWallDecorations()
        {
            // Windows on the top wall.
            DrawWindow(200f, 822f);
            DrawWindow(450f, 822f);
            DrawWindow(1200f, 822f);

            // Round wall clock (center of the top wall).
            float cx = 810f, cy = 845f;
            r.DrawCircle(cx, cy, 36f, Col.Rgb(95, 75, 65), Col.Rgb(45, 35, 30));       // frame (radial)
            r.DrawCircle(cx, cy, 31f, Col.White, Col.Rgb(222, 222, 230));               // face (radial)
            for (int i = 0; i < 12; i++)
            {
                float a = MathHelper.TwoPi * i / 12f;
                r.DrawPoint(cx + MathF.Cos(a) * 26f, cy + MathF.Sin(a) * 26f, 4f, Col.Black);   // Points
            }
            r.DrawLine(cx, cy, cx + 14f, cy - 6f, Col.Black);             // hour hand (static)
            // ROTATION: hands are drawn pointing up from (0,0), rotated clockwise (negative angle),
            // then translated to the clock centre. Second hand = 6 degrees per second.
            r.PushTransform(Xf.Rotate(-0.1f * _time) * Xf.Translate(cx, cy));
            r.DrawLine(0f, 0f, 0f, 22f, Col.Black);                      // minute hand (slow)
            r.PopTransform();
            r.PushTransform(Xf.Rotate(-6f * _time) * Xf.Translate(cx, cy));
            r.DrawLine(0f, 0f, 0f, 26f, Col.Rgb(200, 40, 40));           // second hand
            r.PopTransform();
            r.DrawCircle(cx, cy, 3f, Col.Black);

            // Notice board with pinned papers (cork gradient).
            r.DrawRect(960f, 818f, 170f, 66f, Col.WoodDark);
            r.DrawRectV(966f, 824f, 158f, 54f, Col.Rgb(185, 140, 90), Col.Rgb(222, 178, 122));
            Color4[] paper = { Col.White, Col.Rgb(255, 238, 150), Col.Rgb(255, 190, 200), Col.Rgb(180, 220, 255) };
            for (int i = 0; i < 4; i++)
            {
                float px = 974f + i * 37f;
                r.DrawRectV(px, 832f, 30f, 38f, Dim(paper[i]), paper[i]);
                r.DrawLine(px + 5f, 858f, px + 25f, 858f, Col.Rgb(120, 120, 120));
                r.DrawLine(px + 5f, 850f, px + 25f, 850f, Col.Rgb(120, 120, 120));
                r.DrawPoint(px + 15f, 866f, 5f, Col.Rgb(200, 30, 30));       // red pin
            }
        }

        private void DrawWindow(float x, float y)
        {
            float w = 130f, h = 60f;
            r.DrawRect(x - 6f, y - 6f, w + 12f, h + 12f, Col.Rgb(250, 250, 245));      // frame
            r.DrawRectV(x, y, w, h, Col.Rgb(205, 232, 250), Col.Rgb(105, 165, 225));   // sky gradient
            r.DrawEllipse(x + 25f, y + 15f, 20f, 7f, Col.Rgb(255, 255, 255, 0.95f), Col.Rgb(255, 255, 255, 0f)); // soft cloud
            r.DrawEllipse(x + 95f, y + 40f, 13f, 13f, Col.Rgb(255, 250, 200), Col.Rgb(255, 210, 70));            // sun
            r.DrawLine(x + w / 2f, y, x + w / 2f, y + h, Col.Rgb(250, 250, 245));
            r.DrawLine(x, y + h / 2f, x + w, y + h / 2f, Col.Rgb(250, 250, 245));
            r.DrawRectOutline(x, y, w, h, Col.Rgb(120, 120, 120));
        }

        // ============================ START / EXIT ============================

        private void DrawStartZone()
        {
            // Translucent blue "start" area; the colour fades from left to right.
            r.DrawRectH(92f, 150f, 150f, 200f, Col.Rgb(70, 130, 255, 0.38f), Col.Rgb(70, 130, 255, 0.12f));
            r.DrawRectOutline(92f, 150f, 150f, 200f, Col.Rgb(50, 100, 220));
            r.DrawTriangle(190f, 170f, 190f, 205f, 225f, 187f,
                           Col.Rgb(50, 100, 220, 0.5f), Col.Rgb(50, 100, 220, 0.5f), Col.Rgb(90, 150, 255, 0.95f));
        }

        private void DrawExit()
        {
            // Green mat on the floor in front of the door: brighter toward the door.
            r.DrawRectH(1410f, 330f, 110f, 180f, Col.Rgb(45, 140, 75), Col.Rgb(95, 205, 120));
            r.DrawRectOutline(1410f, 330f, 110f, 180f, Col.Rgb(30, 110, 55));
            Color4 arrowTail = Col.Rgb(215, 240, 220), arrowTip = Col.White;
            // TRANSLATION animation: the arrows slide 0..10 units toward the exit and back.
            r.PushTransform(Xf.Translate(10f * (0.5f + 0.5f * MathF.Sin(_time * 3f)), 0f));
            r.DrawTriangle(1430f, 395f, 1430f, 445f, 1470f, 420f, arrowTail, arrowTail, arrowTip);
            r.DrawTriangle(1465f, 395f, 1465f, 445f, 1505f, 420f, arrowTail, arrowTail, arrowTip);
            r.PopTransform();

            // Door frame + glowing doorway (daylight) + double door split line.
            r.DrawRect(1520f, 320f, 80f, 200f, Col.Rgb(35, 110, 65));
            r.DrawRectH(1520f, 330f, 80f, 180f, Col.Rgb(255, 238, 170), Col.Rgb(255, 255, 240));
            // SCALING animation: the glow is drawn around (0,0), scaled by a pulsing factor, then moved to the door.
            float pulse = 1f + 0.12f * MathF.Sin(_time * 2f);
            r.PushTransform(Xf.Scale(pulse, pulse) * Xf.Translate(1590f, 420f));
            r.DrawEllipse(0f, 0f, 70f, 110f, Col.Rgb(255, 255, 245, 0.85f), Col.Rgb(255, 255, 235, 0f));          // glow
            r.PopTransform();
            r.DrawLine(1520f, 420f, 1600f, 420f, Col.Rgb(150, 140, 100));
            r.DrawCircle(1534f, 440f, 4f, Col.Rgb(255, 235, 140), Col.Rgb(200, 150, 20));
            r.DrawCircle(1534f, 400f, 4f, Col.Rgb(255, 235, 140), Col.Rgb(200, 150, 20));
            r.DrawThickLine(1520f, 330f, 1520f, 510f, 5f, Col.Rgb(25, 80, 45));

            // "EXIT" sign above the door (letters drawn with thick lines).
            r.DrawRectV(1522f, 528f, 76f, 38f, Col.Rgb(20, 120, 55), Col.Rgb(50, 180, 90));
            r.DrawRectOutline(1522f, 528f, 76f, 38f, Col.White);
            float lx = 1528f, ly = 537f;
            DrawLetterE(lx, ly);
            DrawLetterX(lx + 18f, ly);
            DrawLetterI(lx + 36f, ly);
            DrawLetterT(lx + 50f, ly);
        }

        // Tiny "font": each letter is 13 wide, 20 tall, drawn with thick lines.
        private void DrawLetterE(float x, float y)
        {
            r.DrawThickLine(x, y, x, y + 20f, 3f, Col.White);
            r.DrawThickLine(x, y + 20f, x + 12f, y + 20f, 3f, Col.White);
            r.DrawThickLine(x, y + 10f, x + 10f, y + 10f, 3f, Col.White);
            r.DrawThickLine(x, y, x + 12f, y, 3f, Col.White);
        }
        private void DrawLetterX(float x, float y)
        {
            r.DrawThickLine(x, y, x + 13f, y + 20f, 3f, Col.White);
            r.DrawThickLine(x, y + 20f, x + 13f, y, 3f, Col.White);
        }
        private void DrawLetterI(float x, float y)
        {
            r.DrawThickLine(x + 4f, y, x + 4f, y + 20f, 3f, Col.White);
            r.DrawThickLine(x, y + 20f, x + 8f, y + 20f, 3f, Col.White);
            r.DrawThickLine(x, y, x + 8f, y, 3f, Col.White);
        }
        private void DrawLetterT(float x, float y)
        {
            r.DrawThickLine(x, y + 20f, x + 13f, y + 20f, 3f, Col.White);
            r.DrawThickLine(x + 6.5f, y + 20f, x + 6.5f, y, 3f, Col.White);
        }

        // ============================ SCHOOL OBJECTS ============================

        private void DrawLockerRow(float startX, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = startX + i * 60f, y = 690f, w = 58f, h = 90f;
                // Slightly different blue per locker so the row looks natural.
                Color4 body = (i % 2 == 0) ? Col.Rgb(70, 112, 172) : Col.Rgb(60, 98, 156);
                Color4 dark = Col.Rgb(30, 55, 95);

                r.DrawRectH(x, y, w, h, Dim(body), Lit(body));                          // body: shaded left -> right
                r.DrawRectV(x + 4f, y + 4f, w - 8f, h - 8f, Col.Rgb(75, 118, 180), Col.Rgb(100, 148, 208)); // door panel
                r.DrawRectOutline(x, y, w, h, dark);
                for (int k = 0; k < 4; k++)                                             // ventilation slits (Lines)
                    r.DrawLine(x + 14f, y + 74f - k * 5f, x + 44f, y + 74f - k * 5f, dark);
                r.DrawPoint(x + w - 12f, y + 38f, 6f, Col.Gold);                        // handle (Points)
                r.DrawRectV(x + 16f, y + 14f, 26f, 10f, Col.Rgb(215, 215, 220), Col.White);   // name plate
            }
        }

        private void DrawDeskWithChair(float cx, float cy)
        {
            DrawChair(cx, cy - 62f);
            DrawDesk(cx, cy);
        }

        private void DrawDesk(float cx, float cy)
        {
            float w = 120f, h = 64f;
            SoftShadow(cx + 6f, cy - 8f, w * 0.62f, h * 0.7f);                           // soft shadow
            r.DrawRect(cx - w / 2f, cy - h / 2f, w, h, Col.WoodDark);                    // border
            // Desk top: four different corner colours -> wood looks lit from the top-left.
            r.DrawRect(cx - w / 2f + 4f, cy - h / 2f + 4f, w - 8f, h - 8f,
                       Col.Rgb(168, 116, 66), Col.Rgb(150, 100, 55),     // bottom-left, bottom-right
                       Col.Rgb(205, 152, 96), Col.Rgb(178, 126, 72));    // top-left,    top-right
            r.DrawRectOutline(cx - w / 2f, cy - h / 2f, w, h, Col.Rgb(80, 50, 25));
            // Things lying on the desk: notebook, book and pencil.
            r.DrawRectV(cx - 40f, cy - 14f, 30f, 22f, Col.Rgb(170, 50, 50), Col.Rgb(225, 85, 85));
            r.DrawRect(cx - 36f, cy - 10f, 22f, 14f, Col.White);
            r.DrawRectV(cx + 4f, cy - 10f, 28f, 20f, Col.Rgb(45, 90, 170), Col.Rgb(75, 130, 215));
            r.DrawThickLine(cx + 38f, cy - 18f, cx + 38f, cy + 14f, 4f, Col.Rgb(250, 215, 70), Col.Rgb(220, 170, 20));
        }

        private void DrawChair(float cx, float cy)
        {
            SoftShadow(cx + 3f, cy - 4f, 30f, 28f);
            r.DrawRectV(cx - 21f, cy - 21f, 42f, 42f, Col.Rgb(175, 70, 38), Col.Rgb(225, 115, 70));   // seat
            r.DrawRectOutline(cx - 21f, cy - 21f, 42f, 42f, Col.Rgb(110, 45, 20));
            r.DrawThickLine(cx - 21f, cy - 27f, cx + 21f, cy - 27f, 8f, Col.Rgb(110, 42, 18), Col.Rgb(170, 70, 35)); // backrest
        }

        private void DrawTrashBin(float cx, float cy, Color4 color)
        {
            SoftShadow(cx + 4f, cy - 4f, 30f, 28f);
            r.DrawCircle(cx, cy, 24f, Lit(color), Dim(color));                         // outer wall (radial gradient)
            r.DrawCircle(cx, cy, 18f, Col.Rgb(20, 22, 26), Col.Rgb(62, 66, 74));       // dark inside, lighter at the rim
            r.DrawCircleOutline(cx, cy, 24f, Col.Rgb(30, 30, 35));                      // rim (LineLoop)
            r.DrawEllipse(cx - 5f, cy + 3f, 6f, 4f, Col.White, Col.Rgb(210, 210, 215)); // crumpled paper
            r.DrawEllipse(cx + 5f, cy - 4f, 5f, 4f, Col.Rgb(250, 235, 150), Col.Rgb(220, 195, 90));
        }

        private void DrawPlant(float cx, float cy, float phase)
        {
            // ROTATION: the plant is drawn around (0,0), swayed a few degrees (sine of time),
            // then translated to its position.
            r.PushTransform(Xf.Rotate(5f * MathF.Sin(_time * 1.4f + phase)) * Xf.Translate(cx, cy));
            // Plant seen from above: leaf triangles around a round pot.
            SoftShadow(3f, -3f, 34f, 34f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathHelper.PiOver4;
                float a1 = a - 0.30f, a2 = a + 0.30f;
                Color4 dark = (i % 2 == 0) ? Col.Rgb(30, 110, 45) : Col.Rgb(25, 85, 40);
                Color4 light = (i % 2 == 0) ? Col.Rgb(95, 200, 90) : Col.Rgb(70, 165, 75);
                // Dark at the leaf base (near the pot), light at the tip -> 3 different vertex colours.
                r.DrawTriangle(MathF.Cos(a1) * 8f, MathF.Sin(a1) * 8f,
                               MathF.Cos(a2) * 8f, MathF.Sin(a2) * 8f,
                               MathF.Cos(a) * 30f, MathF.Sin(a) * 30f, dark, dark, light);
            }
            r.DrawCircle(0f, 0f, 10f, Col.Rgb(205, 115, 70), Col.Rgb(140, 70, 38));    // pot
            r.DrawCircle(0f, 0f, 6f, Col.Rgb(60, 40, 25), Col.Rgb(100, 70, 42));        // soil
            r.PopTransform();
        }

        private void DrawBench(float x, float y)
        {
            float w = 200f, h = 38f;
            SoftShadow(x + w / 2f + 4f, y + h / 2f - 4f, w * 0.58f, h * 0.9f);
            r.DrawRectV(x, y, w, h, Col.Rgb(125, 82, 42), Col.Rgb(175, 122, 70));
            for (int i = 1; i < 4; i++)                                             // wooden slats
                r.DrawLine(x, y + i * h / 4f, x + w, y + i * h / 4f, Col.Rgb(95, 60, 28));
            r.DrawRectOutline(x, y, w, h, Col.Rgb(80, 50, 25));
        }

        private void DrawWetFloorSign(float cx, float cy)
        {
            SoftShadow(cx + 4f, cy - 8f, 30f, 22f);
            // Yellow gradient: orange at the base corners, bright yellow at the tip.
            r.DrawTriangle(cx - 22f, cy - 20f, cx + 22f, cy - 20f, cx, cy + 26f,
                           Col.Rgb(235, 160, 20), Col.Rgb(235, 160, 20), Col.Rgb(255, 235, 80));
            r.DrawLineLoop(new[] { cx - 22f, cy - 20f, cx + 22f, cy - 20f, cx, cy + 26f }, Col.Black);
            r.DrawThickLine(cx, cy - 2f, cx, cy + 12f, 4f, Col.Black);              // "!" mark
            r.DrawCircle(cx, cy - 10f, 2.5f, Col.Black);
        }

        private void DrawCeilingFan(float cx, float cy)
        {
            // Faint shadow of the fan on the floor and a ring showing the area the blades sweep.
            SoftShadow(cx + 12f, cy - 14f, 90f, 90f);
            r.DrawCircleOutline(cx, cy, 78f, Col.Rgb(0, 0, 0, 0.12f), 60);
            Color4 bladeMid = Col.Rgb(165, 115, 75, 0.97f);
            Color4 bladeEdge = Col.Rgb(95, 60, 35, 0.97f);
            Color4 markerMid = Col.Rgb(235, 195, 115, 0.97f);   // one lighter blade so the rotation is easy to see
            Color4 outline = Col.Rgb(70, 45, 25);

            // ROTATION (animated): the blades are drawn around (0,0). The matrix
            //   Rotate(angle) * Translate(cx, cy)
            // first rotates them about their own centre, then moves them to the fan position.
            // angle = time * 200 degrees per second (deltaTime based, independent of frame rate).
            float fanAngle = _time * 200f;
            r.PushTransform(Xf.Rotate(fanAngle) * Xf.Translate(cx, cy));
            r.DrawEllipse(-40f, 0f, 36f, 10f, markerMid, bladeEdge);
            r.DrawEllipse(40f, 0f, 36f, 10f, bladeMid, bladeEdge);
            r.DrawEllipse(0f, -40f, 10f, 36f, bladeMid, bladeEdge);
            r.DrawEllipse(0f, 40f, 10f, 36f, bladeMid, bladeEdge);
            r.DrawEllipseOutline(-40f, 0f, 36f, 10f, outline);
            r.DrawEllipseOutline(40f, 0f, 36f, 10f, outline);
            r.DrawEllipseOutline(0f, -40f, 10f, 36f, outline);
            r.DrawEllipseOutline(0f, 40f, 10f, 36f, outline);
            r.PopTransform();

            // Motor hub (does not need to rotate): metallic radial gradient.
            r.DrawCircle(cx, cy, 15f, Col.Rgb(110, 114, 126), Col.Rgb(45, 48, 58));
            r.DrawCircleOutline(cx, cy, 15f, Col.Black);
            r.DrawCircle(cx, cy, 6f, Col.White, Col.Rgb(160, 160, 175));
        }

        // ============================ HUD + END SCREENS ============================
        // Drawn last, with no transformation (identity matrix): stamina bar, timer, controls hint,
        // and the WIN / LOSE overlay. Text uses the stroke font (class LineFont).

        private void DrawHud(GameManager g)
        {
            // --- Stamina bar (on the bottom wall) ---
            Player p = g.Student;
            float frac = p.Stamina / Player.MaxStamina;
            float bx = 300f, by = 17f, bw = 260f, bh = 26f;

            LineFont.DrawShadowed(r, "STAMINA", 100f, 17f, 26f, Col.White);
            r.DrawRect(bx - 3f, by - 3f, bw + 6f, bh + 6f, Col.Rgb(20, 22, 30));                      // frame
            r.DrawRectV(bx, by, bw, bh, Col.Rgb(55, 58, 70), Col.Rgb(80, 84, 98));                    // empty part

            // Fill colour: green when full, red when low (Mix = linear blend between two colours).
            Color4 fillColor = p.Exhausted ? Col.Rgb(200, 50, 50) : Col.Mix(Col.Rgb(230, 60, 50), Col.Rgb(70, 210, 100), frac);
            if (frac > 0.001f)
                r.DrawRectV(bx, by, bw * frac, bh, Dim(fillColor), Lit(fillColor));                   // gradient fill
            r.DrawRectOutline(bx - 3f, by - 3f, bw + 6f, bh + 6f, p.IsSprinting ? Col.Gold : Col.White);

            // --- Controls hint ---
            LineFont.DrawShadowed(r, "LEVEL " + g.Level.Number, 600f, 17f, 26f, Col.Gold);
            LineFont.DrawShadowed(r, "WASD MOVE   SHIFT SPRINT", 810f, 22f, 16f, Col.Rgb(235, 235, 245));

            // --- Escape timer (on the bottom wall, right side) ---
            string time = "TIME " + g.ElapsedTime.ToString("0.0", CultureInfo.InvariantCulture);
            LineFont.DrawShadowed(r, time, 1500f - LineFont.Measure(time, 26f), 17f, 26f, Col.White);

            // --- Short "LEVEL n COMPLETED" banner after an automatic level change.
            // It is only drawn on top: the new level is already running and needs no key press.
            if (g.BannerTimer > 0f && g.State == GameState.Playing)
            {
                float a = Math.Min(1f, g.BannerTimer / 0.6f);                                        // fades out at the end
                r.DrawRect(450f, 705f, 700f, 70f, Col.Rgb(0, 0, 0, 0.55f * a));
                LineFont.DrawCentered(r, "LEVEL " + g.CompletedLevel + " COMPLETED", 800f, 723f, 34f, Col.Rgb(255, 225, 90, a));
            }

            // --- Game over overlays ---
            if (g.State == GameState.Playing) return;

            bool won = g.State == GameState.Won;                       // Won = ALL THREE levels finished
            r.DrawRect(0f, 0f, 1600f, 900f, Col.Rgb(0, 0, 0, 0.55f));                                 // dim the scene
            Color4 panelTop = won ? Col.Rgb(30, 110, 60) : Col.Rgb(120, 30, 35);
            Color4 panelBottom = won ? Col.Rgb(15, 55, 35) : Col.Rgb(55, 15, 20);
            r.DrawRectV(300f, 250f, 1000f, 400f, panelBottom, panelTop);
            r.DrawRectOutline(300f, 250f, 1000f, 400f, won ? Col.Gold : Col.Rgb(255, 110, 100));
            r.DrawRectOutline(310f, 260f, 980f, 380f, won ? Col.Gold : Col.Rgb(255, 110, 100));

            if (won)
            {
                // FINAL VICTORY: SPACE starts a new game from Level 1.
                LineFont.DrawCentered(r, "YOU ESCAPED THE SCHOOL!", 800f, 510f, 40f, Col.Rgb(255, 225, 90));
                LineFont.DrawCentered(r, "ALL 3 LEVELS COMPLETED", 800f, 430f, 34f, Col.White);
                LineFont.DrawCentered(r, "TOTAL TIME " + g.TotalTime.ToString("0.0", CultureInfo.InvariantCulture) + " S", 800f, 350f, 34f, Col.White);
                float pulse = 0.55f + 0.45f * MathF.Sin(_time * 4f);
                LineFont.DrawCentered(r, "PRESS SPACE TO PLAY AGAIN", 800f, 290f, 28f, Col.Rgb(255, 255, 255, pulse));
            }
            else
            {
                LineFont.DrawCentered(r, "CAUGHT!", 800f, 500f, 90f, Col.Rgb(255, 90, 80));
                LineFont.DrawCentered(r, "LEVEL " + g.Level.Number + "   YOU LASTED " + g.ElapsedTime.ToString("0.0", CultureInfo.InvariantCulture) + " S", 800f, 410f, 36f, Col.White);
                // Blinking restart prompt (alpha pulses with time): restarts the CURRENT level.
                float blink = 0.55f + 0.45f * MathF.Sin(_time * 4f);
                LineFont.DrawCentered(r, "PRESS SPACE TO RESTART LEVEL", 800f, 300f, 28f, Col.Rgb(255, 255, 255, blink));
            }
        }

        // ============================ CHARACTERS ============================
        // Each character is drawn in LOCAL coordinates around its own origin (0,0) = body centre.
        // It is then PLACED in the world by a model matrix that the vertex shader applies:
        //
        //     place = Scale(s, s*squash)  *  [ReflectX]  *  Translate(x, y)
        //
        //   Scale      : character size (+ a small squash/stretch while running)
        //   ReflectX   : only when the character faces left -> mirrors it (x becomes -x)
        //   Translate  : moves it to its position in the corridor
        // (In OpenTK the LEFT matrix is applied FIRST.)
        //
        // RUNNING ANIMATION: every limb is drawn hanging from its own pivot at (0,0) and is
        // rotated about that pivot by  swing = sin(phase) * 35 degrees, then translated to the
        // hip/shoulder. 'phase' grows with deltaTime. Legs swing opposite to each other and each
        // arm swings opposite to the leg on the same side. The upper body also bobs up and down
        // (translation) twice per step cycle.

        private void DrawStudent(float x, float y, float s, bool facingRight, float phase, float amount)
        {
            float swing = MathF.Sin(phase) * 35f * amount;                     // limb angle in degrees
            float bob = MathF.Abs(MathF.Sin(phase)) * 3f * amount;            // body bounce (translation)
            float squash = 1f + 0.03f * amount * MathF.Sin(phase * 2f);        // tiny stretch (scaling)

            Matrix4 place = Xf.Scale(s, s * squash);                  // 1) scaling
            if (!facingRight) place = place * Xf.ReflectX();          // 2) reflection (turn around)
            place = place * Xf.Translate(x, y);                       // 3) translation
            r.PushTransform(place);

            Color4 shirt = Col.Rgb(120, 175, 235);
            Color4 pants = Col.Rgb(40, 55, 110);
            Color4 hair = Col.Rgb(85, 52, 30);
            Color4 skinCenter = Col.Shade(Col.Skin, 1.08f);
            Color4 skinEdge = Col.Shade(Col.Skin, 0.84f);
            Color4 bag = Col.Rgb(205, 55, 55);

            SoftShadow(0f, -44f, 28f, 9f);                                                            // ground shadow
            DrawLeg(-7f, -8f, swing, 9f, pants, Dim(pants), Col.White, Col.Rgb(195, 195, 208), 10f);  // legs (swing opposite)
            DrawLeg(7f, -8f, -swing, 9f, pants, Dim(pants), Col.White, Col.Rgb(195, 195, 208), 10f);

            r.PushTransform(Xf.Translate(0f, bob));                   // everything above the hips bobs
            r.DrawEllipse(-5f, 2f, 25f, 20f, Lit(bag), Dim(bag));                                     // backpack (left side -> visible when reflected)
            r.DrawRectV(-15f, -16f, 30f, 38f, Dim(shirt), Lit(shirt));                                // shirt
            r.DrawRectV(-15f, -16f, 30f, 8f, Dim(pants), pants);                                      // belt / shorts
            r.DrawTriangle(-9f, 22f, 9f, 22f, 0f, 9f, Col.White, Col.White, Col.Rgb(205, 210, 225));  // collar
            r.DrawCircle(9f, 8f, 3f, Col.Rgb(255, 235, 140), Col.Rgb(205, 150, 20));                  // school badge (right side)
            DrawArm(-15f, 18f, -swing, -1f, 7f, shirt, Dim(shirt), 4.5f, false);                      // arms (opposite to legs)
            DrawArm(15f, 18f, swing, 1f, 7f, shirt, Dim(shirt), 4.5f, false);
            r.DrawRectV(-4f, 21f, 8f, 7f, skinEdge, Col.Skin);                                        // neck

            r.DrawCircle(-17f, 38f, 4.5f, skinCenter, skinEdge);                                      // ears
            r.DrawCircle(17f, 38f, 4.5f, skinCenter, skinEdge);
            r.DrawCircle(0f, 40f, 17f, skinCenter, skinEdge);                                         // head (radial gradient)
            r.DrawEllipseSector(0f, 42f, 18.5f, 17f, 0, 180, Lit(hair), Dim(hair));                   // hair (half ellipse)
            r.DrawTriangle(-17f, 41f, -2f, 41f, -9f, 31f, hair, hair, Dim(hair));                     // fringe
            r.DrawTriangle(-2f, 41f, 17f, 41f, 8f, 32f, hair, hair, Dim(hair));
            r.DrawPoint(-6f, 38f, 5f, Col.Black);                                                     // eyes (Points)
            r.DrawPoint(6f, 38f, 5f, Col.Black);
            r.DrawEllipse(-11f, 32f, 3.5f, 2.5f, Col.Rgb(255, 140, 140, 0.7f), Col.Rgb(255, 140, 140, 0f)); // blush
            r.DrawEllipse(11f, 32f, 3.5f, 2.5f, Col.Rgb(255, 140, 140, 0.7f), Col.Rgb(255, 140, 140, 0f));
            r.DrawLineStrip(new[] { -5f, 32f, -2f, 29.5f, 2f, 29.5f, 5f, 32f }, Col.Black);           // smile (LineStrip)
            r.PopTransform();   // end of bob

            r.PopTransform();   // end of placement
        }

        private void DrawSupervisor(float x, float y, float s, bool facingRight, float phase, float amount)
        {
            float swing = MathF.Sin(phase) * 35f * amount;
            float bob = MathF.Abs(MathF.Sin(phase)) * 3f * amount;
            float squash = 1f + 0.03f * amount * MathF.Sin(phase * 2f);

            Matrix4 place = Xf.Scale(s, s * squash);                  // scaling
            if (!facingRight) place = place * Xf.ReflectX();          // reflection (clipboard switches hands)
            place = place * Xf.Translate(x, y);                       // translation
            r.PushTransform(place);

            Color4 suit = Col.Rgb(65, 68, 82);
            Color4 suitDark = Col.Rgb(40, 42, 52);
            Color4 gray = Col.Rgb(180, 180, 185);
            Color4 skinCenter = Col.Shade(Col.Skin, 1.08f);
            Color4 skinEdge = Col.Shade(Col.Skin, 0.84f);
            Color4 red = Col.Rgb(200, 40, 45);
            Color4 shoeC = Col.Rgb(75, 75, 85);

            SoftShadow(0f, -44f, 31f, 10f);                                                           // ground shadow
            DrawLeg(-8f, -8f, swing, 11f, suitDark, Dim(suitDark), shoeC, Col.Black, 11f);            // legs
            DrawLeg(8f, -8f, -swing, 11f, suitDark, Dim(suitDark), shoeC, Col.Black, 11f);

            r.PushTransform(Xf.Translate(0f, bob));                   // upper body bobs
            r.DrawRectV(-19f, -16f, 38f, 40f, Dim(suit), Lit(suit));                                  // suit jacket
            r.DrawTriangle(-19f, 24f, -4f, 24f, -8f, -4f, suitDark, suitDark, Dim(suitDark));         // lapels
            r.DrawTriangle(19f, 24f, 4f, 24f, 8f, -4f, suitDark, suitDark, Dim(suitDark));
            r.DrawTriangle(-9f, 24f, 9f, 24f, 0f, 6f, Col.White, Col.White, Col.Rgb(210, 214, 228));  // shirt collar
            r.DrawTriangle(-3.5f, 18f, 3.5f, 18f, 0f, -8f, Lit(red), Lit(red), Dim(red));             // red tie
            r.DrawCircle(0f, 18f, 3.5f, Lit(red), Dim(red));                                          // tie knot
            r.DrawLineStrip(new[] { -6f, 25f, 0f, 8f, 6f, 25f }, gray);                               // whistle chain (LineStrip)
            r.DrawCircle(0f, 7f, 3.5f, Col.Rgb(255, 235, 140), Col.Rgb(205, 150, 20));                // whistle
            DrawArm(-19f, 20f, -swing * 0.35f, -1f, 9f, suit, Dim(suit), 5f, true);                   // left arm holds the clipboard (small swing)
            DrawArm(19f, 20f, swing, 1f, 9f, suit, Dim(suit), 5f, false);                            // right arm
            r.DrawRectV(-5f, 23f, 10f, 8f, skinEdge, Col.Skin);                                       // neck

            r.DrawEllipse(-19f, 40f, 4f, 7f, Lit(gray), Dim(gray));                                   // gray side hair
            r.DrawEllipse(19f, 40f, 4f, 7f, Lit(gray), Dim(gray));
            r.DrawCircle(0f, 42f, 19f, skinCenter, skinEdge);                                         // head (radial gradient)
            r.DrawEllipseSector(0f, 46f, 15f, 10f, 20, 160, Lit(gray), Dim(gray));                    // gray hair on top
            r.DrawCircleOutline(-7f, 43f, 5.5f, Col.Black);                                           // glasses (LineLoop)
            r.DrawCircleOutline(7f, 43f, 5.5f, Col.Black);
            r.DrawLine(-1.5f, 43f, 1.5f, 43f, Col.Black);
            r.DrawPoint(-7f, 43f, 4f, Col.Black);                                                     // eyes (Points)
            r.DrawPoint(7f, 43f, 4f, Col.Black);
            r.DrawThickLine(-12f, 51f, -3f, 47.5f, 2.5f, Col.Rgb(90, 90, 95));                        // angry eyebrows
            r.DrawThickLine(12f, 51f, 3f, 47.5f, 2.5f, Col.Rgb(90, 90, 95));
            r.DrawEllipse(0f, 35f, 8f, 3f, Col.Rgb(125, 125, 130), Col.Rgb(70, 70, 76));              // moustache
            r.DrawLineStrip(new[] { -4f, 30f, -1.5f, 31.5f, 1.5f, 31.5f, 4f, 30f }, Col.Rgb(120, 40, 40)); // frown
            r.PopTransform();   // end of bob

            r.PopTransform();   // end of placement
        }

        /// <summary>A leg hanging from the hip pivot. ROTATION: drawn pointing down from (0,0),
        /// rotated by 'angle' about the hip, then translated to the hip position.</summary>
        private void DrawLeg(float hipX, float hipY, float angle, float thickness,
                             Color4 topColor, Color4 bottomColor, Color4 shoeCenter, Color4 shoeEdge, float shoeRx)
        {
            r.PushTransform(Xf.Rotate(angle) * Xf.Translate(hipX, hipY));
            r.DrawThickLine(0f, 0f, 0f, -26f, thickness, topColor, bottomColor);   // leg
            r.DrawEllipse(0f, -30f, shoeRx, 5f, shoeCenter, shoeEdge);             // shoe
            r.PopTransform();
        }

        /// <summary>An arm hanging from the shoulder pivot (same idea as DrawLeg).
        /// dirX = -1 for the left arm, +1 for the right arm (arm hangs slightly outward).
        /// With holdClipboard = true a clipboard is drawn in the hand and swings with the arm.</summary>
        private void DrawArm(float shoulderX, float shoulderY, float angle, float dirX, float thickness,
                             Color4 sleeveTop, Color4 sleeveEnd, float handRadius, bool holdClipboard)
        {
            Color4 skinCenter = Col.Shade(Col.Skin, 1.08f);
            Color4 skinEdge = Col.Shade(Col.Skin, 0.84f);

            r.PushTransform(Xf.Rotate(angle) * Xf.Translate(shoulderX, shoulderY));
            r.DrawThickLine(0f, 0f, dirX * 11f, -22f, thickness, sleeveTop, sleeveEnd);   // arm
            r.DrawCircle(dirX * 12f, -25f, handRadius, skinCenter, skinEdge);               // hand
            if (holdClipboard)
            {
                r.DrawRectV(-25f, -28f, 17f, 24f, Col.Rgb(120, 82, 45), Col.Rgb(170, 122, 72));   // clipboard
                r.DrawRect(-23f, -25f, 13f, 18f, Col.White);                                        // paper
                r.DrawLine(-21f, -12f, -12f, -12f, Col.Rgb(120, 120, 120));
                r.DrawLine(-21f, -17f, -12f, -17f, Col.Rgb(120, 120, 120));
            }
            r.PopTransform();
        }
    }
}
