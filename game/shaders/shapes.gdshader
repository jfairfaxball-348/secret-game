shader_type canvas_item;
render_mode unshaded, blend_disabled;
// Draws the five far shapes once, into the picture that the sky looks up. The joints come from FarShapes.cs.
uniform vec4 joints[25];      // five to a shape, from root to tip: position and thickness
uniform vec3 eye = vec3(0.0, 0.1, 1.35);
uniform vec3 axis_x;
uniform vec3 axis_y;
uniform vec3 axis_z; // the shapes' own axes, in the world
uniform vec3 sun = vec3(0.0, 1.0, 0.0); // towards the light, in the world
uniform float plain = 0.0;    // 0: like clouds or far mountains. 1: as they are
uniform float span = 1.3;     // SHAPES_SPAN in sky.gdshaderinc

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

float clouds(vec3 p) {
	return 0.5 * noise(p) + 0.27 * noise(p * 2.1 + 3.1) + 0.15 * noise(p * 4.3 + 7.7) + 0.08 * noise(p * 8.9 + 1.3);
}

float cone(vec3 p, vec4 a, vec4 b) {
	vec3 along = b.xyz - a.xyz, from = p - a.xyz;
	float t = clamp(dot(from, along) / dot(along, along), 0.0, 1.0);
	return length(from - along * t) - mix(a.w, b.w, t);
}

float join(float a, float b, float soft) {
	float h = max(soft - abs(a - b), 0.0) / soft;
	return min(a, b) - h * h * soft * 0.25;
}

float bare(vec3 p) {
	float all = 9.0, roots = 9.0;
	for (int f = 0; f < 5; f++) {
		roots = join(roots, cone(p, joints[f * 5], joints[f * 5 + 1]), 0.13);
		float one = 9.0;
		for (int s = 1; s < 4; s++) one = join(one, cone(p, joints[f * 5 + s], joints[f * 5 + s + 1]), 0.03);
		all = min(all, one);
	}
	return join(all, roots, 0.07);
}

float shape(vec3 p) {
	float d = bare(p);
	if (d > 0.12) return d - 0.05;
	return d - (clouds(p * 7.0) - 0.46) * mix(0.045, 0.006, plain);
}

void fragment() {
	COLOR = vec4(0.0, 0.0, 0.0, 1.0);
	vec2 at = UV * 2.0 - 1.0;
	float r = length(at);
	if (r < 1.0) {
		float up = 1.0 - r * r * span;
		vec2 flat_ = at / max(r, 1e-5) * sqrt(max(1.0 - up * up, 0.0));
		vec3 look = vec3(flat_.x, up, flat_.y);
		vec3 ray = vec3(dot(look, axis_x), dot(look, axis_y), dot(look, axis_z));
		vec3 light = vec3(dot(sun, axis_x), dot(sun, axis_y), dot(sun, axis_z));
		float t = 0.35, nearest = 1.0;
		bool hit = false;
		for (int i = 0; i < 90 && t < 3.6; i++) {
			float d = shape(eye + ray * t);
			nearest = min(nearest, d / t);
			if (d < 0.0012) { hit = true; break; }
			t += max(d * 0.7, 0.0015);
		}
		if (hit) {
			vec3 p = eye + ray * t;
			vec2 e = vec2(0.004, 0.0);
			vec3 n = normalize(vec3(shape(p + e.xyy) - shape(p - e.xyy), shape(p + e.yxy) - shape(p - e.yxy), shape(p + e.yyx) - shape(p - e.yyx)));
			// Its own shadow.
			float open = 1.0;
			for (float s = 0.03; s < 0.7; s += 0.035) open = min(open, 9.0 * shape(p + n * 0.01 + light * s) / s);
			float lit = smoothstep(-0.08, 0.95, dot(n, light)) * clamp(open, 0.0, 1.0);
			lit += 0.06 * (0.5 + 0.5 * n.z);
			// Everything but the far ends is lost in the haze.
			float seen = smoothstep(0.52, 0.98, length(p.xy * vec2(1.0, 0.92)) + (clouds(p * 3.0 + 11.0) - 0.5) * 0.35);
			seen *= smoothstep(0.18, 0.45, abs(p.x) + max(p.y, 0.0));
			seen = mix(seen, 1.0, plain);
			float rim = smoothstep(0.02, 0.35, abs(dot(n, ray)));
			COLOR = vec4(lit * seen, seen * mix(0.35, 1.0, rim), 0.0, 1.0);
		}
	}
}
