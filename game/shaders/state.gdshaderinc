// Shared access to the simulation. r: ground height, g: fluid depth, b: silt, a: speed.
// Beside a shore the depth goes on below zero: how far the fluid's surface, carried on, passes under the ground.
uniform sampler2D state_before : filter_nearest, repeat_disable;
uniform sampler2D state_now : filter_nearest, repeat_disable;
uniform float blend = 0.0;
uniform float cells = 256.0;
uniform float extent = 100.0; // metres from one end of the grid to the other
uniform sampler2D slow : filter_linear, repeat_disable; // r: loose matter on top, g: bend of the layers, b: damp, a: how far inside the edge of the land, in metres

// Where a place lies on the maps of the land, 0 to 1. Places are in metres from its middle.
vec2 grid_at(vec2 place) {
	return place / extent + 0.5;
}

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

// The land is drawn in tiles that share these numbers. Where a corner of a tile lies on the maps, 0 to 1. Snapped to the corners of
// the squares, and the corner put exactly there, so that neighbouring tiles agree to the last bit and no crack shows. The mesh spans
// the middles of the outermost cells, so that no corner looks beyond the grid.
uniform float squares = 510.0;

vec2 snap_to_land(inout vec3 corner) {
	float span = extent * (cells - 1.0) / cells;
	corner.xz = (round((corner.xz / span + 0.5) * squares) / squares - 0.5) * span;
	return grid_at(corner.xz);
}

// A land may end before its grid does. A corner that lies a little beyond the edge is moved back onto it. Squares further out are not
// drawn: a corner that is no number takes every triangle that touches it with it. "inside" is how far inside the edge it is. False if
// there is nothing more to do for this corner.
bool end_at_edge(inout vec3 corner, inout vec2 uv, float inside) {
	if (inside >= 0.0) return true;
	// A square is less than 1.5 times as wide from corner to corner, so one with any land in it has none further out than that.
	if (inside < -1.5 * extent / squares) {
		corner = vec3(uintBitsToFloat(0x7FC00000u));
		return false;
	}
	float e = 0.5 / cells;
	for (int i = 0; i < 2; i++) {
		vec2 steep = vec2(smooth_look(slow, uv + vec2(e, 0.0)).a - smooth_look(slow, uv - vec2(e, 0.0)).a,
			smooth_look(slow, uv + vec2(0.0, e)).a - smooth_look(slow, uv - vec2(0.0, e)).a) * cells / extent;
		corner.xz -= steep * inside / max(dot(steep, steep), 0.25);
		uv = grid_at(corner.xz);
		inside = smooth_look(slow, uv).a;
	}
	return true;
}
