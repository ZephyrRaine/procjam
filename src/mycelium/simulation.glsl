#[compute]
#version 450
const float TAU = 6.28318530718;
const float PI = 3.14159265359;

struct Params {
    int max_agent;
    int num_agent;
    int out_agent;
    int spawn_x;
    int spawn_y;
    int width;
    int height;
    float maxlife;
    float move_speed;
    int sensorSize;
    float sensorOffsetDst;
    float sensor_angle_degree;
    float turn_speed;
    float trail_weight;
    float delta;
    float time;
    bool spawnOnFoundFood;
    bool is_frame_even;
};

struct Agent {
  float x;
  float y;
  float angle;
  float life;
  uint specie;
  int food_id;
};

struct Food {
  float x;
  float y;
  int stock;
  int id;
};


layout(local_size_x = 256, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) buffer AgentIn {  Agent[] agents_in; };

// A binding to the buffer we create in our script
layout(set = 0, binding = 1, std430) buffer AgentOut { Agent[]  agents_out; };

layout(set = 0, binding = 2, std430) buffer ParamsBuffer { Params params; };

layout(set = 0, binding = 3, std430) readonly buffer environment {
    uint data[];
} environment_buffer;

layout(set = 0, binding = 4, std430) readonly buffer trailMapRead {
    uint data[];
} trailMapRead_buffer;

layout(set = 0, binding = 5, std430) buffer trailMapWrite {
    uint data[];
} trailMapWrite_buffer;

layout(set = 0, binding = 6, std430) readonly buffer food {
    Food data[];
} food_buffer;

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

float sum_all(vec4 v){
    return dot(vec4(1,1,1,1),v);
}


float scaleToRange01(float state) {
    return min(1, max(0, state / 4294967295.0));
}

// new random generation 
// blog: https://www.reedbeta.com/blog/hash-functions-for-gpu-rendering/
// code: https://gist.github.com/JuanDiegoMontoya/f4226d0fa3c627bb78e82fda67057d6e
// Used as initial seed to the PRNG.
uint rng_state;
uint pcg_hash(uint seed)
{
  uint state = seed * 747796405u + 2891336453u;
  uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
  return (word >> 22u) ^ word;
}

// Used to advance the PCG state.
uint rand_pcg()
{
  uint state = rng_state;
  rng_state = rng_state * 747796405u + 2891336453u;
  uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
  return (word >> 22u) ^ word;
}

// Advances the prng state and returns the corresponding random float.
float rand()
{
  uint x = rand_pcg();
  rng_state = x;
  return float(x)*uintBitsToFloat(0x2f800000u);
}

float rand_range(float min, float max) 
{
  return min + (max-min) * scaleToRange01(rand());
}

vec2 rand_circle(float max_radius)
{
    float r =  max_radius * sqrt(rand());
    float angle = rand() * TAU;
    return vec2( r * cos(angle),  r * sin(angle));
}


