shader_type spatial;
render_mode unshaded, cull_front;
uniform sampler2D trailMap;
uniform sampler2D environmentMap;
#define OCTAVES 4

const vec4 species_colors[3] = { vec4(1.0, 0.0, 0.0, 1.0), vec4(0.0, 1.0, 0.0, 1.0), vec4(0.0, 0.0, 1.0, 1.0) };

const vec4 species1[5] = vec4[5](
	vec4(0.051, 0.063, 0.106, 1.0),
	vec4(0.157, 0.102, 0.176, 1.0),
	vec4(0.420, 0.137, 0.255, 1.0),
	vec4(0.686, 0.153, 0.278, 1.0),
	vec4(0.933, 0.141, 0.239, 1.0)
);
const vec4 species2[5] = vec4[5](
	vec4(0.820, 0.796, 0.584, 1.0), // #d1cb95
	vec4(0.251, 0.596, 0.369, 1.0), // #40985e
	vec4(0.102, 0.392, 0.306, 1.0), // #1a644e
	vec4(0.016, 0.216, 0.231, 1.0), // #04373b
	vec4(0.039, 0.102, 0.184, 1.0)  // #0a1a2f
);
const vec4 species3[5] = vec4[5](
	vec4(0.110, 0.024, 0.208, 1.0), // #1c0635
	vec4(0.180, 0.082, 0.447, 1.0), // #2e1572
	vec4(0.208, 0.620, 0.784, 1.0), // #359ec8
	vec4(0.282, 0.820, 0.906, 1.0), // #48d1e7
	vec4(0.325, 1.000, 0.886, 1.0)  // #53ffe2
);

const vec4 FOOD_COLOR = vec4(0.0, 1.0, 0.0, 0.5);

// Some useful functions
vec3 mod289(vec3 x) { return x - floor(x * (1.0 / 289.0)) * 289.0; }
vec2 mod289(vec2 x) { return x - floor(x * (1.0 / 289.0)) * 289.0; }
vec3 permute(vec3 x) { return mod289(((x*34.0)+1.0)*x); }

float snoise(vec2 v) {

	// Precompute values for skewed triangular grid
	const vec4 C = vec4(0.211324865405187,
						// (3.0-sqrt(3.0))/6.0
						0.366025403784439,
						// 0.5*(sqrt(3.0)-1.0)
						-0.577350269189626,
						// -1.0 + 2.0 * C.x
						0.024390243902439);
						// 1.0 / 41.0

	// First corner (x0)
	vec2 i  = floor(v + dot(v, C.yy));
	vec2 x0 = v - i + dot(i, C.xx);

	// Other two corners (x1, x2)
	vec2 i1 = vec2(0.0);
	i1 = (x0.x > x0.y)? vec2(1.0, 0.0):vec2(0.0, 1.0);
	vec2 x1 = x0.xy + C.xx - i1;
	vec2 x2 = x0.xy + C.zz;

	// Do some permutations to avoid
	// truncation effects in permutation
	i = mod289(i);
	vec3 p = permute(
			permute( i.y + vec3(0.0, i1.y, 1.0))
				+ i.x + vec3(0.0, i1.x, 1.0 ));

	vec3 m = max(0.5 - vec3(
						dot(x0,x0),
						dot(x1,x1),
						dot(x2,x2)
						), 0.0);

	m = m*m ;
	m = m*m ;

	// Gradients:
	//  41 pts uniformly over a line, mapped onto a diamond
	//  The ring size 17*17 = 289 is close to a multiple
	//      of 41 (41*7 = 287)

	vec3 x = 2.0 * fract(p * C.www) - 1.0;
	vec3 h = abs(x) - 0.5;
	vec3 ox = floor(x + 0.5);
	vec3 a0 = x - ox;

	// Normalise gradients implicitly by scaling m
	// Approximation of: m *= inversesqrt(a0*a0 + h*h);
	m *= 1.79284291400159 - 0.85373472095314 * (a0*a0+h*h);

	// Compute final noise value at P
	vec3 g = vec3(0.0);
	g.x  = a0.x  * x0.x  + h.x  * x0.y;
	g.yz = a0.yz * vec2(x1.x,x2.x) + h.yz * vec2(x1.y,x2.y);
	return 130.0 * dot(m, g);
}


// Ridged multifractal
// See "Texturing & Modeling, A Procedural Approach", Chapter 12
float ridge(float h, float offset) {
	h = abs(h);     // create creases
	h = offset - h; // invert so creases are at top
	h = h * h;      // sharpen creases
	return h;
}

float ridgedMF(vec2 p) {
	float lacunarity = 2.0;
	float gain = 0.5;
	float offset = 0.9;

	float sum = 0.0;
	float freq = 1.0, amp = 0.5;
	float prev = 1.0;
	for(int i=0; i < OCTAVES; i++) {
		float n = ridge(snoise(p*freq), offset);
		sum += n*amp;
		sum += n*amp*prev;  // scale by previous octave
		prev = n;
		freq *= lacunarity;
		amp *= gain;
	}
	return sum;
}

float fbm (in vec2 st) {
	// Initial values
	float value = 0.0;
	float amplitude = .5;
	float frequency = 0.;
	//
	// Loop of octaves
	for (int i = 0; i < OCTAVES; i++) {
		value += amplitude * abs(snoise(st));
		st *= 2.;
		amplitude *= .5;
	}
	return value;
}

// Converts a vec4 sRGB color into Linear color space
vec4 srgb_to_linear(vec4 c) {
	return vec4(
		(c.r <= 0.04045) ? c.r / 12.92 : pow((c.r + 0.055) / 1.055, 2.4),
		(c.g <= 0.04045) ? c.g / 12.92 : pow((c.g + 0.055) / 1.055, 2.4),
		(c.b <= 0.04045) ? c.b / 12.92 : pow((c.b + 0.055) / 1.055, 2.4),
		c.a
	);
}

vec4 hard_light(vec4 src, vec4 dst)
{
	return mix(2.0*src*dst, 1.0-(2.0-2.0*src) * (1.0-dst), step(0.5,src));
}

vec4 trail_to_color(vec4 trail, vec2 uv)
{
	float fx = uv.x + sin(uv.y * 12.0 + TIME * 0.03) * 0.03;
	float fy= uv.y + cos(uv.x * 10.0 + TIME * 0.07) * 0.03;
	float r = fbm(uv*100.0)*ridgedMF(vec2(fx,fy)*50.0);
  return trail.x * srgb_to_linear(hard_light(species1[3], mix(species1[4], species1[2],r)))
	   + trail.y * srgb_to_linear(hard_light(species2[1], mix(species2[0], species2[2], r)))
	   + trail.z * srgb_to_linear(hard_light(mix(species3[3], species3[4], r),species3[1]))
	   + trail.w * srgb_to_linear(FOOD_COLOR);
}

uniform vec3 box_size = vec3(100, 0.1, 100);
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
		vec4 trail_color = texture(trailMap, uv);
		trail_color = trail_to_color(trail_color, uv);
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
