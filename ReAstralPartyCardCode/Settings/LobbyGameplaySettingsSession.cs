// 用途：观察准备房间的网络角色和完整快照；独立于弹窗可见性，退出房间时解除订阅。
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal sealed class LobbyGameplaySettingsSession : IDisposable
{
    private readonly Control _owner;
    private StartRunLobby? _lobby;
    private INetGameService? _netService;
    private double _elapsed;
    private double _requestElapsed;
    private bool _received;
    private bool _disposed;

    internal event Action? Changed;
    internal LobbyGameplayNetRole Role { get; private set; }
    internal bool CanEdit => !_disposed && LobbyGameplaySettingsSync.IsCurrentLobby(_lobby)
        && !LobbyGameplaySettingsSync.IsRunStartPending
        && Role is LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer;
    internal bool IsWaiting => Role == LobbyGameplayNetRole.Pending || (Role == LobbyGameplayNetRole.Client && !_received);

    internal LobbyGameplaySettingsSession(Control owner)
    {
        _owner = owner;
        LobbyGameplaySettingsSync.SnapshotChanged += OnSnapshot;
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RefreshRequested += OnRefresh;
        Tick(0.25);
    }

    internal LobbyGameplaySettingsSnapshot Read() => LobbyGameplaySettingsSync.TryGetLobbySnapshot(_lobby, out var snapshot)
        ? snapshot : Role is LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer
            ? LobbyGameplaySettingsSync.BuildDefaultSnapshot() : new LobbyGameplaySettingsSnapshot();

    /// <summary>仅允许当前房主或单机提交；快照回调负责刷新，UI 不预先写入独立状态。</summary>
    internal void Update(Action<LobbyGameplaySettingsSnapshot> change)
    {
        if (!CanEdit || _disposed) return;
        LobbyGameplaySettingsSync.UpdateLocalLobbySnapshot(change);
        LobbyGameplaySettingsSync.BroadcastCurrentSnapshot();
    }

    internal void Tick(double delta)
    {
        if (_disposed || (_elapsed += delta) < 0.25) return;
        _requestElapsed += _elapsed;
        _elapsed = 0;
        var lobby = FindLobby();
        var service = lobby?.NetService;
        var role = lobby == null ? LobbyGameplayNetRole.Pending : LobbyGameplayNetRoleHelper.GetCurrentRole(lobby);
        if (!ReferenceEquals(lobby, _lobby) || !ReferenceEquals(service, _netService) || role != Role)
        {
            _lobby = lobby;
            _netService = service;
            Role = role;
            _received = LobbyGameplaySettingsSync.TryGetLobbySnapshot(lobby, out _);
            _requestElapsed = 1.5;
            Changed?.Invoke();
        }
        if (Role == LobbyGameplayNetRole.Client && !_received && _requestElapsed >= 1.5)
        {
            _requestElapsed = 0;
            LobbyGameplaySettingsSync.RequestSnapshotFromHost();
        }
    }

    private StartRunLobby? FindLobby()
    {
        for (Node? node = _owner.GetParent(); node != null; node = node.GetParent())
        {
            var property = node.GetType().GetProperty("Lobby", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null || !typeof(StartRunLobby).IsAssignableFrom(property.PropertyType)) continue;
            if (property.GetValue(node) is StartRunLobby lobby) return lobby;
        }
        return null;
    }

    private void OnSnapshot(LobbyGameplaySettingsSnapshot snapshot)
    {
        if (!LobbyGameplaySettingsSync.IsCurrentLobby(_lobby)) return;
        _received = true;
        // 网络回调可能在延迟刷新前已到达下一份快照，刷新时统一读取最新完整值。
        var lobby = _lobby;
        Callable.From(() =>
        {
            if (!_disposed && _owner.IsInsideTree() && LobbyGameplaySettingsSync.IsCurrentLobby(lobby)) Changed?.Invoke();
        }).CallDeferred();
    }

    private void OnRefresh() => Changed?.Invoke();

    public void Dispose()
    {
        _disposed = true;
        LobbyGameplaySettingsSync.SnapshotChanged -= OnSnapshot;
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RefreshRequested -= OnRefresh;
        Changed = null;
    }
}
