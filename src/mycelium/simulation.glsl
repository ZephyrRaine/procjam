#[compute]
#version 450
const float TAU = 6.28318530718;
const float PI = 3.14159265359;

struct Params {
    int max_agent;
    int num_agent;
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
};

struct Agent {
  float x;
  float y;
  float angle;
  float life;
  uint specie;
  float nextSpawnX;
  float nextSpawnY;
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
layout(set = 0, binding = 0, std430) restrict buffer AngleBuffer {
    Agent data[];
}
agent_buffer;


layout(set = 0, binding = 1, std430) buffer ParamsBuffer {
    Params params;
}
params_buffer;

layout(set = 0, binding = 2, std430) readonly buffer environment {
    uint data[];
} environment_buffer;

layout(set = 0, binding = 3, std430) readonly buffer trailMapRead {
    uint data[];
} trailMapRead_buffer;

layout(set = 0, binding = 4, std430) buffer trailMapWrite {
    uint data[];
} trailMapWrite_buffer;

layout(set = 0, binding = 5, std430) readonly buffer food {
    Food data[];
} food_buffer;

// layout(std430, binding = 6) coherent restrict buffer SSBO_1 {
//   int count;
//   int indices[];
// }freelist;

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

vec4 sense(Agent agent, float sensorAngleOffset) {
    uint id = gl_GlobalInvocationID.x;

    int width = params_buffer.params.width;
    int height = params_buffer.params.height;
    int sensorSize = params_buffer.params.sensorSize;
    float sensorOffsetDst = params_buffer.params.sensorOffsetDst;

    float sensorAngle = agent.angle + sensorAngleOffset;
    vec2 sensorDir = vec2(cos(sensorAngle), sin(sensorAngle));

    vec2 sensorPos = vec2(agent.x, agent.y) + sensorDir * sensorOffsetDst;
    int sensorCenterX = int(sensorPos.x);
    int sensorCenterY = int(sensorPos.y);

    vec4 sum = vec4(0,0,0,0);

    //    ivec4 senseWeight = agent.speciesMask * 2 - 1;

    for (int offsetY = -sensorSize; offsetY <= sensorSize; offsetY++) {
        int sampleY = min(height - 1, max(0, sensorCenterY + offsetY));

        uint row = sampleY * width;

        for (int offsetX = -sensorSize; offsetX <= sensorSize; offsetX++) {
            int sampleX = min(width - 1, max(0, sensorCenterX + offsetX));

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

// The code we want to execute in each invocation
void main() {
    uint max_agent = params_buffer.params.max_agent;
    uint spawn_x = params_buffer.params.spawn_x;
    uint spawn_y = params_buffer.params.spawn_y;
    uint width = params_buffer.params.width;
    uint height = params_buffer.params.height;
    float maxlife = params_buffer.params.maxlife;
    float delta = params_buffer.params.delta;
    float time = params_buffer.params.time;
    float move_speed = params_buffer.params.move_speed;
    float trail_weight = params_buffer.params.trail_weight;
    float sensor_angle_degree = params_buffer.params.sensor_angle_degree;
    float turn_speed = params_buffer.params.turn_speed;

    uint id = gl_GlobalInvocationID.x;

    if(id >= params_buffer.params.num_agent) {
      return;
    }
    
    Agent agent = agent_buffer.data[id];
    
    vec2 pos = vec2(agent.x, agent.y);

    float newLife = agent.life - delta;
    float newAngle = agent.angle;

    //Random state to init the state of our random generator
    uint seed = uint(id + time * 100000);
    rng_state = pcg_hash(seed);


    //If an agent has died in the previous frame we "reset" it
    if(agent.life <= 0.0)
    {
      int food_id = food_index_from_id(agent.food_id);
      bool is_dead = food_id == -1 || food_buffer.data[food_id].stock < 0;
      if (is_dead){
        // DATA PARALLELISM (?)
        // params_buffer.params.num_agent -= 1;
      }
      else
      {
        newLife = maxlife *rand();
        vec2 circle_offset = rand_circle(20);
        vec2 spawn_pos = vec2(food_buffer.data[food_id].x, food_buffer.data[food_id].y);
        pos = spawn_pos + circle_offset;
        newAngle = rand() * TAU;
        // DATA PARALLELISM (?)
        //food_buffer.data[food_id].stock--;
      }
    }

    float sensorAngleRad = sensor_angle_degree * (3.1415 * 0.00555555555);
    vec4 colorWeightForward = sense(agent, 0.0);
    vec4 colorWeightLeft = sense(agent, sensorAngleRad);
    vec4 colorWeightRight = sense(agent, -sensorAngleRad);

    vec4 trail_pref  = vec4(1, 1, 0, 0);
    
    float weightForward = dot(colorWeightForward,trail_pref);
    float weightLeft = dot(colorWeightLeft,trail_pref);
    float weightRight = dot(colorWeightRight,trail_pref);

    float randomSteerStrength = rand();

    // Continue in same direction
    if (weightForward > weightLeft && weightForward > weightRight) {
        newAngle += 0.0;
    }
    // Turn randomly
    else if (weightForward < weightLeft && weightForward < weightRight) {
        newAngle += (randomSteerStrength - 0.5) * 2.0 * turn_speed * delta;
    }
    // Turn right
    else if (weightRight > weightLeft) {
        newAngle -= randomSteerStrength * turn_speed * delta;
    }
    // Turn left
    else if (weightLeft > weightRight) {
        newAngle += randomSteerStrength * turn_speed * delta;
    }

    
    vec2 direction = vec2(cos(newAngle), sin(newAngle));
    vec2 newPos = pos + direction * delta * move_speed;


    if (sampleTrailMap(newPos).y > 0)
    {   
        int found_food_id = closest_food_point(newPos);
        if (found_food_id != -1 && found_food_id != agent.food_id )
        {
            // Avec / sans jsp. 
            // newLife = maxlife;
            
            // Create a new agent: 
            // DATA PARALLELISM (?) Unsafe we don't check that num_agent < max_agent
            int agent_id = atomicAdd(params_buffer.params.num_agent, 1) + 1;
            agent_buffer.data[agent_id].food_id = found_food_id;
            
            // MIssing => Init the food base of the new agent. 
            newAngle = rand() * TAU;
            agent_buffer.data[id].food_id = found_food_id;
        }
        // this is not a good condition.
        // its a woraround to avoid it being activate each frame we are in food. 
    }
    
    
    //Save agent data to buffer
    agent_buffer.data[id].x = newPos.x;
    agent_buffer.data[id].y = newPos.y;
    agent_buffer.data[id].life = newLife;
    agent_buffer.data[id].angle = newAngle;
    
    


    uint cell = getCellIdx(newPos);

    // When hitting a wall => random direction. (Sebastien Lague version) 
    if (newPos.x < 0 || newPos.x >= width || newPos.y < 0 || newPos.y >= height) 
    {
      float randomAngle = rand() * TAU;
      newPos.x = min(width-1,max(0, newPos.x));
      newPos.y = min(height-1,max(0, newPos.y));
      agent_buffer.data[id].angle = randomAngle;
      agent_buffer.data[id].x = newPos.x;
      agent_buffer.data[id].y = newPos.y;
    }
    else
    {
        vec4 color = vec4(1, 0,0  , 1.0);
        vec4 current = sampleTrailMap(newPos);
        vec4 new_color = min(current + color * delta * trail_weight,1);
        // COmpute-shader Repo code alternative: 
        // vec4 new_color = mix(current, red, trail_weight * delta);
        trailMapWrite_buffer.data[cell] = combineColorComponents(new_color);
    }
	

		
}
