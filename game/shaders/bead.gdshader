shader_type spatial;
render_mode unshaded, skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// Small things of pure silver: the drop in the ring and the bob on its line. And now and then one that is as large as somebody, and then one sees that it is never still.
varying vec3 world;
varying vec3 out_;
varying vec3 rest;
varying flat float big;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	out_ = normalize(mat3(MODEL_MATRIX) * NORMAL);
	rest = VERTEX;
	big = smoothstep(0.26, 0.60, length(MODEL_MATRIX[0].xyz));
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

void fragment() {
	vec3 view = normalize(CAMERA_POSITION_WORLD - world), normal = normalize(out_);
	sun_here = sunlit(world);
	vec3 flake = normal, flakes = FLAKES_BRIGHT * 0.8;
	float folds = 1.0;
	if (big > 0.0) {
		// Currents run about in it, and in each of them the sky lies another way.
		vec2 p = rest.xz * 0.16 + rest.y * vec2(0.10, -0.07), on = vec2(0.013, -0.008) * moment;
		vec2 bend = vec2(textureLod(matter, p + on, 3.0).g, textureLod(matter, p.yx * 1.2 + 0.41 - on, 3.0).g) - 0.5;
		vec2 q = rest.xy * 0.12 - rest.z * vec2(0.05, 0.09) + bend * 0.62 - on * 1.6;
		float dim = textureLod(matter, q, 3.0).g;
		vec2 slope = vec2(textureLod(matter, q + vec2(0.02, 0.0), 3.0).g, textureLod(matter, q + vec2(0.0, 0.02), 3.0).g) - dim;
		folds = mix(1.0, 0.12 + 0.88 * smoothstep(0.64, 0.47, dim), big);
		flakes = mix(FLAKES_DARK, flakes, folds);
		flake = normalize(normal + big * 7.0 * vec3(slope.x, 0.5 * (slope.x - slope.y), slope.y));
		normal = normalize(mix(normal, flake, 0.22));
	}
	ALBEDO = silver_emission(flakes, folds, normal, flake, view, sky_at(reflect(-view, normal)), 1.0, 0.0) + glow_tint * mix(0.55, 0.34 * folds, big)
		+ sun_tint * sun_here * silver_lit(normal, flake, view, sun_towards, vec4(flakes, 0.8));
}
