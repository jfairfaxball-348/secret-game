shader_type spatial;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "rock.gdshaderinc"

varying vec4 lying;      // loose matter on top, bend of the layers, damp
varying vec4 here;
varying vec3 world;
varying vec3 level;
varying vec2 shadow;    // these three as in light_at_corner()
varying vec4 around;
varying vec2 brighter;
varying float sun_here; // from fragment() to light()

void vertex() {
	vec4 state, along_x, along_z;
	vec2 grid_uv = snap_to_land(VERTEX);
	// Smoothed, for a cell is damp or not, and its square outline would show.
	lying = smooth_look(slow, grid_uv);
	if (end_at_edge(VERTEX, grid_uv, lying.a)) {
		smooth_state(grid_uv, state, along_x, along_z);
		here = state;
		VERTEX.y = here.r;
		NORMAL = normalize(vec3(-along_x.r, 1.0, -along_z.r));
		level = NORMAL;
		world = VERTEX;
		vec2 shadow_here, brighter_here;
		vec4 around_here;
		light_at_corner(grid_uv, shadow_here, around_here, brighter_here);
		shadow = shadow_here;
		around = around_here;
		brighter = brighter_here;
	}
}

void fragment() {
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
	// It lies on what stands out a little, and fills what is truly a crack.
	float ledge = groove > -0.30 ? groove : -0.60 - groove;
	float flat_enough = clamp((normal.y - 0.775 + (mottle - 0.5) * 0.18 + (torn - 0.5) * 0.14 + (grit - 0.5) * 0.05 + ledge * 0.07) * 20.0 + 0.5, 0.0, 1.0);
	vec3 powder = dust * mix(vec3(0.70, 0.80, 0.80), vec3(1.10, 1.07, 1.03), smoothstep(0.30, 0.70, broad)) * (0.86 + 0.26 * mottle) * (0.92 + 0.18 * grit);
	vec3 silt = dust * vec3(1.10, 1.08, 1.05) * (0.74 + 0.36 * mottle) * (0.80 + 0.40 * grit);
	vec3 colour = mix(rock * (0.92 + 0.16 * grit), powder, flat_enough * 0.90);
	// What is loose never stays on a steep face. A cell there may hold some that is on its way down, and it would be drawn as a smear over all of its height.
	float covered = smoothstep(0.02, 0.15, lying.r + (grit - 0.5) * 0.05) * smoothstep(0.50, 0.57, normal.y + (torn - 0.5) * 0.24 + (grit - 0.5) * 0.10);
	colour = mix(colour, silt, covered);

	// It is fired clay, and crazed all over with fine cracks. Fluid that has gone leaves silver in them for a while.
	float plates = texture(matter, world.xz * 0.047 + (mottle - 0.5) * 0.03).r, crazing = texture(matter, world.zx * 0.19 + 0.37).r;
	float open_here = smoothstep(0.40, 0.62, texture(matter, world.xz * 0.031 + 0.17).g);
	float craze = max((1.0 - smoothstep(0.02, 0.26, plates)) * mix(0.35, 1.0, open_here), (1.0 - smoothstep(0.05, 0.45, crazing)) * 0.45 * open_here);
	craze *= 1.0 - smoothstep(0.10, 0.34, 1.0 - normal.y);
	colour *= 1.0 - 0.42 * craze * (1.0 - 0.7 * covered);

	float damp = smoothstep(0.0, 1.0, lying.b + (torn - 0.5) * 0.5 * lying.b);
	// Far from any fluid the depth stands at -0.03, so nothing but the very shore may be judged by it.
	float wet = max(smoothstep(-0.026, 0.0, here.g), damp * 0.75);
	ALBEDO = colour * mix(1.0, 0.40, wet);
	ROUGHNESS = mix(0.95, 0.32, wet);
	SPECULAR = mix(0.22, 0.6, wet);
	sun_here = sun_over(shadow, world.y);
	AO = open_sky(around, world.y);
	EMISSION = colour * light_of_fluid(around, brighter, world.y, normal) + glow_tint * craze * smoothstep(0.05, 0.9, damp) * 0.9;
	float lit_here = 1.0 - below_somebody(world);
	ALBEDO *= lit_here;
	EMISSION *= lit_here;
	vec3 bumped = normalize(normal + vec3(0.0, groove * 0.35 * (1.0 - flat_enough), 0.0));
	NORMAL = normalize((VIEW_MATRIX * vec4(bumped, 0.0)).xyz);
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	DIFFUSE_LIGHT += lit * dusty(NORMAL, LIGHT, VIEW);
	SPECULAR_LIGHT += lit * wet_shine(NORMAL, LIGHT, VIEW, ROUGHNESS) * step(ROUGHNESS, 0.9);
}
