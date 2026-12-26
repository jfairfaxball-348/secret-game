shader_type sky;

void sky() {
	float height = EYEDIR.y;
	vec3 deep = vec3(0.020, 0.055, 0.070), mist = vec3(0.40, 0.47, 0.46), high = vec3(0.10, 0.20, 0.235);
	vec3 colour = height > 0.0 ? mix(mist, high, pow(height, 0.55)) : mix(mist, deep, pow(-height, 0.5));
	if (LIGHT0_ENABLED) {
		float towards = max(dot(EYEDIR, LIGHT0_DIRECTION), 0.0);
		colour += LIGHT0_COLOR * (0.35 * pow(towards, 24.0) + 6.0 * smoothstep(0.9990, 0.9996, towards));
	}
	COLOR = colour;
}
