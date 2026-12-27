shader_type spatial;
render_mode cull_back;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "rock.gdshaderinc"

// Where a land broke off: its sides and its underside. A corner is only a column and a row, and BrokenStone.cs says what is there. The
// top follows the ground.
uniform sampler2D stone : filter_nearest, repeat_disable;

varying vec2 grid_uv;
varying vec3 world;
varying vec3 facing;
varying float open_to_sun; // the land keeps the sun from the sides that are turned away from it

void vertex() {
	ivec2 at = ivec2(VERTEX.xy + 0.5);
	int rows = textureSize(stone, 0).y / 3;
	vec4 place = texelFetch(stone, at, 0), faces = texelFetch(stone, at + ivec2(0, rows), 0), rim = texelFetch(stone, at + ivec2(0, 2 * rows), 0);
	VERTEX = place.xyz;
	facing = faces.xyz;
	grid_uv = grid_at(rim.xy);
	if (place.w > 0.0) {
		vec4 here, along_x, along_z;
		smooth_state(grid_uv, here, along_x, along_z);
		VERTEX.y += here.r * place.w;
		facing.y *= faces.w / max(faces.w + here.r, 0.1); // the higher the ground, the more the side is drawn out
	}
	world = VERTEX;
	NORMAL = facing;
	// What else stands in the way of the sun is known a little way out over the void.
	open_to_sun = smoothstep(-0.05, 0.25, dot(rim.zw, sun_towards.xz)) * sunlit(vec3(rim.x + rim.z * 0.9, VERTEX.y, rim.y + rim.w * 0.9));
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
