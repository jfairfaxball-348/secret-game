shader_type spatial;
#include "state.gdshaderinc"
#include "look.gdshaderinc"
#include "shade.gdshaderinc"
#include "sky.gdshaderinc"

// Somebody of fired clay, as hollow as a jug. The weight they carry stands in them, up to a level. Below it the clay is dark with
// damp and silver shows in every crack, above it is pale and lets a little light through. The damp has no sharp edge and the cracks
// draw silver up beyond it, or else it would look like clothes. So it can be seen from afar how much they carry.
// Everybody who is made of clay is drawn with this, whatever their shape.
uniform sampler2D joints : filter_nearest, repeat_disable; // a row for each bone: the three rows of what moves it from its place at rest to where it is
uniform float shoulders = 1.45;  // how high those are
uniform ivec2 arms = ivec2(4, 9); // the bones from the first to the last of these fill last
uniform float sways = 1.0;       // how much the slope of the level counts in those, for some reach far out
uniform bool sounding = false;
uniform vec3 dipped = vec3(1.0); // what the clay was dipped into before it was fired. Only those of Quarter were
uniform float inked = 0.0;       // how much darker it gets towards its edges than others do: whoever is played has to be found at a glance
instance uniform int first = 0;      // the row of its first bone
instance uniform float fired = 0.0;  // how much of the last silver has run out of the clay
instance uniform float level = 1.0;  // up to which height of the figure at rest it is full
instance uniform vec2 slosh = vec2(0.0); // how the level slopes, along x and z of the figure at rest
instance uniform float stirs = 0.0;  // how much the silver in it stirs, 0 to 1: a blow has gone in, or it is about to strike

instance uniform float lifted = 0.0;
instance uniform vec3 pattern = vec3(0.0); // glaze, cloth, stray rings
instance uniform int signs = 0;
instance uniform vec3 worn = vec3(0.0);
instance uniform float loose = 0.0;
varying float fitting;
varying vec2 score;
varying float cloth;
varying float seam;
varying float turned;
varying vec3 rest;
varying vec3 rest_facing;
varying vec3 world;
varying float sun_here;
varying float arm;
varying float full;

