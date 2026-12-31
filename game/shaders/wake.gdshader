shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled;
#include "look.gdshaderinc"

// What something heavy leaves behind in the air when it is swung (see Wakes.cs): it is drawn out as if it were still a little wherever it has just been. The mesh knows no places.
// UV: how far back, from 0 to 1, and across from -1 to 1.
uniform sampler2D points : filter_nearest, repeat_disable; // a row for each: places, the newest first, and how wide it was there
instance uniform int row = 0;
const float LAST = 23.0;

varying vec2 at;
varying float much;

vec4 place(int i) {
	return texelFetch(points, ivec2(clamp(i, 0, int(LAST)), row), 0);
}

// Round, for it goes so fast that there is a metre between two of them.
vec4 point_at(float back) {
	int i = int(floor(back));
	float t = back - float(i);
	vec4 a = place(i - 1), b = place(i), c = place(i + 1), d = place(i + 2);
	vec4 found = 0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t * t * t);
	found.w = min(b.w, c.w);
	return found;
}

void vertex() {
	float back = UV.x * LAST;
	vec4 here = point_at(back), next = point_at(min(back + 0.25, LAST)), before = point_at(max(back - 0.25, 0.0));
	vec3 way = before.xyz - next.xyz, view = CAMERA_POSITION_WORLD - here.xyz;
	float moved = 4.0 * length(way), pixel = 2.0 * length(view) / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	vec3 side = normalize(cross(way + vec3(1e-5, 0.0, 0.0), view));
	// Pull the bright head into the point, including through a cutaway.
	float wide = here.w * (1.0 - 0.75 * UV.x) * mix(0.28, 1.0, smoothstep(0.0, 0.24, UV.x));
	// Nothing, where it stood still.
	much = smoothstep(0.02, 0.10, moved) * step(0.001, here.w);
	at = UV;
	VERTEX = (VIEW_MATRIX * vec4(here.xyz + side * UV.y * max(wide, 1.2 * pixel) * step(0.001, here.w), 1.0)).xyz;
}

void fragment() {
	float edge = 1.0 - at.y * at.y, left = 1.0 - at.x;
	// Bright in the middle, with a dark edge, so that it shows before sand as well as before silver.
	ALBEDO = mix(vec3(0.015, 0.02, 0.024), glow_tint * 1.35, smoothstep(0.16, 0.62, edge * (0.40 + 0.60 * left)));
	ALPHA = much * pow(left, 1.4) * smoothstep(0.0, 0.46, edge) * smoothstep(0.0, 0.18, at.x) * 0.94;
}
