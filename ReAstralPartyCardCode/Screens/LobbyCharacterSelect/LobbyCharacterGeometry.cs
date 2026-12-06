// 用途：集中计算选角网格、竖框取景和纵向拖动，避免界面布局影响原生选角与准备状态。
using System;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal readonly record struct LobbyPortraitFrame(float Scale, float X, float Y);
internal readonly record struct LobbySlotGrid(int Columns, int Rows);
internal readonly record struct LobbyCharacterActionButtonPositions(float PreviewX, float CropX, float ExportX);
internal readonly record struct LobbyCharacterArcBounds(float X, float Y, float Width, float Height);

internal static class LobbyCharacterGeometry
{
    /// <summary>按原版 1920×1080 选角画布缩放底部背景椭圆，保留其超出左右和下边界的裁切。</summary>
    internal static LobbyCharacterArcBounds BottomArcBounds(float width, float height) =>
        new(-140 * width / 1920f, 845 * height / 1080f, 2200 * width / 1920f, 426 * height / 1080f);

    internal static bool IsSingleplayerLobby(NetGameType type) => type == NetGameType.Singleplayer;

    internal static LobbyCharacterActionButtonPositions ActionButtonXPositions(float firstActionX, float buttonSize, float gap = 6) =>
        new(firstActionX + buttonSize + gap, firstActionX, firstActionX + (buttonSize + gap) * 2);

    /// <summary>仅在本机准备页预览或原生准备状态为真时显示队伍总览。</summary>
    internal static bool ShouldShowOverview(bool isReady, bool previewMode, bool previewAllowed) =>
        isReady || (previewAllowed && previewMode);

    /// <summary>预览时显示所有已选角色的取景；只决定画像可见性，不改变玩家准备状态。</summary>
    internal static bool ShouldShowPortrait(bool showOverview, bool hasCharacter, bool isReady, bool previewMode) =>
        showOverview && hasCharacter && (isReady || previewMode);

    internal static bool UseReadyHoverSkin(bool enabled, bool hovered, bool focused) =>
        enabled && (hovered || focused);

    /// <summary>角色记录只用于本地展示；额外难度模组不扩大头像角标的显示上限。</summary>
    internal static int AscensionBadge(int? highestUnlocked) => Math.Clamp(highestUnlocked ?? 0, 0, 10);

    /// <summary>四人以内保持原版四栏；扩容时平衡竖框比例、文字宽度和空格，所有玩家都参与布局。</summary>
    internal static LobbySlotGrid SlotGrid(int count, float width, float height, float gap = 18)
    {
        if (count <= 4) return new LobbySlotGrid(4, 1);
        var best = new LobbySlotGrid(count, 1);
        var bestScore = float.MaxValue;
        for (var columns = 1; columns <= count; columns++)
        {
            var rows = (count + columns - 1) / columns;
            var cellWidth = (width - gap * (columns - 1)) / columns;
            var cellHeight = (height - gap * (rows - 1)) / rows;
            if (cellWidth <= 0 || cellHeight <= 0) continue;
            var score = Math.Abs(MathF.Log(cellWidth / cellHeight / 0.6f))
                        + (columns * rows - count) * 0.15f
                        + Math.Max(0, 240 - cellWidth) / 120f
                        + Math.Max(0, 200 - cellHeight) / 120f;
            if (score >= bestScore) continue;
            bestScore = score;
            best = new LobbySlotGrid(columns, rows);
        }
        return best;
    }

    internal static int Columns(float width, float cellWidth, float gap) =>
        Math.Max(1, (int)MathF.Floor((Math.Max(0, width) + gap) / (cellWidth + gap)));

    internal static float ContentHeight(int count, int columns, float cellHeight, float gap) =>
        count <= 0 ? 0 : ((count - 1) / Math.Max(1, columns) + 1) * (cellHeight + gap) - gap;

    /// <summary>列表仍有未显示的下方内容时显示向下浏览按钮。</summary>
    internal static bool CanBrowseDown(float scrollOffset, float maximumScroll) =>
        maximumScroll > scrollOffset + 0.01f;

    /// <summary>向下浏览一页并将结果限制在列表可滚动范围内。</summary>
    internal static float NextBrowseOffset(float scrollOffset, float maximumScroll, float step) =>
        Math.Clamp(scrollOffset + Math.Max(0, step), 0, Math.Max(0, maximumScroll));

    /// <summary>以原生 1920×1080 画布右侧三分之一为取景中心，等比覆盖目标竖框。</summary>
    internal static LobbyPortraitFrame Portrait(float width, float height, float sourceWidth = 1920, float sourceHeight = 1080)
        => Portrait(width, height, LobbyPortraitCrop.Default, sourceWidth, sourceHeight);

    /// <summary>用角色独立的整型中心与缩放取景，始终等比覆盖窗口，避免拖动或缩小时露出空白。</summary>
    internal static LobbyPortraitFrame Portrait(float width, float height, LobbyPortraitCrop crop,
        float sourceWidth = 1920, float sourceHeight = 1080)
    {
        crop = crop.Normalize();
        var cover = Math.Max(width / sourceWidth, height / sourceHeight);
        var scale = Math.Max(cover, Math.Max(width / (sourceWidth / 3f), height / sourceHeight)
                                    * crop.Zoom / LobbyPortraitCrop.Units);
        var x = Math.Clamp(width / 2f - sourceWidth * crop.X / LobbyPortraitCrop.Units * scale, width - sourceWidth * scale, 0);
        var y = Math.Clamp(height / 2f - sourceHeight * crop.Y / LobbyPortraitCrop.Units * scale, height - sourceHeight * scale, 0);
        return new LobbyPortraitFrame(scale, x, y);
    }

    /// <summary>以当前有效裁剪中心计算拖动结果，边缘夹取后不会积累看不见的拖动距离。</summary>
    internal static LobbyPortraitCrop Pan(LobbyPortraitCrop crop, float dx, float dy, float width, float height,
        float sourceWidth, float sourceHeight)
    {
        var frame = Portrait(width, height, crop, sourceWidth, sourceHeight);
        var x = Math.Clamp(frame.X + dx, width - sourceWidth * frame.Scale, 0);
        var y = Math.Clamp(frame.Y + dy, height - sourceHeight * frame.Scale, 0);
        return new LobbyPortraitCrop((int)MathF.Round((width / 2 - x) / (sourceWidth * frame.Scale) * LobbyPortraitCrop.Units),
            (int)MathF.Round((height / 2 - y) / (sourceHeight * frame.Scale) * LobbyPortraitCrop.Units), crop.Zoom).Normalize();
    }
}

internal sealed class LobbyCharacterDrag
{
    private bool _active;
    private bool _dragging;
    private float _startY;
    private float _startScroll;
    internal float ScrollOffset { get; private set; }

    internal void Begin(float y, float scroll)
    {
        _active = true;
        _dragging = false;
        _startY = y;
        _startScroll = scroll;
        ScrollOffset = scroll;
    }

    internal bool Move(float y, float maximum)
    {
        if (!_active) return false;
        _dragging |= Math.Abs(y - _startY) >= 12;
        if (_dragging) ScrollOffset = Math.Clamp(_startScroll + _startY - y, 0, Math.Max(0, maximum));
        return _dragging;
    }

    internal bool End()
    {
        var dragged = _active && _dragging;
        Cancel();
        return dragged;
    }

    internal void Cancel()
    {
        _active = false;
        _dragging = false;
    }
}
