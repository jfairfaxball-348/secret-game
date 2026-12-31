shader_type spatial;
render_mode cull_back;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "rock.gdshaderinc"
#include "silver.gdshaderinc"
#include "mirror.gdshaderinc"
#include "likeness.gdshaderinc"

// Where the fluid now at a place was a while ago (see Drift.cs): two layers of two numbers in each texture.
uniform sampler2D quick_before : filter_linear, repeat_disable;
uniform sampler2D quick_now : filter_linear, repeat_disable;
uniform sampler2D slow_before : filter_linear, repeat_disable;
uniform sampler2D slow_now : filter_linear, repeat_disable;
uniform sampler2D churn_before : filter_linear, repeat_disable;
uniform sampler2D churn_now : filter_linear, repeat_disable;
uniform vec4 shares;   // how much each layer shows
uniform vec4 turns;    // which part of the pattern each layer shows
uniform vec4 landing;  // where a pour lands: x and z, how wide it is there, how much of a stir it makes
const float FARTHEST = 64.0;
const float QUICKEST = 16.0;

varying vec4 here;
varying vec4 quick;
varying vec4 sluggish;
varying vec2 drawn_out;  // how often each quick layer has been drawn out to twice its size here
varying vec2 stir;       // churn, and how hard it lands here
varying vec2 stream;     // its velocity, in metres a second
varying vec2 shadow;     // as in light_at_corner()
varying vec4 around;     // near_by
varying vec2 to_deep;    // how the depth grows, per metre
varying vec3 world;
varying vec3 level;

vec4 back_from(vec4 stored) {
	return (stored * 65535.0 - 32767.5) * (FARTHEST / 32767.0);
}

void vertex() {
	vec4 state, along_x, along_z;
	vec2 uv = snap_to_land(VERTEX);
	bool shows = end_at_edge(VERTEX, uv, smooth_look(slow, uv).a);
	smooth_state(uv, state, along_x, along_z);
	here = state;
	to_deep = vec2(along_x.g, along_z.g);
	// Where there is no fluid the surface is under the ground, so the shore is simply where the two surfaces cross.
	if (shows) VERTEX.y = here.r + here.g;
	quick = back_from(smooth_map(quick_before, quick_now, uv));
	// How the place that each layer shows changes from one side of a cell to the other. If by less than a cell, the pattern is stretched.
	float e = 1.0 / cells, per_metre = 0.5 * cells / extent;
	vec4 on_x = vec4(1.0, 0.0, 1.0, 0.0) + (back_from(textureLod(quick_now, uv + vec2(e, 0.0), 0.0)) - back_from(textureLod(quick_now, uv - vec2(e, 0.0), 0.0))) * per_metre;
	vec4 on_z = vec4(0.0, 1.0, 0.0, 1.0) + (back_from(textureLod(quick_now, uv + vec2(0.0, e), 0.0)) - back_from(textureLod(quick_now, uv - vec2(0.0, e), 0.0))) * per_metre;
	drawn_out = clamp(-0.5 * log2(max(abs(on_x.xz * on_z.yw - on_x.yw * on_z.xz), 0.01)), 0.0, 3.0);
	sluggish = back_from(mix(textureLod(slow_before, uv, 0.0), textureLod(slow_now, uv, 0.0), blend));
	vec4 stirred = mix(textureLod(churn_before, uv, 0.0), textureLod(churn_now, uv, 0.0), blend);
	stir = stirred.rg;
	stream = (stirred.ba * 65535.0 - 32767.5) * (QUICKEST / 32767.0);
	shadow = mix(textureLod(shade_before, uv, 0.0).rg, textureLod(shade_now, uv, 0.0).rg, blend);
	around = textureLod(near_by, uv, 0.0);
	NORMAL = normalize(vec3(-along_x.r - along_x.g, 1.0, -along_z.r - along_z.g));
	level = NORMAL;
	world = VERTEX;
}

// One layer of the pattern: the fold and its slopes, all around zero. "wide" and "tall" say how large a pixel is on the ground.
vec3 layer(vec2 at, float size, float turn, vec2 wide, vec2 tall) {
	return textureGrad(silk, at / size + fract(turn * vec2(0.618, 0.414)), wide / size, tall / size).rgb - vec3(0.45, 0.5, 0.5);
}

// Bubbles do not grow when the raft they make up is pulled apart. So where it was, a finer pattern takes over.
float bubbles(vec2 at, float drawn, float turn) {
	float times = floor(drawn), many = exp2(times) / 3.2;
	vec2 wide = dFdx(at) * many, tall = dFdy(at) * many;
	return mix(textureGrad(silk, at * many + turn, wide, tall).a, textureGrad(silk, at * many * 2.0 + turn, wide * 2.0, tall * 2.0).a, drawn - times);
}

