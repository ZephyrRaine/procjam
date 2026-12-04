#[compute]
#version 450

struct Agent {
  float x;
  float y;
  float angle;
  float life;
  uint specie;
};

layout(set = 0, binding = 1) uniform sampler2D INPUT_TEXTURE;

struct Params {
    uint numAgents;
    uint spawn_x;
    uint spawn_y;
    uint width;
    uint height;
    float life;
    float delta;
};


// Invocations in the (x, y, z) dimension
layout(local_size_x = 1, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) restrict buffer AngleBuffer {
    Agent data[];
}
agent_buffer;

layout(rgba32f, set = 0, binding = 3) restrict uniform image2D OUTPUT_TEXTURE;

layout(set = 0, binding = 2, std430) readonly buffer ParamsBuffer
{
    Params params;
}
params_buffer;


// The code we want to execute in each invocation
void main() {
    // gl_GlobalInvocationID.x uniquely identifies this invocation across all work groups
    agent_buffer.data[gl_GlobalInvocationID.x].angle += 1;

		agent_buffer.data[gl_GlobalInvocationID.x].angle = 1.0 - texture(INPUT_TEXTURE, vec2(0.0,0.0)).x;
		vec4 color = vec4(1.0, 0.0, 1.0, 1.0); // Calculated by Compute Shader
		ivec2 texel = ivec2(gl_GlobalInvocationID.xy);
		imageStore(OUTPUT_TEXTURE, texel, color);
}
