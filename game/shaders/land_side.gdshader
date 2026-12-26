shader_type spatial;
render_mode cull_back;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "rock.gdshaderinc"

// Where a land broke off: its sides and its underside. The corners come from BrokenStone.cs; only the top edge moves, with the ground.
varying vec2 grid_uv;
varying vec3 world;
varying vec3 facing;
varying float open_to_sun; // the land keeps the sun from the sides that are turned away from it

void vertex() {
	vec2 rim = round(UV * squares) / squares;
	grid_uv = mesh_to_grid(rim);
	vec2 out_ = rim - 0.5;
	out_ = abs(out_.x) > abs(out_.y) ? vec2(sign(out_.x), 0.0) : vec2(0.0, sign(out_.y));
	open_to_sun = smoothstep(-0.05, 0.25, dot(out_, sun_towards.xz));
	facing = NORMAL;
	if (UV2.x > 0.0) {
		vec4 here, along_x, along_z;
		smooth_state(grid_uv, here, along_x, along_z);
		VERTEX.y += here.r * UV2.x;
		facing.y *= UV2.y / max(UV2.y + here.r, 0.1); // the higher the ground, the more the side is drawn out
		if (UV2.x == 1.0) VERTEX.xz = (rim - 0.5) * extent;
	}
	world = VERTEX;
}

void fragment() {
	vec3 normal = normalize(facing);
	float groove;
	ALBEDO = rock_at(world, normal, textureLod(slow, grid_uv, 0.0).g, fwidth(world.y), groove);
	AO = 1.0 / (1.0 + max(-6.0 - world.y, 0.0) * 0.02);
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(normal + vec3(0.0, groove * 0.35, 0.0)), 0.0)).xyz);
}

void light() {
	DIFFUSE_LIGHT += LIGHT_COLOR * ATTENUATION / PI * open_to_sun * dusty(NORMAL, LIGHT, VIEW);
}
