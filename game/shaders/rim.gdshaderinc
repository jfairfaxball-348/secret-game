// What the rim of the land remembers of the fluid that left it (see Overflow.cs and RimFalls.cs), for whatever falls from it.
// Include state, look and sky first.
uniform sampler2DArray trail : filter_linear, repeat_disable; // a layer for each step. r: flow, g: speed outwards, b: height of the fluid, a: of the ground
uniform int latest = 0;             // the layer of the last step
uniform float step_seconds = 0.0333;
uniform float gravity = 7.0;
uniform float falling_seconds = 5.0;
uniform float turned = 0.0;         // how far the pattern has moved on, in tiles of 8 seconds
const int LAYERS = 196;

// The record of a place on the rim, 0 to 1 all around, for fluid that has been falling for so long.
vec4 record(float u, float age) {
	// Counted back from the picture between the last two steps.
	float back = max((1.0 - blend) + age / step_seconds, 0.0);
	int newer = int(back);
	vec4 a = textureLod(trail, vec3(u, 0.5, float((latest - newer + 2 * LAYERS) % LAYERS)), 0.0);
	vec4 b = textureLod(trail, vec3(u, 0.5, float((latest - newer - 1 + 2 * LAYERS) % LAYERS)), 0.0);
	return mix(a, b, fract(back));
}

// A heavy fluid pulls itself together as it falls, so a sheet draws in from its ends and grows thick rims. How far, along the rim, in metres.
float drawn_in(float u, float age, float flow) {
	float per_cell = 1.0 / (4.0 * cells), sum = flow + 1e-5, pull = 0.0, side = floor(u * 4.0);
	for (int k = 1; k <= 4; k++) {
		float reach = float(k * 2), next = u + reach * per_cell, last = u - reach * per_cell;
		// Not around the corner of the land.
		float ahead = floor(next * 4.0) == side ? record(next, age).r : 0.0, behind = floor(last * 4.0) == side ? record(last, age).r : 0.0;
		sum += ahead + behind;
		pull += (ahead - behind) * reach * extent / cells;
	}
	return pull / sum * smoothstep(0.0, 2.2, age) * 0.8;
}

// The pattern belongs to the fluid, so it is laid out by when the fluid left the rim, and falls with it, drawn out longer and longer.
vec2 pattern_at(float metres, float age) {
	return vec2(metres / 15.0, turned - age / 8.0);
}

// How much there is of a rope at a place of the pattern: most in the middle, nothing between two of them.
float rope_at(vec2 at, float blur) {
	return textureLod(matter, at, blur).b * 0.66 + textureLod(matter, at * vec2(2.0, 1.0) + 0.31, blur).b * 0.34;
}

// Behind the land the sun goes down with its rim.
float sun_past_rim(vec3 world, vec3 out_, float ground) {
	float behind = -dot(normalize(out_.xz + 1e-4), normalize(sun_towards.xz)), away = max(abs(world.x), abs(world.z)) - 0.5 * extent;
	float shadow = ground - max(away, 0.0) * sun_towards.y / length(sun_towards.xz) / max(behind, 0.05);
	return behind < 0.02 ? 1.0 : smoothstep(-0.6, 0.6, world.y - shadow);
}

// Everything goes down into the haze in the end.
float lost_below(float fallen) {
	return smoothstep(14.0, 85.0, fallen);
}
