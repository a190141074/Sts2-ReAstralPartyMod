// 用途：读取原 hp02_TMP 图集的 alpha 距离场，显示透明背景、黑色轮廓和白色字面。
shader_type canvas_item;
render_mode unshaded;

uniform float face_threshold : hint_range(0.0, 1.0) = 0.5;
uniform float outline_width : hint_range(0.0, 0.4) = 0.15;
varying vec4 vertex_tint;

void vertex() {
    vertex_tint = COLOR;
}

void fragment() {
    float distance_value = texture(TEXTURE, UV).a;
    float smoothing = max(fwidth(distance_value), 0.004);
    float face = smoothstep(face_threshold - smoothing, face_threshold + smoothing, distance_value);
    float coverage = smoothstep(face_threshold - outline_width - smoothing, face_threshold - outline_width + smoothing, distance_value);
    COLOR = vec4(vec3(face), coverage) * vertex_tint;
}
