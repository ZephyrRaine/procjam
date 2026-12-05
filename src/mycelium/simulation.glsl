#[compute]
#version 450
const float TAU = 6.28318530718;
const float PI = 3.14159265359;

struct Params {
    int numAgents;
    int spawn_x;
    int spawn_y;
    int width;
    int height;
    float life;
    float trail_weight;
    float delta;
    float time;
};

struct Agent {
  float x;
  float y;
  float angle;
  float life;
  uint specie;
};
layout(local_size_x = 1, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) restrict buffer AngleBuffer {
    Agent data[];
}
agent_buffer;

layout(set = 0, binding = 1, std430) readonly buffer ParamsBuffer {
    Params params;
}
params_buffer;

layout(set = 0, binding = 2, std430) buffer environment {
    uint data[];
} environment_buffer;

layout(set = 0, binding = 3, std430) buffer trailMapRead {
    uint data[];
} trailMapRead_buffer;

layout(set = 0, binding = 4, std430) buffer trailMapWrite {
    uint data[];
} trailMapWrite_buffer;

//convert vec4 color to uint for byte buffer
uint combineColorComponents(vec4 color) {
    uint combinedColor = uint(color.a * 255.0) << 24u |
    uint(color.b * 255.0) << 16u |
    uint(color.g * 255.0) << 8u |
    uint(color.r * 255.0);
    return combinedColor;
}

//convert uint from byte buffer to vec4 color
vec4 parseCombinedColor(uint combinedColor) {
    uint bitMask = 255u;
    float alpha = float((combinedColor >> 24u) & bitMask) / 255.0;
    float blue = float((combinedColor >> 16u) & bitMask) / 255.0;
    float green = float((combinedColor >> 8u) & bitMask) / 255.0;
    float red = float(combinedColor & bitMask) / 255.0;

    return vec4(red, green, blue, alpha);
}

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

float randRange(uint state, float min, float max) {
  return min + (max-min) * scaleToRange01(state);
}

//from vec2 to which array index in the buffer "maps"
uint getCellIdx(vec2 pos)
{
  uint width = params_buffer.params.width;
  return uint(pos.y) * width + uint(pos.x);
}

uint getCellIdx(float x, float y)
{
  return getCellIdx(vec2(x, y));
}

//return the pixel color of env_map at that position
vec4 sampleEnvMap(vec2 pos)
{
  uint cell = getCellIdx(pos);
  return parseCombinedColor(environment_buffer.data[cell]);
}

vec4 sampleTrailMap(vec2 pos)
{
  uint cell = getCellIdx(pos);
  return parseCombinedColor(trailMapRead_buffer.data[cell]);
}

//check env in general direction :
// |     x       |   y   |    z      |
// |forward - increment|forward|forward+increment| (in radians ofc)
// tofix : we check direction * 1 but we could check further ahead or not by changing it (delta?)
vec3 checkEnv(vec2 pos, float angle, float increment)
{
  vec3 checked = vec3(0.0, 0.0, 0.0);
  vec2 direction = vec2(cos(angle - increment), sin(angle - increment));
  vec2 newPos = pos + direction * 1;
  checked.x = sampleEnvMap(newPos).x;
  direction = vec2(cos(angle), sin(angle));
  newPos = pos + direction * 1;
  checked.y = sampleEnvMap(newPos).x;
  direction = vec2(cos(angle + increment), sin(angle + increment));
  newPos = pos + direction * 1;
  checked.z = sampleEnvMap(newPos).x;
  return checked;
}

// The code we want to execute in each invocation
void main() {
    uint numAgents = params_buffer.params.numAgents;
    uint spawn_x = params_buffer.params.spawn_x;
    uint spawn_y = params_buffer.params.spawn_y;
    uint width = params_buffer.params.width;
    uint height = params_buffer.params.height;
    float life = params_buffer.params.life;
    float delta = params_buffer.params.delta;
    float time = params_buffer.params.time;
    float trail_weight = params_buffer.params.trail_weight;
  
    uint id = gl_GlobalInvocationID.x;

    //this is where we can manage the pool, numAgents and maxAgents could both exist
    if(id >= numAgents) {
      return;
    }
    
    Agent agent = agent_buffer.data[id];
    
    vec2 pos = vec2(agent.x, agent.y);

    float newLife = agent.life - delta;
    float newAngle = agent.angle;
    //only one random used on each iteration, might be bad or not idk
    uint random = hash(uint(pos.y * width + pos.x * height) + hash(id + uint(time * 100000.0)));

    //If an agent has died in the previous frame we "reset" it
    if(agent.life <= 0.0)
    {
      newLife = life;
      pos = vec2(spawn_x, spawn_y);
      newAngle = scaleToRange01(random) * TAU;
    }

    float increment = PI/4.0;
    vec3 samples = checkEnv(pos, newAngle, increment);

    //seeks "whiter" environment
    float winner = max(samples.z, max(samples.x, samples.y));


    // //i removed everything to "smooth" movement but it was something like : 
    // // newAngle += (random - 0.5) * 2.0 + torqueSpeed * deltaTime etc
    // if(winner == samples.y)
    // {
    //   newAngle = newAngle;
    // }
    // else if(winner == samples.x)
    // {
    //   newAngle -= increment;
    // }
    // else if(winner == samples.z)
    // {
    //   newAngle += increment;
    // }
    
    vec2 direction = vec2(cos(agent.angle), sin(agent.angle));
    vec2 newPos = pos + direction * delta * 10;

    
    // Wrap...
    if (newPos.x < 0.0 || newPos.x >= float(width)) {
        newPos.x = mod(newPos.x, float(width));
    }

    if (newPos.y < 0.0 || newPos.y >= float(height)) {
        newPos.y = mod(newPos.y, float(height));
    }
    


    //Save agent data to buffer
		agent_buffer.data[id].x = newPos.x;
		agent_buffer.data[id].y = newPos.y;
		agent_buffer.data[id].life = newLife;
		agent_buffer.data[id].angle = newAngle;


		uint cell = getCellIdx(newPos);
		
		vec4 white = vec4(1.0, 1.0, 1.0, 1.0); // Calculated by Compute Shader
		vec4 current = sampleTrailMap(newPos);
    vec4 new_color = min(current + white * delta * trail_weight,1);
		trailMapWrite_buffer.data[cell] = combineColorComponents(new_color);
		//trailMapWrite_buffer.data[cell] = combineColorComponents(color);

		//This is just to debug the environment is taken into account
		//trailMapWrite_buffer.data[cell] = combineColorComponents(sampleEnvMap(newPos));
}
