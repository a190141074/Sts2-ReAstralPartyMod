// 用途：复用星引擎房间竖框、编号与确认贴纸；玩家名称和角色由原生玩家条展示。
// 生命周期：这里只持有展示快照，准备动效可打断，离场时释放背景、原生玩家条与 Tween。
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.addons.mega_text;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterSlot : Control
{
    private readonly Color _accent;
    private readonly TextureRect _panel = LobbyCharacterTheme.Image("RoomPanel", "panel");
    private readonly LobbyCharacterPortrait _portrait = new();
    private readonly Control _footer = new() { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
    private readonly Label _number;
    private readonly Label _status = LobbyCharacterTheme.Text("Selecting", "", 30, Colors.White);
    private readonly TextureRect _you = LobbyCharacterTheme.Image("You", "you");
    private readonly TextureRect _ready;
    private readonly TextureButton _info = new() { IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered };
    private readonly TextureRect _card = LobbyCharacterTheme.Image("PlayerCard", "nameplate_default");
    private NRemoteLobbyPlayer? _nativeEntry;
    private Tween? _statusTween;
    private Tween? _readyTween;
    private CharacterModel? _character;
    private bool _wasReady;
    private bool _wasSelecting;

    internal int SlotId { get; }
    internal float InfoButtonSize => _info.Size.X;
    internal ulong? PlayerId { get; private set; }
    internal Action<CharacterModel, LobbyCharacterSlot>? InfoRequested { get; set; }
    internal LobbyCharacterPortrait Portrait => _portrait;
    internal void SetCrop(LobbyPortraitCrop crop) => _portrait.Crop = crop;
    private float FooterHeight => Math.Min(93, Size.Y * 0.24f);
    internal Rect2 PortraitRect => new(Position + new Vector2(3, 3), new Vector2(Size.X - 6, Size.Y - FooterHeight - 6));

    internal LobbyCharacterSlot(int slotId)
    {
        SlotId = slotId;
        _accent = LobbyCharacterTheme.PlayerColors[slotId % 4];
        _number = LobbyCharacterTheme.Text("PlayerNumber", $"P{slotId + 1}.", 210, _accent);
        _number.AddThemeConstantOverride("outline_size", 0);
        _number.VerticalAlignment = VerticalAlignment.Bottom;
        _ready = LobbyCharacterTheme.Image("ReadyStamp", "ok" + (slotId % 4 + 1));
        _ready.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_panel);
        AddChild(_portrait);
        AddChild(_number);
        AddChild(_status);
        AddChild(_footer);
        _footer.AddChild(_card);
        AddChild(_ready);
        AddChild(_you);
        _info.Name = "CharacterInfo";
        _info.TextureNormal = LobbyCharacterTheme.Texture("info");
        _info.TextureHover = LobbyCharacterTheme.Texture("info_hover");
        _info.TooltipText = Localize("info");
        _info.Pressed += () => { if (_character != null) InfoRequested?.Invoke(_character, this); };
        AddChild(_info);
        Resized += LayoutSlot;
        LayoutSlot();
    }

    /// <summary>按原生玩家快照更新外观；不调用准备、换角或换位命令。</summary>
    internal void Present(StartRunLobbyPlayer? player, StartRunLobby lobby, bool isLocal, bool isHost,
        bool showOverview, bool previewMode, Control backgroundTemplate, Vector2 referenceSize)
    {
        PlayerId = player?.id;
        _character = player?.character;
        // 本机预览保留本人的准备示意，不改写原生玩家状态或同步链。
        var ready = player?.isReady == true || (isLocal && previewMode);
        // 队友未准备时也可预览已同步取景，但不补出队友的准备标记。
        var showPortrait = LobbyCharacterGeometry.ShouldShowPortrait(showOverview, _character != null, ready, previewMode);
        _status.Text = player == null ? Localize("empty") : isLocal ? Localize("choose") : Localize("selecting");
        _status.Visible = !ready;
        _number.Visible = !ready && !showPortrait;
        _you.Visible = isLocal;
        _ready.Visible = ready;
        _info.Disabled = _character == null;
        _info.Modulate = _info.Disabled ? new Color(1, 1, 1, 0.35f) : Colors.White;
        _portrait.Visible = showPortrait;
        if (_portrait.Visible && _character != null) _portrait.Present(_character, backgroundTemplate, referenceSize);
        else _portrait.Clear();
        if (showOverview && player.HasValue)
        {
            if (_nativeEntry == null || _nativeEntry.PlayerId != player.Value.id)
            {
                RemoveNativeEntry();
                _nativeEntry = NRemoteLobbyPlayer.Create(player.Value, lobby.NetService.Platform,
                    LobbyCharacterGeometry.IsSingleplayerLobby(lobby.NetService.Type));
                _footer.AddChild(_nativeEntry);
                _nativeEntry.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
                _nativeEntry.Size = new Vector2(430, 68);
                var characterIcon = _nativeEntry.GetNode<TextureRect>("%CharacterIcon");
                // 头像放大后仍完整留在原生玩家条高度内，右移时保留与两行文字的间距。
                characterIcon.Position = new Vector2(21, 0);
                characterIcon.Size = new Vector2(68, 68);
                foreach (var path in new[] { "%NameplateLabel", "%CharacterLabel" })
                {
                    var label = _nativeEntry.GetNode<MegaLabel>(path);
                    label.AddThemeFontOverride("font", LobbyCharacterTheme.PartyFont);
                    // 两行文字一起越过名片底图的接缝，保留右边界以免挤出缩小后的玩家框。
                    label.OffsetLeft += 44;
                    label.MaxFontSize = (int)Math.Round(label.MaxFontSize * 1.2f);
                    if (path == "%CharacterLabel")
                    {
                        label.OffsetTop += 5;
                        label.OffsetBottom += 5;
                    }
                    label.Call(MegaLabel.MethodName.AdjustFontSize);
                }
            }
            _nativeEntry.OnPlayerChanged(player.Value);
            _nativeEntry.GetNode<CanvasItem>("%ReadyIndicator").Visible = false;
        }
        else RemoveNativeEntry();
        LayoutSlot();
        AnimateStatus(showOverview && player.HasValue && !ready, showOverview && ready);
    }

    private void AnimateStatus(bool selecting, bool ready)
    {
        if (selecting != _wasSelecting)
        {
            _statusTween?.Kill();
            _statusTween = null;
            _status.Modulate = Colors.White;
            if (selecting)
            {
                _statusTween = CreateTween().SetLoops();
                _statusTween.TweenProperty(_status, "modulate:a", 0.55f, 0.8);
                _statusTween.TweenProperty(_status, "modulate:a", 1f, 0.8);
            }
        }
        if (ready != _wasReady)
        {
            _readyTween?.Kill();
            _readyTween = null;
            _ready.Scale = Vector2.One;
            if (ready)
            {
                _readyTween = CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                _readyTween.TweenProperty(_ready, "scale", Vector2.One, 0.28).From(Vector2.One * 1.4f);
            }
        }
        _wasSelecting = selecting;
        _wasReady = ready;
    }

    internal void Clear()
    {
        PlayerId = null;
        _character = null;
        _portrait.Clear();
        RemoveNativeEntry();
        AnimateStatus(false, false);
    }

    private void RemoveNativeEntry()
    {
        if (GodotObject.IsInstanceValid(_nativeEntry))
        {
            _nativeEntry!.GetParent()?.RemoveChild(_nativeEntry);
            _nativeEntry.QueueFree();
        }
        _nativeEntry = null;
    }

    private void LayoutSlot()
    {
        if (Size.X <= 6 || Size.Y <= 12 || _footer.GetChildCount() == 0) return;
        var artHeight = Size.Y - FooterHeight - 6;
        // 原图实色主体为 x18..416、y0..706；把透明投影留在框外，避免被人像和名片盖住。
        var panelScale = new Vector2(Size.X / 399f, Size.Y / 706f);
        _panel.Position = new Vector2(-18 * panelScale.X, 0);
        _panel.Size = new Vector2(435 * panelScale.X, 724 * panelScale.Y);
        _portrait.Position = new Vector2(3, 3);
        _portrait.Size = new Vector2(Size.X - 6, artHeight);
        _number.Position = new Vector2(0, artHeight * 0.55f);
        _number.Size = new Vector2(Size.X, artHeight * 0.45f);
        var numberSize = (int)Math.Min(Size.X * 0.7f, artHeight * 0.45f);
        var numberFont = _number.GetThemeFont("font");
        while (numberSize > 12 && numberFont.GetStringSize(_number.Text, HorizontalAlignment.Left, -1, numberSize).X > Size.X - 24)
            numberSize--;
        _number.AddThemeFontSizeOverride("font_size", numberSize);
        _status.Position = new Vector2(8, artHeight * 0.43f);
        _status.Size = new Vector2(Size.X - 16, 48);
        _status.AddThemeFontSizeOverride("font_size", (int)Math.Clamp(Size.X / 13f, 15, 30));
        _footer.Position = new Vector2(3, Size.Y - FooterHeight - 3);
        _footer.Size = new Vector2(Size.X - 6, FooterHeight);
        _card.Size = _footer.Size;
        _you.Position = new Vector2(0, _footer.Position.Y - 42);
        _you.Size = new Vector2(Math.Min(86, Size.X * 0.25f), 38);
        _ready.Size = new Vector2(Math.Min(166, Size.X * 0.45f), Math.Min(100, artHeight * 0.32f));
        _ready.Position = new Vector2(Size.X - _ready.Size.X - 8, artHeight - _ready.Size.Y - 4);
        _ready.PivotOffset = _ready.Size / 2;
        _info.Position = new Vector2(8, 8);
        _info.Size = Vector2.One * Math.Min(42, artHeight * 0.2f);
        if (GodotObject.IsInstanceValid(_nativeEntry))
        {
            _nativeEntry!.CancelShake();
            var scale = Math.Min((_footer.Size.Y - 6) / 68f, (_footer.Size.X - 12) / 440f);
            _nativeEntry.Scale = Vector2.One * scale;
            _nativeEntry.Position = new Vector2((_footer.Size.X - 430 * scale) / 2f, (_footer.Size.Y - 68 * scale) / 2f);
        }
    }

    internal static string Localize(string key) => LobbyCharacterTheme.Localize(key);
    public override void _ExitTree() => Clear();
}
