// The one bright stuff in the game. Below a clear, smooth surface that mirrors, it is full of tiny flakes that lie along every
// current and mirror too, each current another part of the sky. That is what makes slow folds of light and dark in it. It also
// shines a little of itself. All of this goes into EMISSION and the light function, and ALBEDO stays black, so that the engine
// adds nothing of its own. Include look and sky first.
varying vec3 lie;        // which way the flakes face, in view space. From fragment() to light()
varying vec4 body;       // rgb: colour of the flakes, a: how smooth the surface is
varying float sun_here;  // how much of the sun gets past the land

const vec3 FLAKES_DARK = vec3(0.045, 0.075, 0.088);
const vec3 FLAKES_BRIGHT = vec3(0.90, 0.92, 0.91);

float schlick(float base, float facing) {
	return base + (1.0 - base) * pow(clamp(1.0 - facing, 0.0, 1.0), 5.0);
}

// The sky as a rough mirror shows it: no shapes, no edges.
vec3 soft_sky(vec3 d) {
	float up = d.y;
	vec3 level = sky_mist + sky_veil * 0.35;
	vec3 colour = up > 0.0 ? mix(level, sky_high, smoothstep(0.0, 0.95, up)) : mix(level, sky_deep, smoothstep(0.0, 0.6, -up));
	// Light and dark by direction, without a point overhead where all directions meet: that would show as a star in every fold.
	float drape = smoothstep(0.36, 0.70, textureLod(matter, d.xz * (0.62 / (1.0 + abs(up))) + 0.13, 4.0).g);
	return colour * (0.5 + 1.3 * drape);
}

// What the fluid gives off apart from the light of the sun. "folds" is how much light its currents carry, 0 to 1.
vec3 silver_emission(vec3 flakes, float folds, vec3 normal, vec3 flake, vec3 view, vec3 mirror, float thick, float froth) {
	float facing = max(dot(normal, view), 0.0);
	float shine = schlick(0.26, facing) * (1.0 - 0.8 * froth);
	// Silver, not steel: only some of the colour of the sky gets into it.
	vec3 satin = soft_sky(reflect(-view, flake)) * 1.6;
	satin = mix(vec3(dot(satin, vec3(0.25, 0.60, 0.15))), satin, 0.45);
	vec3 round_about = mix(sky_mist * 0.6, sky_mist + sky_veil * 0.4, normal.y * 0.5 + 0.5);
	// It shines the same everywhere, but the eye is wider open where the sun does not reach.
	vec3 own = glow_tint * folds * folds * mix(0.10, 0.42, thick) * mix(1.45, 1.0, sun_here);
	// The sun in a still pool dazzles, but it must not burn a white hole into the picture.
	mirror /= 1.0 + 0.55 * max(dot(mirror, vec3(0.34)) - 0.7, 0.0);
	return flakes * (satin * (1.0 - froth) + round_about * mix(0.35, 1.0, froth)) * (1.0 - 0.6 * shine) + own + mirror * shine;
}

// What it gives back of a light of strength one. All directions are of the same space. "stuff" is as in body.
vec3 silver_lit(vec3 normal, vec3 flake, vec3 view, vec3 towards, vec4 stuff) {
	vec3 between = normalize(towards + view);
	// Flakes: a broad sheen where they face half way between eye and light.
	float sheen = pow(clamp(dot(flake, between), 0.0, 1.0), 22.0);
	float even = clamp((dot(normal, towards) + 0.2) / 1.2, 0.0, 1.0);
	// The surface: a hard glint.
	float rough = mix(0.34, 0.12, stuff.a), a2 = rough * rough * rough * rough;
	float n_h = clamp(dot(normal, between), 0.0, 1.0), d = n_h * n_h * (a2 - 1.0) + 1.0;
	float glint = min(a2 / (4.0 * d * d), 3.5) * step(0.0, dot(normal, towards));
	return stuff.rgb * (even * mix(0.70, 0.17, stuff.a) + sheen * 0.45 * stuff.a) + glint * 0.16;
}

// For materials that are "unshaded" and add the sun themselves, with silver_lit(). The engine's own lighting takes the graphics driver one and a half seconds to prepare for each
// material, and all it would add to drops, ropes and falls is the shadow of what stands on the land.
void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	SPECULAR_LIGHT += lit * silver_lit(NORMAL, lie, VIEW, LIGHT, body);
}
