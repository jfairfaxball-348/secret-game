shader_type spatial;
render_mode specular_schlick_ggx, cull_back;
#include "state.gdshaderinc"

varying vec2 grid_uv;

void vertex() {
	grid_uv = mesh_to_grid(UV);
	vec4 here = state_at(grid_uv);
	// Dry cells tuck the surface under the ground so the two never fight for the same pixel.
	VERTEX.y = here.r + here.g - 0.12 * (1.0 - smoothstep(0.0, 0.06, here.g));
}

float surface(vec2 uv) {
	vec4 s = state_at(uv);
	return s.r + s.g;
}

void fragment() {
	vec4 here = state_at(grid_uv);
	if (here.g < 0.012) discard;
	float texel = 1.0 / cells;
	float cell = extent / cells;
	vec3 normal = normalize(vec3(
		surface(grid_uv - vec2(texel, 0.0)) - surface(grid_uv + vec2(texel, 0.0)), 2.0 * cell,
		surface(grid_uv - vec2(0.0, texel)) - surface(grid_uv + vec2(0.0, texel))));
	float murk = clamp(here.b / max(here.g, 0.02) * 6.0, 0.0, 1.0);
	ALBEDO = mix(vec3(0.93, 0.95, 0.97), vec3(0.42, 0.45, 0.48), murk * 0.7);
	METALLIC = 1.0;
	ROUGHNESS = mix(0.10, 0.28, murk);
	EMISSION = vec3(0.70, 0.86, 0.92) * (0.05 + 0.10 * smoothstep(0.0, 1.5, here.g));
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
