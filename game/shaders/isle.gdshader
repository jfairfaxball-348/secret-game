shader_type spatial;
render_mode unshaded, cull_disabled;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"
uniform vec3 soft_stone;
uniform vec3 hard_stone;
uniform vec3 powder;
#define bone soft_stone
#define slate hard_stone
#include "rock.gdshaderinc"

// The top of a land that hangs somewhere on the strand, from far away (see Isle.cs and Vista.cs). One corner for every other cell. It is the same rock in the same light
// as in land.gdshader, for the land underfoot hangs there among the others.
uniform sampler2D cells : filter_nearest, repeat_disable; // r: height of the ground, g: how deep the fluid is, b: how far inside the edge, a: bend of the layers in 64ths, and how much sun
uniform float wide = 100.0;
uniform float shows = 1.0; // 0: lost in the haze
const int LAST = 127;

varying vec3 point;
varying vec3 place;
varying vec3 faces;
varying vec3 lying; // depth, sun, bend

vec4 cell(ivec2 at) {
	return texelFetch(cells, clamp(at, ivec2(0), ivec2(LAST)), 0);
}

float top(vec4 at) {
	return at.r + max(at.g, 0.0);
}

void vertex() {
	ivec2 at = ivec2(round(UV * float(LAST)));
	vec4 here = cell(at), left = cell(at - ivec2(1, 0)), right = cell(at + ivec2(1, 0)), up = cell(at - ivec2(0, 1)), down = cell(at + ivec2(0, 1));
	float apart = 2.0 * wide / float(LAST + 1);
	vec2 edge = vec2(right.b - left.b, down.b - up.b) / apart;
	VERTEX.xz -= 0.25 * wide / float(LAST + 1);
	if (here.b < -1.3) VERTEX = vec3(uintBitsToFloat(0x7fc00000u));
	else {
		if (here.b < 0.0) VERTEX.xz -= edge * here.b / max(dot(edge, edge), 0.25);
		VERTEX.y = top(here);
	}
	faces = normalize(vec3(top(left) - top(right), apart, top(up) - top(down)));
	place = VERTEX;
	point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	lying = vec3(here.g, fract(here.a) / 0.98, floor(here.a) / 64.0);
}

void fragment() {
	vec3 normal = normalize(faces), view = normalize(CAMERA_POSITION_WORLD - point);
	sun_here = lying.y;
	float groove;
	vec3 rock = rock_at(place, normal, lying.z, fwidth(place.y), groove);
	float grit = texture(matter, place.xz * 0.45).a, broad = texture(matter, place.xz * 0.017 + 0.4).g, mottle = texture(matter, place.xz * 0.06).g;
	float flat_enough = clamp((normal.y - 0.775 + (mottle - 0.5) * 0.30 + groove * 0.07) * 14.0 + 0.5, 0.0, 1.0);
	vec3 lies = powder * mix(vec3(0.70, 0.80, 0.80), vec3(1.10, 1.07, 1.03), smoothstep(0.30, 0.70, broad)) * (0.86 + 0.26 * mottle) * (0.92 + 0.18 * grit);
	vec3 colour = mix(rock * (0.92 + 0.16 * grit), lies, flat_enough * 0.90) * (1.0 - 0.55 * smoothstep(0.0, 0.05, lying.x));
	colour *= sky_shed(normal) + sun_tint * sun_here * dusty(normal, sun_towards, view);

	float shore = smoothstep(0.03, 0.14, lying.x);
	if (shore > 0.0) {
		// Slow folds that drift, as on the land underfoot.
		vec3 pattern = (texture(silk, place.xz / 46.0 + vec2(0.010, 0.007) * moment).rgb - vec3(0.45, 0.5, 0.5)) * 0.62
			+ (texture(silk, place.zx / 31.0 + vec2(-0.008, 0.011) * moment + 0.37).rgb - vec3(0.45, 0.5, 0.5)) * 0.52;
		float thick = smoothstep(0.0, 1.6, lying.x), dim = smoothstep(0.50, 0.74, texture(matter, place.xz / 95.0 + 0.004 * moment).g) * thick;
		float folds = smoothstep(0.0, 0.92, 0.55 + pattern.r * 1.35 - dim * 0.40);
		vec3 slopes = vec3(pattern.g, 0.0, pattern.b), flake = normalize(normal + slopes * 1.5), smooth_ = normalize(normal + slopes * 0.08);
		vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
		vec3 silver = silver_emission(flakes, folds, smooth_, flake, view, sky_at(reflect(-view, smooth_)), thick, 0.0)
			+ sun_tint * sun_here * silver_lit(smooth_, flake, view, sun_towards, vec4(flakes, 0.85));
		colour = mix(colour, silver, shore);
	}
	ALBEDO = mix(sky_at(-view), colour, shows);
}
