// What a mirror that lies on the land shows: the land if a ray meets it, and otherwise the sky. It marches over the same heights
// that the land is drawn from, so it knows what is out of the picture too. Include state, look, sky and rock first.
uniform sampler2D heights : filter_linear, repeat_disable; // state_now again, but smooth
uniform int mirror_steps = 10;

vec3 land_seen(vec3 at) {
	vec2 uv = grid_at(at.xz);
	float e = 1.0 / cells;
	vec4 here = textureLod(heights, uv, 0.0);
	if (here.g > 0.03) return glow_tint * 0.62;
	vec2 slope = vec2(textureLod(heights, uv + vec2(e, 0.0), 0.0).r - textureLod(heights, uv - vec2(e, 0.0), 0.0).r,
		textureLod(heights, uv + vec2(0.0, e), 0.0).r - textureLod(heights, uv - vec2(0.0, e), 0.0).r) * (0.5 * cells / extent);
	vec3 normal = normalize(vec3(-slope.x, 1.0, -slope.y));
	vec4 lying = textureLod(slow, uv, 0.0);
	vec3 colour = bed_colour(layer_at(at.y + lying.g, 0.15));
	colour = mix(colour, dust, smoothstep(0.72, 0.95, normal.y) * 0.75);
	return colour * (sun_tint * max(dot(normal, sun_towards), 0.0) * 0.8 * sunlit(at + vec3(0.0, 0.1, 0.0)) + sky_mist * 0.9);
}

vec3 mirrored(vec3 from, vec3 dir) {
	float t = 0.30, before = 0.0, gap_before = 0.0;
	// A ray that climbs is soon above everything.
	for (int i = 0; i < mirror_steps; i++) {
		vec3 p = from + dir * t;
		vec2 uv = grid_at(p.xz);
		if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) break;
		vec2 top = textureLod(heights, uv, 0.0).rg;
		float gap = p.y - top.r - max(top.g, 0.0);
		if (top.r < -40.0) {
			// Over nothing it goes on as far as nothing is known to be there.
			before = t;
			gap_before = gap;
			t += max(-textureLod(slow, uv, 0.0).a, 0.6);
			continue;
		}
		if (gap < 0.0) return land_seen(from + dir * mix(before, t, gap_before / max(gap_before - gap, 1e-4)));
		before = t;
		gap_before = gap;
		t = max(t * 1.34 + 0.28, t + gap * 0.8);
	}
	return sky_at(dir);
}

// What a wild surface shows: only that there is land around it up to some height, and sky above. A sharp picture would cover it
// with thin lines, like agate, and cost ten times as much. "around" is near_by. Include silver first for soft_sky().
vec3 mirrored_roughly(vec3 from, vec3 dir, vec4 around, float sun) {
	float horizon = clamp((max(around.b, around.a) - from.y) * 0.13, -0.1, 0.8);
	vec3 rock = mix(bone, slate, 0.3) * (sun_tint * 0.22 * (0.3 + 0.7 * sun) + sky_mist);
	return mix(rock, soft_sky(dir) * 1.3, smoothstep(horizon - 0.25, horizon + 0.25, dir.y));
}
