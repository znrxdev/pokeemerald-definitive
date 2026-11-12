shader_type canvas_item;
render_mode unshaded;

uniform int coefficient = 0;

void fragment() {
    if (coefficient > 0) {
        vec3 rgb5 = floor(round(COLOR.rgb * 255.0) / 8.0);
        rgb5 = floor(rgb5 * float(16 - coefficient) / 16.0);
        COLOR.rgb = (rgb5 * 8.0 + floor(rgb5 / 4.0)) / 255.0;
    }
}
