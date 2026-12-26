shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "state.gdshaderinc"
#include "rock.gdshaderinc"

varying vec2 grid_uv;
varying vec3 world;

void vertex() {
	grid_uv = mesh_to_grid(UV);
	VERTEX.y = state_at(grid_uv).r;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float texel = 1.0 / cells;
	float cell = extent / cells;
	float left = state_at(grid_uv - vec2(texel, 0.0)).r, right = state_at(grid_uv + vec2(texel, 0.0)).r;
	float up = state_at(grid_uv - vec2(0.0, texel)).r, down = state_at(grid_uv + vec2(0.0, texel)).r;
	vec3 normal = normalize(vec3(left - right, 2.0 * cell, up - down));
	vec4 here = state_at(grid_uv);
	vec2 lying = textureLod(slow, grid_uv, 0.0).rg;

	vec3 silt = vec3(0.70, 0.675, 0.61) * (0.90 + 0.16 * grain(world * 3.1));
	vec3 colour = mix(rock_at(world, lying.g), silt, smoothstep(0.01, 0.12, lying.r));
	float dust = smoothstep(0.80, 0.97, normal.y) * 0.35;
	colour = mix(colour, vec3(0.60, 0.575, 0.51) * (0.82 + 0.25 * grain(world * 2.3)), dust);

	float wet = smoothstep(0.0, 0.03, here.g);
	ALBEDO = colour * mix(1.0, 0.45, wet);
	ROUGHNESS = mix(0.92, 0.35, wet);
	SPECULAR = 0.35;
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
