shader_type spatial;
render_mode unshaded;

uniform sampler2D trailMap;
uniform sampler2D environmentMap;

uniform vec2 plane_size = vec2(100.0, 100.0);

void vertex() {
	// Normalized position from -0.5 to 0.5
	vec2 centered_uv = VERTEX.xz / plane_size;
	// Normalized position from 0.0 to 1.0
	vec2 norm_uv = (VERTEX.xz / plane_size) + 0.5;
	
	vec3 env_color = texture(environmentMap, norm_uv).rgb;
	vec3 trail_color = texture(trailMap, norm_uv).rgb;
	COLOR.xyz = vec3(max(env_color.r, trail_color.r), env_color.gb - trail_color.rr); 
	VERTEX.y = env_color.r*10.0 + trail_color.r*1.0 + trail_color.g*5.0;
}

void fragment(){
  ALBEDO = COLOR.xyz;
}
//void light() {
//	// Called for every pixel for every light affecting the material.
//	// Uncomment to replace the default light processing function with this one.
//}
