shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "rock.gdshaderinc"

// The broken side of a land: from the ground's edge down to an uneven underside.
varying vec2 grid_uv;
varying vec3 world;

const float SIDE = 0.35; // this much of the rows goes down the side

// Flat facets that tilt every way: the height of the nearest of many scattered planes. 0 to 1.
float pieces(vec2 at) {
	vec2 cell = floor(at), f = at - cell;
	float nearest = 9.0, height = 0.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 n = vec2(float(i), float(j)), id = cell + n;
			vec3 r = fract(sin(vec3(dot(id, vec2(127.1, 311.7)), dot(id, vec2(269.5, 183.3)), dot(id, vec2(419.2, 371.9)))) * 43758.5453);
			vec2 to = n + r.xy - f;
			float d = dot(to, to);
			if (d < nearest) {
				nearest = d;
				height = r.z * 0.6 + 0.2 + dot(to, fract(r.zx * 7.13) - 0.5) * 0.9;
			}
		}
	}
	return height;
}

float clouds(vec2 at) {
	return textureLod(matter, at, 0.0).g;
}

void vertex() {
	grid_uv = mesh_to_grid(snap_to_land(VERTEX));
	vec4 here, along_x, along_z;
	smooth_state(grid_uv, here, along_x, along_z);
	// The first rows go down the broken side, the others inwards along the underside, until they meet in the middle.
	float down = min(UV2.y / SIDE, 1.0), inwards = max(UV2.y - SIDE, 0.0) / (1.0 - SIDE);
	vec2 rim = VERTEX.xz, at = rim * (1.0 - inwards * inwards * (3.0 - 2.0 * inwards));
	float near_rim = 6.0 + 15.0 * smoothstep(0.30, 0.70, clouds(rim * 0.011));
	// Broken stone: every piece has a face of its own.
	float deep = near_rim + 30.0 * (1.0 - pow(length(at) / 70.0, 1.5)) * smoothstep(0.0, 0.35, inwards);
	float broken = pieces(at * 0.05) * 11.0 + pieces(at * 0.14 + 0.4) * 3.5;
	float bottom = -deep - (broken - 6.0) * smoothstep(0.0, 0.12, inwards + 0.05);
	VERTEX.y = inwards > 0.0 ? bottom : mix(here.r, -near_rim, down);
	VERTEX.xz = at;
	if (inwards <= 0.0) {
		float in_ = down * down * 2.5 + pieces(vec2(rim.x + rim.y, VERTEX.y * 1.3) * 0.09) * 2.2 * smoothstep(0.0, 0.25, down);
		VERTEX.xz -= NORMAL.xz * in_ * (1.0 - smoothstep(0.85, 1.0, down) * 0.3);
	}
	world = VERTEX;
}

void fragment() {
	vec3 normal = normalize(cross(dFdy(world), dFdx(world)));
	if (dot(normal, CAMERA_POSITION_WORLD - world) < 0.0) normal = -normal;
	float groove;
	ALBEDO = rock_at(world, normal, textureLod(slow, grid_uv, 0.0).g, fwidth(world.y), groove);
	ROUGHNESS = 0.95;
	SPECULAR = 0.25;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(normal + vec3(0.0, groove * 0.35, 0.0)), 0.0)).xyz);
}
