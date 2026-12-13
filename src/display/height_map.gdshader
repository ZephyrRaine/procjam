shader_type spatial;
render_mode unshaded, cull_front;
uniform sampler2D trailMap;
uniform sampler2D environmentMap;
const vec4 species_colors[3] = { vec4(1.0, 0.0, 0.0, 1.0), vec4(0.0, 1.0, 0.0, 1.0), vec4(0.0, 0.0, 1.0, 1.0) };

const vec4 FOOD_COLOR = vec4(0.0, 1.0, 0.0, 0.5);

vec4 trail_to_color(vec4 trail)
{
  return trail.x * species_colors[0]
       + trail.y * species_colors[1]
       + trail.z * species_colors[2]
       + trail.w * FOOD_COLOR;
}

uniform vec3 box_size = vec3(100, 0.25, 100);
uniform ivec3 grid_resolution = ivec3(8192, 26, 8192);
uniform int max_step = 256;

varying vec3 v_ray_dir;
varying vec3 cam_world;

void vertex() {
	vec3 world_vert = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	cam_world = (inverse(VIEW_MATRIX) * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	v_ray_dir = normalize(world_vert - cam_world);
}

float box_intersect(vec3 ro, vec3 rd, vec3 box_min, vec3 box_max) {
	vec3 tmin = (box_min - ro) / rd;
	vec3 tmax = (box_max - ro) / rd;
	vec3 t1 = min(tmin, tmax);
	vec3 t2 = max(tmin, tmax);
	float t_near = max(max(t1.x, t1.y), t1.z);
	float t_far = min(min(t2.x, t2.y), t2.z);
	if (t_near > t_far || t_far < 0.0) return -1.0;
	return max(t_near, 0.0);
}

void fragment() {
	vec3 center_world = (MODEL_MATRIX * vec4(vec3(0.0), 1.0)).xyz;
	vec3 box_min_world = center_world - box_size * 0.5;
	vec3 box_max_world = center_world + box_size * 0.5;
	vec3 ro = cam_world;
	vec3 rd = v_ray_dir;

	float t_entry = box_intersect(ro, rd, box_min_world, box_max_world);
	if (t_entry < 0.0) discard;

	// Add small epsilon to avoid precision issues at entry point
	float epsilon = 1e-5;
	vec3 voxel_size = box_size / vec3(grid_resolution);
	vec3 entry_point = ro + rd * (t_entry + epsilon);
	vec3 p = entry_point - box_min_world;

	// Ensure we're safely inside the volume
	p = clamp(p, vec3(0.0), box_size - voxel_size * 0.5);

	ivec3 map_pos = ivec3(clamp(p / voxel_size, vec3(0.0), vec3(grid_resolution) - vec3(1.0)));

	vec3 ray_step = sign(rd);
	// Prevent division by zero
	vec3 abs_rd = max(abs(rd), vec3(1e-8));
	vec3 t_delta = voxel_size / abs_rd;

	vec3 next_boundary = vec3(map_pos) + max(ray_step, vec3(0.0));
	vec3 t_next = abs((next_boundary * voxel_size - p) / abs_rd);

	bool hit = false;
	for (int i = 0; i < max_step; i++) {
		if (map_pos.x < 0 || map_pos.x >= grid_resolution.x ||
			map_pos.y < 0 || map_pos.y >= grid_resolution.y ||
			map_pos.z < 0 || map_pos.z >= grid_resolution.z) {
			break;
		}

		vec2 uv = (vec2(map_pos.xz) + 0.5) / vec2(grid_resolution.xz);
		float h = texture(environmentMap, uv).r;
			vec4 trail_color = trail_to_color(texture(trailMap, uv));
		int terrain_voxel_y = int(h * float(grid_resolution.y));


		if (map_pos.y <= terrain_voxel_y || trail_color.a > 0.0) {
			ALBEDO = (trail_color.a > 0.0 ? trail_color.rgb : vec3(map_pos)) / vec3(grid_resolution);
			ALBEDO = mix(ALBEDO, trail_color.rgb, step(0.1, trail_color.a));

			hit = true;
			break;
		}

		if (t_next.x < t_next.y && t_next.x < t_next.z) {
			map_pos.x += int(ray_step.x);
			t_next.x += t_delta.x;
		} else if (t_next.y < t_next.z) {
			map_pos.y += int(ray_step.y);
			t_next.y += t_delta.y;
		} else {
			map_pos.z += int(ray_step.z);
			t_next.z += t_delta.z;
		}
	}

	if (!hit) discard;
}

// void vertex() {
// 	vec2 plane_size = vec2(100.0, 100.0);
// 	vec2 grid_size = vec2(2048.0, 2048.0);
// 	// Normalized position from -0.5 to 0.5
// 	vec2 centered_uv = VERTEX.xz / plane_size;
// 	// Normalized position from 0.0 to 1.0
// 	vec2 norm_uv = (VERTEX.xz / plane_size) + 0.5;

// //	norm_uv = floor(norm_uv * grid_size)/grid_size;

// 	vec4 env_color = texture(environmentMap, norm_uv);
// 	vec4 trail_color = texture(trailMap, norm_uv);


// 	vec3 rendering_env_color = env_color.rgb;
// 	vec3 rendering_trail_color = mix(vec3(0.0, 0.0, 0.0), trail_color.rgb, trail_color.g * 2.0); //trail_color.rgb;

// 	//COLOR.xyz = vec3(max(env_color.r, trail_color.r), max(env_color.g, trail_color.g), max(env_color.b, trail_color.b));
// 	//COLOR.xyz = env_color.rgb - trail_color.rgb;
// 	trail_color.rgb = vec3(1.0*step(0.5, trail_color.a), trail_color.g, trail_color.b);
// 	float disFactor = trail_color.r * 0.1 + trail_color.g * 0.2;
// 	VERTEX.y += disFactor;

// 	COLOR.xyz=vec3(fbm(norm_uv));
// 	// COLOR.xyz = mix(rendering_env_color, rendering_trail_color, trail_color.a);
// }

// void fragment(){
//   ALBEDO = COLOR.xyz;
// }
//void light() {
//	// Called for every pixel for every light affecting the material.
//	// Uncomment to replace the default light processing function with this one.
//}
