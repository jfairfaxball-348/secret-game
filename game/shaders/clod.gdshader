shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"

// A piece of the ground that was thrown up (see Clods.cs). Its matrix is twelve numbers, row by row: position and time when it was thrown, velocity and
// size, then for how long it flies, a number of its own, for how many seconds it lies there and whether it is a drop of silver.
const float PULL = 22.0;

varying vec3 world;
varying vec3 facing;
varying vec3 own; // its tone, whether it is silver, how deep in shade it lies
varying float sun_here;

vec3 turned(vec3 v, vec3 axis, float angle) {
	float s = sin(angle), c = cos(angle);
	return v * c + cross(axis, v) * s + axis * (dot(axis, v) * (1.0 - c));
}

void vertex() {
	vec3 from = vec3(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0]), thrown = vec3(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1]);
	float age = moment - MODEL_MATRIX[3][0], size = MODEL_MATRIX[3][1], flies = MODEL_MATRIX[0][2], number = MODEL_MATRIX[1][2], lies = MODEL_MATRIX[2][2], silver = MODEL_MATRIX[3][2];
	float t = min(age, flies), after = max(age - flies, 0.0), rolls = 1.0 - exp(-6.0 * after);
	vec3 centre = from + thrown * t - vec3(0.0, 0.5 * PULL * t * t, 0.0);
	centre.xz += thrown.xz * 0.09 * rolls * (1.0 - silver);
	vec4 state, along_x, along_z;
	smooth_state(mesh_to_grid(centre.xz / extent + 0.5), state, along_x, along_z);
	// Where it lies it may be carried up and down with the ground, and fluid swallows it.
	if (after > 0.0) centre.y = state.r + size * 0.25;
	size *= step(0.0, age) * (1.0 - smoothstep(0.7, 1.0, after / max(lies, 0.1))) * (1.0 - smoothstep(0.0, 0.10, state.g) * step(0.0001, after)) * (1.0 - silver * smoothstep(0.0, 0.5, after));
	vec3 shape = mix(0.55 + 0.9 * fract(number * vec3(13.1, 29.7, 47.3)), vec3(0.9), silver);
	vec3 axis = normalize(vec3(sin(number * 40.0), cos(number * 57.0), sin(number * 91.0 + 1.0)) + 0.001);
	float angle = number * 20.0 + (t + 0.12 * rolls) * (5.0 + 13.0 * fract(number * 7.3));
	world = centre + turned(VERTEX * shape, axis, angle) * size;
	facing = turned(normalize(NORMAL / shape), axis, angle);
	own = vec3(0.78 + 0.34 * fract(number * 3.7), silver, smoothstep(0.0, 0.10, world.y - state.r + 0.03));
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

void fragment() {
	vec3 normal = normalize(facing);
	sun_here = sunlit(world);
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
	ALBEDO = mix(mix(bone, dust, 0.35) * own.x * mix(0.55, 1.0, own.z), vec3(0.5), own.y);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	// The side away from the sun has the light of the haze and of the ground.
	EMISSION = glow_tint * own.y * 0.8 + ALBEDO * (sky_mist * 0.75 + sky_high * max(normal.y, 0.0) * 0.5 + sun_tint * 0.035);
	AO = 0.45 + 0.45 * clamp(normal.y * 0.5 + 0.5, 0.0, 1.0);
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	DIFFUSE_LIGHT += lit * clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
}
