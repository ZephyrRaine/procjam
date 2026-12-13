shader_type spatial;
render_mode unshaded;

uniform sampler2D trailMap;
uniform sampler2D environmentMap;
const vec4 species_colors[3] = { vec4(1.0, 0.0, 0.0, 1.0), vec4(0.0, 1.0, 0.0, 1.0), vec4(0.0, 0.0, 1.0, 1.0) };

const vec4 FOOD_COLOR = vec4(0.0, 1.0, 0.0, 0.5);

vec4 trail_to_color(vec4 trail)
{
  return trail.x * flag_to_vec4(species_params[0].color_flag)
       + trail.y * flag_to_vec4(species_params[1].color_flag)
       + trail.z * flag_to_vec4(species_params[2].color_flag)
       + trail.w * FOOD_COLOR;
}


void vertex() {
	vec2 plane_size = vec2(100.0, 100.0);
	vec2 grid_size = vec2(2048.0, 2048.0);
	// Normalized position from -0.5 to 0.5
	vec2 centered_uv = VERTEX.xz / plane_size;
	// Normalized position from 0.0 to 1.0
	vec2 norm_uv = (VERTEX.xz / plane_size) + 0.5;

	norm_uv = floor(norm_uv * grid_size)/grid_size;

	vec4 env_color = texture(environmentMap, norm_uv);
	vec4 trail_color = trail_to_color(texture(trailMap, norm_uv));


	vec3 rendering_env_color = env_color.rgb;
	vec3 rendering_trail_color = mix(vec3(0.0, 0.0, 0.0), trail_color.rgb, trail_color.g * 2.0); //trail_color.rgb;

	//COLOR.xyz = vec3(max(env_color.r, trail_color.r), max(env_color.g, trail_color.g), max(env_color.b, trail_color.b));
	//COLOR.xyz = env_color.rgb - trail_color.rgb;
	trail_color.rgb = vec3(1.0*step(0.5, trail_color.a), trail_color.g, trail_color.b);
	float disFactor = ((.5 * abs(sin(TIME * 2.0 * norm_uv.x * cos(norm_uv.y))) + 0.1) * trail_color.r * 1.0) + trail_color.g * 2.0;
	VERTEX.y -= disFactor;


	COLOR.xyz = mix(rendering_env_color, rendering_trail_color, trail_color.a);
}

void fragment(){
  ALBEDO = COLOR.xyz;
}
//void light() {
//	// Called for every pixel for every light affecting the material.
//	// Uncomment to replace the default light processing function with this one.
//}
