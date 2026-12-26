shader_type spatial;
render_mode unshaded, cull_disabled, skip_vertex_transform, shadows_disabled;
#include "look.gdshaderinc"

// The line of the plumb bob: light and dark by turns, half a metre each, so that one sees on any ground how far down it goes.
// UV: across from -1 to 1, and along from 0 to 1.
uniform vec3 from = vec3(0.0);
uniform vec3 to = vec3(0.0, -1.0, 0.0);

varying float down;
varying float wide;

void vertex() {
	vec3 at = mix(from, to, UV.y), view = CAMERA_POSITION_WORLD - at;
	float pixel = 2.0 * length(view) / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	wide = max(0.0035, 0.85 * pixel);
	vec3 side = normalize(cross(to - from + vec3(1e-4, 0.0, 0.0), view));
	down = UV.y * length(to - from);
	VERTEX = (VIEW_MATRIX * vec4(at + side * UV.x * wide, 1.0)).xyz;
}

void fragment() {
	float step_ = fwidth(down) + 0.004, share = abs(fract(down) - 0.5) - 0.25;
	float light_ = mix(smoothstep(-step_, step_, share), 0.5, smoothstep(0.2, 0.6, step_));
	ALBEDO = mix(vec3(0.010, 0.013, 0.015), glow_tint * 0.9, light_);
}
