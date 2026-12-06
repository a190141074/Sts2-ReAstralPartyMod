// 用途：同步一个准备房间内各玩家当前角色的显示取景，不修改角色、准备状态或玩法 RNG。
// 生命周期：由选角页在 Godot 主线程调用 Tick；关闭时 Dispose，旧会话消息不得进入新房间。
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using System.Runtime.CompilerServices;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed class LobbyPortraitCropSync : IDisposable
{
    private static readonly ConditionalWeakTable<StartRunLobby, PeerSessionState> PeerSessions = new();
    private readonly StartRunLobby _lobby;
    private readonly INetGameService _net;
    private readonly string _session;
    private readonly PeerSessionState _peerSession;
    private readonly Dictionary<(ulong, string), LobbyPortraitCropEntry> _entries = [];
    private readonly Dictionary<ulong, (string Session, int Request)> _peers = [];
    private readonly Dictionary<ulong, int> _ownerRevisions = [];
    private readonly Dictionary<ulong, string> _ownerSessions = [];
    private readonly HashSet<(ulong, string)> _retiredSessions = [];
    private readonly HashSet<ulong> _replyPeers = [];
    private string _hostSession = "";
    private string _roster = "";
    private string _localCharacter = "";
    private int _localRevision;
    private int _hostRevision = 1;
    private int _requestRevision = 1;
    private int _appliedRevision;
    private int _appliedRequest;
    private double _sendElapsed = 0.1;
    private double _retryElapsed = 1;
    private bool _pendingLocal;
    private bool _needSnapshot = true;
    private bool _broadcast;
    private bool _disposed;
    private bool _registered;
    private readonly LobbyPortraitCropTransport? _transport;

    internal event Action? Changed;

    internal LobbyPortraitCropSync(StartRunLobby lobby)
    {
        _lobby = lobby;
        _net = lobby.NetService;
        // 同一房间重建界面时沿用本机网络会话并递增请求序号，使已排队的旧请求可被房主识别并拒绝。
        _peerSession = _net.Type == NetGameType.Client
            ? PeerSessions.GetValue(lobby, static _ => new PeerSessionState())
            : new PeerSessionState();
        _session = _peerSession.Session;
        if (_net.Type is NetGameType.Host or NetGameType.Client)
        {
            _transport = new LobbyPortraitCropTransport(_net, Receive);
            _net.Disconnected += OnDisconnected;
            _registered = true;
        }
        RefreshRoster();
    }

    /// <summary>读取本房间已确认的取景；本机未确认编辑立即显示，单机使用本地偏好。</summary>
    internal LobbyPortraitCrop Read(ulong playerId, string characterId)
    {
        if (_disposed) return LobbyPortraitCrop.Default;
        if (_entries.TryGetValue((playerId, characterId), out var entry)) return entry.Crop;
        return playerId == _net.NetId
            ? LobbyPortraitCropPreferences.Read(characterId,
                _lobby.Players.FirstOrDefault(player => player.id == playerId).character?.CharacterSelectBg)
            : CurrentCharacter(playerId) == characterId
                ? LobbyPortraitCropProfile.Read(characterId,
                    _lobby.Players.FirstOrDefault(player => player.id == playerId).character?.CharacterSelectBg)
                : LobbyPortraitCrop.Default;
    }

    /// <summary>只编辑本机当前角色，立即更新预览；不写盘，也不在鼠标移动时直接发包。</summary>
    internal void UpdateLocal(string characterId, LobbyPortraitCrop crop)
    {
        if (_disposed || _net.Type is not (NetGameType.Singleplayer or NetGameType.Host or NetGameType.Client)) return;
        RefreshRoster();
        if (characterId != _localCharacter || characterId.Length == 0) return;
        SetLocal(crop.Normalize());
    }

    /// <summary>观察角色与成员变化，将自动发送及房主广播限制为每秒最多十轮。</summary>
    internal void Tick(double delta)
    {
        if (_disposed) return;
        RefreshRoster();
        _sendElapsed += Math.Max(0, delta);
        _retryElapsed += Math.Max(0, delta);
        if (_sendElapsed >= 0.1) SendPending(false);
    }

    /// <summary>立即发送最后一次编辑；持久化由调用方单独保存，避免重复写盘。</summary>
    internal void Flush()
    {
        if (_disposed) return;
        RefreshRoster();
        SendPending(true);
    }

    private ulong HostId => _net.Type == NetGameType.Host ? _net.NetId
        : (_net as INetClientGameService)?.NetClient?.HostNetId ?? 0;

    private string? CurrentCharacter(ulong id)
    {
        foreach (var player in _lobby.Players)
            if (player.id == id) return player.character?.Id.ToString();
        return null;
    }

    private void RefreshRoster()
    {
        var players = _lobby.Players.OrderBy(player => player.id).ToArray();
        var signature = string.Join("|", players.Select(player => $"{player.id}:{player.character?.Id}"));
        if (signature == _roster) return;
        _roster = signature;
        var ids = players.Select(player => player.id).ToHashSet();
        foreach (var key in _entries.Keys.Where(key => !ids.Contains(key.Item1)).ToArray()) _entries.Remove(key);
        foreach (var id in _peers.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            _peers.Remove(id);
            _ownerRevisions.Remove(id);
            _ownerSessions.Remove(id);
            _replyPeers.Remove(id);
            _retiredSessions.RemoveWhere(key => key.Item1 == id);
        }
        var local = CurrentCharacter(_net.NetId) ?? "";
        if (local != _localCharacter)
        {
            _localCharacter = local;
            if (local.Length != 0) SetLocal(LobbyPortraitCropPreferences.Read(local,
                players.FirstOrDefault(player => player.id == _net.NetId).character?.CharacterSelectBg), true);
        }
        if (_net.Type == NetGameType.Host)
        {
            foreach (var player in players)
            {
                var character = player.character?.Id.ToString();
                if (character != null && !_entries.ContainsKey((player.id, character)))
                    _entries[(player.id, character)] = new(player.id, character,
                        LobbyPortraitCropProfile.Read(character, player.character?.CharacterSelectBg), 0);
            }
            _hostRevision++;
            _broadcast = true;
        }
        else if (_net.Type == NetGameType.Client)
        {
            _requestRevision = _peerSession.NextRequestRevision();
            _needSnapshot = true;
            _retryElapsed = 1;
        }
        Changed?.Invoke();
    }

    private void SetLocal(LobbyPortraitCrop crop, bool force = false)
    {
        var key = (_net.NetId, _localCharacter);
        if (!force && _entries.TryGetValue(key, out var previous) && previous.Crop == crop) return;
        _localRevision = _peerSession.NextLocalRevision();
        _entries[key] = new(_net.NetId, _localCharacter, crop, _localRevision);
        if (_net.Type == NetGameType.Host)
        {
            _hostRevision++;
            _broadcast = true;
        }
        else if (_net.Type == NetGameType.Client) _pendingLocal = true;
        Changed?.Invoke();
    }

    private void SendPending(bool force)
    {
        if (!_net.IsConnected || _net.Type is not (NetGameType.Host or NetGameType.Client)) return;
        if (_net.Type == NetGameType.Host)
        {
            if (!_broadcast && _replyPeers.Count == 0) return;
            var entries = Capture();
            foreach (var (id, peer) in _peers.OrderBy(pair => pair.Key).ToArray())
                if (_broadcast || _replyPeers.Contains(id))
                {
                    var sent = _transport?.SendToPeer(new LobbyPortraitCropMessage
                    {
                        Operation = LobbyPortraitCropOperation.Snapshot, RoomSession = _session,
                        PeerSession = peer.Session, RequestRevision = peer.Request, Revision = _hostRevision, Entries = entries
                    }, id) == true;
                    // 可靠模式的发送入口仍可能限流或暂时不可达，只有成功入队才清掉此玩家的重试。
                    if (sent) _replyPeers.Remove(id);
                    else _replyPeers.Add(id);
                }
            _broadcast = false;
        }
        else
        {
            if (HostId == 0) return;
            if (_needSnapshot && (force || _retryElapsed >= 1))
                _transport?.SendToHost(new LobbyPortraitCropMessage
                {
                    Operation = LobbyPortraitCropOperation.Request, RoomSession = _hostSession, PeerSession = _session,
                    RequestRevision = _requestRevision, Entries = []
                }, HostId);
            else if (_hostSession.Length != 0 && _pendingLocal && _localCharacter.Length != 0 &&
                     (force || _retryElapsed >= 1 || _lastSentLocal != _localRevision))
            {
                _transport?.SendToHost(new LobbyPortraitCropMessage
                {
                    Operation = LobbyPortraitCropOperation.Proposal, RoomSession = _hostSession, PeerSession = _session,
                    RequestRevision = _requestRevision, Entries = [_entries[(_net.NetId, _localCharacter)]]
                }, HostId);
                _lastSentLocal = _localRevision;
            }
            else return;
            _retryElapsed = 0;
        }
        _sendElapsed = 0;
    }

    private int _lastSentLocal;

    private LobbyPortraitCropEntry[] Capture() => _lobby.Players
        .Where(player => player.character != null).OrderBy(player => player.id)
        .Select(player => _entries.GetValueOrDefault((player.id, player.character.Id.ToString()),
            new LobbyPortraitCropEntry(player.id, player.character.Id.ToString(),
                LobbyPortraitCropProfile.Read(player.character.Id.ToString(), player.character.CharacterSelectBg), 0)))
        .ToArray();

    private void Receive(LobbyPortraitCropMessage message, ulong sender)
    {
        if (_disposed || message.Version != LobbyPortraitCropMessage.Schema ||
            !Enum.IsDefined(message.Operation) || message.PeerSession?.Length != 32 || message.RequestRevision <= 0 ||
            message.Revision < 0 || message.Entries == null || message.Entries.Length > 256) return;
        RefreshRoster();
        if (_net.Type == NetGameType.Host) ReceiveOwner(message, sender);
        else if (_net.Type == NetGameType.Client && sender == HostId) ReceiveSnapshot(message);
    }

    private void ReceiveOwner(LobbyPortraitCropMessage message, ulong sender)
    {
        if (sender == _net.NetId || CurrentCharacter(sender) == null ||
            _retiredSessions.Contains((sender, message.PeerSession))) return;
        if (message.Operation == LobbyPortraitCropOperation.Request)
        {
            if (message.Entries.Length != 0 || (!string.IsNullOrEmpty(message.RoomSession) && message.RoomSession != _session)) return;
            if (_peers.TryGetValue(sender, out var previous))
            {
                if (previous.Session == message.PeerSession && message.RequestRevision < previous.Request) return;
            }
            _peers[sender] = (message.PeerSession, message.RequestRevision);
            _replyPeers.Add(sender);
            return;
        }
        if (message.Operation != LobbyPortraitCropOperation.Proposal || message.RoomSession != _session ||
            message.Entries.Length != 1 || !_peers.TryGetValue(sender, out var currentPeer) ||
            currentPeer.Session != message.PeerSession || currentPeer.Request != message.RequestRevision) return;
        var entry = message.Entries[0];
        if (entry.PlayerId != sender || entry.CharacterId != CurrentCharacter(sender) ||
            entry.Crop != entry.Crop.Normalize() || entry.Revision <= 0) return;
        // 只有携带本房间令牌的真实所有者提案才能切换其会话；旧空请求不能清空已确认序号。
        if (_ownerSessions.GetValueOrDefault(sender) != message.PeerSession)
        {
            if (_ownerSessions.TryGetValue(sender, out var oldSession)) _retiredSessions.Add((sender, oldSession));
            _ownerSessions[sender] = message.PeerSession;
            _ownerRevisions.Remove(sender);
        }
        // 快速换角时提案可能早于本体换角消息到达；丢弃后由所有者带同一最终值重试。
        var last = _ownerRevisions.GetValueOrDefault(sender);
        if (entry.Revision <= last)
        {
            if (entry.Revision == last) _replyPeers.Add(sender);
            return;
        }
        _ownerRevisions[sender] = entry.Revision;
        var changed = !_entries.TryGetValue((sender, entry.CharacterId), out var old) || old.Crop != entry.Crop;
        _entries[(sender, entry.CharacterId)] = entry;
        _hostRevision++;
        _broadcast = true;
        if (changed) Changed?.Invoke();
    }

    private void ReceiveSnapshot(LobbyPortraitCropMessage message)
    {
        if (message.Operation != LobbyPortraitCropOperation.Snapshot || message.PeerSession != _session ||
            message.RoomSession?.Length != 32 || (_hostSession.Length != 0 && message.RoomSession != _hostSession) ||
            message.RequestRevision != _requestRevision || message.Revision < _appliedRevision ||
            (message.Revision == _appliedRevision && message.RequestRevision == _appliedRequest)) return;
        var keys = new HashSet<(ulong, string)>();
        foreach (var entry in message.Entries)
            if (CurrentCharacter(entry.PlayerId) == null || string.IsNullOrWhiteSpace(entry.CharacterId) ||
                entry.CharacterId.Length > 256 || entry.Revision < 0 || entry.Crop != entry.Crop.Normalize() ||
                !keys.Add((entry.PlayerId, entry.CharacterId))) return;
        _hostSession = message.RoomSession;
        _appliedRevision = message.Revision;
        _appliedRequest = message.RequestRevision;
        _needSnapshot = false;
        var changed = false;
        foreach (var entry in message.Entries)
        {
            // 旧确认不能把本机尚未发完的鼠标预览拉回去；确认到当前序号后才结束重试。
            if (entry.PlayerId == _net.NetId && entry.CharacterId == _localCharacter)
            {
                if (entry.Revision != _localRevision || entry.Crop != _entries[(_net.NetId, _localCharacter)].Crop) continue;
                _pendingLocal = false;
            }
            var key = (entry.PlayerId, entry.CharacterId);
            changed |= !_entries.TryGetValue(key, out var old) || old.Crop != entry.Crop;
            _entries[key] = entry;
        }
        if (changed) Changed?.Invoke();
    }

    private void OnDisconnected(NetErrorInfo _) => Dispose();

    /// <summary>解绑本实例处理器并清空房间缓存；已排队的旧委托通过 disposed 检查失效。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_registered)
        {
            _transport?.Dispose();
            _net.Disconnected -= OnDisconnected;
            _registered = false;
        }
        _entries.Clear();
        _peers.Clear();
        _ownerRevisions.Clear();
        _ownerSessions.Clear();
        _retiredSessions.Clear();
        _replyPeers.Clear();
        Changed = null;
    }

    private sealed class PeerSessionState
    {
        private int _requestRevision = 1;
        private int _localRevision;

        internal string Session { get; } = Guid.NewGuid().ToString("N");

        internal int NextRequestRevision() => Interlocked.Increment(ref _requestRevision);

        internal int NextLocalRevision() => Interlocked.Increment(ref _localRevision);
    }
}
