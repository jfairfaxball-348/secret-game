shader_type sky;
#include "look.gdshaderinc"
#include "sky.gdshaderinc"

void sky() {
	COLOR = sky_at(EYEDIR);
}
