shader_type spatial;
render_mode cull_disabled, depth_prepass_alpha;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"
#include "rim.gdshaderinc"

// The sheets and ropes that fall past the rim. A corner knows its place on the rim (UV.x) and for how long its fluid has been
// falling (UV.y). The record of the rim says how fast and how high that fluid was when it left. The rest is a stone's throw.
varying vec3 world;
varying vec3 onward;     // the way the fluid falls, in metres a second
varying vec4 left_rim;   // flow, metres along the rim, seconds of falling, height of the ground at the rim

void vertex() {
	float age = falling_seconds * UV.y * sqrt(UV.y);
	vec4 was = record(UV.x, age);
	vec3 along = vec3(-NORMAL.z, 0.0, NORMAL.x);
	float top = mix(was.b, was.a, UV2.x);
	// At the lip it joins the surface that is drawn there, which is smoother than the record.
	vec4 here, along_x, along_z;
	smooth_state(mesh_to_grid(VERTEX.xz / extent + 0.5), here, along_x, along_z);
	top = mix(UV2.x > 0.5 ? here.r - 0.02 : here.r + max(here.g, 0.0), top, smoothstep(0.0, 0.25, age));
	VERTEX = vec3(VERTEX.x, top - 0.5 * gravity * age * age, VERTEX.z) + NORMAL * was.g * age + along * drawn_in(UV.x, age, was.r);
	world = VERTEX;
	onward = NORMAL * was.g - vec3(0.0, gravity * age, 0.0);
	left_rim = vec4(was.r, UV2.y, age, was.a);
}

void fragment() {
	float age = left_rim.z, thick = left_rim.r / max(length(onward), 0.3);
	if (left_rim.r < 0.004) discard;
	vec2 at = pattern_at(left_rim.y, age);
	float rope = texture(matter, at).b * 0.66 + texture(matter, at * vec2(2.0, 1.0) + 0.31).b * 0.34;
	// The thinner it gets, the more of it has parted. Ropes run out to a point, and what is left of them are drops (rim_drop.gdshader).
	float parted = smoothstep(0.16, 0.01, thick) * 0.46 + age * age * mix(0.085, 0.022, smoothstep(0.1, 2.0, left_rim.r));
	float solid = rope - 0.06 - parted;
	// Never harder than a pixel is wide, so that thin ropes neither crumble nor flicker.
	ALPHA = clamp(solid / max(fwidth(solid), 0.05) + 0.3, 0.0, 1.0);
	if (ALPHA < 0.01) discard;

	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 normal = normalize(cross(dFdy(world), dFdx(world)));
	// Every rope is round, and so is the edge of every hole.
	vec3 along = normalize(vec3(-onward.z, 0.0, onward.x) + 1e-5);
	const float ASIDE = 0.004;
	float lean = (rope_at(at + vec2(ASIDE, 0.0), 1.0) - rope_at(at - vec2(ASIDE, 0.0), 1.0)) * (1.0 - 0.6 * smoothstep(0.1, 0.5, thick));
	float rim = 1.0 - smoothstep(0.0, 0.14, solid);
	normal = normalize(normal - along * lean * (2.6 + 3.0 * rim));
	vec3 flake = normalize(normal - along * lean * 2.0);

	float folds = smoothstep(0.12, 0.62, rope) * (1.0 - 0.35 * rim);
	vec3 flakes = mix(FLAKES_DARK, FLAKES_BRIGHT, folds);
	float away = lost_below(left_rim.w - world.y);
	sun_here = sun_past_rim(world, onward, left_rim.w);
	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(flakes * (1.0 - away), 0.85);
	lie = normalize((VIEW_MATRIX * vec4(flake, 0.0)).xyz);
	vec3 shines = silver_emission(flakes, folds, normal, flake, view, sky_at(reflect(-view, normal)), 0.9, 0.0);
	EMISSION = mix(shines, sky_at(-view), away);
	NORMAL = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
}