//from vec2 to which array index in the buffer "maps"
uint getCellIdx(vec2 pos)
{
  uint width = params.width;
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

vec4 sense(Agent agent, float sensorAngleOffset, Params params) {
    uint id = gl_GlobalInvocationID.x;

    float sensorAngle = agent.angle + sensorAngleOffset;
    vec2 sensorDir = vec2(cos(sensorAngle), sin(sensorAngle));

    vec2 sensorPos = vec2(agent.x, agent.y) + sensorDir * params.sensorOffsetDst;
    int sensorCenterX = int(sensorPos.x);
    int sensorCenterY = int(sensorPos.y);

    vec4 sum = vec4(0,0,0,0);

    //    ivec4 senseWeight = agent.speciesMask * 2 - 1;

    for (int offsetY = -params.sensorSize; offsetY <= params.sensorSize; offsetY++) {
        int sampleY = min(params.height - 1, max(0, sensorCenterY + offsetY));

        uint row = sampleY * params.width;

        for (int offsetX = -params.sensorSize; offsetX <= params.sensorSize; offsetX++) {
            int sampleX = min(params.width - 1, max(0, sensorCenterX + offsetX));

            uint cell = row + sampleX;

            vec4 color = parseCombinedColor(trailMapRead_buffer.data[cell]);
            sum += color;
        }
    }
    return sum;
}

int closest_food_point(vec2 pos)
{
    int closest_id = -1;
    float closest_dist = 1.0 / 0.0; // haha it seesm infinity is 1/0 and does nto throw error (i love it)
    for (int i = 0; i < food_buffer.data.length(); i++)
    {
       vec2 food_pos = vec2(food_buffer.data[i].x,food_buffer.data[i].y);
       vec2 from_pos_to_food = food_pos - pos;
       float dist = dot(from_pos_to_food,from_pos_to_food);
       if (dist < closest_dist)
       {
            closest_dist = dist;
            closest_id = food_buffer.data[i].id;
       }
    }
    return closest_id;
}

int food_index_from_id(int id)
{
    for (int i = 0; i < food_buffer.data.length(); i++)
    {
        if (food_buffer.data[i].id == id)
        {
            return i;
        }
    }
    return -1;
}

// set agent position, angle & life to start a new path from a food
void restart_agent(out Agent agent, Food fromFood, float maxLife)
{
    agent.life = maxLife * rand();
    vec2 spawn_pos = rand_circle(20) + vec2(fromFood.x, fromFood.y);
    agent.x = spawn_pos.x;
    agent.y = spawn_pos.y;
    agent.angle = rand() * TAU;
}

// write agent to be updated next frame
void save_agent(Agent newAgent)
{
    uint remainingIndex = atomicAdd(params.out_agent, 1);
    if (params.is_frame_even)
    {
        agents_out[remainingIndex] = newAgent;
    }
    else
    {
        agents_in[remainingIndex] = newAgent;
    }
}

// The code we want to execute in each invocation
void main() 
{
    uint id = gl_GlobalInvocationID.x;
    if (id >= params.num_agent) 
    {
      return;
    }
    
    //Random state to init the state of our random generator
    uint seed = uint(id + params.time * 100000);
    rng_state = pcg_hash(seed);

    Agent agent = params.is_frame_even ? agents_in[id] : agents_out[id];

    // death & restart
    agent.life -= params.delta;
    if (agent.life < 0.0)
    {
      int food_index = food_index_from_id(agent.food_id);
      if (food_index >= 0 && food_buffer.data[food_index].stock > 0) // agent restart from its food source
      {
        restart_agent(agent, food_buffer.data[food_index], params.maxlife);
        // TODO: eat food (parallelism?)
        // food_buffer.data[food_index].stock--;
      }
      else
      {
        // agent is dead: no update, no add in remaining buffer
        return;
      }
    }

    float sensorAngleRad = params.sensor_angle_degree * (3.1415 * 0.00555555555);
    vec4 colorWeightForward = sense(agent, 0.0, params);
    vec4 colorWeightLeft = sense(agent, sensorAngleRad, params);
    vec4 colorWeightRight = sense(agent, -sensorAngleRad, params);

    vec4 trail_pref  = vec4(1, 1, 0, 0);
    
    float weightForward = dot(colorWeightForward,trail_pref);
    float weightLeft = dot(colorWeightLeft,trail_pref);
    float weightRight = dot(colorWeightRight,trail_pref);

    float randomSteerStrength = rand();

    // Continue in same direction
    if (weightForward > weightLeft && weightForward > weightRight) {
        agent.angle += 0.0;
    }
    // Turn randomly
    else if (weightForward < weightLeft && weightForward < weightRight) {
        agent.angle += (randomSteerStrength - 0.5) * 2.0 * params.turn_speed * params.delta;
    }
    // Turn right
    else if (weightRight > weightLeft) {
        agent.angle -= randomSteerStrength * params.turn_speed * params.delta;
    }
    // Turn left
    else if (weightLeft > weightRight) {
        agent.angle += randomSteerStrength * params.turn_speed * params.delta;
    }
 
    vec2 direction = vec2(cos(agent.angle), sin(agent.angle));
    vec2 newPos = vec2(agent.x, agent.y) + direction * params.delta * params.move_speed;

    if (sampleTrailMap(newPos).y > 0)
    {   
        int found_food_id = closest_food_point(newPos);
        if (found_food_id != -1 && found_food_id != agent.food_id)
        {
            // Avec / sans jsp. 
            //agent.life = params.maxlife;
            
            // Create & start a new agent from found food:
            Food newFood = food_buffer.data[food_index_from_id(found_food_id)];
            Agent newAgent = agent;
            newAgent.food_id = found_food_id;
            restart_agent(newAgent, newFood, params.maxlife);

            // test remainingIndex <(=? +1?) maxAgent avant de spawn
            // todo: calm down agent spawn speed to avoid fast spawn
            save_agent(newAgent);
        }
    }
    

    uint cell = getCellIdx(newPos);
    // When hitting a wall => random direction. (Sebastien Lague version) 
    if (newPos.x < 0 || newPos.x >= params.width || newPos.y < 0 || newPos.y >= params.height) 
    {
        agent.angle = rand() * TAU;
        newPos.x = min(params.width-1,max(0, newPos.x));
        newPos.y = min(params.height-1,max(0, newPos.y));
    }
    else
    {
        vec4 color = vec4(1, 0,0  , 1.0);
        vec4 current = sampleTrailMap(newPos);
        vec4 new_color = min(current + color * params.delta * params.trail_weight,1);
        // Compute-shader Repo code alternative: 
        // vec4 new_color = mix(current, red, params.trail_weight * params.delta);
        
        // ça existe mais faut l'image, à voir?
        //imageAtomicAdd(trailMapWrite_buffer, cell, combineColorComponents(new_color));
        trailMapWrite_buffer.data[cell] = combineColorComponents(new_color);
    }

    agent.x = newPos.x;
    agent.y = newPos.y;
	
    //Save current agent data to buffer
    save_agent(agent);

    // if buffer copy with remaining works, we shouldn't need this line (but it's not working :( ))
    //agents_in[id] = agent;
}
