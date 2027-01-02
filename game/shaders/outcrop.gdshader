shader_type spatial;
render_mode unshaded, cull_disabled;
#include "look.gdshaderinc"

uniform sampler2D heights : filter_nearest, repeat_disable;
uniform vec3 tint;   // soft rock, hard rock, and what lies where it is level
uniform vec3 ink;
uniform vec3 powder;
uniform float comes = 0.0;
varying vec3 point;
varying vec3 wet;

void vertex() {
	vec4 cell = textureLod(heights, UV, 0.0);
	if (cell.z < -1.1) VERTEX.x = uintBitsToFloat(0x7fc00000u);
	VERTEX.y = mix(-15.0, cell.x, smoothstep(-0.65, 0.3, cell.z));
	point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wet = cell.yzw;
}

void fragment() {
	vec3 n = normalize(cross(dFdx(point), dFdy(point)));
	if (n.y < 0.0) n = -n;
	float sun = max(0.0, dot(n, sun_towards));
	vec3 stuff = mix(mix(tint, ink, 0.85 * smoothstep(0.35, 0.65, wet.z)), powder, smoothstep(0.74, 0.93, n.y) * 0.9);
	vec3 clay = stuff * (0.52 + 0.48 * n.y) * (sky_shed(n) + sun * sun_tint * mix(0.50, 0.92, sky_bends));
	clay *= 0.8 + texture(matter, UV * 1.7).g * 0.44;
	vec3 silver = glow_tint * (1.2 + texture(matter, UV * 0.75 + moment * 0.011).g);
	vec3 rock = mix(clay, silver, smoothstep(0.03, 0.23, wet.x));
	rock *= mix(0.16, 1.0, smoothstep(-0.6, 0.2, wet.y));
	float far = smoothstep(120.0, 980.0, length(CAMERA_POSITION_WORLD - point));
	ALBEDO = mix(sky_mist, rock, comes * (1.0 - mix(0.40, 0.20, sky_bends) * far));
}
