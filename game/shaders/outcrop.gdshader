shader_type spatial;
render_mode unshaded, cull_disabled;
#include "look.gdshaderinc"

uniform sampler2D heights : filter_nearest, repeat_disable;
uniform vec3 tint;
uniform float comes = 0.0;
varying vec3 point;
varying vec2 wet;

void vertex() {
	vec3 cell = textureLod(heights, UV, 0.0).xyz;
	if (cell.z < -1.1) VERTEX.x = uintBitsToFloat(0x7fc00000u);
	VERTEX.y = mix(-15.0, cell.x, smoothstep(-0.65, 0.3, cell.z));
	point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wet = cell.yz;
}

void fragment() {
	vec3 n = normalize(cross(dFdx(point), dFdy(point)));
	if (n.y < 0.0) n = -n;
	float sun = max(0.0, dot(n, sun_towards));
	vec3 clay = tint * (0.52 + 0.48 * n.y) * (sky_shed(n) + sun * sun_tint * 0.44);
	clay *= 0.8 + texture(matter, UV * 1.7).g * 0.44;
	vec3 silver = glow_tint * (1.2 + texture(matter, UV * 0.75 + moment * 0.011).g);
	vec3 rock = mix(clay, silver, smoothstep(0.03, 0.23, wet.x));
	rock *= mix(0.16, 1.0, smoothstep(-0.6, 0.2, wet.y));
	float far = smoothstep(120.0, 980.0, length(CAMERA_POSITION_WORLD - point));
	ALBEDO = mix(sky_mist, rock, comes * (1.0 - 0.40 * far));
}
