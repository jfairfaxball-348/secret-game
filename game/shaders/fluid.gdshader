shader_type spatial;
render_mode cull_back;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "rock.gdshaderinc"
#include "mirror.gdshaderinc"
#include "silver.gdshaderinc"

// Where the fluid now at a place was a while ago (see Drift.cs): two layers of two numbers in each texture.
uniform sampler2D quick_before : filter_linear, repeat_disable;
uniform sampler2D quick_now : filter_linear, repeat_disable;
uniform sampler2D slow_before : filter_linear, repeat_disable;
uniform sampler2D slow_now : filter_linear, repeat_disable;
uniform sampler2D churn_before : filter_linear, repeat_disable;
uniform sampler2D churn_now : filter_linear, repeat_disable;
uniform vec4 shares;   // how much each layer shows
uniform vec4 turns;    // which part of the pattern each layer shows
const float FARTHEST = 64.0;

varying vec4 here;
varying vec4 quick;
varying vec4 sluggish;
varying vec2 stir;       // churn, and how hard it lands here
varying vec2 to_deep;    // how the depth grows, per metre
varying vec3 world;
varying vec3 level;

vec4 back_from(vec4 stored) {
	return (stored * 65535.0 - 32767.5) * (FARTHEST / 32767.0);
}

void vertex() {
	vec4 state, along_x, along_z;
	vec2 uv = mesh_to_grid(snap_to_land(VERTEX));
	smooth_state(uv, state, along_x, along_z);
	here = state;
	to_deep = vec2(along_x.g, along_z.g);
	// Where there is no fluid the surface is under the ground, so the shore is simply where the two surfaces cross.
	VERTEX.y = here.r + here.g;
	quick = back_from(smooth_map(quick_before, quick_now, uv));
	sluggish = back_from(mix(textureLod(slow_before, uv, 0.0), textureLod(slow_now, uv, 0.0), blend));
	stir = mix(textureLod(churn_before, uv, 0.0).rg, textureLod(churn_now, uv, 0.0).rg, blend);
	NORMAL = normalize(vec3(-along_x.r - along_x.g, 1.0, -along_z.r - along_z.g));
	level = NORMAL;
	world = VERTEX;
}

// One layer of the pattern: the fold and its slopes, all around zero, and froth.
vec4 layer(vec2 at, float size, float turn, float soften) {
	vec4 s = texture(silk, at / size + fract(turn * vec2(0.618, 0.414)), soften);
	return vec4(s.r - 0.45, s.gb - 0.5, s.a);
}

void fragment() {
	if (here.g < 0.0) discard;
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	float fast = smoothstep(0.30, 1.3, here.a);
	float thick = smoothstep(0.0, 1.6, here.g);
	float murk = clamp(here.b / max(here.g, 0.05) * 6.0, 0.0, 1.0);

	// The pattern, carried along.
	vec4 swift = shares.x * layer(world.xz + quick.xy, 14.0, turns.x, 0.5) + shares.y * layer(world.xz + quick.zw, 14.0, turns.y, 0.5);
	vec4 calm = shares.z * layer(world.xz + sluggish.xy, 46.0, turns.z, 1.5) + shares.w * layer(world.xz + sluggish.zw, 46.0, turns.w, 1.5);
	vec4 pattern = mix(calm, swift, fast);
	// Whole currents of it are dark, many metres wide.
	float dim = shares.z * texture(matter, (world.xz + sluggish.xy) / 95.0 + turns.z * 0.37).g + shares.w * texture(matter, (world.xz + sluggish.zw) / 95.0 + turns.w * 0.37).g;
	dim = smoothstep(0.50, 0.74, dim / max(shares.z + shares.w, 0.01)) * thick;
	float folds = smoothstep(0.0, 0.92, 0.55 + pattern.r * 1.35 - dim * 0.40 * (1.0 - 0.7 * fast));
	// Froth is small, so it is looked up closer. It gathers in rafts, and thins to threads before it goes.
	float froth = smoothstep(0.05, 0.8, stir.x);
	if (froth > 0.01) {
		float bubbles = shares.x * texture(silk, (world.xz + quick.xy) / 5.0 + turns.x).a + shares.y * texture(silk, (world.xz + quick.zw) / 5.0 + turns.y).a;
		froth = smoothstep(0.62, 1.05, froth * 0.75 + bubbles * 0.42 + swift.r * 0.55);
	}

	// A heavy fluid that does not wet the ground ends in a round edge.
	float shore = here.g / max(length(to_deep), 0.03);
	float edge = 1.0 - clamp(shore / 0.26, 0.0, 1.0);
	vec2 outward = -to_deep / max(length(to_deep), 1e-4);
	vec3 normal = normalize(level);
	normal = normalize(normal + vec3(outward.x, 0.0, outward.y) * edge * edge * 1.3);
	vec3 slopes = vec3(pattern.g, 0.0, pattern.b);
	vec3 flake = normalize(normal + slopes * 1.7);
	normal = normalize(normal + slopes * mix(0.06, 0.40, fast) * (1.0 - edge));

	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	flakes = mix(flakes, vec3(0.42, 0.42, 0.37), murk * 0.5);
	flakes = mix(flakes, vec3(0.97), froth);
	vec3 mirror = mirrored(world + vec3(0.0, 0.02, 0.0), reflect(-view, normal));

	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(flakes, 1.0 - max(froth, murk * 0.6));
	lie = normalize((VIEW_MATRIX * vec4(flake, 0.0)).xyz);
	sun_here = sunlit(world);
	EMISSION = mix(0.55, 1.0, open_sky(world)) * silver_emission(flakes, max(folds * (1.0 - murk * 0.6), froth), normal, flake, view, mirror, thick, froth);
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
