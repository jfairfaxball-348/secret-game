shader_type spatial;
render_mode unshaded, blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled;
#include "look.gdshaderinc"

// Haze right in front of the eye, for when somebody falls out of one place and into another.
uniform float thick = 0.0;

void vertex() {
	POSITION = vec4(VERTEX.xy * 2.0, 1.0, 1.0);
}

void fragment() {
	// It closes in from the edges, and not evenly.
	float torn = texture(matter, SCREEN_UV * vec2(0.5, 0.28) + vec2(0.0, moment * 0.10)).g;
	ALBEDO = (sky_mist + sky_veil * 0.22) * (0.75 + 0.5 * torn);
	ALPHA = smoothstep(0.0, 1.0, thick * 1.7 - 0.7 * (1.0 - length(SCREEN_UV - 0.5)) - (torn - 0.5) * 0.5 * (1.0 - thick)) * smoothstep(0.0, 0.1, thick);
}
