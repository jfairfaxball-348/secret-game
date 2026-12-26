// Shared access to the simulation. r: ground height, g: fluid depth, b: silt, a: speed.
uniform sampler2D state_before : filter_linear, repeat_disable;
uniform sampler2D state_now : filter_linear, repeat_disable;
uniform float blend = 0.0;
uniform float cells = 192.0;
uniform float extent = 100.0;

vec4 state_at(vec2 uv) {
	return mix(textureLod(state_before, uv, 0.0), textureLod(state_now, uv, 0.0), blend);
}

// The mesh spans the centres of the outermost cells, so that no vertex samples beyond the grid.
vec2 mesh_to_grid(vec2 uv) {
	return (uv * (cells - 1.0) + 0.5) / cells;
}
