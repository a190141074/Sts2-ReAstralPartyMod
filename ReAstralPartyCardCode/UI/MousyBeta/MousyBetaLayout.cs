// 用途：计算可移动图标及相邻菜单的缩放、窗口边界和控件避让。
// 作者：待填写。
// 修改记录：2026-11-06，入口移至能量球旁、移除冗余提示，附魔三选一使用统一局部布局。
// 历史记录：2026-11-06，将固定底部布局替换为图标旁浮动菜单。
using Godot;
namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal readonly record struct MousyBetaMenuLayout(Vector2 Position, Vector2 Size, float Scale, int Columns);

internal static class MousyBetaLayout
{
    internal const float ButtonSize = 80;
    internal const float DragThreshold = 10;
    private const float Gap = 12;

    /// <summary>计算能量球右侧的位置。入参为能量球可见区域，返回垂直居中的坐标，不主动抛出异常。</summary>
    internal static Vector2 DefaultPosition(Rect2 energy) => new(energy.End.X + Gap,
        energy.Position.Y + (energy.Size.Y - ButtonSize) / 2);

    /// <summary>限制图标并避开固定控件。入参为位置、界面尺寸和障碍，返回坐标，不主动抛出异常。</summary>
    internal static Vector2 ClampIcon(Vector2 position, Vector2 bounds, IReadOnlyList<Rect2> obstacles) =>
        Fit(position, new Vector2(ButtonSize, ButtonSize), bounds, obstacles);

    /// <summary>计算图标旁菜单。入参为图标位置、界面尺寸和障碍，返回布局；无效尺寸抛出参数异常。</summary>
    internal static MousyBetaMenuLayout Calculate(Vector2 icon, Vector2 bounds, IReadOnlyList<Rect2> obstacles)
    {
        if (bounds.X <= 0 || bounds.Y <= 0) throw new ArgumentOutOfRangeException(nameof(bounds));
        var leftSpace = Math.Max(0, icon.X - Gap);
        var rightSpace = Math.Max(0, bounds.X - icon.X - ButtonSize - Gap);
        var available = Math.Max(leftSpace, rightSpace);
        var columns = available >= 664 ? 6 : 3;
        var size = new Vector2(columns == 6 ? 664 : 344, columns == 6 ? 71 : 134);
        var scale = Math.Min(1, Math.Min(Math.Max(available, 1) / size.X, bounds.Y / size.Y));
        var drawn = size * scale;
        var left = leftSpace >= drawn.X ? icon.X - Gap - drawn.X : icon.X + ButtonSize + Gap;
        var position = Fit(new Vector2(left, icon.Y + ButtonSize / 2 - drawn.Y / 2), drawn, bounds,
            obstacles.Append(new Rect2(icon, new Vector2(ButtonSize, ButtonSize))).ToArray());
        return new MousyBetaMenuLayout(position, size, scale, columns);
    }

    /// <summary>在窗口内选择与障碍不相交的最近位置。入参为位置、尺寸、边界和障碍，返回位置，不主动抛出异常。</summary>
    private static Vector2 Fit(Vector2 position, Vector2 size, Vector2 bounds, IReadOnlyList<Rect2> obstacles)
    {
        position = Clamp(position, size, bounds);
        for (var pass = 0; pass < 8; pass++)
        {
            var collision = obstacles.FirstOrDefault(o => new Rect2(position, size).Intersects(o.Grow(Gap)));
            if (collision.Size == Vector2.Zero) break;
            var block = collision.Grow(Gap);
            var candidates = new[]
            {
                new Vector2(position.X, block.Position.Y - size.Y), new Vector2(position.X, block.End.Y),
                new Vector2(block.Position.X - size.X, position.Y), new Vector2(block.End.X, position.Y)
            }.Select(p => Clamp(p, size, bounds)).Distinct().ToArray();
            var clear = candidates.Where(p => !obstacles.Any(o => new Rect2(p, size).Intersects(o.Grow(Gap)))).ToArray();
            if (clear.Length == 0) break;
            position = clear.OrderBy(p => p.DistanceSquaredTo(position)).First();
        }
        return position;
    }

    /// <summary>限制左上角坐标。入参为位置、尺寸和界面边界，返回坐标，不主动抛出异常。</summary>
    private static Vector2 Clamp(Vector2 position, Vector2 size, Vector2 bounds) => new(
        Math.Clamp(position.X, 0, Math.Max(0, bounds.X - size.X)),
        Math.Clamp(position.Y, 0, Math.Max(0, bounds.Y - size.Y)));
}
