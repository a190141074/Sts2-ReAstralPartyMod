// 用途：准备房间入口生命周期与弹窗挂载；网络观察由独立 session 管理，面板关闭不影响收包。
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class CharacterSelectGameplayPreviewPanel : Control
{
    private LobbyGameplaySettingsSession? _session;
    private LobbySettingsEntry? _entry;
    private LobbySettingsPopup? _popup;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _session = new LobbyGameplaySettingsSession(this);
        _session.Changed += Refresh;
        _entry = new LobbySettingsEntry();
        _entry.Activated += Open;
        AddChild(_entry);
    }

    public override void _Process(double delta) => _session?.Tick(delta);

    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree() || _popup != null || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab }) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
        Open();
        GetViewport().SetInputAsHandled();
    }

    private void Open()
    {
        if (_popup != null || _session == null || NModalContainer.Instance == null || NModalContainer.Instance.OpenModal != null) return;
        _popup = new LobbySettingsPopup(_session.Read, _session.Update, () => _session.CanEdit, Status, OnClosed);
        _entry?.Suspend(true);
        NModalContainer.Instance.Add(_popup);
    }

    private string Status()
    {
        if (_session == null || _session.IsWaiting) return LobbySettingCatalog.Text("syncing");
        if (LobbyGameplaySettingsSync.IsRunStartPending) return LobbySettingCatalog.Text("starting");
        var snapshot = _session.Read();
        var mode = LobbySettingCatalog.Text($"RE_ASTRAL_PARTY_MOD_SETTINGS.content_mode.{(snapshot.CurrentContentMode == AstralContentMode.Vanilla ? "vanilla" : "modpack")}.title");
        return mode + " · " + LobbySettingCatalog.Text(_session.CanEdit
            ? "RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_panel.footer_host" : "RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_panel.footer_client");
    }

    private void Refresh() => _popup?.Refresh();

    private void OnClosed()
    {
        _popup = null;
        if (IsInsideTree()) _entry?.Suspend(false);
    }

    public override void _ExitTree()
    {
        _session?.Dispose();
        _session = null;
        _popup?.Close();
        _popup = null;
    }
}
