// What every surface shares: the pictures of patterns (see Swatch.cs), the light, the time and the colours of this depth (see Palette.cs).
uniform sampler2D matter : filter_linear_mipmap_anisotropic, repeat_enable; // r: cracks, g: soft clouds, b: strands along v, a: fine grain
uniform sampler2D silk : filter_linear_mipmap_anisotropic, repeat_enable;   // r: folds, g and b: their slopes, a: froth
global uniform vec3 sun_towards; // to where the light comes from
global uniform vec3 sun_tint;    // its colour and strength
global uniform vec3 sky_high;    // overhead
global uniform vec3 sky_mist;    // at the level of the eye
global uniform vec3 sky_deep;    // far below
global uniform vec3 sky_veil;    // tall drapes of lit haze
global uniform float sky_bends;  // 0: the drapes hang straight. 1: they bend together far below, and ink runs between them
global uniform vec3 shape_tint;  // the five far shapes
global uniform vec3 bone;        // soft rock
global uniform vec3 slate;       // hard rock
global uniform vec3 dust;        // what lies on level ground
global uniform vec3 glow_tint;   // the light that weight gives of itself
global uniform float moment;     // seconds of the scene's own clock
global uniform vec4 standing;    // where the feet of whoever is played are, and how much they darken what is below them

// What the whole sky sheds on a surface that faces this way, as the engine works it out from sky.gdshader. For materials that do without its lighting (see silver.gdshaderinc).
vec3 sky_shed(vec3 normal) {
	float up = normal.y, square = up * up;
	vec3 shed = sky_mist * (0.511 + 0.023 * up - 0.211 * square) + sky_high * (0.232 + 0.343 * up + 0.108 * square) + sky_deep * (0.258 - 0.365 * up + 0.103 * square)
		+ sky_veil * (0.143 + 0.063 * up - 0.069 * square) + sun_tint * 0.039 * max(dot(normal, sun_towards) * 0.9 + 0.1, 0.0);
	return shed * 1.3; // as Heavens.cs sets it
}
