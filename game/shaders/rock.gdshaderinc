// What the ground is made of. Bands follow the real layers of the simulation, so a cut shows the truth. Include state and look first.
uniform sampler2D layers : filter_nearest, repeat_disable; // r: hardness, g: a tone of its own
const float STACK = 128.0; // metres of layers in the texture

vec2 layer_at(float height, float blur) {
	// Between two bands the change takes as much height as a pixel does, so that the edge of a bed is neither blurred nor jagged.
	float bands = float(textureSize(layers, 0).x), at = height * bands / STACK, edge = floor(at + 0.5);
	float above = clamp((at - edge) * STACK / bands / max(blur, 0.01) + 0.5, 0.0, 1.0);
	return mix(textureLod(layers, vec2((edge - 0.5) / bands, 0.5), 0.0).rg, textureLod(layers, vec2((edge + 0.5) / bands, 0.5), 0.0).rg, above);
}

float hardness_of(float layer) {
	return smoothstep(1.5, 5.0, layer);
}

// The plain colour of the bed at a height in the stack, without any detail.
vec3 bed_colour(vec2 layer) {
	vec3 soft_rock = bone * mix(vec3(0.66, 0.74, 0.76), vec3(1.16, 1.12, 1.06), layer.g);
	vec3 hard_rock = slate * mix(vec3(0.80, 0.90, 0.95), vec3(1.75, 1.60, 1.45), layer.g);
	return mix(soft_rock, hard_rock, hardness_of(layer.r));
}

// Patterns on a steep face are looked at along x and along z. How much the face turns to the second of the two.
float turned_to_x(vec3 facing) {
	vec2 turn = abs(facing.xz);
	return smoothstep(0.35, 0.65, turn.x / (turn.x + turn.y + 1e-4));
}

// Rock as seen on a cut face. "facing" is the direction the face looks, "blur" the size of a pixel in metres of height.
vec3 rock_at(vec3 world, vec3 facing, float bend, float blur, out float groove) {
	float steep = smoothstep(0.35, 0.8, 1.0 - abs(facing.y)), to_x = turned_to_x(facing);
	float wander = textureLod(matter, world.xz * 0.021, 4.0).g - 0.5;
	float height = world.y + bend + wander * 0.9;
	// The same both ways, however the face turns. On one that runs at a slant to the grid the turn flickers from cell to cell, and the edges of the beds would be saws.
	float ragged = (textureLod(matter, vec2(world.x, height) * 0.045, 2.0).g + textureLod(matter, vec2(world.z, height) * 0.045 + 0.5, 2.0).g - 1.0) * 0.7;
	ragged *= mix(0.15, 0.60, steep);
	vec2 layer = layer_at(height + ragged, blur);
	float hard = hardness_of(layer.r);
	vec3 colour = bed_colour(layer);
	// Thin leaves within a bed, deeper in soft rock.
	float up_leaf = height * 0.55 + ragged * 0.3;
	float leaves = mix(texture(matter, vec2(up_leaf, world.x * 0.010)).b, texture(matter, vec2(up_leaf, world.z * 0.010 + 0.37)).b, to_x);
	// Hard rock splits into upright pieces.
	float upright = mix(texture(matter, vec2(world.x * 0.052, height * 0.017)).r, texture(matter, vec2(world.z * 0.052 + 0.5, height * 0.017)).r, to_x);
	float split = mix(1.0, smoothstep(0.0, 0.55, mix(texture(matter, world.xz * 0.07 + 0.21).r, upright, steep)), hard);
	groove = mix((leaves - 0.5) * 0.9, (split - 1.0) * 0.8 + (leaves - 0.5) * 0.25, hard);
	colour *= 0.74 + 0.52 * leaves * (1.0 - 0.4 * hard);
	colour *= mix(1.0, 0.66 + 0.34 * split, hard);
	return colour;
}

// Dry, dusty stone: brighter towards the light than a smooth wall would be. Rough 0.6, after Oren and Nayar.
float dusty(vec3 normal, vec3 light, vec3 view) {
	float to_light = max(dot(normal, light), 0.0), to_view = max(dot(normal, view), 0.0);
	float s = dot(light, view) - to_light * to_view;
	return to_light * (0.74 + 0.36 * s / (s > 0.0 ? max(max(to_light, to_view), 0.05) : 1.0));
}

// The shine of a wet surface.
float wet_shine(vec3 normal, vec3 light, vec3 view, float rough) {
	float a2 = rough * rough * rough * rough;
	float n_h = max(dot(normal, normalize(light + view)), 0.0), d = n_h * n_h * (a2 - 1.0) + 1.0;
	return 0.04 * min(a2 / (4.0 * d * d), 8.0) * step(0.0, dot(normal, light));
}
