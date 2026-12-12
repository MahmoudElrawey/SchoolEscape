#version 330 core
// STAGE 2 FRAGMENT SHADER
// vColor arrives from the vertex shader. Between the vertices of a primitive the GPU
// automatically INTERPOLATES it, so different vertex colours blend smoothly into
// gradients across the shape. The fragment shader just outputs that colour.

in vec4 vColor;
out vec4 FragColor;

void main()
{
    FragColor = vColor;
}
