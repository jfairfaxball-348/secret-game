shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "state.gdshaderinc"

varying vec2 grid_uv;
varying vec3 world;

void vertex() {
	grid_uv = mesh_to_grid(UV);
	VERTEX.y = state_at(grid_uv).r;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float grain(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void fragment() {
	float texel = 1.0 / cells;
	float cell = extent / cells;
	float left = state_at(grid_uv - vec2(texel, 0.0)).r, right = state_at(grid_uv + vec2(texel, 0.0)).r;
	float up = state_at(grid_uv - vec2(0.0, texel)).r, down = state_at(grid_uv + vec2(0.0, texel)).r;
	vec3 normal = normalize(vec3(left - right, 2.0 * cell, up - down));
	vec4 here = state_at(grid_uv);

	// Bands show where the ground has been cut, because they are fixed in height and not in the surface.
	float warp = grain(world * 0.12) * 2.2 + grain(world * 0.9) * 0.35;
	float band = fract((world.y + warp) * 0.55);
	float layer = floor((world.y + warp) * 0.55);
	vec3 pale = vec3(0.60, 0.575, 0.52), dark = vec3(0.17, 0.215, 0.22);
	vec3 rock = mix(dark, pale, 0.25 + 0.55 * hash(vec3(layer, 3.0, 7.0)));
	rock *= 0.86 + 0.14 * smoothstep(0.0, 0.12, band);
	float flat_top = smoothstep(0.72, 0.95, normal.y);
	vec3 colour = mix(rock, pale * (0.82 + 0.25 * grain(world * 2.3)), flat_top * 0.75);

	float wet = smoothstep(0.0, 0.03, here.g);
	ALBEDO = colour * mix(1.0, 0.45, wet);
	ROUGHNESS = mix(0.92, 0.35, wet);
	SPECULAR = 0.35;
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
