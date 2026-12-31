// Light and shadow that a height grid can work out for itself (see Shade.cs and Surroundings.cs). Include state.gdshaderinc first.
// The land does not cast shadows through the engine, only things that stand on it do.
uniform sampler2D shade_before : filter_linear, repeat_disable; // r: how high the land's shadow stands here, g: how far away is what casts it
uniform sampler2D shade_now : filter_linear, repeat_disable;
uniform sampler2D near_by : filter_linear, repeat_disable; // coarse. r: light of the fluid near by, g: how high that fluid stands, b: height of the land near by, a: and further around

const float COARSE = 64.0; // values of near_by from one side to the other

// The surfaces of the land look these maps up at the corners of their mesh, which lie closer together than the values do. That
// saves nine looks for every pixel, and lets the coarse map be smoothed properly: its plain blend shows as a row of scallops on a bank.
// "shadow": as in the texture. "around": near_by. "brighter": how the light of the fluid grows along x and z, per metre.
void light_at_corner(vec2 grid_uv, out vec2 shadow, out vec4 around, out vec2 brighter) {
	shadow = mix(textureLod(shade_before, grid_uv, 0.0).rg, textureLod(shade_now, grid_uv, 0.0).rg, blend);
	vec2 p = grid_uv * COARSE - 0.5;
	ivec2 middle = ivec2(floor(p + 0.5));
	vec2 f = p - vec2(middle);
	vec2 weight[3] = { 0.5 * (0.5 - f) * (0.5 - f), 0.75 - f * f, 0.5 * (0.5 + f) * (0.5 + f) };
	vec2 change[3] = { f - 0.5, -2.0 * f, f + 0.5 };
	around = vec4(0.0);
	brighter = vec2(0.0);
	for (int j = 0; j < 3; j++) {
		for (int i = 0; i < 3; i++) {
			vec4 here = texelFetch(near_by, clamp(middle + ivec2(i - 1, j - 1), ivec2(0), ivec2(int(COARSE) - 1)), 0);
			around += here * weight[i].x * weight[j].y;
			brighter += here.r * vec2(change[i].x * weight[j].y, weight[i].x * change[j].y);
		}
	}
	brighter *= COARSE / extent;
}

// How much of the sun gets past the land to a place at this height, 0 to 1.
float sun_over(vec2 shadow, float height) {
	float soft = 0.05 + 0.016 * shadow.g;
	return 1.0 - smoothstep(-soft, soft, shadow.r - height);
}

// The same for any place on or above the land, looked up there and then.
float sunlit(vec3 world) {
	vec2 uv = grid_at(world.xz);
	return sun_over(mix(textureLod(shade_before, uv, 0.0).rg, textureLod(shade_now, uv, 0.0).rg, blend), world.y);
}

// How much of the sky a place at this height sees: less in a hollow, all of it on a ridge.
float open_sky(vec4 around, float height) {
	return 1.0 / (1.0 + max(around.b - height, 0.0) * 0.45 + max(around.a - height, 0.0) * 0.12);
}

// The light that fluid casts on what stands near it.
vec3 light_of_fluid(vec4 around, vec2 brighter, float height, vec3 normal) {
	float below = around.g - height;
	vec3 towards = normalize(vec3(brighter.x * 9.0, clamp(below * 0.15, -0.5, 0.4), brighter.y * 9.0) + normal * 0.15);
	return glow_tint * around.r * (0.35 + 0.65 * clamp(dot(normal, towards) * 0.7 + 0.3, 0.0, 1.0)) * exp(-max(-below - 0.5, 0.0) * 0.30);
}

// Whoever is played keeps the light from what is right below them, the less the higher they are. It says where they are above the
// ground, at every quality and wherever the sun stands. Include look.gdshaderinc first.
float below_somebody(vec3 world) {
	vec3 off = world - standing.xyz;
	float above = max(-off.y, 0.0), wide = 0.36 + 0.055 * above;
	return standing.w * 0.78 / (1.0 + 0.16 * above) * exp(-dot(off.xz, off.xz) / (wide * wide)) * smoothstep(1.2, 0.3, off.y);
}

// Open a sightline through hanging clay and its ropes together. In perspective the hole is
// just wider than the moving arms. Keep the object intact beyond them and in the sun shadow.
bool hides_body(vec3 world, vec2 pixel, vec3 eye, float breadth) {
	if (standing.w < 0.5) return false;
	vec3 to = standing.xyz + vec3(0.0, 1.10, 0.0) - eye, off = world - eye;
	float far = max(0.1, length(to)), along = dot(off, to) / far;
	if (along > far - 0.22) return false;
	float away = length(off - to * (along / far)), wide = 0.48 + breadth * along / far;
	float seen = smoothstep(wide * 0.72, wide * 1.15, away);
	return seen < fract(52.9829189 * fract(dot(floor(pixel), vec2(0.06711056, 0.00583715)))) + 0.0001;
}

bool hides_hands(vec3 world, vec2 pixel, vec3 eye) {
	return hides_body(world, pixel, eye, 1.95);
}
