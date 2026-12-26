shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, shadows_disabled;
#include "state.gdshaderinc"
#include "look.gdshaderinc"

// Something hangs or stands over the land and keeps the light from it (see SinkerView.cs). It lies on the ground and on the fluid.
instance uniform vec4 where = vec4(0.0); // x, z, radius, how dark

varying vec2 at;

void vertex() {
	at = VERTEX.xz;
	vec2 place = where.xy + at * where.z;
	vec4 state, along_x, along_z;
	smooth_state(mesh_to_grid(place / extent + 0.5), state, along_x, along_z);
	vec3 seen = (VIEW_MATRIX * vec4(place.x, state.r + max(state.g, 0.0) + 0.02, place.y, 1.0)).xyz;
	// The ground is drawn with larger triangles, so this has to lie a little nearer to the eye.
	seen *= 1.0 - 0.002 - 0.05 / max(length(seen), 1.0);
	VERTEX = seen;
}

void fragment() {
	float r = length(at);
	ALBEDO = vec3(0.008, 0.012, 0.014);
	ALPHA = where.w * (1.0 - smoothstep(0.35, 1.0, r));
}
