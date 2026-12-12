#[compute]
#version 460
#extension GL_EXT_shader_atomic_float:enable

struct Params {
    int width;
    int height;
    float delta;
    float evaporateSpeed;
    float diffuseSpeed;
    int numFoods;
    float foodRadius;
    int CamX;
    int CamY;
    int CamWidth;
    int CamHeight;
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

struct TrailStats {
  float r_left;
  float g_left;
  float b_left;
  float r_right;
  float g_right;
  float b_right;
};

// Invocations in the (x, y, z) dimension
layout(local_size_x = 256, local_size_y = 1, local_size_z = 1) in;

layout(set = 0, binding = 0, std430) readonly buffer ParamsBuffer
{
    Params params;
}
params_buffer;


// layout(set = 1, binding = 0, rgba32f) uniform image2D trailMapRead_buffer;
// layout(set = 2, binding = 0, rgba32f) uniform image2D trailMapWrite_buffer;

layout(set = 1, binding = 0, rgba32f) uniform image2D trailMap_in_buffer;
layout(set = 2, binding = 0, rgba32f) uniform image2D trailMap_out_buffer;

layout(set = 0, binding = 1, std430) buffer FoodBuffer
{
  Food data[];
}
food_buffer;

layout(set = 0, binding = 2, std430) buffer StatsBuffer
{
  TrailStats stats;
}
stats_buffer;

float invLerp(float from, float to, float value){
  return (value - from) / (to - from);
}

vec4 parseCombinedColor(uint combinedColor) {
    uint bitMask = 255u;
    float alpha = float((combinedColor >> 24u) & bitMask) / 255.0;
    float blue = float((combinedColor >> 16u) & bitMask) / 255.0;
    float green = float((combinedColor >> 8u) & bitMask) / 255.0;
    float red = float(combinedColor & bitMask) / 255.0;

    return vec4(red, green, blue, alpha);
}


uint combineColorComponents(vec4 color) {
    uint combinedColor = uint(color.a * 255.0) << 24u |
    uint(color.b * 255.0) << 16u |
    uint(color.g * 255.0) << 8u |
    uint(color.r * 255.0);
    return combinedColor;
}

void main() {
    uint id = gl_GlobalInvocationID.x;

    int width = params_buffer.params.width;
    int height = params_buffer.params.height;
    float delta = params_buffer.params.delta;
    float evaporateSpeed = params_buffer.params.evaporateSpeed;
    float diffuseSpeed = params_buffer.params.diffuseSpeed;

    if (id >= width * height) {
        return;
    }

    int x = int(id % width);
    int y = int(id / width);
    ivec2 pos = ivec2(x,y);

    vec4 sum = vec4(0.0);
    // 3x3 blur
    for (int offsetX = -1; offsetX <= 1; offsetX++) {
        for (int offsetY = -1; offsetY <= 1; offsetY++) {
            int sampleX = int(mod(x + offsetX, width));
            int sampleY = int(mod(y + offsetY, height));

            uint cell = sampleY * width + sampleX;
            sum += imageLoad(trailMap_in_buffer, ivec2(sampleX, sampleY));//parseCombinedColor(trailMap_in_buffer.data[cell]);
        }
    }

    vec4 blurredCol = sum / 9.0;

    float diffuseWeight = clamp(diffuseSpeed * delta, 0.0, 1.0);

    vec4 original = imageLoad(trailMap_in_buffer, pos);//parseCombinedColor(trailMap_in_buffer.data[id]);
    blurredCol = mix(original, blurredCol, diffuseWeight) - evaporateSpeed * delta;


    vec4 newVal = vec4(max(0, blurredCol.r), max(0, blurredCol.g), max(0, blurredCol.b), max(0, blurredCol.a));
    newVal = vec4(min(1, newVal.r), min(1, newVal.g), min(1, newVal.b), min(1, newVal.a));

    for(int i = 0; i < params_buffer.params.numFoods; i++)
    {
      Food f = food_buffer.data[i];
      if(length(vec2(x,y) - vec2(f.x, f.y)) < params_buffer.params.foodRadius)
      {
        newVal.g = 1.0;
        newVal.a = 0.5;
      }
    }

    vec2 minCorner = vec2(params_buffer.params.CamX - params_buffer.params.CamWidth * 0.5, params_buffer.params.CamY - params_buffer.params.CamHeight * 0.5);
    vec2 maxCorner = minCorner + vec2(params_buffer.params.CamWidth * 0.5, params_buffer.params.CamHeight);

    vec2 p = vec2(x,y);
    
    vec2 bl = step(minCorner, p);          // 1.0 where p >= minCorner
    vec2 tr = step(p, maxCorner);          // 1.0 where p <= maxCorner
    float inside = bl.x * bl.y * tr.x * tr.y; // 1.0 only if inside all 4 sides
    
    if(inside == 1.0)
    {
      atomicAdd( stats_buffer.stats.r_left , newVal.r / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      atomicAdd( stats_buffer.stats.g_left , newVal.g / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      atomicAdd( stats_buffer.stats.b_left , newVal.b / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      // newVal = mix(newVal, vec4(1.0), 0.2);
    }

    minCorner.x += params_buffer.params.CamWidth * 0.5;
    maxCorner.x += params_buffer.params.CamWidth * 0.5;

    bl = step(minCorner, p);
    tr = step(p, maxCorner);
    inside = bl.x * bl.y * tr.x * tr.y; // 1.0 only if inside all 4 sides
    
    if(inside == 1.0)
    {
      atomicAdd( stats_buffer.stats.r_right , newVal.r / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      atomicAdd( stats_buffer.stats.g_right, newVal.g / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      atomicAdd( stats_buffer.stats.b_right, newVal.b / (params_buffer.params.CamWidth * 0.5 * params_buffer.params.CamHeight));
      // newVal = mix(newVal, vec4(1.0), 0.2);
    }
    
    // trailMap_out_buffer.data[id] = combineColorComponents(newVal);
    imageStore(trailMap_out_buffer, pos, newVal);
}
