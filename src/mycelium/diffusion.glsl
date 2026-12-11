#[compute]
#version 460

struct Params {
    int width;
    int height;
    float delta;
    float evaporateSpeed;
    float diffuseSpeed;
    int numFoods;
    float foodRadius;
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

    // trailMap_out_buffer.data[id] = combineColorComponents(newVal);
    imageStore(trailMap_out_buffer, pos, newVal);
}
