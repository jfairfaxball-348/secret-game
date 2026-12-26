shader_type spatial;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "rock.gdshaderinc"

varying vec2 grid_uv;
varying vec4 here;
varying vec3 world;
varying vec3 level;
varying float sun_here; // from fragment() to light()

void vertex() {
	vec4 state, along_x, along_z;
	grid_uv = mesh_to_grid(snap_to_land(VERTEX));
	smooth_state(grid_uv, state, along_x, along_z);
	here = state;
	VERTEX.y = here.r;
	NORMAL = normalize(vec3(-along_x.r, 1.0, -along_z.r));
	level = NORMAL;
	world = VERTEX;
}

void fragment() {
	vec4 lying = texture(slow, grid_uv);
	vec3 normal = normalize(level);
	float blur = fwidth(world.y);
	float groove;
	vec3 rock = rock_at(world, normal, lying.g, blur, groove);
	float steep = smoothstep(0.25, 0.55, 1.0 - normal.y);

	// Whatever is level gathers dust, thickest where nothing ever washed it away.
	vec2 face_z = world.xy * vec2(1.0, 1.6), face_x = world.zy * vec2(1.0, 1.6) + 7.3;
	float to_x = turned_to_x(normal);
	float grit = texture(matter, world.xz * 0.45).a, broad = texture(matter, world.xz * 0.017 + 0.4).g;
	float mottle = mix(texture(matter, world.xz * 0.06).g, mix(texture(matter, face_z * 0.06).g, texture(matter, face_x * 0.06).g, to_x), steep);
	float torn = mix(texture(matter, world.xz * 0.23).g, mix(texture(matter, face_z * 0.23).g, texture(matter, face_x * 0.23).g, to_x), steep);
	float flat_enough = clamp((normal.y - 0.775 + (mottle - 0.5) * 0.18 + (torn - 0.5) * 0.14 + (grit - 0.5) * 0.05 + groove * 0.07) * 20.0 + 0.5, 0.0, 1.0);
	vec3 powder = dust * mix(vec3(0.70, 0.80, 0.80), vec3(1.10, 1.07, 1.03), smoothstep(0.30, 0.70, broad)) * (0.86 + 0.26 * mottle) * (0.92 + 0.18 * grit);
	vec3 silt = dust * vec3(1.10, 1.08, 1.05) * (0.90 + 0.20 * grit);
	vec3 colour = mix(rock * (0.92 + 0.16 * grit), powder, flat_enough * 0.90);
	float covered = smoothstep(0.02, 0.15, lying.r + (grit - 0.5) * 0.05);
	colour = mix(colour, silt, covered);

	// It is fired clay, and crazed all over with fine cracks. Fluid that has gone leaves silver in them for a while.
	float plates = texture(matter, world.xz * 0.047 + (mottle - 0.5) * 0.03).r, crazing = texture(matter, world.zx * 0.19 + 0.37).r;
	float open_here = smoothstep(0.40, 0.62, texture(matter, world.xz * 0.031 + 0.17).g);
	float craze = max((1.0 - smoothstep(0.02, 0.26, plates)) * mix(0.35, 1.0, open_here), (1.0 - smoothstep(0.05, 0.45, crazing)) * 0.45 * open_here);
	craze *= 1.0 - smoothstep(0.10, 0.34, 1.0 - normal.y);
	colour *= 1.0 - 0.42 * craze * (1.0 - 0.7 * covered);

	float damp = lying.b;
	float wet = max(smoothstep(-0.035, 0.0, here.g), damp * 0.75);
	float shade = 1.0 - 0.45 * smoothstep(-0.30, 0.0, here.g);
	ALBEDO = colour * mix(1.0, 0.40, wet) * shade;
	ROUGHNESS = mix(0.95, 0.32, wet);
	SPECULAR = mix(0.22, 0.6, wet);
	sun_here = sunlit(world);
	AO = open_sky(world);
	EMISSION = colour * light_of_fluid(world, normal) * shade + glow_tint * craze * smoothstep(0.05, 0.9, damp) * 0.9;
	vec3 bumped = normalize(normal + vec3(0.0, groove * 0.35 * (1.0 - flat_enough), 0.0));
	NORMAL = normalize((VIEW_MATRIX * vec4(bumped, 0.0)).xyz);
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	DIFFUSE_LIGHT += lit * dusty(NORMAL, LIGHT, VIEW);
	SPECULAR_LIGHT += lit * wet_shine(NORMAL, LIGHT, VIEW, ROUGHNESS) * step(ROUGHNESS, 0.9);
}
