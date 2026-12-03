// 用途：从原生 InfoPanel 复制只读角色介绍，在原生模态容器中展示，不改变任何玩家的选角。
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
    private Control _canvas = null!;
    private Button _close = null!;
    private NHotkeyManager? _hotkeyManager;
    private Tween? _entrance;
    private bool _closing;
    private static readonly string[] CloseHotkeys = [MegaInput.cancel, MegaInput.back, MegaInput.pauseAndBack];
    public Control? DefaultFocusedControl => _close;

    internal LobbyCharacterInfo(CharacterModel character, Control source)
    {
        _character = character;
        _source = source;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.72f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        shade.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            { GetViewport().SetInputAsHandled(); Close(); }
        };
        _canvas = new Control { Size = new Vector2(680, 900), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_canvas);
        var panel = LobbyCharacterTheme.Image("InfoBackground", "panel");
        _canvas.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var info = (Control)_source.Duplicate();
        _canvas.AddChild(info);
        info.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        info.Position = new Vector2(40, 60);
        info.Size = new Vector2(600, 800);
        info.Scale = Vector2.One;
        info.Modulate = Colors.White;
        info.Visible = true;
        info.GetNode<MegaLabel>("VBoxContainer/Name").SetTextAutoSize(new LocString("characters", _character.CharacterSelectTitle).GetFormattedText());
        info.GetNode<MegaRichTextLabel>("VBoxContainer/DescriptionLabel").Text = new LocString("characters", _character.CharacterSelectDesc).GetFormattedText();
        var random = _character is MegaCrit.Sts2.Core.Models.Characters.RandomCharacter;
        info.GetNode<MegaLabel>("VBoxContainer/HpGoldSpacer/HpGold/Hp/Label").SetTextAutoSize(random ? "??/??" : $"{_character.StartingHp}/{_character.StartingHp}");
        info.GetNode<MegaLabel>("VBoxContainer/HpGoldSpacer/HpGold/Gold/Label").SetTextAutoSize(random ? "???" : _character.StartingGold.ToString());
        var relic = random ? null : _character.StartingRelics.FirstOrDefault();
        info.GetNode<MegaRichTextLabel>("VBoxContainer/Relic/Name/RichTextLabel").Text = relic?.Title.GetFormattedText() ?? "";
        info.GetNode<MegaRichTextLabel>("VBoxContainer/Relic/Description").Text = relic?.DynamicDescription.GetFormattedText() ?? "";
        var icon = info.GetNode<TextureRect>("VBoxContainer/Relic/Icon");
        icon.Texture = relic?.Icon;
        icon.SelfModulate = Colors.White;
        var outline = info.GetNode<TextureRect>("VBoxContainer/Relic/Icon/Outline");
        outline.Texture = relic?.IconOutline;
        outline.SelfModulate = new Color(0, 0, 0, 0.5f);
        _close = new Button { Text = LobbyCharacterTheme.Localize("close"), Position = new Vector2(524, 16), Size = new Vector2(136, 44) };
        _close.AddThemeFontOverride("font", LobbyCharacterTheme.PartyFont);
        _close.AddThemeFontSizeOverride("font_size", 25);
        _close.Pressed += Close;
        _canvas.AddChild(_close);
        Resized += LayoutInfo;
        LayoutInfo();
        _entrance = CreateTween();
        _entrance.TweenProperty(_canvas, "modulate:a", 1f, 0.15).From(0f);
        // 返回输入交给原生管理器，只有最高阻塞屏幕所属的节点才能响应。
        _hotkeyManager = NHotkeyManager.Instance;
        foreach (var hotkey in CloseHotkeys)
            _hotkeyManager?.PushHotkeyPressedBinding(hotkey, this, CloseFromHotkey);
    }

    private void LayoutInfo()
    {
        if (_canvas == null) return;
        var scale = Math.Min(Size.X / 740, Size.Y / 960);
        _canvas.Scale = Vector2.One * scale;
        _canvas.Position = (Size - _canvas.Size * scale) / 2;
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
                _hotkeyManager!.RemoveHotkeyPressedBinding(hotkey, this, CloseFromHotkey);
        _hotkeyManager = null;
    }
}
