// 用途：只替换原生准备／取消准备按钮的显示内容，输入、热键和开局命令仍由原生按钮执行。
// 约束：确认与取消共用右下角热区，沿用原生按钮的启用状态、输入和滑入滑出，不增加准备状态。
using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterReadySkin : Control
{
    internal const float Width = 272;
    private const float Height = 306;
    private const string SkinName = "ReAstralPartyMod_LobbyReadySkin";
    private readonly List<(CanvasItem Node, bool Visible)> _originalVisibility = [];
    private readonly Texture2D _normal;
    private readonly Texture2D _hover;
    private readonly Texture2D _cancelNormal;
    private readonly Texture2D _cancelHover;
    private readonly TextureRect _art;
    private readonly Label _title;
    private readonly string _textKey;
    private NButton? _button;
    private NCharacterSelectScreen? _screen;
    private TextureRect? _nativeImage;
    private Color _originalImageColor;
    private Vector2 _originalSize;
    private Vector2 _originalOffset;
    private Vector2 _originalShowPosition;
    private Vector2 _originalHidePosition;
    private bool _applied;
    private bool _wasEnabled;
    private bool _hovered;

    private LobbyCharacterReadySkin(string textKey)
    {
        Name = SkinName;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        _textKey = textKey;
        _normal = LobbyCharacterTheme.Texture("confirm_normal")
                  ?? throw new InvalidOperationException("准备按钮的星引擎原版贴图缺失。");
        _hover = LobbyCharacterTheme.Texture("confirm_hover")
                 ?? throw new InvalidOperationException("准备按钮的星引擎原版悬停贴图缺失。");
        _cancelNormal = LobbyCharacterTheme.Texture("confirm_cancel_normal");
        _cancelHover = LobbyCharacterTheme.Texture("confirm_cancel_hover");
        _art = LobbyCharacterTheme.Image("ReadyArt", "confirm_normal");
        _art.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        AddChild(_art);
        _title = LobbyCharacterTheme.Text("ReadyTitle", "", 25, Colors.Black);
        _title.AddThemeConstantOverride("outline_size", 0);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.ClipText = true;
        AddChild(_title);
        RefreshText();
    }

    /// <summary>只为原生确认和取消准备按钮安装显示层，不建立任何代理输入或重复回调。</summary>
    internal static void Attach(NCharacterSelectScreen screen)
    {
        Install(screen, screen.GetNode<NButton>("ConfirmButton"), "confirm");
        Install(screen, screen.GetNode<NButton>("UnreadyButton"), "cancel");
    }

    private static void Install(NCharacterSelectScreen screen, NButton button, string textKey)
    {
        var image = button.GetNode<TextureRect>("Image");
        var existing = image.GetNodeOrNull<LobbyCharacterReadySkin>(SkinName);
        if (existing is { _applied: true })
        {
            existing.RefreshText();
            return;
        }
        LobbyCharacterReadySkin? skin = null;
        try
        {
            // 资源全部成功加载后才隐藏原图，资源缺失时仍可使用原生准备按钮。
            skin = new LobbyCharacterReadySkin(textKey)
            {
                _button = button, _screen = screen, _nativeImage = image, _originalImageColor = image.SelfModulate,
                _originalSize = button.Size, _originalOffset = button.Get("_posOffset").AsVector2(),
                _originalShowPosition = button.Get("_showPos").AsVector2(),
                _originalHidePosition = button.Get("_hidePos").AsVector2()
            };
            foreach (var path in new[] { "Shadow", "Outline", "Image/Icon" })
            {
                var node = button.GetNode<CanvasItem>(path);
                skin._originalVisibility.Add((node, node.Visible));
            }
            if (existing != null)
            {
                image.RemoveChild(existing);
                existing.QueueFree();
            }
            image.AddChild(skin);
            // 原生手柄图标继续绘制在皮肤上方，原 Icon 只保留节点与原生引用。
            image.MoveChild(skin, 0);
            skin._applied = true;
            button.MouseEntered += skin.OnMouseEntered;
            button.MouseExited += skin.OnMouseExited;
            image.SelfModulate = Colors.Transparent;
            foreach (var (node, _) in skin._originalVisibility) node.Visible = false;
            skin.RefreshVisuals();
        }
        catch (Exception exception)
        {
            skin?.Restore();
            MainFile.Logger.Warn($"[LobbyCharacterSelect] 准备按钮换肤失败，保留原生外观：{exception.Message}");
        }
    }

    /// <summary>读取原生焦点与启用状态更新贴图；原生按压颜色和缩放由父节点自然传入。</summary>
    public override void _Process(double delta) => RefreshVisuals();

    private void RefreshVisuals()
    {
        if (!_applied || !GodotObject.IsInstanceValid(_button) || !GodotObject.IsInstanceValid(_nativeImage)) return;
        RefreshButtonLayout();
        var enabled = _button!.IsEnabled;
        // 原生准备后禁用确认并启用取消；不绘制禁用按钮，避免留下无法点击的黑色确认区。
        Visible = enabled;
        if (enabled != _wasEnabled)
        {
            _wasEnabled = enabled;
            RefreshText();
        }
        Position = -_nativeImage!.Position;
        Size = _button.Size;
        _art.Position = Vector2.Zero;
        _art.Size = Size;
        var focused = _button.Get(NClickableControl.PropertyName.IsFocused).AsBool();
        var hovered = LobbyCharacterGeometry.UseReadyHoverSkin(enabled, _hovered, focused);
        _art.Texture = _textKey == "cancel"
            ? hovered ? _cancelHover : _cancelNormal
            : hovered ? _hover : _normal;
        var scale = Size.X / Width;
        _title.AddThemeFontSizeOverride("font_size", (int)(32 * scale));
        _title.Position = new Vector2(76, Height - 65) * scale;
        _title.Size = new Vector2(Width - 84, 50) * scale;
    }

    /// <summary>只调整原生按钮的展示终点；两类原生按钮继续自行处理热键、禁用及动画。
    /// 原生窗口回调会重算缓存，因此在下一帧核对，不能每帧重启 Tween。
    /// </summary>
    private void RefreshButtonLayout()
    {
        if (!GodotObject.IsInstanceValid(_screen) || _screen!.Size.X <= 0 || _screen.Size.Y <= 0) return;
        var scale = Math.Max(0.1f, Math.Min(_screen.Size.X / 1920f, _screen.Size.Y / 1080f));
        var size = new Vector2(Width, Height) * scale;
        var show = _screen.Size - size;
        var hide = new Vector2(_screen.Size.X + 16 * scale, show.Y);
        // 当前 NBackButton 的 Tween 使用 global_position，NConfirmButton 使用局部 position。
        var showCache = _button is NBackButton ? _screen.GetGlobalTransform() * show : show;
        var hideCache = _button is NBackButton ? _screen.GetGlobalTransform() * hide : hide;
        if (_button!.Size.IsEqualApprox(size) && _button.Get("_showPos").AsVector2().IsEqualApprox(showCache) &&
            _button.Get("_hidePos").AsVector2().IsEqualApprox(hideCache)) return;
        if (_button.Get("_moveTween").AsGodotObject() is Tween move) move.Kill();
        _button.Size = size;
        _button.Set("_showPos", showCache);
        _button.Set("_hidePos", hideCache);
        _button.Position = _button.IsEnabled ? show : hide;
    }

    private void RefreshText() => _title.Text = LobbyCharacterSlot.Localize(_textKey);

    private void OnMouseEntered() => _hovered = true;
    private void OnMouseExited() => _hovered = false;

    public override void _Notification(int what)
    {
        if (_applied && what == NotificationVisibilityChanged && IsVisibleInTree()) RefreshText();
    }

    /// <summary>恢复同一原生实例的显示属性，不更改其焦点、启用状态或热键绑定。</summary>
    internal void Restore(bool removeNode = true)
    {
        if (_applied)
        {
            _applied = false;
            Hide();
            if (GodotObject.IsInstanceValid(_nativeImage)) _nativeImage!.SelfModulate = _originalImageColor;
            if (GodotObject.IsInstanceValid(_button))
            {
                _button!.MouseEntered -= OnMouseEntered;
                _button.MouseExited -= OnMouseExited;
            }
            foreach (var (node, visible) in _originalVisibility)
                if (GodotObject.IsInstanceValid(node)) node.Visible = visible;
            if (GodotObject.IsInstanceValid(_button))
            {
                if (_button!.Get("_moveTween").AsGodotObject() is Tween move) move.Kill();
                _button.Size = _originalSize;
                _button.Set("_posOffset", _originalOffset);
                _button.Set("_showPos", _originalShowPosition);
                _button.Set("_hidePos", _originalHidePosition);
                if (_button.IsInsideTree() && GodotObject.IsInstanceValid(_screen) && !_screen!.IsQueuedForDeletion())
                    _button.Call("OnWindowChange");
            }
        }
        if (removeNode && GodotObject.IsInstanceValid(this))
        {
            GetParent()?.RemoveChild(this);
            QueueFree();
        }
    }

    public override void _ExitTree() => Restore(false);
}
