shader_type spatial;
render_mode unshaded, cull_back, depth_prepass_alpha, skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// What comes down on a land all the time from somewhere above it (see Cataracts.cs). UV.x goes around it, UV.y up from its foot. Its matrix is not a matrix but plain
// numbers. First column: where it lands, along x and z, and how wide it is. Second: when it began and when it ended, in seconds of the land's clock, and how much it is. Third: a number of its own,
// and whether something lives in it.
uniform float now = 0.0;
const float HIGH = 112.0; // as far up as it is drawn, in metres
const float FAST = 13.0;  // as in Fall.cs

varying vec3 world;
varying vec3 outwards;
varying vec4 at;    // around, metres above its foot, its own number, how much it is
varying vec4 ends;  // how far up it begins and ends, whether something lives in it, radius

// Two looks at the pattern that go over into each other, so that it runs around without a seam.
float strand(float turn, float born, float own) {
	float share = smoothstep(0.25, 0.75, turn);
	return mix(texture(matter, vec2(turn * 0.55 + own, born)).b, texture(matter, vec2((turn - 1.0) * 0.55 + own, born)).b, share);
}

float strand_lod(float turn, float born, float own, float blur) {
	float share = smoothstep(0.25, 0.75, turn);
	return mix(textureLod(matter, vec2(turn * 0.55 + own, born), blur).b, textureLod(matter, vec2((turn - 1.0) * 0.55 + own, born), blur).b, share);
}

void vertex() {
	vec3 foot = MODEL_MATRIX[0].xyz, when = MODEL_MATRIX[1].xyz, own = MODEL_MATRIX[2].xyz;
	float up = HIGH * pow(UV.y, 1.7), share = UV.x > 0.999 ? 0.0 : UV.x, turn = share * TAU;
	outwards = vec3(cos(turn), 0.0, sin(turn));
	// It hangs in air that moves a little, and the further up the more of that one sees.
	float far = up / HIGH;
	vec2 sway = vec2(sin(now * 0.43 + own.x * 9.0 + up * 0.030), cos(now * 0.37 + own.x * 5.0 + up * 0.026)) * far * far * 1.3;
	vec4 here, along_x, along_z;
	smooth_state(grid_at(foot.xy), here, along_x, along_z);
	float top = here.r + max(here.g, 0.0), radius = foot.z;
	float flutes = strand_lod(share, (up + FAST * now) * 0.021, own.x, 4.0);
	radius *= (0.74 + 0.52 * flutes) * mix(1.0, 0.72, smoothstep(0.0, 50.0, up));
	// Where it lands it spreads, on each side as low as it lies there.
	float skirt = exp(-up * 1.5);
	vec2 place = foot.xy + sway + outwards.xz * radius * (1.0 + 0.9 * skirt);
	smooth_state(grid_at(place), here, along_x, along_z);
	// It does not climb what stands next to it.
	VERTEX = vec3(place.x, mix(top, min(here.r + max(here.g, 0.0), top + 0.4), skirt) + up, place.y);
	world = VERTEX;
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	at = vec4(UV.x, up, own.x, when.z);
	ends = vec4(max(HIGH - FAST * (now - when.x), 0.0), HIGH - FAST * max(now - when.y, 0.0), own.y, radius);
}

void fragment() {
	// It begins and it ends with a ragged edge that comes down.
	float ragged = (texture(matter, vec2(at.x * 2.0, at.z)).g - 0.5) * 7.0;
	if (at.y < ends.x + (ends.x > 0.0 ? ragged : 0.0) || at.y > ends.y + ragged) discard;
	float born = (at.y + FAST * now) * 0.021;
	float rope = strand(at.x, born, at.z) * 0.62 + strand(at.x, born * 2.3 + 0.4, at.z + 0.31) * 0.38;
	float aside = strand(at.x + 0.012, born, at.z) - strand(at.x - 0.012, born, at.z);
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	float facing = max(dot(outwards, view), 0.0);
	// Towards its sides one looks past the ropes. What is thin parts more.
	float solid = 0.85 * rope + 0.95 * facing - 0.50 - 0.22 * smoothstep(1.6, 0.0, at.w) - 0.10 * sqrt(at.y * 0.02);
	float alpha = smoothstep(0.0, 0.30, solid) * (1.0 - smoothstep(44.0, 104.0, at.y));
	alpha *= smoothstep(0.0, 0.5, at.y + 0.15);
	// Whoever stands behind it can be seen through it.
	if (standing.w > 0.5) {
		vec3 to = standing.xyz + vec3(0.0, 1.1, 0.0) - CAMERA_POSITION_WORLD, off = world - CAMERA_POSITION_WORLD;
		float far = max(length(to), 0.1), along = dot(off, to) / far, away = length(off - to * (along / far));
		if (along < far + 1.0) alpha *= mix(0.16, 1.0, smoothstep(1.1, 2.6, away));
	}
	if (alpha < 0.01) discard;
	vec3 around = vec3(-outwards.z, 0.0, outwards.x);
	vec3 normal = normalize(outwards - around * aside * 2.2), flake = normalize(outwards - around * aside * 3.2 - vec3(0.0, 0.22, 0.0));
	float folds = smoothstep(0.24, 0.66, rope);
	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	sun_here = mix(sunlit(world), 1.0, smoothstep(2.0, 12.0, at.y));
	vec3 colour = silver_emission(flakes, folds, normal, flake, view, sky_at(reflect(-view, normal)), 0.85, 0.0)
		+ sun_tint * sun_here * silver_lit(normal, flake, view, sun_towards, vec4(flakes, 0.9));
	// What lives in it goes down with it: dark grains with a bright rim, in turn on either side.
	if (ends.z > 0.5) {
		float row = (at.y + FAST * now) * 0.16, which = floor(row), side = fract(which * 0.381966 + at.z);
		vec2 off = vec2((abs(fract(at.x - side + 0.5) - 0.5)) * TAU * ends.w, (fract(row) - 0.5) / 0.16);
		float round_ = length(off * vec2(1.0, 0.62));
		colour = mix(colour, glow_tint * 2.2, smoothstep(0.62, 0.46, round_));
		colour = mix(colour, vec3(0.008, 0.016, 0.020), smoothstep(0.42, 0.32, round_));
		alpha = max(alpha, smoothstep(0.62, 0.50, round_) * (1.0 - smoothstep(44.0, 104.0, at.y)));
	}
	ALBEDO = mix(colour, sky_at(-view), 0.55 * smoothstep(20.0, 100.0, at.y));
	ALPHA = alpha;
}
