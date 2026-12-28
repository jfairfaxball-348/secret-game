shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"

uniform vec4 travel;
uniform float strength = 1.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 0.000001, 1.0);
}

// Four octaves carried along the curled edge of a high bank of cloud. A little light leaks along its lip.
vec2 vapour(vec2 p, float seed) {
	vec2 q = p + seed;
	vec2 bend = vec2(textureLod(matter, q * 0.81, 3.0).g, textureLod(matter, q * 0.81 + 0.39, 3.0).g) - 0.5;
	q += 0.26 * bend;
	float mass = textureLod(matter, q, 3.0).g;
	float billow = textureLod(matter, q * 2.6, 3.0).g * 0.54 + textureLod(matter, q * 6.8, 2.5).g * 0.31 + textureLod(matter, q * 15.4, 2.0).g * 0.15;
	return vec2(mix(mass, billow, 0.34), billow);
}

void fragment() {
	vec3 ray = (INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 1.0, 1.0)).xyz;
	vec3 look = normalize(mat3(INV_VIEW_MATRIX) * ray);
	vec3 local = transpose(mat3(MODEL_MATRIX)) * look;
	vec3 beyond = sky_at(look);
	float high = travel.y / 290.0;
	float day = 0.5 + 0.5 * cos(1.8 * high + travel.w);
	float sun = smoothstep(-0.82, 0.97, dot(normalize(look + vec3(0.0, 0.55, 0.0)), sun_towards));
	vec3 col = mix(sky_deep + sky_high * 0.25, sky_mist, 0.32 + 0.33 * day);
	vec2 way = local.xz / max(-local.y, 0.075);
	for (int i = 3; i >= 0; i--) {
		float shelf = floor(high) + 1.0 + float(i);
		float below = (shelf - high) * 290.0;
		vec2 p = (travel.xz + way * below) * 0.00048;
		float own = shelf * 0.73 + travel.w;
		vec2 cloud = vapour(p + vec2(moment * 0.0015, 0.0), own);
		float mist = smoothstep(0.44, 0.68, cloud.x);
		float rim = smoothstep(0.41, 0.65, cloud.y) * (1.0 - smoothstep(0.54, 0.62, cloud.x));
		vec3 lit = mix(sky_mist * 0.78, sky_veil * (0.55 + 0.65 * sun + 0.39 * day), mist);
		lit += sun_tint * (0.18 * rim + 0.04) * sun * mist;
		float joins = smoothstep(0.0, 134.0, below) * (1.0 - smoothstep(790.0, 1160.0, below));
		col = mix(col, lit, joins * mist * 0.69);
	}
	float deep = smoothstep(0.02, 0.63, -local.y);
	col += sky_veil * sun * day * 0.13;
	col = mix(beyond + sky_veil * (0.16 + sun * 0.32) * day, col, deep);
	ALBEDO = mix(beyond, col, strength);
}
