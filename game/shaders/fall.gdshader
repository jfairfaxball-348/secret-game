shader_type spatial;
render_mode unshaded, cull_disabled;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"

uniform float strength = 1.0;
varying vec3 world;
varying vec3 where;
varying vec3 own;

void vertex() {
	float number = INSTANCE_CUSTOM.x, kind = INSTANCE_CUSTOM.y;
	vec3 pos = VERTEX;
	if (kind < 1.5) {
		// Shorn flat above, splintered below. Each has its own broken-off profile.
		float rough = textureLod(matter, pos.xz * 0.17 + pos.y * 0.07 + number, 2.0).g;
		pos.xz *= 1.0 + 0.52 * pos.y + 0.5 * (rough - 0.5);
		if (kind < 0.5) {
			pos.xz += vec2(0.34 * number, 0.38) * pos.y;
			pos.y = min(pos.y + rough * 0.21, 0.64 + number * 0.04 + pos.x * 0.045);
		}
	} else if (kind < 2.5) {
		pos.xz *= 0.75 + 0.55 * pos.y;
	} else if (kind > 5.5) {
		pos.xz = normalize(pos.xz + vec2(0.00001)) * (1.0 - smoothstep(0.70, 1.0, pos.y));
	}
	float dist = length(MODEL_MATRIX[3].xyz - CAMERA_POSITION_WORLD);
	float fades = kind == 1.0 ? 1.0 - smoothstep(445.0, 570.0, dist) : (1.0 - smoothstep(850.0, 1160.0, dist)) * strength;
	world = (MODEL_MATRIX * vec4(pos * fades, 1.0)).xyz;
	where = pos;
	own = INSTANCE_CUSTOM.xyz;
	VERTEX = pos * fades;
}

void fragment() {
	vec3 normal = normalize(cross(dFdy(world), dFdx(world)));
	vec3 view = CAMERA_POSITION_WORLD - world;
	float far = length(view);
	view /= max(far, 0.01);
	if (dot(normal, view) < 0.0) normal = -normal;
	float number = own.x, kind = own.y;
	vec3 colour;
	if (kind < 1.5) {
		vec4 grain = texture(matter, (where.xy + where.z * vec2(0.19, 0.37)) * vec2(0.38, 0.68) + number);
		float ridge = where.y * (8.0 + 13.0 * number) + 0.33 * grain.g;
		float band = 0.5 + 0.5 * sin(ridge * 6.283);
		vec3 rock = mix(vec3(0.014, 0.031, 0.039), vec3(0.46, 0.44, 0.39), clamp(0.09 * band + 0.13 * grain.g + 0.88 * normal.y, 0.0, 1.0));
		rock *= mix(0.49, 1.0, smoothstep(0.06, 0.25, grain.r));
		colour = rock * (sky_shed(normal) * 0.67 + sun_tint * 0.60 * max(dot(normal, sun_towards), 0.0));
		if (kind > 0.5) colour *= 0.25;
	} else if (kind < 3.5) {
		float wet = texture(matter, where.xy * vec2(0.32, 0.55) + number + vec2(0.0, moment * 0.32)).b;
		colour = glow_tint * (0.55 + 1.8 * wet + normal.y * 0.38);
	} else if (kind > 5.5) {
		colour = mix(slate * 0.31, sky_veil, smoothstep(0.87, 0.92, fract(where.y * 24.0)));
	} else if (kind > 4.5) {
		vec3 p = where * 51.0;
		vec4 plates = texture(matter, p.xy * 0.63 + number);
		vec4 grain = texture(matter, p.zy * 0.24 + number);
		float level = p.y + 0.06 * (plates.g - 0.5) + 0.14 * (grain.g - 0.5);
		float vein = 1.0 - smoothstep(0.0, 0.065, min(plates.r, grain.r));
		float band = smoothstep(0.03, 0.06, abs(level + 0.62));
		float wet = 1.0 - smoothstep(-1.22, -1.11, level);
		vec3 clay = mix(bone * (0.53 + 0.42 * grain.g), slate * 0.39, wet);
		float rim = pow(max(0.0, 1.0 - dot(view, normal)), 3.0);
		colour = clay * (sky_shed(normal) + sun_tint * max(0.0, dot(normal, sun_towards)) * 0.55);
		colour = mix(colour, glow_tint * (0.25 + wet * 1.53), max(vein * wet, 1.0 - band));
		colour += sky_veil * rim * 0.55;
	} else {
		colour = sky_veil * (0.47 + number * 1.4);
	}
	float veil = 1.0 - exp(-far * (kind > 4.5 ? 0.0011 : kind == 2.0 ? 0.003 : 0.00186));
	vec3 fog = mix(sky_deep, sky_mist * 1.48, 1.0 - 0.62 * abs(view.y));
	ALBEDO = mix(colour, fog, veil);
}
