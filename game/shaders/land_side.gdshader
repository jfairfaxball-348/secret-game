shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;
#include "state.gdshaderinc"
#include "rock.gdshaderinc"

// The broken side of a land: from the ground's edge down to an uneven underside.
varying vec2 grid_uv;
varying vec3 world;

void vertex() {
	grid_uv = mesh_to_grid(snap_to_land(VERTEX));
	vec4 here, along_x, along_z;
	smooth_state(grid_uv, here, along_x, along_z);
	vec3 at = vec3(VERTEX.x, 0.0, VERTEX.z);
	float bottom = -7.0 + 9.0 * (grain(at * 0.11) - 0.5) + 2.5 * (grain(at * 0.6) - 0.5);
	VERTEX.y = mix(here.r, bottom, UV2.y);
	// Lower parts break inwards, more in some places than in others.
	float inward = UV2.y * UV2.y * (4.0 + 7.0 * grain(at * 0.13 + 7.0)) + UV2.y * 1.2 * grain(vec3(VERTEX.x, VERTEX.y * 1.4, VERTEX.z) * 0.8);
	VERTEX.xz -= NORMAL.xz * inward;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 normal = normalize(cross(dFdy(world), dFdx(world)));
	ALBEDO = rock_at(world, textureLod(slow, grid_uv, 0.0).g);
	ROUGHNESS = 0.95;
	SPECULAR = 0.3;
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
