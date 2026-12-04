#[compute]
#version 450

struct Agent {
  float x;
  float y;
  float angle;
  float life;
  uint specie;
};


struct Params {
    uint numAgents;
    uint spawn_x;
    uint spawn_y;
    uint width;
    uint height;
    float life;
    float delta;
};


// layout(set = 0, binding = 0) uniform sampler2D INPUT_TEXTURE;

// Invocations in the (x, y, z) dimension
layout(local_size_x = 1, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) restrict buffer AngleBuffer {
    Agent data[];
}
agent_buffer;

layout(r8, binding = 1) restrict uniform image2D map;

layout(set = 0, binding = 2, std430) readonly buffer ParamsBuffer
{
    Params params;
}
params_buffer;


// The code we want to execute in each invocation
void main() {
    // gl_GlobalInvocationID.x uniquely identifies this invocation across all work groups
    agent_buffer.data[gl_GlobalInvocationID.x].angle = params_buffer.params.spawn_x;
    // // Grab the current pixel's position from the ID of this specific invocation ("thread").
	  // ivec2 coords = ivec2(gl_GlobalInvocationID.xy);
	  // ivec2 dimensions = imageSize(map);
}
