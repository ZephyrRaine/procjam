#[compute]
#version 460

#include "common.glsl.include"

// Invocations in the (x, y, z) dimension
layout(local_size_x = 100, local_size_y = 1, local_size_z = 1) in;

layout(set = 0, binding = 0, std430) buffer AgentIn {Agent[] agents_in;};
layout(set = 0, binding = 1, std430) buffer AgentOut {Agent[] agents_out;};
layout(set = 0, binding = 2, std430) buffer ParamsBuffer {AgentParams params;};
layout(set = 0, binding = 4, std430) buffer food {
    Food food_buffer[];
};
layout(set = 0, binding = 5, std430) buffer specie {
    SpecieParams species_params[];
};



Agent create_agent(Food from_food, Nest nest)
{
    Agent agent;
    agent.specie = nest.specie;
    agent.food_id = from_food.id;
    float max_life = from_food.max_life + species_params[nest.specie].supp_life;
    agent.life = max_life * (0.5 + 0.5*rand());
    vec2 spawn_pos = rand_circle(20) + vec2(from_food.x, from_food.y);
    agent.x = spawn_pos.x;
    agent.y = spawn_pos.y;
    agent.angle = rand() * TAU;


    // HUNT TEST: no target
    agent.target_x = -1.0;
    agent.target_y = -1.0;
    bool fresh = nest.swarm_time > 0.0 && params.time - nest.swarm_time < TARGET_MEMORY;
    if (fresh) {
        agent.target_x = float(nest.swarm_cell % params.width);
        agent.target_y = float(nest.swarm_cell / params.width);
    } else {
        agent.target_x = -1.0;  // old bite is forgotten
    }

    return agent;
}



void nest_spawn(int start_id, int born, Food food, Nest nest)
{
  for (int i = 0; i < born; i++) {
    Agent a = create_agent(food, nest);
    if (params.is_frame_even){
      agents_out[start_id + i] = a;
    }
    else
    {
      agents_in[start_id + i]  = a;
    }
  }
}


void main() {
    uint id = gl_GlobalInvocationID.x;
    if (id >= params.num_food)
    {
      return;
    }

    //Random state to init the state of our random generator
    uint seed = uint(id * 9781u + params.time * 100000);
    rng_state = pcg_hash(seed);

    Food food = food_buffer[id];
    float N_MAX = float(food.max_agents);
    for (int i = 0; i < MAX_SPECIES; i++ )
    {
      float L = food.max_life; // We don't take into account the specie supplife bonus
      float P = float(food.nest[i].num_agent) + food.nest[i].growth_carry;
      // https://www.youtube.com/watch?v=uRTtlpD_U54
      // The formula aims to have a pop growth based on the current pop size.
      // Growth acelerate based on the current pop, but slows down as we reach max_agent.
      // at max agent the number of agent spawns matches the natural death of agents.
      // So it does not overshoot the food.max_agents too much.
      float growth =  P * (2 - P / N_MAX) / L * params.delta;

      float new_pop = min(P + growth, N_MAX);

      // because of the delta time, growth is often 0.8, we can't spawn 0.8 agent, but we need to add it, to spawn a full agent next frame
      float floating = new_pop - int(new_pop);
      int born = max(int(floor(new_pop) - floor(P)), 0);

      // agents requested by C# (initial nest, click): created once, here
      born += food.nest[i].to_spawn;
      food_buffer[id].nest[i].to_spawn = 0;

      // Checks that we don't go over the food stock, or go over agent buffer size.
      int start_id = atomicAdd(params.out_agent, born);
      born = clamp(born, 0, params.max_agent - start_id); // agent buffer full

      food_buffer[id].nest[i].num_agent += born;
      food_buffer[id].nest[i].growth_carry = floating;

      if (born > 0)
      {
        if (!food.is_infinite)
        {
          // we can go in negative food stock, but it does not matter and the food gets delete at the next frame.
          atomicAdd(food_buffer[id].stock, -born);
        }
        nest_spawn(start_id, born, food, food.nest[i]);
      }
    }
}
