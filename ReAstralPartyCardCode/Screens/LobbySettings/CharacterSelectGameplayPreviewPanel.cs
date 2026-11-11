// 用途：准备房间入口生命周期与弹窗挂载；网络观察由独立 session 管理，面板关闭不影响收包。
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class CharacterSelectGameplayPreviewPanel : Control
{
    private LobbyGameplaySettingsSession? _session;
    private LobbySettingsEntry? _entry;
    private LobbySettingsPopup? _popup;
    private StartRunLobby? _lobby;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _entry = new LobbySettingsEntry();
        _entry.Activated += Open;
        AddChild(_entry);
        _entry.Suspend(true);
    }

    /// <summary>角色选择页面可复用，每次实际房间初始化都重新建立本机观察。</summary>
    internal void BeginLobby(StartRunLobby lobby)
    {
        if (ReferenceEquals(_lobby, lobby)) return;
        EndLobby(_lobby);
        _lobby = lobby;
        _session = new LobbyGameplaySettingsSession(this);
        _session.Changed += Refresh;
        _entry?.Suspend(false);
    }

    /// <summary>只释放对应房间的弹窗和观察，旧清理不能关闭新房间界面。</summary>
    internal void EndLobby(StartRunLobby? lobby)
    {
        if (lobby == null || !ReferenceEquals(_lobby, lobby)) return;
        _session?.Dispose();
        _session = null;
        _lobby = null;
        _popup?.Close();
        _popup = null;
        _entry?.Suspend(true);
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
        var session = _session;
        var lobby = _lobby;
        LobbySettingsPopup popup = null!;
        popup = new LobbySettingsPopup(session.Read, session.Update, () => session.CanEdit, Status,
            () => OnClosed(lobby, popup));
        _popup = popup;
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

    private void OnClosed(StartRunLobby? lobby, LobbySettingsPopup popup)
    {
        // QueueFree 的退出回调可能晚于房间清理，旧弹窗不得重新显示入口或清空新弹窗。
        if (!ReferenceEquals(_lobby, lobby) || !ReferenceEquals(_popup, popup)) return;
        _popup = null;
        if (IsInsideTree()) _entry?.Suspend(_session == null);
    }

    public override void _ExitTree()
    {
        var lobby = _lobby;
        EndLobby(lobby);
        LobbyGameplaySettingsSync.EndLobby(lobby);
    }
}
