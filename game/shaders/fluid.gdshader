shader_type spatial;
render_mode specular_schlick_ggx, cull_back;
#include "state.gdshaderinc"

varying vec4 here;

void vertex() {
	vec4 state, along_x, along_z;
	smooth_state(mesh_to_grid(snap_to_land(VERTEX)), state, along_x, along_z);
	here = state;
	// Where there is no fluid the surface is under the ground, so the shore is simply where the two surfaces cross.
	VERTEX.y = here.r + here.g;
	NORMAL = normalize(vec3(-along_x.r - along_x.g, 1.0, -along_z.r - along_z.g));
}

void fragment() {
	if (here.g < 0.0) discard;
	float murk = clamp(here.b / max(here.g, 0.05) * 6.0, 0.0, 1.0);
	ALBEDO = mix(vec3(0.93, 0.95, 0.97), vec3(0.42, 0.45, 0.48), murk * 0.7);
	METALLIC = 1.0;
	ROUGHNESS = mix(0.10, 0.28, murk);
	EMISSION = vec3(0.70, 0.86, 0.92) * (0.05 + 0.10 * smoothstep(0.0, 1.5, here.g));
}
