#[compute]
#version 450
const float TAU = 6.28318530718;
const float PI = 3.14159265359;

struct SpecieParams {
    float maxlife;
    float move_speed;
    float erratic_move_intensity;
    int sensorSize;
    float sensorOffsetDst;
    float sensor_angle_degree;
    float turn_speed;
    float trail_weight;
    uint color_flag;
    uint trail_pref;
};

struct Params {
    int max_agent;
    int num_agent;
    int out_agent;
    int width;
    int height;
    float delta;
    float time;
    float food_radius;
    int num_food;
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
  int max_agent;
  int num_agent;
  bool is_infinite;
};


layout(local_size_x = 256, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) buffer AgentIn {  Agent[] agents_in; };

// A binding to the buffer we create in our script
layout(set = 0, binding = 1, std430) buffer AgentOut { Agent[]  agents_out; };

layout(set = 0, binding = 2, std430) buffer ParamsBuffer { Params params; };

layout(set = 0, binding = 3, std430) buffer environment {
    uint data[];
} environment_buffer;

layout(set = 1, binding = 0, rgba32f) uniform image2D trailMapRead_buffer;
layout(set = 2, binding = 0, rgba32f) uniform image2D trailMapWrite_buffer;

layout(set = 0, binding = 4, std430) buffer food {
    Food food_buffer[];
};

layout(set = 0, binding = 5, std430) buffer specie {
    SpecieParams species_params[];
};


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

vec4 sampleTrailMap(ivec2 pos)
{
  return imageLoad(trailMapRead_buffer, pos);
}

vec4 sense(Agent agent, float sensorAngleOffset, SpecieParams specie_params) {
    uint id = gl_GlobalInvocationID.x;

    float sensorAngle = agent.angle + sensorAngleOffset;
    vec2 sensorDir = vec2(cos(sensorAngle), sin(sensorAngle));

    vec2 sensorPos = vec2(agent.x, agent.y) + sensorDir * specie_params.sensorOffsetDst;
    int sensorCenterX = int(sensorPos.x);
    int sensorCenterY = int(sensorPos.y);

    vec4 sum = vec4(0,0,0,0);

    //    ivec4 senseWeight = agent.speciesMask * 2 - 1;

    for (int offsetY = -specie_params.sensorSize; offsetY <= specie_params.sensorSize; offsetY++) {
        int sampleY = min(params.height - 1, max(0, sensorCenterY + offsetY));

        uint row = sampleY * params.width;

        for (int offsetX = -specie_params.sensorSize; offsetX <= specie_params.sensorSize; offsetX++) {
            int sampleX = min(params.width - 1, max(0, sensorCenterX + offsetX));

            uint cell = row + sampleX;

            vec4 color = sampleTrailMap(ivec2(sampleX, sampleY));
            sum += color;
        }
    }
    return sum;
}

// look at a given position.
// If it's inside a food source, returns it.
// Else return -1
int id_of_food_at(vec2 pos)
{
    float radius_squared = params.food_radius * params.food_radius;
    for (int i = 0; i < params.num_food; i++)
    {
        vec2 food_pos = vec2(food_buffer[i].x,food_buffer[i].y);
        vec2 from_pos_to_food = food_pos - pos;
        float squared_dist = dot(from_pos_to_food,from_pos_to_food);
        if (squared_dist < radius_squared)
        {
            return food_buffer[i].id;
        }
    }
    return -1;
}

int food_index_from_id(int id)
{
    for (int i = 0; i < params.num_food; i++)
    {
        if (food_buffer[i].id == id)
        {
            return i;
        }
    }
    return -1;
}

// set agent position, angle & life to start a new path from a food
void restart_agent(inout Agent agent, Food fromFood, float maxLife)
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
    int remainingIndex = atomicAdd(params.out_agent, 1);
    if (params.is_frame_even)
    {
        agents_out[remainingIndex] = newAgent;
    }
    else
    {
        agents_in[remainingIndex] = newAgent;
    }
}

