shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "state.gdshaderinc"
#include "rock.gdshaderinc"

varying vec2 grid_uv;
varying vec4 here;
varying vec3 world;
varying float level;

void vertex() {
	vec4 state, along_x, along_z;
	grid_uv = mesh_to_grid(snap_to_land(VERTEX));
	smooth_state(grid_uv, state, along_x, along_z);
	here = state;
	VERTEX.y = here.r;
	NORMAL = normalize(vec3(-along_x.r, 1.0, -along_z.r));
	level = NORMAL.y;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 lying = textureLod(slow, grid_uv, 0.0).rg;

	vec3 silt = vec3(0.70, 0.675, 0.61) * (0.90 + 0.16 * grain(world * 3.1));
	vec3 colour = mix(rock_at(world, lying.g), silt, smoothstep(0.01, 0.12, lying.r));
	float dust = smoothstep(0.80, 0.97, level) * 0.35;
	colour = mix(colour, vec3(0.60, 0.575, 0.51) * (0.82 + 0.25 * grain(world * 2.3)), dust);

	float wet = smoothstep(-0.03, 0.01, here.g);
	ALBEDO = colour * mix(1.0, 0.45, wet);
	ROUGHNESS = mix(0.92, 0.35, wet);
	SPECULAR = 0.35;
}
