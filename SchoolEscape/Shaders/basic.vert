#version 330 core
// STAGE 3 VERTEX SHADER
// Inputs (one set per vertex, read from the VBO):
//   location 0 : aPosition  (x, y)        - vertex position in LOCAL (object) coordinates
//   location 1 : aColor     (r, g, b, a)  - vertex colour
//
// GEOMETRIC TRANSFORMATIONS happen here, on the GPU, using 4x4 matrices:
//   uModel      : translation / rotation / scaling / reflection of the object being drawn
//                 (built on the CPU with Matrix4 in C#, then sent as a uniform)
//   uProjection : converts world coordinates (0..1600, 0..900) to clip space (the 2D camera)
//
// Order of use: local position -> uModel -> world position -> uProjection -> screen.

layout(location = 0) in vec2 aPosition;
layout(location = 1) in vec4 aColor;

uniform mat4 uModel;
uniform mat4 uProjection;

out vec4 vColor;   // sent to the fragment shader (interpolated between vertices)

void main()
{
    gl_Position = uProjection * uModel * vec4(aPosition, 0.0, 1.0);
    vColor = aColor;
}
