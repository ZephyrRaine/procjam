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
    float time;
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


uint hash(uint state) {
    state ^= 2747636419u;
    state *= 2654435769u;
    state ^= state >> 16;
    state *= 2654435769u;
    state ^= state >> 16;
    state *= 2654435769u;
    return state;
}

float scaleToRange01(uint state) {
    return min(1, max(0, float(state) / 4294967295.0));
}

// The code we want to execute in each invocation
void main() {
    Agent current_agent = agent_buffer.data[gl_GlobalInvocationID.x];

		agent_buffer.data[gl_GlobalInvocationID.x].x++;
    vec2 agent_uv = vec2(current_agent.x / params_buffer.params.width, current_agent.y / params_buffer.params.height); 
    
		vec4 color = vec4(1.0, 0.0, 1.0, 1.0); // Calculated by Compute Shader
		ivec2 texel = ivec2(int(agent_uv.x * 512), int(agent_uv.y * 512));
		imageStore(OUTPUT_TEXTURE, texel, color);
}
