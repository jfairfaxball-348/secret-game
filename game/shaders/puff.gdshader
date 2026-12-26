shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"

// A puff of dust (see Puffs.cs). Its matrix is twelve numbers, row by row: position and time when it was raised, velocity and size, then for how
// many seconds it hangs there, a number of its own and how thick it is.
varying vec2 at;
varying vec3 own;     // number of its own, thickness, how much of its life is over
varying float clear_; // of the ground
varying vec3 light_;

void vertex() {
	vec3 from = vec3(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0]), speed = vec3(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1]);
	float age = moment - MODEL_MATRIX[3][0], size = MODEL_MATRIX[3][1], lasts = MODEL_MATRIX[0][2], over = clamp(age / max(lasts, 0.1), 0.0, 1.0);
	own = vec3(MODEL_MATRIX[1][2], MODEL_MATRIX[2][2], over);
	at = VERTEX.xy;
	// The air stops it soon, and it goes on rising a little.
	vec3 centre = from + speed * (1.0 - exp(-3.2 * age)) / 3.2 + vec3(0.0, 0.22 * age, 0.0);
	size *= 0.35 + 1.25 * sqrt(over);
	vec3 view = normalize(CAMERA_POSITION_WORLD - centre), across = normalize(cross(vec3(0.0, 1.0, 0.0), view)), up = cross(view, across);
	vec3 world = centre + (across * at.x + up * at.y * 0.8) * size;
	vec4 state, along_x, along_z;
	smooth_state(mesh_to_grid(world.xz / extent + 0.5), state, along_x, along_z);
	clear_ = smoothstep(-0.05, 0.30, world.y - state.r - max(state.g, 0.0));
	light_ = sky_mist * 1.9 + sky_veil * 0.35 + sun_tint * sunlit(centre) * (0.17 + 0.16 * pow(max(dot(-view, sun_towards), 0.0), 3.0));
	VERTEX = age >= 0.0 && age < lasts ? (VIEW_MATRIX * vec4(world, 1.0)).xyz : vec3(0.0, 0.0, 1.0);
}

void fragment() {
	float torn = texture(matter, at * 0.16 + own.x * 7.0 + own.z * 0.04).g, edge = 1.0 - smoothstep(0.15, 0.95, length(at) + (torn - 0.5) * 1.1);
	ALBEDO = dust * light_ * (1.02 + 0.70 * torn);
	ALPHA = own.y * edge * clear_ * (1.0 - own.z) * (1.0 - own.z);
}
