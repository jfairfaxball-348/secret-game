shader_type spatial;
render_mode cull_back, depth_prepass_alpha;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// Fluid being poured (see Stream.cs). UV.x goes around the rope, UV.y along it, which is how long that bit has been falling.
uniform sampler2D poured : filter_nearest, repeat_disable; // a column for each step. Above: from where, and how much. Below: how fast
uniform int latest = 0;
uniform float step_seconds = 0.0333;
uniform float gravity = 7.0;
uniform float turned = 0.0;
const int ROWS = 64;

varying vec3 world;
varying vec3 outwards;
varying vec3 onward;
varying vec4 at; // around, seconds of falling, radius, how near it is to what it lands in (0 to 1)

// Two looks at the pattern that go over into each other, so that it runs around the rope without a seam.
float strand(float turn, float born, float blur) {
	float share = smoothstep(0.3, 0.7, turn);
	return mix(textureLod(matter, vec2(turn * 0.25, born * 3.0), blur).b, textureLod(matter, vec2((turn - 1.0) * 0.25, born * 3.0), blur).b, share);
}

void vertex() {
	float age = UV.y * UV.y * (float(ROWS) - 3.0) * step_seconds;
	float back = max((1.0 - blend) + age / step_seconds, 0.0);
	int newer = (latest - int(back) + 2 * ROWS) % ROWS, older = (newer - 1 + ROWS) % ROWS;
	vec4 from = mix(texelFetch(poured, ivec2(newer, 0), 0), texelFetch(poured, ivec2(older, 0), 0), fract(back));
	vec3 thrown = mix(texelFetch(poured, ivec2(newer, 1), 0).xyz, texelFetch(poured, ivec2(older, 1), 0).xyz, fract(back));
	vec3 centre = from.xyz + thrown * age - vec3(0.0, 0.5 * gravity * age * age, 0.0);
	onward = thrown - vec3(0.0, gravity * age, 0.0);
	float speed = max(length(onward), 0.8), radius = sqrt(max(from.a, 0.0) / (PI * speed));
	vec3 down = onward / speed;
	vec3 side = normalize(cross(down, abs(down.y) > 0.9 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0)));
	vec3 front = cross(down, side);
	// It is not round but fluted, and turns as it falls.
	// The last corner around it is the first again, to the last bit, or the sky would shine through between them.
	float share = UV.x > 0.999 ? 0.0 : UV.x, turn = share * TAU, born = turned - age / 8.0;
	float flutes = strand(share, born, 3.0);
	outwards = side * cos(turn) + front * sin(turn);
	radius *= (0.72 + 0.56 * flutes) * sqrt(smoothstep(0.0, 0.35, age));
	// Where it lands it spreads into what is there, on each side as low as that lies there.
	vec3 edge = centre + outwards * radius;
	vec4 here, along_x, along_z;
	smooth_state(mesh_to_grid(clamp(edge.xz / extent + 0.5, 0.0, 1.0)), here, along_x, along_z);
	float foot = exp(-max(edge.y - here.r - max(here.g, 0.0), 0.0) * 2.2);
	radius *= 1.0 + 1.3 * foot;
	VERTEX = centre + outwards * radius;
	world = VERTEX;
	at = vec4(UV.x, age, radius, foot);
}

void fragment() {
	if (at.z < 0.004) discard;
	// Goes over into the surface where it lands instead of being cut off by it.
	vec4 below, along_x, along_z;
	smooth_state(mesh_to_grid(clamp(world.xz / extent + 0.5, 0.0, 1.0)), below, along_x, along_z);
	ALPHA = smoothstep(0.0, 0.3, world.y - below.r - max(below.g, 0.0)) * (1.0 - smoothstep(0.5, 0.96, at.w));
	if (ALPHA < 0.01) discard;
	float born = turned - at.y / 8.0;
	float blur = log2(max(max(length(dFdx(at.xy)), length(dFdy(at.xy))) * 256.0, 1.0));
	float rope = strand(at.x, born, blur), aside = strand(at.x + 0.024, born, blur) - strand(at.x - 0.024, born, blur);
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 around = normalize(cross(onward, outwards));
	vec3 normal = normalize(outwards - around * aside * 1.6);
	vec3 flake = normalize(outwards - around * aside * 2.4);
	float folds = smoothstep(0.15, 0.70, rope);
	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	sun_here = sunlit(world);
	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(flakes, 0.95);
	lie = normalize((VIEW_MATRIX * vec4(flake, 0.0)).xyz);
	EMISSION = silver_emission(flakes, folds, normal, flake, view, sky_at(reflect(-view, normal)), 1.0, 0.0);
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
