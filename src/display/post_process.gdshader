shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
uniform vec2 blur_center = vec2(0.5, 0.5);
uniform float blur_power : hint_range(-0.2, 0.5) = 0.02;
uniform int samples : hint_range(1, 32) = 12;
// The distance from the center where blurring begins
uniform float min_radius : hint_range(0.0, 2.0) = 0.15;
uniform float min_radius_warp : hint_range(0.0, 10.0) = 2.0;
// How smoothly the blur fades in after the minimum radius
uniform float mask_feather : hint_range(0.0, 0.5) = 0.1;
uniform float blur_multiplier : hint_range(0.1, 100.0) = 1.0;

void fragment() {
	vec2 uv = SCREEN_UV; // Get the current pixel's UV coordinates
	vec2 centerUV = vec2(0.5, 0.5); // Convert the center to UV space

	// Adjust for aspect ratio to prevent oval distortion
	vec2 aspect_ratio = vec2(SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 1.0);
	vec2 adjusted_uv = (uv - centerUV) * aspect_ratio + centerUV;
	vec2 corrected_dir = (SCREEN_UV - blur_center) * vec2(aspect_ratio.x, 1.0);
	
	float dist = length(corrected_dir);

	// Compute warp intensity based on distance and power setting
	float warp = 1.0 - clamp(1.0 - pow(dist / min_radius_warp, blur_power*blur_multiplier), 0.0, 1.0);
	
	// Apply the distortion effect by pulling UVs towards the center
	vec2 warped_uv = uv + (centerUV - uv) * warp;

	// Aspect-corrected direction vector for distance calculations
	
	// Create a smooth mask: 0.0 inside the radius, scaling up to 1.0 outside
	float blur_mask = smoothstep(min_radius, min_radius + mask_feather, dist);
	
	// Original screen space vector for sampling direction
	vec2 sample_dir = warped_uv - blur_center;
	// Scale the effective blur power based on the mask
	float effective_blur = blur_power * blur_mask;
	
	vec3 accum = vec3(0.0);

	for (int i = 0; i < samples; i++) {
		float t = float(i) / float(max(samples - 1, 1));
		vec2 uv = warped_uv - sample_dir * effective_blur * t;
		accum += texture(screen_texture, uv).rgb;
	}

	COLOR = vec4(accum / float(samples), 1.0);
}
