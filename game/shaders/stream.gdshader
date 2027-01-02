shader_type spatial;
render_mode unshaded, cull_back, depth_prepass_alpha;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// Fluid that runs through the air (see Stream.cs). UV.x goes around the rope, UV.y along it, which is how long that bit has been on its way.
uniform sampler2D poured : filter_nearest, repeat_disable; // a column for each step. Above: from where, and how much. Below: how fast, and when it is caught. Last: how hard it is drawn aside
uniform vec4 hand = vec4(0.0); // if w is 1 it is drawn towards this place and not poured
uniform int latest = 0;
uniform float step_seconds = 0.0333;
uniform float gravity = 22.0;
uniform float turned = 0.0;
const int ROWS = 64;

varying vec3 world;
varying vec3 outwards;
varying vec3 onward;
varying vec4 at; // around, seconds of falling, radius, how near it is to what it lands in (0 to 1)

// Two looks at the pattern that go over into each other, so that it runs around the rope without a seam.
float strand(float turn, float born, float blur) {
	float share = smoothstep(0.3, 0.7, turn);
	return mix(textureLod(matter, vec2(turn * 0.25, born * 3.0), blur).b, textureLod(matter, vec2((turn - 1.0) * 0.25, born * 3.0), blur).b, share);
}

// A thick bead with a dark hollow just behind it. Both follow the age of the
// actual parcels, including around bends. Exactly 19 pass in an eight-second turn.
float bead(float born) {
	float crest = cos(TAU * 19.0 * born);
	return smoothstep(0.40, 1.0, crest);
}

void vertex() {
	float age = UV.y * UV.y * (float(ROWS) - 3.0) * step_seconds;
	float back = max((1.0 - blend) + age / step_seconds, 0.0);
	int newer = (latest - int(back) + 2 * ROWS) % ROWS, older = (newer - 1 + ROWS) % ROWS;
	vec4 from = mix(texelFetch(poured, ivec2(newer, 0), 0), texelFetch(poured, ivec2(older, 0), 0), fract(back));
	vec4 thrown = mix(texelFetch(poured, ivec2(newer, 1), 0), texelFetch(poured, ivec2(older, 1), 0), fract(back));
	vec2 bent = mix(texelFetch(poured, ivec2(newer, 2), 0).xy, texelFetch(poured, ivec2(older, 2), 0).xy, fract(back));
	// Whatever catches it ends it there.
	float ends = max(thrown.w, 0.01), way = min(age / ends, 1.0);
	age = min(age, ends);
	vec3 draws = vec3(bent.x, -gravity, bent.y);
	vec3 centre = from.xyz + thrown.xyz * age + 0.5 * draws * age * age;
	onward = thrown.xyz + draws * age;
	// The hand has moved since. The nearer it has come, the more it knows of that.
	vec3 off = (hand.xyz - from.xyz - thrown.xyz * ends + vec3(0.0, 0.5 * gravity * ends * ends, 0.0)) * hand.w;
	centre += off * way * way;
	onward += off * 2.0 * way / ends;
	float speed = max(length(onward), 0.8), radius = sqrt(max(from.a, 0.0) / (PI * speed));
	radius *= mix(1.0, mix(1.7, 0.55, way) * sqrt(smoothstep(0.0, 0.14, way)), hand.w) * (way < 1.0 ? 1.0 : 0.0);
	vec3 down = onward / speed;
	// It stays in the upright plane in which it was thrown, more or less. What points out of that plane is never along it.
	vec2 level = thrown.xz + 0.5 * bent * age + vec2(0.002, 0.001);
	vec3 side = normalize(vec3(level.y, 0.0, -level.x));
	side = normalize(side - down * dot(side, down));
	vec3 front = cross(down, side);
	// It is not round but fluted, and turns as it falls.
	// The last corner around it is the first again, to the last bit, or the sky would shine through between them.
	float share = UV.x > 0.999 ? 0.0 : UV.x, turn = share * TAU, born = turned - age / 8.0;
	float flutes = strand(share, born, 3.0);
	outwards = side * cos(turn) + front * sin(turn);
	radius *= (0.72 + 0.56 * flutes) * mix(sqrt(smoothstep(0.0, 0.35, age)), 1.0, hand.w);
	radius *= mix(0.89, 1.32, bead(born));
	// Where it lands it spreads into what is there, on each side as low as that lies there.
	vec3 edge = centre + outwards * radius;
	vec4 here, along_x, along_z;
	smooth_state(grid_at(edge.xz), here, along_x, along_z);
	float foot = exp(-max(edge.y - here.r - max(here.g, 0.0), 0.0) * 2.2);
	radius *= 1.0 + 1.3 * foot;
	VERTEX = centre + outwards * radius;
	world = VERTEX;
	at = vec4(UV.x, age, radius, foot);
}

void fragment() {
	if (at.z < 0.004) discard;
	// Goes over into the surface where it lands instead of being cut off by it.
	vec4 below, along_x, along_z;
	smooth_state(grid_at(world.xz), below, along_x, along_z);
	ALPHA = smoothstep(0.0, 0.3, world.y - below.r - max(below.g, 0.0)) * (1.0 - smoothstep(0.5, 0.96, at.w));
	if (ALPHA < 0.01) discard;
	float born = turned - at.y / 8.0;
	float blur = log2(max(max(length(dFdx(at.xy)), length(dFdy(at.xy))) * 256.0, 1.0));
	float rope = strand(at.x, born, blur), aside = strand(at.x + 0.024, born, blur) - strand(at.x - 0.024, born, blur);
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 around = normalize(cross(onward, outwards));
	vec3 normal = normalize(outwards - around * aside * 1.6);
	vec3 flake = normalize(outwards - around * aside * 2.4);
	float folds = smoothstep(0.15, 0.70, rope);
	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	sun_here = sunlit(world);
	ALBEDO = silver_emission(flakes, folds, normal, flake, view, sky_at(reflect(-view, normal)), 1.0, 0.0)
		+ sun_tint * sun_here * silver_lit(normal, flake, view, sun_towards, vec4(flakes, 0.95));
	float glint = bead(born), hollow = bead(born - 0.012);
	ALBEDO = ALBEDO * (0.86 - 0.60 * hollow) + glow_tint * glint * (0.40 + 0.50 * folds);
}
