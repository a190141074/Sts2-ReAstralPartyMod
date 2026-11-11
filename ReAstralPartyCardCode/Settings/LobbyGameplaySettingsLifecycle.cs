// 用途：将准备房间设置、开局锁和交接收尾绑定到实际 StartRunLobby。
// 生命周期只处理本 Mod 状态，旧房间的清理及异步完成不得影响新房间。
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static partial class LobbyGameplaySettingsSync
{
    private static StartRunLobby? _currentLobby;
    private static bool _runStartPending;

    internal static StartRunLobby? CurrentLobby { get { lock (Gate) return _currentLobby; } }
    public static bool IsRunStartPending { get { lock (Gate) return _runStartPending; } }

    internal static bool IsCurrentLobby(StartRunLobby? lobby)
    {
        lock (Gate) return lobby != null && ReferenceEquals(_currentLobby, lobby);
    }

    private static bool IsRegisteredSession(INetGameService service, StartRunLobby? lobby)
    {
        lock (Gate) return ReferenceEquals(_registeredNetService, service) && ReferenceEquals(_currentLobby, lobby);
    }

    /// <summary>只读取指定房间的快照，避免复用页面时继承上一房间设置。</summary>
    internal static bool TryGetLobbySnapshot(StartRunLobby? lobby, out LobbyGameplaySettingsSnapshot snapshot)
    {
        lock (Gate)
        {
            if (lobby == null || !ReferenceEquals(_currentLobby, lobby) || _currentSnapshot == null)
            {
                snapshot = null!;
                return false;
            }
            snapshot = _currentSnapshot.Clone();
            return true;
        }
    }

    /// <summary>在实际房间初始化后建立观察；房主及单机读取本机默认，客机等待房主。</summary>
    internal static void BeginLobby(StartRunLobby lobby)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        lock (Gate)
        {
            if (ReferenceEquals(_currentLobby, lobby)) return;
            if (_registeredNetService != null) UnregisterHandlersLocked(_registeredNetService);
            _registeredNetService = null;
            _currentLobby = lobby;
            _currentSnapshot = null;
            _runStartPending = false;
        }
        Register(lobby.NetService);
        if (LobbyGameplayNetRoleHelper.GetCurrentRole(lobby) is LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer)
        {
            InitializeFromPersistent(ReAstralPartyModSettingsManager.ReadLocalSettings());
            BroadcastCurrentSnapshot();
        }
        else RequestSnapshotFromHost();
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RequestRefreshAll();
    }

    /// <summary>只冻结本房间的提交，重复通知不会重复改变状态。</summary>
    public static void MarkRunStarting(StartRunLobby lobby)
    {
        lock (Gate)
        {
            if (!ReferenceEquals(_currentLobby, lobby) || _runStartPending) return;
            _runStartPending = true;
        }
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RequestRefreshAll();
    }

    /// <summary>本局设置已建立时释放提交锁；保留房间显示快照直到实际房间清理。</summary>
    public static void OnRunSnapshotEstablished(StartRunLobby? lobby)
    {
        lock (Gate)
        {
            if (lobby == null || !ReferenceEquals(_currentLobby, lobby) || !_runStartPending) return;
            _runStartPending = false;
        }
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RequestRefreshAll();
    }

    /// <summary>取消、失败或成功交接时释放房间状态，不删除已经保存的本局快照。</summary>
    internal static void EndLobby(StartRunLobby? lobby)
    {
        lock (Gate)
        {
            if (lobby == null || !ReferenceEquals(_currentLobby, lobby)) return;
            if (_registeredNetService != null) UnregisterHandlersLocked(_registeredNetService);
            _registeredNetService = null;
            _currentLobby = null;
            _currentSnapshot = null;
            _runStartPending = false;
        }
        CharacterSelectGameplayPreviewPanelRuntimeBridge.RequestRefreshAll();
    }
}
