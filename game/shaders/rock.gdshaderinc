// What the ground is made of. Bands follow the real layers of the simulation, so a cut shows the truth.
uniform sampler2D layers : filter_nearest, repeat_disable; // r: hardness, g: a tone of its own
uniform sampler2D slow : filter_linear, repeat_disable; // r: loose matter on top, g: bend of the layers
const float STACK = 128.0; // metres of layers in the texture

float hash(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float grain(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

// Colour of the rock at a place, from its height in the stack of layers.
vec3 rock_at(vec3 world, float bend) {
	float rough = (grain(world * 1.7) - 0.5) * 0.16;
	vec2 layer = textureLod(layers, vec2((world.y + bend + rough) / STACK, 0.5), 0.0).rg;
	float hard = smoothstep(1.5, 6.0, layer.r);
	vec3 soft_rock = mix(vec3(0.44, 0.42, 0.37), vec3(0.60, 0.575, 0.51), layer.g);
	vec3 hard_rock = mix(vec3(0.115, 0.155, 0.165), vec3(0.19, 0.24, 0.245), layer.g);
	float line = grain(vec3(world.x * 0.25, (world.y + bend) * 9.0, world.z * 0.25));
	return mix(soft_rock, hard_rock, hard) * (0.86 + 0.22 * line);
}
