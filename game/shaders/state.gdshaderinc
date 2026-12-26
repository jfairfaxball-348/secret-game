// Shared access to the simulation. r: ground height, g: fluid depth, b: silt, a: speed.
// Beside a shore the depth goes on below zero: how far the fluid's surface, carried on, passes under the ground.
uniform sampler2D state_before : filter_nearest, repeat_disable;
uniform sampler2D state_now : filter_nearest, repeat_disable;
uniform float blend = 0.0;
uniform float cells = 256.0;
uniform float extent = 100.0;

vec4 cell_at(ivec2 cell) {
	cell = clamp(cell, ivec2(0), ivec2(int(cells) - 1));
	return mix(texelFetch(state_before, cell, 0), texelFetch(state_now, cell, 0), blend);
}

// The state at a place, and how it changes along x and z, per metre. It is a smooth surface through the cells (a quadratic
// B-spline), whose slope has no jumps, so that an edge or a ridge running at a slant to the grid does not turn into saw teeth.
// LandPicture.Smooth in core gives the same heights, for whatever stands on them.
void smooth_state(vec2 uv, out vec4 value, out vec4 along_x, out vec4 along_z) {
	vec2 p = uv * cells - 0.5;
	ivec2 middle = ivec2(floor(p + 0.5));
	vec2 f = p - vec2(middle);
	vec2 weight[3] = { 0.5 * (0.5 - f) * (0.5 - f), 0.75 - f * f, 0.5 * (0.5 + f) * (0.5 + f) };
	vec2 change[3] = { f - 0.5, -2.0 * f, f + 0.5 };
	value = vec4(0.0);
	along_x = vec4(0.0);
	along_z = vec4(0.0);
	for (int j = 0; j < 3; j++) {
		for (int i = 0; i < 3; i++) {
			vec4 here = cell_at(middle + ivec2(i - 1, j - 1));
			value += here * weight[i].x * weight[j].y;
			along_x += here * change[i].x * weight[j].y;
			along_z += here * weight[i].x * change[j].y;
		}
	}
	along_x *= cells / extent;
	along_z *= cells / extent;
}

// The same smooth surface through any map of the land, without its slopes, from four looks at a texture that blends between cells.
vec4 smooth_look(sampler2D map, vec2 uv) {
	vec2 p = uv * cells - 0.5, middle = floor(p + 0.5), f = p - middle;
	vec2 first = 0.5 * (0.5 - f) * (0.5 - f), last = 0.5 * (0.5 + f) * (0.5 + f), half_middle = 0.5 * (0.75 - f * f);
	vec2 low = first + half_middle, high = last + half_middle;
	vec2 a = (middle - 1.0 + half_middle / low + 0.5) / cells, b = (middle + last / high + 0.5) / cells;
	return low.y * (low.x * textureLod(map, a, 0.0) + high.x * textureLod(map, vec2(b.x, a.y), 0.0))
		+ high.y * (low.x * textureLod(map, vec2(a.x, b.y), 0.0) + high.x * textureLod(map, b, 0.0));
}

vec4 smooth_map(sampler2D before, sampler2D now, vec2 uv) {
	return mix(smooth_look(before, uv), smooth_look(now, uv), blend);
}

// The land is drawn in tiles that share these numbers. Where a corner of a tile lies on the whole land, 0 to 1. Snapped to the
// corners of the squares, and the corner put exactly there, so that neighbouring tiles agree to the last bit and no crack shows.
uniform float squares = 510.0;

vec2 snap_to_land(inout vec3 corner) {
	vec2 uv = round((corner.xz / extent + 0.5) * squares) / squares;
	corner.xz = (uv - 0.5) * extent;
	return uv;
}

// The mesh spans the centres of the outermost cells, so that no corner samples beyond the grid.
vec2 mesh_to_grid(vec2 uv) {
	return (uv * (cells - 1.0) + 0.5) / cells;
}
