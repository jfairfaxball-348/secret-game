shader_type spatial;
render_mode unshaded, cull_disabled, skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"
#include "shade.gdshaderinc"
#include "rim.gdshaderinc"

// Drops of what falls past the rim. Each falls again and again from its own place, and is only there if fluid left the rim there
// when it did. Its matrix is not a matrix but plain numbers (see RimFalls.cs).
uniform float now = 0.0; // seconds, beginning again after a whole number of falls

varying vec3 world;
varying vec2 round_;
varying vec3 across;
varying vec3 upright;
varying vec2 lost; // how far into the haze, how much sun

void vertex() {
	Spot spot = spot_on_rim(int(MODEL_MATRIX[0][0]), MODEL_MATRIX[0][1]);
	float begins = MODEL_MATRIX[0][2], large = MODEL_MATRIX[1][0], aside = MODEL_MATRIX[1][1], faster = MODEL_MATRIX[1][2];
	vec3 rim = vec3(spot.at.x, 0.0, spot.at.y), out_ = vec3(spot.out_.x, 0.0, spot.out_.y);
	float metres = spot.line.x + spot.share * spot.line.w;
	float age = mod(now + begins, falling_seconds);
	vec4 was = record(spot.one, spot.two, spot.share, age);
	vec3 along = vec3(-out_.z, 0.0, out_.x);
	// Drops are what ropes turn into, so there are most of them where there was a rope.
	float rope = rope_at(pattern_at(metres, age), 1.0);
	float there = step(0.01, was.r) * smoothstep(0.36, 0.66, rope + min(was.r, 1.0) * 0.16) * smoothstep(0.35, 1.7, age);
	float size = (0.045 + 0.24 * large * large * large) * sqrt(min(was.r * 1.5 + 0.2, 1.4)) * there;
	vec3 centre = rim + vec3(0.0, mix(was.b, was.a, 0.5) - 0.5 * gravity * age * age, 0.0) + out_ * was.g * age * (1.0 + 0.25 * (faster - 0.5))
		+ along * (drawn_in(spot, age, was.r) + (aside - 0.5) * 0.35 * age);
	vec3 moving = out_ * was.g - vec3(0.0, gravity * age, 0.0);
	vec3 view = normalize(CAMERA_POSITION_WORLD - centre);
	vec3 flat_ = moving - view * dot(moving, view);
	float speed = length(flat_);
	upright = speed > 0.01 ? flat_ / speed : vec3(0.0, 1.0, 0.0);
	across = normalize(cross(upright, view));
	// Never thinner than a pixel, or it would flicker.
	size = max(size, length(CAMERA_POSITION_WORLD - centre) * 0.00055 * step(0.001, size));
	world = centre + across * VERTEX.x * size + upright * VERTEX.y * (size + 0.010 * speed * step(0.001, size));
	round_ = VERTEX.xy;
	lost = vec2(lost_below(was.a - world.y), sun_past_rim(world, out_, was.a, was.g * age));
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

void fragment() {
	float r2 = dot(round_, round_);
	if (r2 > 1.0) discard;
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 normal = normalize(across * round_.x + upright * round_.y + view * sqrt(1.0 - r2));
	sun_here = lost.y;
	ALBEDO = mix(silver_emission(FLAKES_BRIGHT * 0.8, 0.9, normal, normal, view, sky_at(reflect(-view, normal)), 1.0, 0.0), sky_at(-view), lost.x)
		+ sun_tint * sun_here * silver_lit(normal, normal, view, sun_towards, vec4(FLAKES_BRIGHT * 0.85 * (1.0 - lost.x), 0.8));
}
