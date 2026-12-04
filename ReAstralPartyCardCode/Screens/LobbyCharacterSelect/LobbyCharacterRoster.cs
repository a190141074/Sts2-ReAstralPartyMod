// 用途：把原生选角按钮布置为单排可视的纵向网格，保留原生选择、解锁和焦点行为。
// 鼠标按下先由本组件接管，松开且未拖动时才交回原生选择，避免 FocusEntered 在拖动前误选。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Saves;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterRoster : Control
{
    private const float CellWidth = 100;
    private const float CellHeight = 148;
    private const float Gap = 16;
    private const float Padding = 8;
    private const float BrowseButtonSize = 72;
    private static readonly FieldInfo ButtonContainerField = typeof(NCharacterSelectScreen)
        .GetField("_charButtonContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private readonly LobbyCharacterDrag _drag = new();
    private readonly Dictionary<NCharacterSelectButton, Action> _focusHandlers = new();
    private readonly Dictionary<NCharacterSelectButton, Label> _names = new();
    private readonly Dictionary<NCharacterSelectButton, Control> _ranks = new();
    private readonly Button _browseDown = new()
    {
        Name = "AstralRosterBrowseDown", FocusMode = FocusModeEnum.None, Text = "", Visible = false
    };
    private NCharacterSelectScreen? _screen;
    private Control? _clip;
    private GridContainer? _grid;
    private ColorRect? _scrollTrack;
    private ColorRect? _scrollThumb;
    private NCharacterSelectButton? _pressedButton;
    private bool _pointerPressed;
    private bool _watchingSize;
    private float _scroll;
    private float _maximumScroll;
    private int _columns = 1;

    /// <summary>在原生按钮构造后接入网格；按钮继续作为原生字段所指容器的直接子节点。</summary>
    internal void Attach(NCharacterSelectScreen screen)
    {
        if (_screen != null) return;
        _screen = screen;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        _browseDown.TooltipText = LobbyCharacterTheme.Localize("browse_down");
        _browseDown.AddThemeStyleboxOverride("normal", BrowseButtonStyle(new Color(0.035f, 0.045f, 0.07f, 0.94f)));
        _browseDown.AddThemeStyleboxOverride("hover", BrowseButtonStyle(new Color(0.12f, 0.19f, 0.25f, 0.98f)));
        _browseDown.AddThemeStyleboxOverride("pressed", BrowseButtonStyle(new Color(0.02f, 0.11f, 0.17f, 1)));
        _browseDown.Pressed += BrowseDownOneRow;
        AddChild(_browseDown);
        _browseDown.AddChild(BrowseArrowLayer("BrowseArrowShadow", 1.38f, new Color(0.01f, 0.02f, 0.04f)));
        _browseDown.AddChild(BrowseArrowLayer("BrowseArrowOutline", 1.17f, Colors.White));
        _browseDown.AddChild(BrowseArrowLayer("BrowseArrow", 1, new Color(0.05f, 0.9f, 1)));
        var original = screen.GetNode<Control>("CharSelectButtons/ButtonContainer");
        _clip = original.GetParent<Control>();
        var index = original.GetIndex();
        _grid = new GridContainer { Name = original.Name, MouseFilter = MouseFilterEnum.Pass };
        _grid.AddThemeConstantOverride("h_separation", (int)Gap);
        _grid.AddThemeConstantOverride("v_separation", (int)Gap);
        _clip.RemoveChild(original);
        _clip.AddChild(_grid);
        _clip.MoveChild(_grid, index);
        foreach (var child in original.GetChildren()) child.Reparent(_grid, false);
        // 原生开屏、禁用和远端标记都直接枚举此字段，不能只改视觉父节点。
        ButtonContainerField.SetValue(screen, _grid);
        original.QueueFree();
        _clip.ClipContents = true;
        _clip.SetAnchorsPreset(LayoutPreset.TopLeft);
        _scrollTrack = new ColorRect
        {
            Name = "AstralRosterScrollTrack", Color = new Color(0, 0, 0, 0.38f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _scrollThumb = new ColorRect
        {
            Name = "AstralRosterScrollThumb", Color = new Color(0.92f, 0.76f, 0.34f, 0.9f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _clip.AddChild(_scrollTrack);
        _clip.AddChild(_scrollThumb);
        WatchSize();
        RefreshLayout();
    }

    /// <summary>只读取原生按钮状态并重排显示，不写入角色或准备状态。</summary>
    internal void RefreshLayout()
    {
        if (!GodotObject.IsInstanceValid(_screen) || !GodotObject.IsInstanceValid(_grid) ||
            !GodotObject.IsInstanceValid(_clip)) return;
        WatchSize();
        var size = _screen!.Size;
        if (size.X <= 0 || size.Y <= 0) return;
        var scale = Math.Max(0.1f, Math.Min(size.X / 1920f, size.Y / 1080f));
        // 按钮圆形下半部藏在视口外，底边只露出黑色半圆与完整向下箭头。
        _browseDown.Position = new Vector2(10 * scale, size.Y - (BrowseButtonSize / 2) * scale);
        _browseDown.Size = Vector2.One * BrowseButtonSize;
        _browseDown.Scale = Vector2.One * scale;
        _clip!.Position = new Vector2(170 * scale, size.Y - 206 * scale);
        _clip.Scale = Vector2.One * scale;
        _clip.Size = new Vector2(Math.Max(CellWidth + Padding * 2, size.X / scale - 170 - LobbyCharacterReadySkin.Width - 24),
            CellHeight + Padding * 2);
        var buttons = Buttons();
        foreach (var button in buttons)
        {
            if (!_focusHandlers.ContainsKey(button))
            {
                Action handler = () => Reveal(button);
                _focusHandlers.Add(button, handler);
                button.FocusEntered += handler;
            }
            RefreshName(button);
            RefreshRank(button);
        }
        var visible = buttons.Where(static button => button.Visible).ToArray();
        _columns = Math.Min(Math.Max(1, visible.Length),
            LobbyCharacterGeometry.Columns(_clip.Size.X - Padding * 2, CellWidth, Gap));
        var width = _columns * (CellWidth + Gap) - Gap;
        var height = LobbyCharacterGeometry.ContentHeight(visible.Length, _columns, CellHeight, Gap);
        _grid!.Columns = _columns;
        _grid.CustomMinimumSize = new Vector2(width, height);
        _grid.Size = new Vector2(width, height);
        _grid.Position = new Vector2((_clip.Size.X - width) / 2, Padding - _scroll);
        _grid.QueueSort();
        _maximumScroll = Math.Max(0, height - CellHeight);
        SetScroll(_scroll);
        for (var i = 0; i < visible.Length; i++)
        {
            visible[i].FocusNeighborLeft = visible[(i + visible.Length - 1) % visible.Length].GetPath();
            visible[i].FocusNeighborRight = visible[(i + 1) % visible.Length].GetPath();
            visible[i].FocusNeighborTop = visible[i >= _columns ? i - _columns : i].GetPath();
            var nextRowExists = (i / _columns + 1) * _columns < visible.Length;
            visible[i].FocusNeighborBottom = visible[nextRowExists ? Math.Min(visible.Length - 1, i + _columns) : i].GetPath();
        }
        if (!_pointerPressed)
        {
            var focused = visible.FirstOrDefault(static button => button.HasFocus());
            if (focused != null) Reveal(focused);
        }
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (_clip == null || !GodotObject.IsInstanceValid(_clip) || !IsVisibleInTree() ||
            !_clip.IsVisibleInTree() || NModalContainer.Instance?.OpenModal != null ||
            _screen == null || !ActiveScreenContext.Instance.IsCurrent(_screen))
        {
            CancelDrag();
            return;
        }
        if (inputEvent is InputEventMouseButton mouse)
        {
            var point = _clip.GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
            var inside = new Rect2(Vector2.Zero, _clip.Size).HasPoint(point);
            // _Input 先于 GUI 分发；只在鼠标实际命中角色栏时开始手势，给上方 Mod 菜单保留输入。
            var hovered = GetViewport().GuiGetHoveredControl();
            var ownsPointer = hovered != null && (hovered == _clip || _clip.IsAncestorOf(hovered));
            if (inside && ownsPointer && mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                SetScroll(_scroll + (mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1) * (CellHeight + Gap));
                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.Left)
            {
                if (mouse.Pressed && inside && ownsPointer)
                {
                    _pointerPressed = true;
                    _pressedButton = HitButton(mouse.Position);
                    _drag.Begin(point.Y, _scroll);
                    GetViewport().SetInputAsHandled();
                }
                else if (!mouse.Pressed && _pointerPressed)
                {
                    var dragged = _drag.End();
                    var button = _pressedButton;
                    _pointerPressed = false;
                    _pressedButton = null;
                    if (!dragged && inside && ownsPointer && button != null && GodotObject.IsInstanceValid(button) &&
                        button.IsEnabled && HitButton(mouse.Position) == button)
                    {
                        button.GrabFocus();
                        button.Select();
                    }
                    GetViewport().SetInputAsHandled();
                }
            }
        }
        else if (inputEvent is InputEventMouseMotion motion && _pointerPressed)
        {
            var y = (_clip.GetGlobalTransformWithCanvas().AffineInverse() * motion.Position).Y;
            if (_drag.Move(y, _maximumScroll)) SetScroll(_drag.ScrollOffset);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) CancelDrag();
    }

    public override void _EnterTree()
    {
        if (_screen != null) Callable.From(RefreshLayout).CallDeferred();
    }

    public override void _ExitTree()
    {
        CancelDrag();
        if (_watchingSize && GodotObject.IsInstanceValid(_screen)) _screen!.Resized -= RefreshLayout;
        _watchingSize = false;
        foreach (var pair in _focusHandlers)
            if (GodotObject.IsInstanceValid(pair.Key)) pair.Key.FocusEntered -= pair.Value;
        _focusHandlers.Clear();
    }

    private void WatchSize()
    {
        if (_watchingSize || _screen == null) return;
        _screen.Resized += RefreshLayout;
        _watchingSize = true;
    }

    private NCharacterSelectButton[] Buttons() => _grid!.GetChildren().OfType<NCharacterSelectButton>().ToArray();

    private NCharacterSelectButton? HitButton(Vector2 point) => Buttons().FirstOrDefault(button =>
        button.Visible && new Rect2(Vector2.Zero, button.Size).HasPoint(
            button.GetGlobalTransformWithCanvas().AffineInverse() * point));

    private void Reveal(NCharacterSelectButton button)
    {
        if (_pointerPressed || _grid == null || !GodotObject.IsInstanceValid(button)) return;
        var visible = Buttons().Where(static item => item.Visible).ToArray();
        var index = Array.IndexOf(visible, button);
        if (index < 0) return;
        var top = index / _columns * (CellHeight + Gap);
        if (top < _scroll) SetScroll(top);
        else if (top + CellHeight > _scroll + CellHeight) SetScroll(top);
    }

    private void SetScroll(float scroll)
    {
        _scroll = Math.Clamp(scroll, 0, _maximumScroll);
        _browseDown.Visible = LobbyCharacterGeometry.CanBrowseDown(_scroll, _maximumScroll);
        if (_grid == null || _clip == null || _scrollTrack == null || _scrollThumb == null) return;
        _grid.Position = new Vector2(_grid.Position.X, Padding - _scroll);
        var visible = _maximumScroll > 0;
        _scrollTrack.Visible = visible;
        _scrollThumb.Visible = visible;
        if (!visible) return;
        var height = CellHeight * CellHeight / (_maximumScroll + CellHeight);
        _scrollTrack.Position = new Vector2(_clip.Size.X - 4, Padding);
        _scrollTrack.Size = new Vector2(3, CellHeight);
        _scrollThumb.Position = new Vector2(_clip.Size.X - 4, Padding +
            (CellHeight - height) * _scroll / _maximumScroll);
        _scrollThumb.Size = new Vector2(3, height);
    }

    private void BrowseDownOneRow() =>
        SetScroll(LobbyCharacterGeometry.NextBrowseOffset(_scroll, _maximumScroll, CellHeight + Gap));

    private static StyleBoxFlat BrowseButtonStyle(Color background) => new()
    {
        BgColor = background, BorderColor = new Color(0.02f, 0.9f, 1),
        BorderWidthTop = 3, BorderWidthRight = 3, BorderWidthBottom = 3, BorderWidthLeft = 3,
        CornerRadiusTopLeft = 34, CornerRadiusTopRight = 34,
        CornerRadiusBottomRight = 34, CornerRadiusBottomLeft = 34
    };

    private static Polygon2D BrowseArrowLayer(string name, float scale, Color color) => new()
    {
        Name = name, Position = new Vector2(BrowseButtonSize / 2, 20), Scale = Vector2.One * scale, Color = color,
        Polygon =
        [
            new Vector2(-6, -22), new Vector2(6, -22), new Vector2(6, 2),
            new Vector2(19, 2), new Vector2(0, 24), new Vector2(-19, 2), new Vector2(-6, 2)
        ]
    };

    private void CancelDrag()
    {
        _pointerPressed = false;
        _pressedButton = null;
        _drag.Cancel();
    }

    private void RefreshName(NCharacterSelectButton button)
    {
        // 随机按钮到原生 OnSubmenuOpened 才初始化角色，首次挂载时不提前读取模型。
        if (button.Character == null) return;
        if (!_names.TryGetValue(button, out var label))
        {
            var band = new ColorRect
            {
                Name = "AstralCharacterNameBand", Position = new Vector2(4, 122), Size = new Vector2(92, 24),
                Color = new Color(0.025f, 0.025f, 0.04f, 0.88f), MouseFilter = MouseFilterEnum.Ignore
            };
            button.AddChild(band);
            label = new Label
            {
                Name = "AstralCharacterName", Position = new Vector2(3, 122), Size = new Vector2(94, 24),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                ClipText = true, MouseFilter = MouseFilterEnum.Ignore
            };
            label.AddThemeColorOverride("font_color", Colors.White);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            label.AddThemeConstantOverride("outline_size", 3);
            label.AddThemeFontOverride("font", LobbyCharacterTheme.PartyFont);
            button.AddChild(label);
            _names.Add(button, label);
        }
        label.Text = button.IsLocked
            ? new LocString("main_menu_ui", "CHARACTER_SELECT.locked.title").GetFormattedText()
            : new LocString("characters", button.Character.CharacterSelectTitle).GetFormattedText();
        var font = label.GetThemeFont("font");
        var fontSize = 18;
        while (fontSize > 10 && font.GetStringSize(label.Text, HorizontalAlignment.Left, -1, fontSize).X > 90)
            fontSize--;
        label.AddThemeFontSizeOverride("font_size", fontSize);
    }

    /// <summary>只读本机每角色进度，不创建存档条目，也不使用全角色共享的多人难度上限。</summary>
    private void RefreshRank(NCharacterSelectButton button)
    {
        if (button.Character == null) return;
        if (!_ranks.TryGetValue(button, out var badge))
        {
            badge = LobbyCharacterTheme.Image("AscensionBadge", "rank");
            badge.Position = new Vector2(-2, -5);
            badge.Size = new Vector2(42, 42);
            var number = LobbyCharacterTheme.Text("AscensionNumber", "", 29, Colors.White);
            number.Size = badge.Size;
            badge.AddChild(number);
            button.AddChild(badge);
            _ranks.Add(button, badge);
        }
        badge.Visible = !button.IsLocked && !button.IsRandom;
        if (!badge.Visible) return;
        var highest = SaveManager.Instance.Progress.GetStatsForCharacter(button.Character.Id)?.MaxAscension;
        var level = LobbyCharacterGeometry.AscensionBadge(highest);
        var label = badge.GetChild<Label>(0);
        label.Text = level.ToString();
        label.AddThemeFontSizeOverride("font_size", level == 10 ? 25 : 29);
    }
}
