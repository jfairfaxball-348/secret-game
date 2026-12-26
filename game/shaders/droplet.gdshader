shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// One droplet (see SprayView.cs). Its matrix is not a matrix but twelve numbers, row by row: position and time when it was
// thrown, velocity and radius, seconds until it lands, a number of its own.
uniform float now = 0.0;
uniform float gravity = 7.0;

varying vec3 world;
varying vec2 round_;
varying vec3 across;
varying vec3 upright;

void vertex() {
	vec3 from = vec3(MODEL_MATRIX[0][0], MODEL_MATRIX[1][0], MODEL_MATRIX[2][0]);
	vec3 thrown = vec3(MODEL_MATRIX[0][1], MODEL_MATRIX[1][1], MODEL_MATRIX[2][1]);
	float age = now - MODEL_MATRIX[3][0], size = MODEL_MATRIX[3][1], life = MODEL_MATRIX[0][2];
	vec3 centre = from + thrown * age - vec3(0.0, 0.5 * gravity * age * age, 0.0);
	vec3 moving = thrown - vec3(0.0, gravity * age, 0.0);
	vec3 view = normalize(CAMERA_POSITION_WORLD - centre);
	// Drawn out along the way it flies, as far as it goes in a hundredth of a second.
	vec3 flat_ = moving - view * dot(moving, view);
	float speed = length(flat_);
	upright = speed > 0.01 ? flat_ / speed : vec3(0.0, 1.0, 0.0);
	across = normalize(cross(upright, view));
	float there = step(0.0, age) * step(age, life) * smoothstep(0.0, 0.05, age);
	// Never thinner than a pixel, or it would flicker.
	float least = length(CAMERA_POSITION_WORLD - centre) * 0.00055;
	size = max(size * (1.0 - 0.25 * age / max(life, 0.1)), least) * there;
	world = centre + across * VERTEX.x * size + upright * VERTEX.y * (size + 0.011 * speed * there);
	round_ = VERTEX.xy;
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

void fragment() {
	float r2 = dot(round_, round_);
	if (r2 > 1.0) discard;
	vec3 view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 normal = normalize(across * round_.x + upright * round_.y + view * sqrt(1.0 - r2));
	sun_here = sunlit(world);
	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(FLAKES_BRIGHT * 0.85, 0.8);
	lie = normalize((VIEW_MATRIX * vec4(normal, 0.0)).xyz);
	EMISSION = silver_emission(FLAKES_BRIGHT * 0.8, 0.9, normal, normal, view, sky_at(reflect(-view, normal)), 1.0, 0.0);
	NORMAL = lie;
}
