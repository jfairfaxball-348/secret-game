// The sky as a function of direction, so that the background and everything that mirrors it agree. Include look.gdshaderinc first.
uniform sampler2D far_shapes : filter_linear, repeat_disable, hint_default_black; // baked by shapes.gdshader. r: light, g: how solid

const float SHAPES_SPAN = 1.3; // the picture of the shapes reaches from overhead down to where the direction's y is 1 minus this

vec2 shapes_uv(vec3 d) {
	return 0.5 + 0.5 * d.xz / sqrt(SHAPES_SPAN * (1.0 + max(d.y, -0.9)));
}

vec3 sky_at(vec3 d) {
	float up = d.y;
	// Brightest at the level of the eye, but without a line there: nothing down here has a horizon.
	float off = max(sqrt(up * up + 0.006) - sqrt(0.006), 0.0);
	vec3 colour = mix(sky_mist, mix(sky_deep, sky_high, smoothstep(-0.25, 0.25, up)), up > 0.0 ? pow(off, 0.68) : pow(off, 0.55));
	if (up > 1.02 - SHAPES_SPAN) {
		vec2 shape = textureLod(far_shapes, shapes_uv(d), 0.0).rg;
		// As by day with the moon: what is not lit has the colour of the sky before it.
		colour = mix(colour, colour * 0.86 + shape_tint * shape.r, shape.g);
	}
	// Drapes of haze, as tall as the sky. They give silver something to show, as strips of light do in a photographer's studio.
	float around = atan(d.z, d.x) / TAU;
	// Lower down they are like iron round a pole: all of them lean to one place far below, and part from another one above.
	around -= sky_bends * 0.125 * sin(TAU * (around - 0.11)) * smoothstep(0.75, -0.55, up);
	float broad = textureLod(matter, vec2(around * 3.0, up * 0.11 + 0.13), 1.0).g;
	float narrow = textureLod(matter, vec2(around * 9.0, up * 0.16 + 0.61), 1.0).g;
	float drape = smoothstep(0.40, 0.80, broad * 0.64 + narrow * 0.36);
	float level = (up - 0.20) / (up > 0.20 ? 0.42 : 0.30);
	colour += sky_veil * drape * exp(-level * level);
	float ink = smoothstep(0.44, 0.66, textureLod(matter, vec2(around * 4.0 + 0.37, up * 0.07 + 0.71), 1.0).g * 0.7 + narrow * 0.3);
	colour = mix(colour, sky_high * 0.9, sky_bends * ink * (1.0 - 0.6 * smoothstep(0.05, -0.55, up)) * 0.86);
	// The light has no disc, only a glow with a heart.
	float towards = max(dot(d, sun_towards), 0.0);
	colour += sun_tint * (0.07 * pow(towards, 4.0) + 0.16 * pow(towards, 24.0) + 0.55 * pow(towards, 260.0));
	return colour;
}
