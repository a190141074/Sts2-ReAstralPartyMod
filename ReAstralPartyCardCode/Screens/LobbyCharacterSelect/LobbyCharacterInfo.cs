// 用途：将原生只读角色资料适配为竖框内的深色半透明介绍层，保留背景与原生模态输入归属。
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.addons.mega_text;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterInfo : Control, IScreenContext
{
    private readonly CharacterModel _character;
    private readonly Control _source;
    private readonly LobbyCharacterSlot _anchor;
    private Control _canvas = null!;
    private TextureButton _close = null!;
    private ScrollContainer _scroll = null!;
    private Rect2 _lastBounds;
    private NHotkeyManager? _hotkeyManager;
    private Tween? _entrance;
    private bool _closing;
    private static readonly string[] CloseHotkeys = [MegaInput.cancel, MegaInput.back, MegaInput.pauseAndBack];
    public Control? DefaultFocusedControl => _close;

    internal LobbyCharacterInfo(CharacterModel character, Control source, LobbyCharacterSlot anchor)
    {
        _character = character;
        _source = source;
        _anchor = anchor;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Name = "OutsideShade", Color = new Color(0, 0, 0, 0.06f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        shade.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            { GetViewport().SetInputAsHandled(); Close(); }
        };
        _canvas = new Control { Name = "CharacterInfoOverlay", Size = new Vector2(410, 560), ClipContents = true, MouseFilter = MouseFilterEnum.Stop };
        AddChild(_canvas);
        // 比参考界面加深遮罩，同时保留角色原图；不再用不透明竖框盖住整幅背景。
        var panel = new ColorRect { Name = "InfoBackground", Color = new Color(0.025f, 0.03f, 0.045f, 0.45f), MouseFilter = MouseFilterEnum.Ignore };
        _canvas.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildHeader();
        BuildContent();
        Resized += LayoutInfo;
        LayoutInfo();
        _entrance = CreateTween();
        _entrance.TweenProperty(_canvas, "modulate:a", 1f, 0.15).From(0f);
        // 返回输入交给原生管理器，只有最高阻塞屏幕所属的节点才能响应。
        _hotkeyManager = NHotkeyManager.Instance;
        foreach (var hotkey in CloseHotkeys)
        {
#if STS2_AT_LEAST_0_114_0
            _hotkeyManager?.PushHotkeyPressedBinding(hotkey, this, CloseFromHotkey);
#else
            _hotkeyManager?.PushHotkeyPressedBinding(hotkey, CloseFromHotkey);
#endif
        }
    }

    private void LayoutInfo()
    {
        if (_canvas == null || !GodotObject.IsInstanceValid(_anchor)) return;
        var bounds = _anchor.Portrait.GetGlobalRect();
        if (bounds.Size.X <= 0 || bounds.Size.Y <= 0) return;
        var scale = bounds.Size.X / 410;
        _canvas.Size = new Vector2(410, bounds.Size.Y / scale);
        _canvas.Scale = Vector2.One * scale;
        _canvas.GlobalPosition = bounds.Position;
        _scroll.Size = new Vector2(382, Math.Max(0, _canvas.Size.Y - 78));
        _lastBounds = bounds;
    }

    private void BuildHeader()
    {
        var header = new HBoxContainer { Name = "InfoHeader", Position = new Vector2(5, 5), Size = new Vector2(400, 48) };
        header.AddThemeConstantOverride("separation", 10);
        _canvas.AddChild(header);
        _close = new TextureButton
        {
            Name = "CloseInfo", TextureNormal = LobbyCharacterTheme.Texture("info"),
            TextureHover = LobbyCharacterTheme.Texture("info_hover"), IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(36, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = LobbyCharacterTheme.Localize("close")
        };
        _close.Pressed += Close;
        header.AddChild(_close);
        var title = (MegaLabel)_source.GetNode<MegaLabel>("VBoxContainer/Name").Duplicate();
        title.Name = "CharacterTitle";
        title.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        title.CustomMinimumSize = new Vector2(0, 44);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.HorizontalAlignment = HorizontalAlignment.Left;
        title.VerticalAlignment = VerticalAlignment.Center;
        title.MinFontSize = 18;
        title.MaxFontSize = 30;
        title.Scale = Vector2.One;
        title.Modulate = Colors.White;
        header.AddChild(title);
        title.AddThemeFontOverride("font", LobbyCharacterTheme.PartyFont);
        title.AddThemeColorOverride("font_color", Colors.White);
        title.AddThemeColorOverride("font_outline_color", Colors.Black);
        title.AddThemeConstantOverride("outline_size", 4);
        title.SetTextAutoSize(new LocString("characters", _character.CharacterSelectTitle).GetFormattedText());
        title.Call(MegaLabel.MethodName.AdjustFontSize);
    }

    /// <summary>沿用真实角色、生命、金币、介绍和初始遗物；长文与多人小竖框通过滚动完整阅读。</summary>
    private void BuildContent()
    {
        _scroll = new ScrollContainer
        {
            Name = "InfoScroll", Position = new Vector2(14, 66),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto, FollowFocus = true
        };
        _canvas.AddChild(_scroll);
        var content = new VBoxContainer { Name = "InfoContent", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 14);
        _scroll.AddChild(content);
        var stats = new VBoxContainer { Name = "StartingStats" };
        stats.AddThemeConstantOverride("separation", 8);
        content.AddChild(stats);
        var random = _character is MegaCrit.Sts2.Core.Models.Characters.RandomCharacter;
        AddStat(stats, "Hp", "health", random ? "??/??" : $"{_character.StartingHp}/{_character.StartingHp}");
        AddStat(stats, "Gold", "gold", random ? "???" : _character.StartingGold.ToString());
        AddRichText(content, "VBoxContainer/DescriptionLabel", "CharacterDescription",
            new LocString("characters", _character.CharacterSelectDesc).GetFormattedText(), 22, Colors.White);
        var relic = random ? null : _character.StartingRelics.FirstOrDefault();
        if (relic == null) return;
        var relicHeader = new HBoxContainer { Name = "StartingRelic" };
        relicHeader.AddThemeConstantOverride("separation", 8);
        content.AddChild(relicHeader);
        relicHeader.AddChild(new TextureRect
        {
            Name = "RelicIcon", Texture = relic.Icon, CustomMinimumSize = new Vector2(40, 40),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        });
        AddRichText(relicHeader, "VBoxContainer/Relic/Name/RichTextLabel", "RelicTitle", relic.Title.GetFormattedText(), 24, new Color(1, 0.83f, 0.18f));
        AddRichText(content, "VBoxContainer/Relic/Description", "RelicDescription", relic.DynamicDescription.GetFormattedText(), 22, Colors.White);
    }

    private void AddStat(VBoxContainer parent, string kind, string texture, string value)
    {
        var row = new HBoxContainer { Name = kind + "Stat" };
        row.AddThemeConstantOverride("separation", 3);
        parent.AddChild(row);
        // 沿用原版58像素属性组件和42号数字；保留原图透明留白，避免图标与数值错位。
        row.AddChild(new TextureRect
        {
            Name = kind + "Icon", Texture = LobbyCharacterTheme.Texture(texture),
            CustomMinimumSize = new Vector2(58, 58), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        });
        var label = LobbyCharacterTheme.Text(kind + "Value", value, 42, Colors.White);
        label.AddThemeFontOverride("font", LobbyCharacterTheme.NumberFont);
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.CustomMinimumSize = new Vector2(0, 58);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(label);
    }

    private void AddRichText(Container parent, string sourcePath, string name, string text, int fontSize, Color color)
    {
        var label = (MegaRichTextLabel)_source.GetNode<MegaRichTextLabel>(sourcePath).Duplicate();
        label.Name = name;
        label.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        label.CustomMinimumSize = Vector2.Zero;
        label.Size = Vector2.Zero;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        label.Scale = Vector2.One;
        label.Modulate = Colors.White;
        label.AutoSizeEnabled = false;
        label.FitContent = true;
        label.ScrollActive = false;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        parent.AddChild(label);
        // MegaRichTextLabel 的原生 Ready 会替换语言字体，必须在它完成后覆盖全部文字样式。
        foreach (var key in new[] { "normal", "bold", "italics", "bold_italics", "mono" })
        {
            label.AddThemeFontOverride(key + "_font", LobbyCharacterTheme.PartyFont);
            label.AddThemeFontSizeOverride(key + "_font_size", fontSize);
        }
        label.AddThemeColorOverride("default_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 3);
        label.AddThemeConstantOverride("line_separation", 3);
        label.Text = text;
    }

    public override void _Process(double delta)
    {
        if (_closing) return;
        if (!GodotObject.IsInstanceValid(_anchor) || !_anchor.IsVisibleInTree()) { Close(); return; }
        if (_anchor.Portrait.GetGlobalRect() != _lastBounds) LayoutInfo();
    }

    /// <summary>原生热键延迟分发后再次核对当前屏幕，避免关闭被新界面覆盖的介绍。</summary>
    private void CloseFromHotkey()
    {
        if (_closing || !IsVisibleInTree() || !ActiveScreenContext.Instance.IsCurrent(this)) return;
        Close();
    }

    /// <summary>经原生容器退出，确保恢复被模态阻断的房间输入与焦点。</summary>
    internal void Close()
    {
        if (_closing) return;
        _closing = true;
        _entrance?.Kill();
        var container = NModalContainer.Instance;
        if (container != null && ReferenceEquals(container.OpenModal, this)) container.Clear();
        else QueueFree();
    }

    public override void _ExitTree()
    {
        _closing = true;
        _entrance?.Kill();
        if (GodotObject.IsInstanceValid(_hotkeyManager))
            foreach (var hotkey in CloseHotkeys)
            {
#if STS2_AT_LEAST_0_114_0
                _hotkeyManager!.RemoveHotkeyPressedBinding(hotkey, this, CloseFromHotkey);
#else
                _hotkeyManager!.RemoveHotkeyPressedBinding(hotkey, CloseFromHotkey);
#endif
            }
        _hotkeyManager = null;
    }
}
