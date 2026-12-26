shader_type spatial;
render_mode skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"

// The cord (see Cord.cs). Its mesh knows no places, only how far along the cord a corner lies, in points, and at which angle.
// UV: along and angle. UV2: which of the loose strands at its end, 0 for the cord itself, and how far along that strand.
uniform sampler2D points : filter_nearest, repeat_disable; // a row for each cord
uniform float soaked = 0.0;
instance uniform int row = 0;
instance uniform float coarse = 1.0; // how many times as thick as that of a figure
const float LAST = 30.0, WOUND = 12.0, FRAYS = 25.4;

varying vec3 world;
varying vec3 facing;
varying float sun_here;

vec3 point_at(int i) {
	return texelFetch(points, ivec2(clamp(i, 0, int(LAST)), row), 0).xyz;
}

vec3 cord_at(float along) {
	int i = int(floor(along));
	float t = along - float(i);
	vec3 a = point_at(i - 1), b = point_at(i), c = point_at(i + 1), d = point_at(i + 2);
	return 0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t * t * t);
}

void vertex() {
	float along = UV.x, angle = UV.y * TAU, strand = UV2.x;
	vec3 at = cord_at(along), way = normalize(cord_at(min(along + 0.2, LAST)) - cord_at(max(along - 0.2, 0.0)) + vec3(0.0, 1e-5, 0.0));
	// Turned towards the eye, for any fixed direction would twist it wherever the cord runs along that.
	vec3 to_eye = CAMERA_POSITION_WORLD - (MODEL_MATRIX * vec4(at, 1.0)).xyz;
	vec3 a = normalize(cross(way, to_eye) + vec3(1e-5, 0.0, 0.0)), b = cross(way, a);
	float pixel = PROJECTION_MATRIX[3][3] > 0.5 ? 0.0 : 2.0 * length(to_eye) / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	// From further away single strands would only flicker, so the cord stays whole to its end.
	float open = smoothstep(FRAYS, LAST, along), whole = smoothstep(0.003, 0.007, pixel);
	float thick = mix(0.012, 0.0155, smoothstep(WOUND - 1.0, WOUND + 1.5, along)) * mix(1.0, mix(0.30, 0.65, whole), open);
	thick *= coarse;
	if (strand > 0.5) {
		// The loose ones part from each other, and each waves a little for itself.
		float turn = strand * 2.4 + UV2.y * 1.6, spread = 0.010 + open * (0.012 + 0.030 * fract(strand * 0.37)) + 0.010 * sin(UV2.y * 5.0 + strand);
		at += (a * cos(turn) + b * sin(turn)) * spread * coarse;
		at += vec3(sin(moment * 2.3 + strand * 1.9 + UV2.y * 3.0), 0.6 * sin(moment * 1.7 + strand), cos(moment * 2.0 + strand * 2.7 + UV2.y * 2.0)) * 0.012 * open * coarse;
		thick = mix(0.0052, 0.0018, UV2.y) * (1.0 - whole) * coarse;
	}
	if (thick > 0.0) thick = max(thick, pixel * (strand > 0.5 ? 0.3 : 0.75));
	facing = a * cos(angle) + b * sin(angle);
	world = (MODEL_MATRIX * vec4(at + facing * thick, 1.0)).xyz;
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	NORMAL = (VIEW_MATRIX * vec4(facing, 0.0)).xyz;
}

void fragment() {
	// Three yarns twisted round each other.
	float turns = UV.y * 3.0 - UV.x * mix(0.9, 2.6, step(WOUND, UV.x)), yarn = abs(fract(turns) - 0.5) * 2.0;
	float seen = 1.0 - smoothstep(0.15, 0.6, fwidth(turns));
	float groove = mix(0.72, smoothstep(0.0, 0.65, 1.0 - yarn), seen * step(UV2.x, 0.5));
	// Tarred, and marked at even lengths with pale thread, like a line for sounding depths. So some of it shows on any ground, dark or pale.
	// Where it was cut the bare fibre shows.
	float mark = (UV.x - WOUND) / 3.6, away = abs(fract(mark) - 0.5) * 3.6, soft = max(fwidth(UV.x), 0.06);
	float pale = max(smoothstep(0.62 + soft, 0.62 - soft, away) * step(WOUND, UV.x) * step(UV.x, FRAYS), smoothstep(FRAYS - 0.4, FRAYS + 1.2, UV.x));
	ALBEDO = mix(vec3(0.050, 0.046, 0.042), mix(vec3(0.62, 0.57, 0.47), vec3(0.30, 0.31, 0.30), soaked), pale) * (0.45 + 0.75 * groove);
	ROUGHNESS = mix(0.95, 0.45, soaked);
	SPECULAR = 0.2;
	AO = 0.6;
	EMISSION = glow_tint * soaked * smoothstep(0.55, 1.0, yarn) * 0.16 * seen * step(UV2.x, 0.5);
	sun_here = sunlit(world);
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	DIFFUSE_LIGHT += lit * clamp((dot(NORMAL, LIGHT) + 0.3) / 1.3, 0.0, 1.0);
}
