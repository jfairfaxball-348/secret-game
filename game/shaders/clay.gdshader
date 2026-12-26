shader_type spatial;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"

// A lump of fired clay that can hold fluid (see SinkerView.cs). It is of the same stuff as a figure, and shows in the same way how full it is: dark with damp and
// silver in every crack up to a level, pale above. It is so much larger that its cracks are broad and few. Somebody pressed it into shape, and their skin has left its lines.
instance uniform float level = 0.0; // up to which height in the world it is full
instance uniform float own = 0.0;   // a number of its own
instance uniform float size = 1.5;  // the radius of its foot
const float TALL = 1.37;
const float THUMB = 0.40;

varying vec3 rest;
varying vec3 rest_facing;
varying vec3 world;
varying float sun_here;
varying float full;

void vertex() {
	rest = VERTEX;
	rest_facing = NORMAL;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// The pictures, rolled round the lump, and laid on flat where it faces up or into its hole. (Looked at along x here and along z there, one side was the mirror of the next, and
// the cracks between them made a face.) "often" is how many of them fit into a metre. r: how near a crack is, g: clouds, a: grain.
vec4 clay_at(float often, float begins) {
	// Round it they go a whole number of times, or there would be a seam.
	float far = max(length(rest.xz), 0.05), turns = max(round(TAU * 0.84 * size * often), 1.0);
	vec2 outwards = rest.xz / far, sideways = vec2(-outwards.y, outwards.x);
	vec3 share = pow(vec3(abs(dot(rest_facing.xz, outwards)), abs(rest_facing.y), abs(dot(rest_facing.xz, sideways))), vec3(4.0));
	share /= share.x + share.y + share.z;
	// Somewhere an angle jumps from its end to its beginning. How fast it changes from one pixel to the next does not jump, so that is worked out apart.
	vec2 per = sideways * turns / (far * TAU);
	vec3 at = rest * size * often, right = dFdx(rest), down = dFdy(rest);
	vec2 rolled = vec2(atan(rest.z, rest.x) / TAU * turns, at.y) + begins;
	vec4 round_it = textureGrad(matter, rolled, vec2(dot(right.xz, per), right.y * size * often), vec2(dot(down.xz, per), down.y * size * often));
	return round_it * share.x + texture(matter, at.xz + begins + 0.37) * share.y + texture(matter, at.xy + begins + 0.61) * share.z;
}

// Whatever stands between the eye and whoever is played opens, more the nearer it is to the eye.
bool in_the_way(vec2 pixel, vec3 eye) {
	if (standing.w < 0.5) return false;
	vec3 chest = standing.xyz + vec3(0.0, 1.0, 0.0), to = chest - eye, off = world - eye;
	float far = length(to), along = dot(off, to) / far;
	if (along > far - 0.5) return false;
	float away = length(off - to / far * along), wide = 0.35 + 1.55 * along / far;
	float seen = smoothstep(wide * 0.72, wide * 1.15, away + 0.25 * (texture(matter, pixel * 0.004).g - 0.5));
	return seen < fract(52.9829189 * fract(dot(floor(pixel), vec2(0.06711056, 0.00583715)))) + 0.002;
}

void fragment() {
	if (in_the_way(FRAGCOORD.xy, CAMERA_POSITION_WORLD)) discard;
	vec3 normal = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), view = normalize(CAMERA_POSITION_WORLD - world);
	vec3 at = rest * size;
	float blur = fwidth(at.y) + fwidth(at.x) + 0.002;

	// The lines of a thumb, round and round in a hollow of one side, and faint ones where the other fingers went.
	vec2 off = (rest.xy - vec2(0.0, THUMB * TALL)) / vec2(0.23, 0.31);
	float inside = (1.0 - smoothstep(0.62, 1.05, length(off))) * step(0.0, rest.z);
	vec2 whorl = off + vec2(0.10 * sin(off.y * 3.0), 0.22);
	float turns = length(whorl * vec2(1.0, 0.72)) * 9.5 + 0.35 * sin(atan(whorl.y, whorl.x) * 2.0 + 0.6), ridge = abs(fract(turns) - 0.5) * 2.0;
	float seen_lines = inside * (1.0 - smoothstep(0.25, 0.7, fwidth(turns)));
	float line = mix(0.5, smoothstep(0.25, 0.75, ridge), seen_lines);

	vec4 plates = clay_at(0.30, own), fine = clay_at(1.1, own * 2.0);
	float broad_crack = 1.0 - smoothstep(0.02, 0.13 + min(blur * 6.0, 0.22), plates.r), fine_crack = (1.0 - smoothstep(0.05, 0.36, fine.r)) * (1.0 - smoothstep(0.010, 0.035, blur));

	// It is damp up to the level, and the cracks draw silver up beyond that. The level is never quite still.
	float ripple = sin(world.x * 7.0 + moment * 3.1) * 0.010 + sin(world.z * 9.0 - moment * 3.7) * 0.008;
	float under = (level - world.y) / (size * 1.37) + ripple;
	full = smoothstep(-0.10, 0.05, under + (fine.g - 0.5) * 0.14 + (plates.g - 0.5) * 0.12);

	vec3 pale = mix(vec3(0.33, 0.325, 0.305), vec3(0.52, 0.515, 0.49), plates.g) * (0.80 + 0.34 * fine.a);
	// The wheel has left rings on it.
	pale *= 0.94 + 0.10 * sin(rest.y * 34.0 + 2.0 * plates.g) * (1.0 - smoothstep(0.02, 0.06, blur));
	pale *= mix(1.0, 0.70 + 0.55 * line, seen_lines);
	pale *= 1.0 - 0.72 * max(broad_crack, fine_crack * 0.4);
	vec3 dark = mix(vec3(0.012, 0.015, 0.017), vec3(0.040, 0.045, 0.047), plates.g) * (0.7 + 0.5 * fine.a) * mix(1.0, 0.7 + 0.7 * line, seen_lines);
	ALBEDO = mix(pale, dark, full) * (1.0 - below_somebody(world));
	ROUGHNESS = mix(0.82, 0.50, full);
	SPECULAR = mix(0.2, 0.35, full);

	float climbs = smoothstep(-0.22, 0.0, under), near_level = exp(-abs(under) * 13.0);
	float vein = (broad_crack + fine_crack * 0.45 * full) * climbs;
	// What stands in the dish on top, once it is quite full.
	float dish = smoothstep(0.93, 0.99, rest_facing.y) * step(TALL * 0.8, rest.y) * smoothstep(0.985, 1.03, (level - world.y) / (size * 1.37) + 1.0) * (1.0 - smoothstep(0.44, 0.52, length(rest.xz)));
	sun_here = sunlit(world);
	float facing = max(dot(normal, view), 0.0);
	vec3 rim = (sky_mist * 0.6 + sky_veil * 0.25) * pow(1.0 - facing, 3.0) * mix(0.25, 0.8, full);
	EMISSION = glow_tint * (vein * (0.50 + 0.75 * near_level) + near_level * 0.10 + dish * 0.8) + rim;
	AO = 0.30 + 0.60 * clamp(normal.y * 0.5 + 0.5, 0.0, 1.0);
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	DIFFUSE_LIGHT += lit * clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float a2 = ROUGHNESS * ROUGHNESS * ROUGHNESS * ROUGHNESS, n_h = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), d = n_h * n_h * (a2 - 1.0) + 1.0;
	SPECULAR_LIGHT += lit * mix(0.03, 0.05, full) * min(a2 / (4.0 * d * d), 12.0) * step(0.0, dot(NORMAL, LIGHT));
}
