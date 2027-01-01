shader_type spatial;
render_mode unshaded;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"

// One turned piece, struck off the wheel at both ends. The same small
// vocabulary makes the people and the things that they put together.
varying vec3 world;
varying vec3 facing;
varying vec3 clay;
varying float along;
varying flat vec3 axis;

void vertex() {
	float t = VERTEX.y + 0.5;
	float taper = INSTANCE_CUSTOM.y;
	float radius = mix(1.0, taper, t);
	float end = smoothstep(0.26, 0.49, abs(VERTEX.y));
	VERTEX.xz *= radius * (1.0 - end * 0.32);
	vec3 n = NORMAL;
	if (abs(n.y) < 0.5) n.y = 1.0 - taper + end * sign(VERTEX.y) * radius;
	// The columns are perpendicular, but never of unit length.
	vec3 x = MODEL_MATRIX[0].xyz, y = MODEL_MATRIX[1].xyz, z = MODEL_MATRIX[2].xyz;
	facing = normalize(n.x * x / max(1e-9, dot(x,x)) + n.y * y / max(1e-9, dot(y,y)) + n.z * z / max(1e-9, dot(z,z)));
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	clay = INSTANCE_CUSTOM.xzw;
	along = t;
	axis = normalize(y + vec3(0.0, 1e-9, 0.0));
}

void fragment() {
	if (clay.z > 0.0 && PROJECTION_MATRIX[3][3] < 0.5 && hides_body(world, FRAGCOORD.xy, CAMERA_POSITION_WORLD, 0.48)) discard;
	vec3 n = normalize(facing), view = normalize(CAMERA_POSITION_WORLD - world);
	// What is hardly wider than a pixel shows its bright side in one and its dark side in the next, and comes out as a row of dots. It is given the side that one sees on the whole.
	float thin = smoothstep(0.6, 1.3, length(fwidth(facing)));
	n = normalize(mix(n, normalize(view - axis * dot(view, axis) + vec3(0.0, 1e-4, 0.0)), thin));
	vec4 grit = texture(matter, world.xz * 0.67 + world.y * vec2(0.43, 0.23));
	float lip = 1.0 - smoothstep(0.0, 0.065 + fwidth(along), abs(along - 0.76));
	float light = max(0.0, dot(n, sun_towards)) * sunlit(world);
	float rim = mix(pow(1.0 - clamp(dot(n, view), 0.0, 1.0), 3.0), 0.12, thin);
	vec3 ivory = mix(vec3(0.59, 0.56, 0.48), bone, 0.38);
	vec3 body = mix(vec3(0.016, 0.021, 0.027), ivory, clay.x);
	body *= (0.78 + 0.33 * grit.g + 0.13 * grit.a) * mix(1.0, 0.62, lip * abs(clay.z));
	// A little reflected sky on the underside of a hollow rim.
	vec3 lit = (sky_shed(n) * 0.92 + light * sun_tint * 0.36) * body;
	lit += sky_mist * rim * 0.48;
	lit *= (1.0 - below_somebody(world));
	ALBEDO = lit + glow_tint * clay.y * (0.64 + 0.56 * lip + 0.38 * rim);
}
