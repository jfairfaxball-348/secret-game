// What the ground is made of. Bands follow the real layers of the simulation, so a cut shows the truth. Include look.gdshaderinc first.
uniform sampler2D layers : filter_nearest, repeat_disable; // r: hardness, g: a tone of its own
uniform sampler2D slow : filter_linear, repeat_disable;    // r: loose matter on top, g: bend of the layers, b: damp
uniform sampler2D near_light : filter_linear, repeat_disable; // light of the fluid near by. r: how much, g: height of what gives it
const float STACK = 128.0; // metres of layers in the texture

vec2 layer_at(float height, float blur) {
	// Two looks, so that the edge of a bed is no sharper than a pixel.
	return 0.5 * (textureLod(layers, vec2((height - blur) / STACK, 0.5), 0.0).rg + textureLod(layers, vec2((height + blur) / STACK, 0.5), 0.0).rg);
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

// Where a place on a steep face lies along it, in metres.
float along_face(vec3 world, vec3 facing) {
	vec2 side = abs(facing.xz) + 0.001;
	side /= side.x + side.y;
	return world.x * side.y * sign(facing.z) + world.z * side.x * sign(-facing.x);
}

// Rock as seen on a cut face. "facing" is the direction the face looks, "blur" the size of a pixel in metres of height.
vec3 rock_at(vec3 world, vec3 facing, float bend, float blur, out float groove) {
	float along = along_face(world, facing), steep = smoothstep(0.35, 0.8, 1.0 - facing.y);
	float wander = texture(matter, world.xz * 0.021).g - 0.5;
	float height = world.y + bend + wander * 0.9;
	float ragged = (texture(matter, vec2(along * 0.09, height * 0.05)).g - 0.5) * mix(0.10, 0.45, steep);
	vec2 layer = layer_at(height + ragged, 0.03 + blur * 0.5);
	float hard = hardness_of(layer.r);
	vec3 colour = bed_colour(layer);
	// Thin leaves within a bed, deeper in soft rock.
	float leaves = texture(matter, vec2(height * 0.55 + ragged * 0.3, along * 0.010 + 0.37)).b;
	// Hard rock splits into upright pieces.
	float split = mix(1.0, texture(matter, vec2(along * 0.052, height * 0.017)).r, hard);
	groove = mix((leaves - 0.5) * 0.9, (split - 1.0) * 1.2 + (leaves - 0.5) * 0.25, hard);
	colour *= 0.74 + 0.52 * leaves * (1.0 - 0.4 * hard);
	colour *= mix(1.0, 0.45 + 0.55 * split, hard);
	return colour;
}

// The light that fluid casts on what stands near it.
vec3 light_of_fluid(vec3 world, vec3 normal) {
	vec2 uv = world.xz / extent + 0.5;
	const float NEXT = 1.0 / 64.0;
	vec2 here = textureLod(near_light, uv, 0.0).rg;
	vec2 grows = vec2(textureLod(near_light, uv + vec2(NEXT, 0.0), 0.0).r - textureLod(near_light, uv - vec2(NEXT, 0.0), 0.0).r,
		textureLod(near_light, uv + vec2(0.0, NEXT), 0.0).r - textureLod(near_light, uv - vec2(0.0, NEXT), 0.0).r);
	float below = here.g - world.y;
	vec3 towards = normalize(vec3(grows.x * 3.0, clamp(below * 0.15, -0.5, 0.4), grows.y * 3.0) + normal * 0.15);
	return glow_tint * here.r * (0.35 + 0.65 * clamp(dot(normal, towards) * 0.7 + 0.3, 0.0, 1.0)) * exp(-max(-below - 0.5, 0.0) * 0.30);
}
