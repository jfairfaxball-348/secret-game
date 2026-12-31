// Whoever is played, as the fluid knows them: a few round limbs (see Outline.cs), so that it can mirror them, and show them when they are under it. And
// where they last trod on it, for rings that run outwards from there. Include look.gdshaderinc first.
uniform sampler2D likeness : filter_nearest, repeat_disable; // two for each limb: where it begins, how thick; where it ends, how full. Then the treads: x, z, when, how hard. Last a ball round it all
const int LIMBS = 30;
const int TREADS = 8;

// Where a ray comes closest to a limb: how far along the ray, and by how much it misses it.
vec2 pass_by(vec3 from, vec3 way, vec3 a, vec3 b, out vec3 gap) {
	vec3 limb = b - a, off = from - a;
	float ll = max(dot(limb, limb), 1e-6), lw = dot(limb, way), ow = dot(off, way), across = ll - lw * lw;
	float s = across > 1e-6 ? clamp((dot(off, limb) - lw * ow) / across, 0.0, 1.0) : 0.0;
	float t = max(lw * s - ow, 0.0);
	gap = off + way * t - limb * s;
	return vec2(t, length(gap));
}

bool passes(vec3 from, vec3 way, vec4 ball) {
	vec3 off = ball.xyz - from;
	float along = max(dot(off, way), 0.0);
	return ball.w > 0.0 && length(off - way * along) < ball.w;
}

vec4 whole_ball() {
	return texelFetch(likeness, ivec2(2 * LIMBS + TREADS, 0), 0);
}

// What a mirror at this place shows of them: colour, and how much of it.
vec4 mirrored_body(vec3 from, vec3 way, float sun, float pixel) {
	vec4 seen = vec4(0.0);
	if (!passes(from, way, whole_ball())) return seen;
	float nearest = 1e6;
	for (int i = 0; i < LIMBS; i++) {
		vec4 a = texelFetch(likeness, ivec2(2 * i, 0), 0), b = texelFetch(likeness, ivec2(2 * i + 1, 0), 0);
		if (a.w <= 0.0) continue;
		vec3 gap;
		vec2 near = pass_by(from, way, a.xyz, b.xyz, gap);
		float soft = pixel * (1.0 + near.x * 0.1) + 0.004, covers = 1.0 - smoothstep(a.w - soft, a.w + soft, near.y);
		if (covers <= 0.0 || covers < seen.a * 0.99 && near.x > nearest) continue;
		vec3 normal = normalize(gap - way * sqrt(max(a.w * a.w - near.y * near.y, 0.0)));
		vec3 clay = mix(vec3(0.43, 0.44, 0.43), vec3(0.022, 0.026, 0.028), min(b.w, 1.0));
		vec3 colour = clay * (sun_tint * max(dot(normal, sun_towards), 0.0) * 0.32 * sun + (sky_mist * 1.4 + sky_veil * 0.2) * (0.6 + 0.4 * normal.y));
		if (b.w > 1.5) colour = glow_tint * 0.8;
		seen = vec4(colour, max(covers, seen.a));
		nearest = near.x;
	}
	return seen;
}

// How dark the fluid is where they are under it: 0 to 1. The deeper, the fainter and the less sharp.
float sunken_body(vec3 from, vec3 way) {
	if (!passes(from, way, whole_ball())) return 0.0;
	float dark = 0.0;
	for (int i = 0; i < LIMBS; i++) {
		vec4 a = texelFetch(likeness, ivec2(2 * i, 0), 0), b = texelFetch(likeness, ivec2(2 * i + 1, 0), 0);
		if (a.w <= 0.0 || b.w > 1.5) continue;
		vec3 gap;
		vec2 near = pass_by(from, way, a.xyz, b.xyz, gap);
		// Even a wrist under a torrent needs to cover more than one pixel.
		float soft = 0.034 + 0.028 * near.x;
		dark = max(dark, (1.0 - smoothstep(a.w, a.w + soft, near.y)) * exp(-0.10 * near.x));
	}
	return dark;
}

// How the rings bend the surface at a place.
vec2 rings_at(vec2 at) {
	vec2 bent = vec2(0.0);
	for (int i = 0; i < TREADS; i++) {
		vec4 tread = texelFetch(likeness, ivec2(2 * LIMBS + i, 0), 0);
		float age = moment - tread.z;
		vec2 off = at - tread.xy;
		float away = length(off), ring = away - 0.12 - 2.1 * age, wide = 0.16 + 0.16 * age;
		if (tread.w <= 0.0 || age < 0.0 || age > 2.2 || abs(ring) > 3.0 * wide) continue;
		float wave = tread.w * exp(-1.9 * age) * exp(-ring * ring / (wide * wide)) * sin(ring * 5.2 / wide);
		bent += off / max(away, 0.05) * wave;
	}
	return bent;
}
