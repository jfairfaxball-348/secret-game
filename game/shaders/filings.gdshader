shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"

// Iron dust on the lands where weight leans towards weight. Each sliver is one triangle that turns its broad side to the eye. Nothing tells it where it lies or where it points to but its number
// and these two pictures, so there is nothing to work out for it anywhere else. See Filings.cs.
uniform sampler2D heavy : filter_nearest, repeat_disable; // whatever is heavy near by: where its middle is, and how much is in it
uniform sampler2D lakes : filter_linear, repeat_disable;  // how much lower fluid makes each place feel, in metres
uniform int many = 0;      // of what is heavy
uniform float thick = 0.0; // so many of them, by number, are near whoever looks, and the rest all over the land

const float SPAN = 38.0;   // those near by cover a square of so many metres

varying flat vec3 colour;

vec4 luck_of(uint n) {
	uvec4 v = uvec4(n, n ^ 0x9E3779B9u, n * 0x85EBCA6Bu, n + 0x6C8E9CF5u) * uvec4(1664525u) + uvec4(1013904223u);
	v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
	v = v ^ (v >> uvec4(16u));
	v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
	return vec4(v & uvec4(0xFFFFFFu)) / 16777216.0;
}

void vertex() {
	// x: which corner, y: 0 at the foot and 1 at the tip, z: its number
	float number = VERTEX.z, tip = VERTEX.y, corner = VERTEX.x;
	bool near_by_eye = number < thick;
	vec4 luck = luck_of(uint(number)), more = luck_of(uint(number) + 700001u);
	vec3 eye = CAMERA_POSITION_WORLD;
	vec2 about = eye.xz + CAMERA_DIRECTION_WORLD.xz * 15.0, place;
	float size = 1.0;
	if (near_by_eye) {
		place = luck.xy * SPAN;
		place += SPAN * round((about - place) / SPAN);
		size = 1.0 - smoothstep(0.34, 0.49, length(place - about) / SPAN);
	} else {
		place = (luck.xy - 0.5) * extent;
		size = smoothstep(0.24, 0.52, length(place - about) / SPAN);
	}

	vec2 uv = grid_at(place);
	VERTEX = vec3(0.0, -400.0, 0.0);
	if (size > 0.01 && textureLod(slow, uv, 0.0).a > 0.25) {
		vec2 p = uv * cells - 0.5;
		ivec2 cell = ivec2(floor(p));
		vec2 f = p - vec2(cell);
		vec2 a = cell_at(cell).rg, b = cell_at(cell + ivec2(1, 0)).rg, c = cell_at(cell + ivec2(0, 1)).rg, d = cell_at(cell + ivec2(1, 1)).rg;
		vec2 here = mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
		vec2 slope = vec2(mix(b.x - a.x, d.x - c.x, f.y), mix(c.x - a.x, d.x - b.x, f.x)) * cells / extent;
		vec3 up = normalize(vec3(-slope.x, 1.0, -slope.y)), foot = vec3(place.x, here.x, place.y);

		vec3 pull = vec3(0.0);
		for (int k = 0; k < many; k++) {
			vec4 lode = texelFetch(heavy, ivec2(k, 0), 0);
			vec3 to = lode.xyz - foot;
			float far = dot(to, to);
			pull += to * (lode.w * inversesqrt(far + 0.01) / (far + 5.0));
		}
		float block = 1.0 / float(textureSize(lakes, 0).x);
		vec2 lower = vec2(textureLod(lakes, uv + vec2(block, 0.0), 0.0).r - textureLod(lakes, uv - vec2(block, 0.0), 0.0).r,
			textureLod(lakes, uv + vec2(0.0, block), 0.0).r - textureLod(lakes, uv - vec2(0.0, block), 0.0).r);
		pull.xz += lower * (0.5 / (block * extent)) * 9.0;
		pull -= up * dot(pull, up);
		float strong = length(pull), sure = smoothstep(0.008, 0.16, strong);

		// It gathers where it is drawn hard, lies in drifts elsewhere, and never on a face that is too steep.
		float drifts = textureLod(matter, place * 0.043 + 0.2, 2.0).g * 0.62 + textureLod(matter, place * 0.17, 1.0).g * 0.38;
		float lies = smoothstep(0.44, 0.58, drifts + 0.26 * smoothstep(0.15, 1.6, strong) + 0.16 * (more.w - 0.5));
		lies *= smoothstep(0.70, 0.84, up.y) * (1.0 - smoothstep(0.004, 0.03, here.y));
		// Whoever is played stands in a clear patch, and a little of it lies towards the eye. Among slivers of their own size and shade they would be lost.
		vec2 beside = place - standing.xz, towards = normalize(eye.xz - standing.xz + vec2(1e-4, 0.0));
		float away = length(beside - towards * clamp(dot(beside, towards), 0.0, 1.5));
		lies *= 1.0 - clamp(standing.w, 0.0, 1.0) * (1.0 - smoothstep(0.9, 2.5, away)) * smoothstep(8.0, 2.5, standing.y - here.x);
		size *= lies * (1.0 - smoothstep(95.0, 135.0, distance(eye, foot)));
		if (size > 0.02) {
			vec3 stray = vec3(more.x - 0.5, 0.0, more.y - 0.5) * 2.0;
			vec3 way = mix(stray, pull / max(strong, 1e-4) + stray * 0.16, sure);
			// Close to something heavy they stand up, and shiver.
			float stands = mix(0.16, 1.05, smoothstep(0.5, 4.5, strong)) + 0.22 * more.z;
			way += stray.zyx * 0.06 * sin(moment * (19.0 + 11.0 * luck.z) + 40.0 * luck.w) * smoothstep(0.9, 4.0, strong);
			way = normalize(normalize(way) + up * stands);
			float tall = (0.11 + 0.13 * luck.z + 0.26 * smoothstep(0.15, 3.2, strong) * (0.55 + 0.9 * luck.w)) * size * (near_by_eye ? 1.0 : 3.2);
			vec3 to_eye = eye - foot;
			float far = length(to_eye), wide = max(0.006 + 0.012 * tall, far * 0.00046) * (near_by_eye ? 1.0 : 1.5);
			vec3 broad = normalize(cross(way, to_eye / far) + vec3(1e-5, 0.0, 0.0));
			VERTEX = foot - up * 0.03 + way * (tall * tip) + broad * (wide * corner);

			// Ink, some of it rusty, with a glint where a sliver lies across the light.
			vec3 between = normalize(sun_towards + to_eye / far);
			float along = dot(way, between), glint = pow(max(1.0 - along * along, 0.0), 42.0) * (0.35 + 0.65 * more.x);
			float open = sunlit(foot + vec3(0.0, 0.12, 0.0));
			vec3 body = mix(slate * 0.34, bone * 0.62, 0.55 * smoothstep(0.62, 1.0, more.y));
			colour = body * (sky_shed(up) * 0.9 + sun_tint * open * (0.16 + 0.34 * max(dot(broad, sun_towards), 0.0)));
			colour += sun_tint * glint * open * 0.17;
			colour *= 1.0 - below_somebody(foot);
		}
	}
}

void fragment() {
	ALBEDO = colour;
}
