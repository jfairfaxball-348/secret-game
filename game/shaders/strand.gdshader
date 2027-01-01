shader_type spatial;
render_mode unshaded, cull_disabled, skip_vertex_transform, shadows_disabled, blend_mix, depth_draw_never;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// Everything that runs from one land to another, and the threads on which they hang: bent ribbons that face the eye (see StrandView.cs).
// Their matrix is not a matrix but plain numbers. First column: from where. Second: to where. Third: which way it leaves, along x and z, and how
// wide it is. Last: a number of its own, what it is, and how bright. INSTANCE_CUSTOM: how clear it is at both ends, how much it sags or swings, and whether something lives in it (1) or it is
// a light (-1).
const float THREAD = 0.0, FLUID = 1.0, BEAD = 2.0, MIST = 3.0;

varying float along;
varying float metres;
varying vec4 what;  // its own number, what it is, how bright, how clear here
varying float lives;
varying vec3 towards;
varying vec3 sideways;
varying vec3 downwards;
varying float thick_;

float metres_to(float t, vec3 a, vec3 b) {
	return t * length(b - a);
}

void vertex() {
	vec3 a = MODEL_MATRIX[0].xyz, b = MODEL_MATRIX[1].xyz, leaves = MODEL_MATRIX[2].xyz, own = MODEL_MATRIX[3].xyz;
	vec4 more = INSTANCE_CUSTOM;
	float t = UV.y, s = 1.0 - t, kind = own.y, drop = a.y - b.y;
	vec3 c1, c2;
	if (kind == FLUID) {
		c1 = a + vec3(leaves.x, 0.0, leaves.y) * more.z - vec3(0.0, 0.10 * drop, 0.0);
		c2 = b + vec3(0.0, 0.62 * drop, 0.0);
	} else {
		vec3 sway = vec3(sin(moment * 0.9 + own.x * 7.0), -1.0, cos(moment * 0.7 + own.x * 5.0) * 0.6) * more.z;
		c1 = mix(a, b, 0.33) + sway;
		c2 = mix(a, b, 0.67) + sway;
	}
	vec3 at = s * s * s * a + 3.0 * s * s * t * c1 + 3.0 * s * t * t * c2 + t * t * t * b;
	vec3 onward = 3.0 * s * s * (c1 - a) + 6.0 * s * t * (c2 - c1) + 3.0 * t * t * (b - c2);
	vec3 view = CAMERA_POSITION_WORLD - at;
	float pixel = 2.0 * length(view) / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y), half_ = leaves.z;
	vec3 side;
	if (kind >= BEAD) {
		side = normalize(cross(vec3(0.0, 1.0, 0.0), view));
		at = a + normalize(cross(view, side)) * (UV.y * 2.0 - 1.0) * half_;
	} else {
		side = normalize(cross(onward + vec3(1e-4, 0.0, 0.0), view));
		// It spreads on the way down, and draws together for a moment below the rim.
		if (kind == FLUID) half_ *= 0.70 + 0.30 * exp(-metres_to(t, a, b) * 0.25) + 0.75 * t;
		half_ = max(half_, 0.75 * pixel);
	}
	sideways = side;
	downwards = normalize(onward + vec3(0.0, -1e-3, 0.0));
	thick_ = half_;
	at += side * UV.x * half_;
	along = t;
	metres = t * length(b - a);
	what = vec4(own.x, kind, own.z, mix(more.x, more.y, t));
	lives = more.w;
	towards = normalize(at - CAMERA_POSITION_WORLD);
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

void fragment() {
	// Between equal corners it is not quite the same number any more.
	float off = UV.x, kind = round(what.y);
	vec3 colour = glow_tint * what.z;
	float solid = what.w;
	if (kind == FLUID) {
		// Ropes that run down in it at a steady pace, and part the further it has fallen.
		float born = metres * 0.0115 - moment * 0.15 + what.x * 3.0, across = off * thick_;
		vec2 at = vec2(across * 0.021 + what.x, born);
		float rope = texture(matter, at).b * 0.64 + texture(matter, at * vec2(2.3, 1.7) + 0.31).b * 0.36;
		float edge = 1.0 - off * off, parted = 0.08 + 0.34 * along;
		float there = smoothstep(0.0, 0.30, rope * 0.9 + edge * 0.55 - 0.42 - parted * (1.0 - 0.55 * edge));
		solid *= there * smoothstep(0.0, 0.12, edge);
		vec3 normal = normalize(sideways * (off * 0.9 + (rope - 0.5) * 1.3) - towards * sqrt(max(edge, 0.05)));
		vec3 flake = normalize(normal + sideways * (rope - 0.5) * 1.2 - downwards * 0.25);
		float folds = smoothstep(0.18, 0.62, rope);
		vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
		sun_here = 0.85;
		colour = silver_emission(flakes, folds, normal, flake, -towards, sky_at(reflect(towards, normal)), 0.9, 0.0) + sun_tint * sun_here * silver_lit(normal, flake, -towards, sun_towards, vec4(flakes, 0.85));
		colour *= what.z;
		// What lives in it goes down as a row of dark grains with a bright rim.
		float grain = fract(metres * 0.062 - moment * 0.78 + what.x * 5.0), round_ = length(vec2(off * 0.8, (grain - 0.5) * 5.0));
		colour = mix(colour, glow_tint * 2.6, lives * smoothstep(0.62, 0.48, round_));
		colour = mix(colour, vec3(0.006, 0.014, 0.018), lives * smoothstep(0.42, 0.30, round_));
	} else if (kind == BEAD) {
		vec2 flat_ = vec2(off, UV.y * 2.0 - 1.0);
		float r = dot(flat_, flat_);
		if (r > 1.0) discard;
		vec3 right = normalize(cross(towards, vec3(0.0, 1.0, 0.0))), up = cross(right, towards);
		vec3 n = normalize(right * flat_.x + up * flat_.y - towards * sqrt(1.0 - r));
		colour = sky_at(reflect(towards, n)) * 1.3 + glow_tint * (0.16 + 0.30 * max(n.y, 0.0)) * what.z + sun_tint * pow(max(dot(reflect(towards, n), sun_towards), 0.0), 60.0) * 0.8;
		// Above the pool of those who are one there is no light, but something that looks.
		if (lives > 0.5) colour = mix(glow_tint * 2.6, vec3(0.006, 0.014, 0.018), smoothstep(0.52, 0.38, r));
		// A light on a tower, and the one above whoever looks at all this, are the other way round.
		if (lives < -0.5) colour = mix(vec3(0.006, 0.014, 0.018), glow_tint * 2.9, smoothstep(0.62, 0.48, r));
		solid *= smoothstep(1.0, 0.90, r);
	} else if (kind == MIST) {
		float r = length(vec2(off, UV.y * 2.0 - 1.0));
		float cloud = texture(matter, vec2(off, UV.y) * 0.21 + vec2(what.x, moment * 0.05 + what.x)).g;
		solid *= smoothstep(1.0, 0.15, r + (cloud - 0.5) * 0.7);
		colour = (sky_shed(vec3(0.0, 1.0, 0.0)) + sun_tint * 0.30 + glow_tint * 0.20) * 0.62 * what.z;
	} else {
		solid *= smoothstep(1.0, 0.55, abs(off));
	}
	ALBEDO = colour;
	ALPHA = clamp(solid, 0.0, 1.0);
	if (ALPHA < 0.004) discard;
}
