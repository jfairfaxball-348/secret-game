shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled;
#include "state.gdshaderinc"
#include "look.gdshaderinc"

// A hole that a foot has left, and the cracks round it (see Marks.cs). Its matrix is twelve numbers, row by row: x, z, time and radius of the
// patch, then its turn, how much silver ran into it, how cracked it is and how wide the hole is as a share of the radius, then for how many seconds it is there.
varying vec2 at;
varying vec4 kind;     // turn, silver, cracks, hole
varying vec2 since;    // its age, and how much of its life is over
varying float dry;

void vertex() {
	vec2 centre = vec2(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0]);
	float age = moment - MODEL_MATRIX[2][0], radius = MODEL_MATRIX[3][0], lasts = MODEL_MATRIX[0][2];
	kind = vec4(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1], MODEL_MATRIX[3][1]);
	at = VERTEX.xz;
	since = vec2(age, age / max(lasts, 0.1));
	vec2 place = centre + vec2(at.x * cos(kind.x) - at.y * sin(kind.x), at.x * sin(kind.x) + at.y * cos(kind.x)) * radius;
	vec4 state, along_x, along_z;
	smooth_state(mesh_to_grid(place / extent + 0.5), state, along_x, along_z);
	// Fluid washes over it.
	dry = 1.0 - smoothstep(0.0, 0.04, state.g);
	vec3 seen = (VIEW_MATRIX * vec4(place.x, state.r + 0.012, place.y, 1.0)).xyz;
	// The ground is drawn with larger triangles, so this has to lie a little nearer to the eye.
	seen *= 1.0 - 0.0015 - 0.03 / max(length(seen), 1.0);
	VERTEX = age >= 0.0 && age < lasts ? seen : vec3(0.0, 0.0, 1.0);
}

void fragment() {
	float r = length(at), pixel = fwidth(at.x) + fwidth(at.y), hole = kind.w;
	// Cracks run outwards. The picture of cracks is laid round the hole three times, and drawn out.
	float turn = atan(at.y, at.x) / TAU;
	vec2 round_about = vec2(turn * 3.0 + kind.x, r * 0.42 + kind.x * 0.7);
	float level = log2(max(pixel * 500.0, 1.0)), ragged = textureLod(matter, at * 0.35 + kind.x, level).g;
	float line = textureLod(matter, round_about, level).r;
	float crack = (1.0 - smoothstep(0.02, 0.20 + min(pixel * 3.0, 0.25), line)) * (1.0 - smoothstep(0.30, 1.0, r + (ragged - 0.5) * 0.9)) * kind.z;
	// The rim of the hole is broken, and one side of it is in the light.
	float broken = hole * (0.95 + 1.1 * (textureLod(matter, vec2(turn * 2.0 + kind.x, kind.x * 3.7), level).g - 0.5));
	float pit = 1.0 - smoothstep(broken - 0.6 * pixel - 0.10 * hole, broken + 0.6 * pixel, r);
	vec2 from_sun = vec2(cos(kind.x) * sun_towards.x + sin(kind.x) * sun_towards.z, cos(kind.x) * sun_towards.z - sin(kind.x) * sun_towards.x);
	float lit = 0.35 + 0.95 * smoothstep(0.7, -0.9, dot(at / hole, from_sun));
	float there = dry * (1.0 - smoothstep(0.55, 1.0, since.y));
	float dark = max(pit * 0.72, crack * 0.62) * there;
	// What ran out of the foot sinks into the ground, last of all in the hole itself.
	float bright = kind.y * (pit * lit * exp(-since.x * 0.55) + crack * exp(-since.x * 1.1)) * dry;
	ALBEDO = glow_tint * bright;
	ALPHA = clamp(dark + bright, 0.0, 1.0);
}
