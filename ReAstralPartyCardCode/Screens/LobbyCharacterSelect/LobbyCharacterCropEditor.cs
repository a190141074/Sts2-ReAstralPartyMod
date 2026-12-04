// 用途：在当前角色的本机预览框中拖动和缩放取景，变更交给独立展示同步链。
// 输入只走原生 GUI 命中；上层模态和阻塞屏打开时结束手势，退出不留下背景实例。
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterCropEditor : Control
{
    private readonly TextureButton _toggle = new()
    {
        Name = "AdjustPortrait", IgnoreTextureSize = true,
        StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered, ToggleMode = true
    };
    private readonly TextureButton _previewToggle = new()
    {
        Name = "PreviewPrepareLayout", IgnoreTextureSize = true,
        StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered, ToggleMode = true
    };
    private readonly TextureButton _export = new()
    {
        Name = "ExportPortraitProfile", IgnoreTextureSize = true,
        StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered
    };
    private readonly LobbyCharacterPortrait _preview = new() { Visible = false };
    private readonly Panel _surface = new() { Name = "CropDragSurface", Visible = false, MouseFilter = MouseFilterEnum.Stop };
    private readonly Label _hint = new() { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
    private NCharacterSelectScreen? _screen;
    private Control? _template;
    private CharacterModel? _character;
    private LobbyCharacterPortrait? _target;
    private LobbyPortraitCrop _crop = LobbyPortraitCrop.Default;
    private LobbyPortraitCrop _defaultCrop = LobbyPortraitCrop.Default;
    private Vector2 _lastPointer;
    private bool _dragging;
    private bool _editing;
    private bool _previewMode;
    private bool _previewAllowed;
    private double _saveDelay;
    internal Action<LobbyPortraitCrop>? CropChanged { get; set; }
    internal Action<string, LobbyPortraitCrop>? EditCommitted { get; set; }
    internal Action<bool>? PreviewModeChanged { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_preview);
        AddChild(_surface);
        AddChild(_toggle);
        AddChild(_previewToggle);
        AddChild(_export);
        AddChild(_hint);
        AddIconBackground(_toggle);
        AddIconBackground(_previewToggle);
        AddIconBackground(_export);
        _toggle.TextureNormal = LobbyCharacterTheme.Texture("adjust_view");
        _toggle.TooltipText = LobbyCharacterTheme.Localize("adjust");
        _previewToggle.TextureNormal = LobbyCharacterTheme.Texture("preview_layout");
        _previewToggle.TextureHover = _previewToggle.TextureNormal;
        _previewToggle.TooltipText = LobbyCharacterTheme.Localize("preview");
        _export.TextureNormal = LobbyCharacterTheme.Texture("export_profile");
        _export.TextureHover = _export.TextureNormal;
        _export.TooltipText = LobbyCharacterTheme.Localize("export");
        _export.Pressed += ExportProfile;
        _toggle.Toggled += value =>
        {
            if (!CanInteract()) { _toggle.SetPressedNoSignal(_editing); return; }
            _editing = value;
            Commit();
            UpdateVisibility();
        };
        _previewToggle.Toggled += value =>
        {
            if (!CanInteract() || !_previewAllowed)
            {
                _previewToggle.SetPressedNoSignal(_previewMode);
                return;
            }
            _previewMode = value;
            _previewToggle.Modulate = value ? new Color(1, 0.82f, 0.38f) : Colors.White;
            PreviewModeChanged?.Invoke(value);
        };
        var border = new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(1, 0.85f, 0.15f),
            BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2
        };
        _surface.AddThemeStyleboxOverride("panel", border);
        _surface.GuiInput += HandleDrag;
        _hint.Text = LobbyCharacterTheme.Localize("adjust_hint");
        _hint.AddThemeFontSizeOverride("font_size", 18);
        _hint.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hint.AddThemeConstantOverride("outline_size", 5);
        _hint.Visible = false;
    }

    /// <summary>在图标后绘制灰黑底；背景不接收输入，按钮保留原有点击和选中行为。</summary>
    private static void AddIconBackground(TextureButton button)
    {
        var background = new Panel
        {
            Name = "IconBackground", ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore
        };
        background.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("44454a"),
            CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2
        });
        button.AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>按钮归属本人，未准备时提供与本人竖框同比例的实时预览，不移动原生大背景。</summary>
    internal void Present(NCharacterSelectScreen screen, Control template, CharacterModel character,
        LobbyCharacterSlot? slot, bool overview, LobbyPortraitCrop crop, bool previewMode, bool previewAllowed)
    {
        if (!ReferenceEquals(_character, character)) { Commit(); _preview.Clear(); }
        _screen = screen;
        _toggle.Visible = true;
        _previewAllowed = previewAllowed;
        _previewMode = previewMode;
        _previewToggle.Visible = previewAllowed;
        _export.Visible = !overview;
        _previewToggle.SetPressedNoSignal(previewMode);
        _previewToggle.Modulate = previewMode ? new Color(1, 0.82f, 0.38f) : Colors.White;
        _template = template;
        _character = character;
        _crop = crop;
        _defaultCrop = LobbyPortraitCropProfile.DefaultFor(character.Id.ToString(), character.CharacterSelectBg);
        _target = overview ? slot?.Portrait : _preview;
        var buttonSize = Math.Clamp(screen.Size.Y / 26, 30, 42);
        _toggle.Size = Vector2.One * buttonSize;
        _previewToggle.Size = Vector2.One * buttonSize;
        _export.Size = Vector2.One * buttonSize;
        if (overview && slot != null)
        {
            var firstActionX = 8 + slot.InfoButtonSize + 6;
            var positions = LobbyCharacterGeometry.ActionButtonXPositions(firstActionX, buttonSize);
            _previewToggle.Position = slot.Position + new Vector2(positions.PreviewX, 8);
            _toggle.Position = slot.Position + new Vector2(positions.CropX, 8);
            _export.Position = slot.Position + new Vector2(positions.ExportX, 8);
        }
        else
        {
            var difficulty = screen.GetNode<Control>("%AscensionPanel");
            var rect = difficulty.GetGlobalRect();
            var positions = LobbyCharacterGeometry.ActionButtonXPositions(rect.End.X + 12, buttonSize);
            var y = rect.Position.Y + Math.Max(0, (rect.Size.Y - buttonSize) / 2);
            _previewToggle.GlobalPosition = new Vector2(positions.PreviewX, y);
            _toggle.GlobalPosition = new Vector2(positions.CropX, y);
            _export.GlobalPosition = new Vector2(positions.ExportX, y);
        }
        if (slot != null)
        {
            // 未准备时的编辑预览保留当前人数对应的长宽比，修改结果与准备后的实际框一致。
            var ratio = slot.Portrait.Size.X / Math.Max(1, slot.Portrait.Size.Y);
            var height = Math.Min(screen.Size.Y - 425, screen.Size.X * 0.34f / Math.Max(0.2f, ratio));
            _preview.Size = new Vector2(height * ratio, height);
            _preview.Position = new Vector2(screen.Size.X - _preview.Size.X - screen.Size.X * 0.07f, 60);
        }
        UpdateVisibility();
    }

    private bool CanInteract() => GodotObject.IsInstanceValid(_screen) && IsVisibleInTree() &&
        ActiveScreenContext.Instance.IsCurrent(_screen) && NModalContainer.Instance?.OpenModal == null &&
        NHotkeyManager.Instance?.BlockingScreens.Any(node => GodotObject.IsInstanceValid(node) && node.IsInsideTree() &&
            (node is not CanvasItem canvas || canvas.IsVisibleInTree())) != true;

    /// <summary>沿用本体 getlogs 的用户数据目录及文件定位方式，导出本机当前角色的最终取景。</summary>
    private void ExportProfile()
    {
        if (!CanInteract() || !_export.Visible || _character == null) return;
        Commit();
        try
        {
            var path = LobbyPortraitCropProfile.SaveExport(OS.GetUserDataDir(), _character.Id.ToString(),
                _crop, _character.CharacterSelectBg);
            var error = OS.ShellShowInFileManager(ProjectSettings.GlobalizePath(path));
            if (error != Error.Ok)
                OS.Alert(LobbyCharacterTheme.Localize("export_open_failed") + "\n" + path,
                    LobbyCharacterTheme.Localize("export"));
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"[LobbyPortraitCrop] 导出角色取景失败：{exception.Message}");
            OS.Alert(LobbyCharacterTheme.Localize("export_failed") + "\n" + exception.Message,
                LobbyCharacterTheme.Localize("export"));
        }
    }

    private void UpdateVisibility()
    {
        var active = _editing && _character != null && _target != null;
        _toggle.Modulate = _editing ? new Color(1, 0.82f, 0.38f) : Colors.White;
        _preview.Visible = active && ReferenceEquals(_target, _preview);
        if (_preview.Visible && _screen != null && _template != null)
        {
            _preview.Crop = _crop;
            _preview.Present(_character!, _template, _screen.Size);
        }
        else _preview.Clear();
        _surface.Visible = active;
        _hint.Visible = active;
        if (!active) return;
        // 保留顶部介绍与取景按钮的原生热区，编辑面不能盖住同一角色的介绍入口。
        var header = ReferenceEquals(_target, _preview) ? 0 : _toggle.Size.Y + 12;
        _surface.GlobalPosition = _target!.GlobalPosition + new Vector2(0, header);
        _surface.Size = new Vector2(_target.Size.X, Math.Max(0, _target.Size.Y - header));
        _hint.Position = _surface.Position + new Vector2(4, _surface.Size.Y - 56);
        _hint.Size = new Vector2(Math.Max(0, _surface.Size.X - 8), 52);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    private void HandleDrag(InputEvent input)
    {
        if (!CanInteract() || !_editing || _target == null || _screen == null) { Commit(); return; }
        if (input is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left)
            {
                if (mouse.Pressed && mouse.DoubleClick) Apply(_defaultCrop);
                _dragging = mouse.Pressed;
                _lastPointer = mouse.GlobalPosition;
                if (!mouse.Pressed) Commit();
                _surface.AcceptEvent();
            }
            else if (mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                var factor = mouse.ButtonIndex == MouseButton.WheelUp ? 1.1f : 1 / 1.1f;
                Apply(_crop with { Zoom = (int)MathF.Round(_crop.Zoom * factor) });
                _surface.AcceptEvent();
            }
        }
        else if (input is InputEventMouseMotion motion && _dragging)
        {
            var delta = motion.GlobalPosition - _lastPointer;
            _lastPointer = motion.GlobalPosition;
            Apply(LobbyCharacterGeometry.Pan(_crop, delta.X, delta.Y, _target.Size.X, _target.Size.Y,
                _screen.Size.X, _screen.Size.Y));
            _surface.AcceptEvent();
        }
    }

    private void Apply(LobbyPortraitCrop crop)
    {
        _crop = crop.Normalize();
        if (_target != null) _target.Crop = _crop;
        CropChanged?.Invoke(_crop);
        _saveDelay = 0.35;
    }

    public override void _Process(double delta)
    {
        if (_dragging && (!Input.IsMouseButtonPressed(MouseButton.Left) || !CanInteract())) Commit();
        if (_editing && !CanInteract())
        {
            _surface.Visible = false;
            _hint.Visible = false;
        }
        else if (_editing) UpdateVisibility();
        if (_saveDelay > 0 && (_saveDelay -= delta) <= 0 && _character != null)
            EditCommitted?.Invoke(_character.Id.ToString(), _crop);
    }

    private void Commit()
    {
        _dragging = false;
        if (_saveDelay <= 0) return;
        _saveDelay = 0;
        if (_character != null) EditCommitted?.Invoke(_character.Id.ToString(), _crop);
    }

    internal void EndLobby()
    {
        Commit();
        _editing = false;
        _character = null;
        _target = null;
        _screen = null;
        _toggle.SetPressedNoSignal(false);
        _previewToggle.SetPressedNoSignal(false);
        _toggle.Visible = false;
        _previewToggle.Visible = false;
        _export.Visible = false;
        _preview.Clear();
        _preview.Visible = _surface.Visible = _hint.Visible = false;
    }

    public override void _ExitTree() => EndLobby();
}
