shader_type spatial;
render_mode unshaded, cull_back;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"
uniform vec3 soft_stone;
uniform vec3 hard_stone;
#define bone soft_stone
#define slate hard_stone
#include "rock.gdshaderinc"

// Where a land that hangs somewhere on the strand broke off, from far away. The same corners and the same rock as in land_side.gdshader.
uniform sampler2D stone : filter_nearest, repeat_disable;
uniform sampler2D cells : filter_nearest, repeat_disable;
uniform float wide = 100.0;
uniform float shows = 1.0;
const int LAST = 127;

varying vec3 point;
varying vec3 place;
varying vec3 faces;
varying vec2 lying; // how open it is to the sun, bend

vec4 cell(vec2 at) {
	return texelFetch(cells, clamp(ivec2(at), ivec2(0), ivec2(LAST)), 0);
}

void vertex() {
	ivec2 at = ivec2(VERTEX.xy + 0.5);
	int rows = textureSize(stone, 0).y / 3;
	vec4 where = texelFetch(stone, at, 0), facing = texelFetch(stone, at + ivec2(0, rows), 0), rim = texelFetch(stone, at + ivec2(0, 2 * rows), 0);
	VERTEX = where.xyz;
	faces = facing.xyz;
	vec2 on = (rim.xy / wide + 0.5) * float(LAST + 1) - 0.25, low = floor(on), share = on - low;
	vec4 a = cell(low), b = cell(low + vec2(1.0, 0.0)), c = cell(low + vec2(0.0, 1.0)), d = cell(low + 1.0);
	if (where.w > 0.0) {
		float ground = mix(mix(a.r, b.r, share.x), mix(c.r, d.r, share.x), share.y);
		VERTEX.y += ground * where.w;
		faces.y *= facing.w / max(facing.w + ground, 0.1);
	}
	place = VERTEX;
	vec4 bends = floor(vec4(a.a, b.a, c.a, d.a)) / 64.0;
	lying = vec2(smoothstep(-0.05, 0.25, dot(rim.zw, sun_towards.xz)), mix(mix(bends.x, bends.y, share.x), mix(bends.z, bends.w, share.x), share.y));
	point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 normal = normalize(faces), view = normalize(CAMERA_POSITION_WORLD - point);
	float groove;
	vec3 colour = rock_at(place, normal, lying.y, fwidth(place.y), groove);
	float deep = 1.0 / (1.0 + max(-6.0 - place.y, 0.0) * 0.02);
	colour *= sky_shed(normal) * deep + sun_tint * lying.x * dusty(normal, sun_towards, view);
	ALBEDO = mix(sky_at(-view), colour, shows * mix(0.70, 1.0, smoothstep(-46.0, -8.0, place.y)));
}
