// What the rim of the land remembers of the fluid that left it (see Overflow.cs and RimFalls.cs), for whatever falls from it.
// Include state, look, sky and shade first.
uniform sampler2DArray trail : filter_linear, repeat_disable; // a layer for each step. r: flow, g: speed outwards, b: height of the fluid, a: of the ground
uniform int latest = 0;             // the layer of the last step
uniform float step_seconds = 0.0333;
uniform float gravity = 7.0;
uniform float falling_seconds = 5.0;
uniform float turned = 0.0;         // how far the pattern has moved on, in tiles of 8 seconds
uniform sampler2D verges : filter_nearest, repeat_disable; // the places on the rim, row 0: x, z, and the way out along x and z, row 1: metres along the rim, first of its line, how many are on it, metres to the next
const int LAYERS = 196;

// The number of the place that comes so many after another on the same closed line.
int along_rim(int place, int by, vec4 line) {
	int first = int(line.y), many = int(line.z);
	return first + (place - first + by + 4 * many) % many;
}

// A spot between two neighbouring places on the rim.
struct Spot {
	int one;
	int two;
	float share;
	vec2 at;
	vec2 out_;
	vec4 line;
};

Spot spot_on_rim(int place, float share) {
	Spot spot;
	spot.one = place;
	spot.line = texelFetch(verges, ivec2(place, 1), 0);
	spot.two = along_rim(place, 1, spot.line);
	spot.share = share;
	vec4 a = texelFetch(verges, ivec2(spot.one, 0), 0), b = texelFetch(verges, ivec2(spot.two, 0), 0);
	spot.at = mix(a.xy, b.xy, share);
	spot.out_ = normalize(mix(a.zw, b.zw, share) + 1e-5);
	return spot;
}

// The record between two places on the rim, for fluid that has been falling for so long.
vec4 record(int one, int two, float share, float age) {
	// Counted back from the picture between the last two steps.
	float back = max((1.0 - blend) + age / step_seconds, 0.0);
	int newer = (latest - int(back) + 2 * LAYERS) % LAYERS, older = (newer + LAYERS - 1) % LAYERS;
	vec4 a = mix(texelFetch(trail, ivec3(one, 0, newer), 0), texelFetch(trail, ivec3(one, 0, older), 0), fract(back));
	vec4 b = mix(texelFetch(trail, ivec3(two, 0, newer), 0), texelFetch(trail, ivec3(two, 0, older), 0), fract(back));
	return mix(a, b, share);
}

// A heavy fluid pulls itself together as it falls, so a sheet draws in from its ends and grows thick rims. How far, along the rim, in metres.
float drawn_in(Spot spot, float age, float flow) {
	float sum = flow + 1e-5, pull = 0.0;
	for (int k = 2; k <= 8; k += 2) {
		float ahead = record(along_rim(spot.one, k, spot.line), along_rim(spot.two, k, spot.line), spot.share, age).r;
		float behind = record(along_rim(spot.one, -k, spot.line), along_rim(spot.two, -k, spot.line), spot.share, age).r;
		sum += ahead + behind;
		pull += (ahead - behind) * float(k) * spot.line.w;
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

// Behind the land the sun goes down with its rim, "away" metres from it. Over the grid it is known what else stands in its way.
float sun_past_rim(vec3 world, vec3 out_, float ground, float away) {
	vec2 uv = abs(world.xz / extent);
	float known = max(uv.x, uv.y) < 0.49 ? sunlit(world) : 1.0;
	float behind = -dot(normalize(out_.xz + 1e-4), normalize(sun_towards.xz));
	float shadow = ground - max(away, 0.0) * sun_towards.y / length(sun_towards.xz) / max(behind, 0.05);
	return known * (behind < 0.02 ? 1.0 : smoothstep(-0.6, 0.6, world.y - shadow));
}

// Everything goes down into the haze in the end.
float lost_below(float fallen) {
	return smoothstep(14.0, 85.0, fallen);
}
