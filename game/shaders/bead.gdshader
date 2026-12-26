shader_type spatial;
render_mode skip_vertex_transform;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"
#include "silver.gdshaderinc"

// Small things of pure silver: the drop in the ring and the bob on its line.
varying vec3 world;
varying vec3 out_;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	out_ = normalize(mat3(MODEL_MATRIX) * NORMAL);
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	NORMAL = (VIEW_MATRIX * vec4(out_, 0.0)).xyz;
}

void fragment() {
	vec3 view = normalize(CAMERA_POSITION_WORLD - world), normal = normalize(out_);
	sun_here = sunlit(world);
	ALBEDO = vec3(0.0);
	SPECULAR = 0.0;
	ROUGHNESS = 1.0;
	body = vec4(FLAKES_BRIGHT * 0.85, 0.8);
	lie = NORMAL;
	EMISSION = silver_emission(FLAKES_BRIGHT * 0.8, 1.0, normal, normal, view, sky_at(reflect(-view, normal)), 1.0, 0.0) + glow_tint * 0.55;
}
