# 文件用途：绘制本批原生矩形与椭圆，尺寸随属性时间线重绘。
# 作者：待填写。
# 修改记录：2026-12-04，仅实现拼点组件直接使用的基础图形。
extends Control

@export var shape_kind: String = "rect"
@export var fill_color: Color = Color.TRANSPARENT
@export var border_color: Color = Color.WHITE
@export var border_width: float = 0.0

# 功能：绑定尺寸变化后的重绘。入参：无。出参：无。异常：无。
func _ready() -> void:
    resized.connect(queue_redraw)

# 功能：按当前尺寸绘制原始图形。入参：无。出参：无。异常：无，空尺寸跳过。
func _draw() -> void:
    if size.x <= 0.0 or size.y <= 0.0:
        return
    if shape_kind == "rect":
        draw_rect(Rect2(Vector2.ZERO, size), fill_color)
        if border_width > 0.0:
            draw_rect(Rect2(Vector2.ZERO, size), border_color, false, border_width)
        return
    if shape_kind == "ellipse":
        var points = PackedVector2Array()
        for index in range(65):
            var angle = TAU * float(index) / 64.0
            points.append(size * 0.5 + Vector2(cos(angle), sin(angle)) * size * 0.5)
        if fill_color.a > 0.0:
            draw_colored_polygon(points, fill_color)
        if border_width > 0.0:
            draw_polyline(points, border_color, border_width, true)
