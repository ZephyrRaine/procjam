#[compute]
#version 450

#include "common.glsl.include"

const vec4 FOOD_COLOR = vec4(0.0, 0, 0.0, 1);


layout(local_size_x = 256, local_size_y = 1, local_size_z = 1) in;

// A binding to the buffer we create in our script
layout(set = 0, binding = 0, std430) buffer AgentIn {  Agent[] agents_in; };

// A binding to the buffer we create in our script
layout(set = 0, binding = 1, std430) buffer AgentOut { Agent[]  agents_out; };

layout(set = 0, binding = 2, std430) buffer ParamsBuffer { AgentParams params; };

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

vec4 trail_to_color(vec4 trail)
{
  return trail.x * flag_to_vec4(species_params[0].color_flag)
       + trail.y * flag_to_vec4(species_params[1].color_flag)
       + trail.z * flag_to_vec4(species_params[2].color_flag)
       + trail.w * FOOD_COLOR;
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

    agent.life -= params.delta;
    // death
    if (agent.life < 0.0)
    {
      int food_index = food_index_from_id(agent.food_id);
      if (food_index >= 0 )
      {
        int count = atomicAdd(food_buffer[food_index].nest[agent.specie].num_agent, -1);
      }
      return;
    }

    // Agent movement
    float sensorAngleRad = specie_params.sensor_angle_degree * (3.1415 * 0.00555555555);
    vec4 colorWeightForward = sense(agent, 0.0, specie_params);
    vec4 colorWeightLeft = sense(agent, sensorAngleRad, specie_params);
    vec4 colorWeightRight = sense(agent, -sensorAngleRad, specie_params);

    vec4 trail_pref  = parseCombinedColor(specie_params.trail_pref) * 2 - 1;

    float weightForward = dot(trail_to_color(colorWeightForward),trail_pref);
    float weightLeft = dot(trail_to_color(colorWeightLeft),trail_pref);
    float weightRight = dot(trail_to_color(colorWeightRight),trail_pref);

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

    // HUNT TEST: no target yet -> take the nest's last bite, if it is recent
    if (agent.target_x < 0.0)
    {
        int nest_index = food_index_from_id(agent.food_id);
        if (nest_index >= 0)
        {
            Nest nest = food_buffer[nest_index].nest[agent.specie];
            bool fresh = nest.swarm_time > 0.0 && params.time - nest.swarm_time < TARGET_MEMORY;
            if (fresh)
            {
                agent.target_x = float(nest.swarm_cell % params.width);
                agent.target_y = float(nest.swarm_cell / params.width);
            }
        }
    }

    // // HUNT test: turn all agent toward the bite target
    vec2 to_target = vec2(agent.target_x, agent.target_y) - vec2(agent.x, agent.y);
    if (agent.target_x>0 && length(to_target) > 70.0)
    {
        if (rand() < 0.1)
        {
            vec2 facing = vec2(cos(agent.angle), sin(agent.angle));
            float side = facing.x * to_target.y - facing.y * to_target.x;
            agent.angle += sign(side) * 0.5 * specie_params.turn_speed * params.delta;
        }
    }

    vec2 direction = vec2(cos(agent.angle), sin(agent.angle));
    vec2 old_pos = vec2(agent.x, agent.y);
    vec2 newPos =  old_pos + direction * specie_params.move_speed * params.delta;

    // find food and spawn new agents
    int found_food_id = id_of_food_at(newPos);
    if (found_food_id != agent.food_id && found_food_id != -1)
    {
      int food_index = food_index_from_id(found_food_id);
      int old_food_index = food_index_from_id(agent.food_id);
      Food new_food = food_buffer[food_index];
      atomicAdd(food_buffer[food_index].nest[agent.specie].to_spawn, 1);
      agent.life =0;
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
        // starts as what is on the cell; the rules below change it, and it is written once at the end
        vec4 new_trail = sampleTrailMap(ivec2(newPos.x, newPos.y));

        // HUNT TEST
        int own_channel = int(agent.specie);
        vec4 others = vec4(1.0, 1.0, 1.0, 0.0);
        others[own_channel] = 0.0;
        vec4 hunters = vec4(float(species_params[0].hunter), float(species_params[1].hunter), float(species_params[2].hunter), 0.0);
        vec4 enemy_mask = specie_params.hunter ? others : others * hunters;

        float own = new_trail[own_channel];
        float enemy = dot(new_trail, enemy_mask);

        if (enemy > own)
        {
            agent.life -= 20 * params.delta;
        }
        if (specie_params.hunter && enemy > 0.0)
        {
            float bite = min(enemy, specie_params.trail_weight * params.delta);
            vec4 bite_strength = new_trail / enemy;
            new_trail -= enemy_mask * (bite * bite_strength);

            // tell the nest where this bite happened
            int nest_index = food_index_from_id(agent.food_id);
            if (nest_index >= 0)
            {
                food_buffer[nest_index].nest[agent.specie].swarm_cell = int(cell);
                food_buffer[nest_index].nest[agent.specie].swarm_time = params.time;
            }
        }
        new_trail[own_channel] = min(new_trail[own_channel] + params.delta * specie_params.trail_weight, 1.0);
        imageStore(trailMapWrite_buffer, ivec2(newPos.x, newPos.y), new_trail);
    }

    agent.x = newPos.x;
    agent.y = newPos.y;

    //Save current agent data to buffer
    save_agent(agent);
}