void vertex() {
	vec4 x = vec4(0.0), y = vec4(0.0), z = vec4(0.0);
	arm = 0.0;
	for (int k = 0; k < 4; k++) {
		int row = max(0, int(CUSTOM0[k] + 0.5));
		x += texelFetch(joints, ivec2(0, first + row), 0) * CUSTOM1[k];
		y += texelFetch(joints, ivec2(1, first + row), 0) * CUSTOM1[k];
		z += texelFetch(joints, ivec2(2, first + row), 0) * CUSTOM1[k];
		if (row >= arms.x && row <= arms.y) arm += CUSTOM1[k];
	}
	rest = VERTEX;
	rest_facing = NORMAL;
	float cut = -CUSTOM0.w;
    fitting = step(6.5, cut);
    // The old skin is scored at the shin, thigh, crown, sole, hip, each
    // forearm, upper arm, breast and waist. A second and third line grow in.
    score = vec2(0.0);
    if (signs != 0 && cut <= 0.0) {
        int b = int(CUSTOM0.x + 0.5);
        int use = b >= 14 ? 3 : b >= 12 ? 0 : b >= 10 ? 1 : b >= 6 ? (b % 2 == 1 ? 5 : 6) :
            b >= 4 ? 7 : b >= 2 ? 2 : b == 1 ? 8 : abs(rest.x) > 0.06 ? 4 : 9;
        float centre = use == 0 ? 0.36 : use == 1 ? 0.76 : use == 2 ? 1.80 : use == 3 ? 0.082 :
            use == 4 ? 1.03 : use == 7 ? 1.29 : use == 8 ? 1.38 : use == 9 ? 1.12 : 1.0;
        score = vec2(rest.y - centre, float((signs >> (use * 2)) & 3));
    }
    turned = step(3.5, cut);
    cloth = cut > 0.0 && cut < 3.5 ? 1.0 : 0.0;
    seam = 0.0;
    if (cut > 0.0) {
        if (cloth > 0.5) {
            seam = max((cut == 2.0 ? 1.11 : 1.52) - rest.y, 0.0);
            float drape = seam * seam * (1.0 - step(0.001, fired));
            float beat = moment * 3.6 - 5.0 * seam + rest.x * 8.0;
            VERTEX.xz += vec2(sin(beat), 0.7 * cos(beat + 0.8)) * (0.115 * drape);
            VERTEX.y += drape * 0.083 * cos(beat);
        }
        // All corners of unused triangles follow the same bone to the same point.
        if (fitting > 0.5) {
            float n = mod(cut - 6.0, 16.0);
            float slot = n < 4.5 ? worn.x : (n < 8.5 ? worn.y : worn.z);
            if (mod(slot, 16.0) != n || slot < cut - 6.0) VERTEX = vec3(0.0);
            else {
                // Hang below a mantle or the three sounding rings. Carry the
                // end further out over the apron so it still breaks the outline.
                if (loose < 0.5 && n > 4.5 && n < 8.5 && (pattern.y == 3.0 || pattern.z == 3.0)) {
                    VERTEX.y -= 0.29;
                    VERTEX.z -= 0.06;
                }
                if (loose < 0.5 && n > 8.5 && pattern.y == 2.0) VERTEX.xz += vec2(0.093, -0.135);
                if (loose < 0.5 && n > 8.5 && (pattern.y == 3.0 || pattern.z == 3.0)) {
                    VERTEX.y -= 0.22 * smoothstep(0.14, 0.24, rest.x);
                }
                if (n == 5.0 && fired == 0.0) VERTEX.y += 0.065 * rest.x * sin(moment * 5.3 + rest.x * 5.0);
            }
        } else if (cut != (cloth > 0.5 ? pattern.y : pattern.z + 3.0)) VERTEX = vec3(0.0);
    }
    vec4 from = vec4(VERTEX, 1.0);
	VERTEX = vec3(dot(x, from), dot(y, from), dot(z, from));
    if (loose > 0.5 && fitting < 0.5) VERTEX = vec3(0.0);
	NORMAL = normalize(vec3(dot(x.xyz, NORMAL), dot(y.xyz, NORMAL), dot(z.xyz, NORMAL)));
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// The cracks, looked at from the side that faces most. r: how near one is, g: clouds, a: grain.
vec4 clay_at(vec3 at, vec3 facing) {
	vec3 share = pow(abs(facing), vec3(4.0));
	share /= share.x + share.y + share.z;
	return texture(matter, at.zy) * share.x + texture(matter, at.xz) * share.y + texture(matter, at.xy) * share.z;
}

void fragment() {
    if (sounding && PROJECTION_MATRIX[3][3] < 0.5 && hides_hands(world, FRAGCOORD.xy, CAMERA_POSITION_WORLD)) discard;
    if (cloth + turned > 0.5 && dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;
	vec3 normal = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), view = normalize(CAMERA_POSITION_WORLD - world);
	float facing = max(dot(normal, view), 0.0), blur = fwidth(rest.y) + 0.002;
	vec4 plates = clay_at(rest * 0.85 + 0.21, rest_facing), fine = clay_at(rest * 1.9 + 0.4, rest_facing);
	// From further away the fine ones would only make everything grey,
	// and the broad ones have to grow, or nothing would be left of them.
	float broad_crack = 1.0 - smoothstep(0.03, 0.20 + min(blur * 26.0, 0.34), plates.r), fine_crack = (1.0 - smoothstep(0.05, 0.40, fine.r)) * (1.0 - smoothstep(0.003, 0.008, blur));

	// The level is never quite still. The arms fill last, from the shoulder on, or they would seem to wear gloves.
	float ripple = sin(rest.x * 31.0 + moment * 5.1) * 0.004 + sin(rest.z * 47.0 - moment * 6.7) * 0.003;
	float under = level + dot(slosh, rest.xz) * mix(1.0, sways, arm) + ripple - mix(rest.y, shoulders + (shoulders - rest.y) * 0.40, arm);
	full = smoothstep(-0.13, 0.07, under + (fine.g - 0.5) * 0.24 + (plates.g - 0.5) * 0.16);

	vec3 pale = mix(vec3(0.35, 0.365, 0.36), vec3(0.50, 0.515, 0.505), plates.g) * (0.86 + 0.24 * fine.a);
	pale *= dipped * (1.0 - 0.6 * max(broad_crack, fine_crack * 0.45));
	// Where it turns away it is darker, or a pale one would be lost before bright fluid.
	pale *= mix(1.0, mix(0.42, 0.07, inked), pow(1.0 - facing, mix(2.2, 1.15, inked)));
	vec3 dark = mix(vec3(0.010, 0.013, 0.015), vec3(0.030, 0.035, 0.037), plates.g) * (0.7 + 0.5 * fine.a);
	// The slip is visible on the dry and wet halves. Leave the climbing level intact.
    if (pattern.x == 1.0) {
        pale *= vec3(1.42, 1.25, 1.02);
        dark *= vec3(1.8, 1.32, 0.94);
    } else if (pattern.x == 2.0) {
        pale *= vec3(0.24, 0.78, 0.84) * (0.55 + 0.6 * plates.g);
        dark *= vec3(0.36, 1.25, 1.36);
    } else if (pattern.x == 3.0) {
        float stratum = smoothstep(-0.54, 0.62, sin(rest.y * 32.0 + rest.x * 9.0 + plates.g * 3.4));
        pale *= mix(vec3(0.16, 0.20, 0.23), vec3(0.87, 0.97, 1.04), stratum);
        dark *= 0.6 + stratum;
    }
    ALBEDO = mix(pale, dark, full);
	ROUGHNESS = pattern.x == 2.0 ? 0.24 : mix(0.75, 0.58, full);
	SPECULAR = mix(0.2, 0.3, full);

	// Silver in the cracks, brightest about the level, and light that comes through the clay there.
	float climbs = smoothstep(-0.34, 0.0, under), near_level = exp(-abs(under) * 7.0);
	float vein = (broad_crack + fine_crack * 0.5 * full) * climbs;
	sun_here = sunlit(world);
	// An edge of light from the haze behind, so that it stands out before dark rock.
	vec3 rim = (sky_mist * 0.9 + sky_veil * 0.35) * pow(1.0 - facing, 3.0) * mix(0.35, 1.0, full);
	EMISSION = glow_tint * (vein * (0.55 + 0.75 * near_level) + near_level * 0.05) + rim;
    if (inked > 0.5 && lifted < 0.5) {
        // A thin dark edge on dry clay against the stream, and a silver
        // one on wet clay against a pot. Keep the middle so its level reads.
        float edge = (1.0 - smoothstep(0.08, 0.61, facing)) * smoothstep(6.0, 16.0, length(CAMERA_POSITION_WORLD - world));
        EMISSION = mix(EMISSION, glow_tint * (0.018 + 0.53 * full), edge);
        ALBEDO *= 1.0 - 0.88 * edge * (1.0 - full);
    }
    if (sounding) {
        // A meniscus laps the scored outside of the cup, even seen from the back.
        float lip = 1.0 - smoothstep(0.025, 0.075 + blur, abs(under));
        EMISSION += glow_tint * (lip * (0.6 + 0.4 * fine.a) + 0.29 * stirs * arm);
        ALBEDO *= 0.79 + 0.21 * smoothstep(0.86, 1.0, cos(30.0 * rest.y));
    }
	// It runs into every crack there is, also where it does not stand, and they open.
	EMISSION += glow_tint * stirs * (1.0 - smoothstep(0.05, 0.42 + min(blur * 26.0, 0.3), plates.r)) * (1.1 + 0.5 * sin(moment * 38.0 + rest.y * 14.0));
	// Its own limbs keep some of the sky from it, most from below. Thin clay passes on what light there is, so that it is the palest thing in any shade.
	AO = (0.35 + 0.45 * clamp(normal.y * 0.5 + 0.5, 0.0, 1.0)) * mix(1.7, 1.0, full);
	if (cloth > 0.5) {
        float selvedge = smoothstep(0.80, 0.95, cos(49.0 * seam - 1.8 * rest.x));
        vec3 dye = pattern.x == 1.0 ? vec3(0.025, 0.09, 0.116) : (pattern.x == 2.0 ? vec3(0.115, 0.099, 0.068) : vec3(0.022, 0.043, 0.045));
        vec3 thread = mix(dye, vec3(0.52, 0.49, 0.37), selvedge);
        ALBEDO = thread * (0.51 + 0.69 * fine.a);
        EMISSION = rim * 0.4;
        ROUGHNESS = 0.95;
    }
    if (turned > 0.5) {
        float rim_band = smoothstep(0.78, 0.91, sin(51.0 * rest.x + 29.0 * rest.y - 6.0 * plates.g));
        ALBEDO = mix(ALBEDO * 0.42, vec3(0.5, 0.45, 0.33), rim_band);
    }
    if (score.y > 0.5) {
        float y = score.x + 0.008 * (plates.g - 0.5);
        float line = clamp(round(y * 22.0), 0.0, score.y - 1.0);
        float d = abs(y - line / 22.0);
        ALBEDO *= 0.22 + 0.78 * smoothstep(0.014, 0.023 + blur, d);
        ALBEDO += vec3(0.65, 0.56, 0.40) * (1.0 - smoothstep(0.005, 0.014 + blur * 0.4, d));
    }
    if (fitting > 0.5) {
        float grain = sin(35.0 * rest.y + 15.0 * rest.x + 7.0 * plates.g);
        vec3 slip = mix(vec3(0.018, 0.032, 0.034), vec3(0.07, 0.098, 0.102), plates.g);
        ALBEDO = mix(slip, vec3(0.52, 0.42, 0.24), smoothstep(0.91, 1.0, grain)) * (0.65 + fine.a * 0.54);
        EMISSION = rim * 0.72 + glow_tint * (0.24 + 0.87 * loose) * (broad_crack + 0.27 * fine_crack);
        ROUGHNESS = 0.38;
    }
    // A great deal of light comes up off the cloud deck. Without it every
    // sample of dry clay reads as the same dark silhouette against the sky.
    EMISSION += lifted * ALBEDO * (0.26 + 0.18 * max(0.0, -normal.y)) * (0.23 + 0.77 * facing);
    if (fired > 0.0) {
		// It hardens from the head down. The same bands that lie in the land run
		// straight through the pose regardless of how it was bent.
		float height = world.y - MODEL_MATRIX[3].y + 0.03 * plates.g;
		float band = smoothstep(0.72, 0.88, sin(height * 37.0 + sin(height * 9.0)));
		float dry = smoothstep(-0.16, 0.12, height - (1.0 - fired) * 2.1);
		ALBEDO = mix(dark, mix(vec3(0.08, 0.09, 0.10), pale, 0.22 + 0.60 * band), dry);
		EMISSION = rim * 0.48 + glow_tint * vein * (1.0 - dry) * 0.9;
		ROUGHNESS = 0.92;
	}
}

void light() {
	vec3 lit = LIGHT_COLOR * ATTENUATION / PI;
	if (LIGHT_IS_DIRECTIONAL) lit *= sun_here;
	float towards = dot(NORMAL, LIGHT);
	DIFFUSE_LIGHT += lit * clamp(towards, 0.0, 1.0);
	// Empty clay is so thin that the sun comes through it. So its own shadow does not count here, and it is brightest when one looks into the light.
	// It has to go a longer way through at the edges, which keeps the body round.
	float through = (1.0 - full) * (0.20 + 0.34 * clamp(-dot(VIEW, LIGHT), 0.0, 1.0)) * clamp(0.55 - 0.45 * towards, 0.0, 1.0) * mix(0.25, 1.0, clamp(dot(NORMAL, VIEW), 0.0, 1.0));
	DIFFUSE_LIGHT += LIGHT_COLOR / PI * (LIGHT_IS_DIRECTIONAL ? sun_here : ATTENUATION) * through * vec3(0.84, 1.0, 1.16);
	float a2 = ROUGHNESS * ROUGHNESS * ROUGHNESS * ROUGHNESS, n_h = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), d = n_h * n_h * (a2 - 1.0) + 1.0;
	SPECULAR_LIGHT += lit * mix(0.03, 0.045, full) * min(a2 / (4.0 * d * d), 12.0) * step(0.0, towards);
}