vec4 flag_to_vec4(uint flag)
{
  vec4 color = vec4((flag >> 0u) & 1u,
                    (flag >> 1u) & 1u,
                    (flag >> 2u) & 1u,
                    (flag >> 3u) & 1u);
  return color;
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
    SpecieParams specie_params = species_params[agent.specie];

    // death & restart
    agent.life -= params.delta;
    if (agent.life < 0.0)
    {
      int food_index = food_index_from_id(agent.food_id);
      if (food_index >= 0 && (food_buffer[food_index].is_infinite || food_buffer[food_index].stock > 0)) // agent restart from its food source
      {
        restart_agent(agent, food_buffer[food_index], specie_params.maxlife);
        // TODO: eat food (parallelism?)
        atomicAdd(food_buffer[food_index].stock, -1);
      }
      else
      {
        // agent is dead: no update, no add in remaining buffer
        return;
      }
    }

    // Agent movement
    float sensorAngleRad = specie_params.sensor_angle_degree * (3.1415 * 0.00555555555);
    vec4 colorWeightForward = sense(agent, 0.0, specie_params);
    vec4 colorWeightLeft = sense(agent, sensorAngleRad, specie_params);
    vec4 colorWeightRight = sense(agent, -sensorAngleRad, specie_params);

    vec4 trail_pref  = parseCombinedColor(specie_params.trail_pref) * 2 - 1;

    float weightForward = dot(colorWeightForward,trail_pref);
    float weightLeft = dot(colorWeightLeft,trail_pref);
    float weightRight = dot(colorWeightRight,trail_pref);

    float randomSteerStrength = rand()  * specie_params.erratic_move_intensity;

    // Continue in same direction
    if (weightForward > weightLeft && weightForward > weightRight) {
        agent.angle += 0.0;
    }
    // Turn randomly
    else if (weightForward < weightLeft && weightForward < weightRight) {
        agent.angle += (randomSteerStrength - 0.5) * 2.0 * specie_params.turn_speed * params.delta;
    }
    // Turn right
    else if (weightRight > weightLeft) {
        agent.angle -= randomSteerStrength * specie_params.turn_speed * params.delta;
    }
    // Turn left
    else if (weightLeft > weightRight) {
        agent.angle += randomSteerStrength * specie_params.turn_speed * params.delta;
    }

    vec2 direction = vec2(cos(agent.angle), sin(agent.angle));
    vec2 old_pos = vec2(agent.x, agent.y);
    vec2 newPos =  old_pos + direction * specie_params.move_speed * params.delta;

    // find food and spawn new agents
    int found_food_id = id_of_food_at(newPos);
    bool just_entered = found_food_id != -1 && id_of_food_at(old_pos) != found_food_id;
    if (just_entered && found_food_id != agent.food_id)
    {
        agent.life = 0;
       // check the new food point and if we can spawn an agent from it.
        int food_index = food_index_from_id(found_food_id);
        Food new_food = food_buffer[food_index];
        int food_num_agent = atomicAdd(food_buffer[food_index].num_agent, 1);
        if (food_num_agent >= new_food.max_agent)
        {
            atomicAdd(food_buffer[food_index].num_agent, -1);
        }
        else
        {
             // Create & start a new agent from found food:
            Agent new_agent = agent;
            new_agent.food_id = found_food_id;
            restart_agent(new_agent, new_food, specie_params.maxlife);
            save_agent(new_agent);
        }
    }

    // When hitting a wall => random direction. (Sebastien Lague version)
    if (newPos.x < 0 || newPos.x >= params.width || newPos.y < 0 || newPos.y >= params.height)
    {
        agent.angle = rand() * TAU;
        newPos.x = min(params.width-1,max(0, newPos.x));
        newPos.y = min(params.height-1,max(0, newPos.y));
    }
    else
    {
        uint cell = getCellIdx(newPos);
        vec4 color = flag_to_vec4(specie_params.color_flag);
        vec4 current = sampleTrailMap(ivec2(newPos.x, newPos.y));
        vec4 new_color = min(current + color * params.delta * specie_params.trail_weight,1);
        // trailMapWrite_buffer.data[cell] = combineColorComponents(new_color);
        imageStore(trailMapWrite_buffer, ivec2(newPos.x, newPos.y), new_color);
    }

    agent.x = newPos.x;
    agent.y = newPos.y;

    //Save current agent data to buffer
    save_agent(agent);
}
