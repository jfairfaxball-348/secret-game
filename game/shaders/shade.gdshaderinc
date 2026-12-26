// Light and shadow that a height grid can work out for itself (see Shade.cs and Surroundings.cs). Include state.gdshaderinc first.
// The land does not cast shadows through the engine, only things that stand on it do.
uniform sampler2D shade_before : filter_linear, repeat_disable; // r: how high the land's shadow stands here, g: how far away is what casts it
uniform sampler2D shade_now : filter_linear, repeat_disable;
uniform sampler2D near_by : filter_linear, repeat_disable; // coarse. r: light of the fluid near by, g: how high that fluid stands, b: height of the land near by, a: and further around

// How much of the sun reaches a place on or above the land, 0 to 1.
float sunlit(vec3 world) {
	vec2 uv = mesh_to_grid(world.xz / extent + 0.5);
	vec2 shadow = mix(textureLod(shade_before, uv, 0.0).rg, textureLod(shade_now, uv, 0.0).rg, blend);
	float soft = 0.05 + 0.016 * shadow.g;
	return 1.0 - smoothstep(-soft, soft, shadow.r - world.y);
}

// How much of the sky a place sees: less in a hollow, all of it on a ridge.
float open_sky(vec3 world) {
	vec2 around = textureLod(near_by, mesh_to_grid(world.xz / extent + 0.5), 0.0).ba;
	return 1.0 / (1.0 + max(around.x - world.y, 0.0) * 0.45 + max(around.y - world.y, 0.0) * 0.12);
}

// The light that fluid casts on what stands near it.
vec3 light_of_fluid(vec3 world, vec3 normal) {
	vec2 uv = mesh_to_grid(world.xz / extent + 0.5);
	const float NEXT = 1.0 / 64.0;
	vec2 here = textureLod(near_by, uv, 0.0).rg;
	vec2 grows = vec2(textureLod(near_by, uv + vec2(NEXT, 0.0), 0.0).r - textureLod(near_by, uv - vec2(NEXT, 0.0), 0.0).r,
		textureLod(near_by, uv + vec2(0.0, NEXT), 0.0).r - textureLod(near_by, uv - vec2(0.0, NEXT), 0.0).r);
	float below = here.g - world.y;
	vec3 towards = normalize(vec3(grows.x * 3.0, clamp(below * 0.15, -0.5, 0.4), grows.y * 3.0) + normal * 0.15);
	return glow_tint * here.r * (0.35 + 0.65 * clamp(dot(normal, towards) * 0.7 + 0.3, 0.0, 1.0)) * exp(-max(-below - 0.5, 0.0) * 0.30);
}