void fragment() {
	if (here.g < 0.0) discard;
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	float fast = smoothstep(0.30, 1.3, here.a);
	float thick = smoothstep(0.0, 1.6, here.g);
	float murk = clamp(here.b / max(here.g, 0.05) * 6.0, 0.0, 1.0);

	// The pattern, carried along.
	vec2 wide = dFdx(world.xz), tall = dFdy(world.xz);
	vec3 pattern = vec3(0.0);
	float strands = 0.0;
	if (fast < 1.0) {
		pattern = (1.0 - fast) * (shares.z * layer(world.xz + sluggish.xy, 46.0, turns.z, wide * 2.8, tall * 2.8) + shares.w * layer(world.xz + sluggish.zw, 46.0, turns.w, wide * 2.8, tall * 2.8));
	}
	if (fast > 0.0) {
		// Fast fluid is drawn out into strands: several looks along its way, as far apart in all as it goes in a third of a second.
		// Each look covers the way to the next, or every fold would be seen four times over.
		vec3 swift = vec3(0.0);
		vec2 apart = stream * 0.08;
		float pixel = 1.4 * max(length(wide), 0.6 * length(tall)), gone = length(apart);
		vec2 on = gone > 1e-3 ? apart / gone : vec2(1.0, 0.0), aside = vec2(-on.y, on.x) * max(pixel, gone * 0.25);
		on *= max(pixel, gone);
		for (int i = 0; i < 4; i++) {
			vec2 at = world.xz + apart * (float(i) - 1.5);
			swift += shares.x * layer(at + quick.xy, 18.0, turns.x, on, aside) + shares.y * layer(at + quick.zw, 18.0, turns.y, on, aside);
		}
		swift *= 0.25 * mix(1.0, 1.6, smoothstep(1.0, 5.0, here.a));
		strands = swift.r;
		pattern += fast * swift;
	}
	// Whole currents of it are dark, many metres wide.
	float dim = shares.z * texture(matter, (world.xz + sluggish.xy) / 95.0 + turns.z * 0.37).g + shares.w * texture(matter, (world.xz + sluggish.zw) / 95.0 + turns.w * 0.37).g;
	dim = smoothstep(0.50, 0.74, dim / max(shares.z + shares.w, 0.01)) * thick;
	float folds = smoothstep(0.0, 0.92, 0.55 + pattern.r * 1.35 - dim * 0.40 * (1.0 - 0.7 * fast));
	// Froth is small, so it is looked up closer. It gathers in rafts, and thins to threads before it goes.
	float froth = smoothstep(0.05, 0.8, stir.x);
	if (froth > 0.01) {
		float raft = shares.x * bubbles(world.xz + quick.xy, drawn_out.x, turns.x) + shares.y * bubbles(world.xz + quick.zw, drawn_out.y, turns.y);
		froth = smoothstep(0.55, 1.05, froth * 0.80 + raft * 0.26 + strands * 0.75);
	}

	// A heavy fluid that does not wet the ground ends in a round edge.
	float shore = here.g / max(length(to_deep), 0.03);
	float edge = 1.0 - clamp(shore / 0.26, 0.0, 1.0);
	vec2 outward = -to_deep / max(length(to_deep), 1e-4);
	vec3 normal = normalize(level);
	normal = normalize(normal + vec3(outward.x, 0.0, outward.y) * edge * edge * 1.3);
	vec3 slopes = vec3(pattern.g, 0.0, pattern.b);
	vec3 flake = normalize(normal + slopes * mix(1.7, 0.8, fast));
	normal = normalize(normal + slopes * mix(0.06, 0.26, fast) * (1.0 - edge));
	// Rings run outwards from where a pour lands.
	vec2 from_pour = world.xz - landing.xy;
	float away = length(from_pour);
	if (landing.w > 0.0 && away < 8.0) {
		float ring = max(away - landing.z, 0.0);
		float wave = landing.w * exp(-ring * 0.55) * cos(ring * 4.6 - moment * 9.0) * smoothstep(8.0, 5.0, away) * 0.16;
		normal = normalize(normal + vec3(from_pour.x, 0.0, from_pour.y) / max(away, 0.1) * wave);
		flake = normalize(flake + vec3(from_pour.x, 0.0, from_pour.y) / max(away, 0.1) * wave * 2.0);
	}

	vec2 rings = rings_at(world.xz) * (1.0 - edge);
	normal = normalize(normal - vec3(rings.x, 0.0, rings.y));
	flake = normalize(flake - vec3(rings.x, 0.0, rings.y) * 2.0);

	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	flakes = mix(flakes, vec3(0.42, 0.42, 0.37), murk * 0.5);
	flakes = mix(flakes, vec3(0.97), froth);
	sun_here = sun_over(shadow, world.y);
	vec3 onwards = reflect(-view, normal), mirror = vec3(0.0);
	// Rings would break a sharp picture up into a string of little eyes.
	float wild = max(max(fast, froth), landing.w * smoothstep(8.0, 4.5, away));
	if (wild > 0.0) mirror = wild * mirrored_roughly(world, onwards, around, sun_here);
	if (wild < 1.0) mirror += (1.0 - wild) * mirrored(world + vec3(0.0, 0.02, 0.0), onwards);
	vec4 somebody = mirrored_body(world, onwards, sun_here, length(wide) + 0.02 * wild);
	mirror = mix(mirror, somebody.rgb, somebody.a * (1.0 - 0.5 * wild));

	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(flakes, 1.0 - max(froth, murk * 0.6));
	lie = normalize((VIEW_MATRIX * vec4(flake, 0.0)).xyz);
	EMISSION = mix(0.55, 1.0, open_sky(around, world.y)) * silver_emission(flakes, max(folds * (1.0 - murk * 0.6), froth), normal, flake, view, mirror, thick, froth);
	// Whoever is under it shows as something dark in all that brightness. Its light bends them, as any glass would.
	float sunken = sunken_body(world, normalize(refract(-view, normalize(normal + slopes * 0.12), 0.75)));
	float lit_here = (1.0 - 0.8 * below_somebody(world)) * (1.0 - 0.97 * sunken);
	EMISSION *= lit_here;
	body.rgb *= lit_here;
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
