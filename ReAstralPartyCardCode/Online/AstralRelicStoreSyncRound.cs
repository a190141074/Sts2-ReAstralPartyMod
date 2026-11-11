// 用途：管理筹码商店一次主机快照的请求、确认和放行，不依赖游戏节点或网络传输。
// 此处只保存本次传输的快照；玩法状态仍保存在 AstralRelicStore 的 RunSavedData 中。
namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal enum AstralRelicStoreSyncPhase { MapReady, BeforeRoom }
internal enum AstralRelicStoreSyncKind { Request, Snapshot, Acknowledge, Release, Abort }

internal readonly record struct AstralRelicStoreSyncScope(
    string RunSeed, int ActIndex, int MapGeneration, int Sequence,
    AstralRelicStoreSyncPhase Phase, int Col, int Row);

internal readonly record struct AstralRelicStoreNodeSnapshot(int ActIndex, int Col, int Row);

internal sealed record AstralRelicStoreSyncState(
    bool Enabled, AstralRelicStoreNodeSnapshot[] Nodes, string[] ConsumedActKeys, string PlatformsJson = "");

internal readonly record struct AstralRelicStoreSyncPacket(
    AstralRelicStoreSyncKind Kind, AstralRelicStoreSyncScope Scope, int Revision,
    AstralRelicStoreSyncState? State = null, string Error = "",
    bool CatchUp = false, int HostSequence = 0, int HostMapGeneration = 0,
    string RunId = "", string ClientSessionId = "");

/// <summary>所有当前连接的玩家应用同一份主机快照后，才允许本次房间流程继续。</summary>
internal sealed class AstralRelicStoreSyncRound
{
    private readonly bool _isHost;
    private readonly ulong _hostId;
    private readonly HashSet<ulong> _peers;
    private readonly HashSet<ulong> _acknowledged = [];
    private readonly Action<ulong, AstralRelicStoreSyncPacket> _send;
    private readonly Action<AstralRelicStoreSyncState> _apply;
    private readonly AstralRelicStoreSyncPacket _snapshot;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _appliedRevision;
    private string? _failure;

    public AstralRelicStoreSyncScope Scope { get; }
    public Task Completion => _completion.Task;
    public int AppliedRevision => _appliedRevision;
    public AstralRelicStoreSyncState? State => _snapshot.State;

    public AstralRelicStoreSyncRound(bool isHost, ulong hostId, AstralRelicStoreSyncScope scope,
        int revision, IEnumerable<ulong> peers, AstralRelicStoreSyncState? state,
        Action<ulong, AstralRelicStoreSyncPacket> send, Action<AstralRelicStoreSyncState> apply)
    {
        _isHost = isHost;
        _hostId = hostId;
        Scope = scope;
        _peers = peers.ToHashSet();
        _send = send;
        _apply = apply;
        _appliedRevision = isHost ? revision : -1;
        _snapshot = new(AstralRelicStoreSyncKind.Snapshot, scope, revision, state);
    }

    /// <summary>首次发送和每秒重试共用同一份快照，不重新选择节点或推进随机流。</summary>
    public void Retry()
    {
        if (_completion.Task.IsCompleted)
            return;
        if (!_isHost)
        {
            _send(_hostId, new(AstralRelicStoreSyncKind.Request, Scope, _appliedRevision));
            return;
        }
        foreach (var peer in _peers.Order())
            if (!_acknowledged.Contains(peer))
                _send(peer, _snapshot);
        TryRelease();
    }

    /// <summary>只接受本次流程及正确发送方的消息；确认消息不会修改玩法数据。</summary>
    public void Receive(AstralRelicStoreSyncPacket packet, ulong senderId)
    {
        if (packet.Scope != Scope || (_isHost ? !_peers.Contains(senderId) : senderId != _hostId))
            return;
        if (_isHost)
        {
            if (packet.Kind == AstralRelicStoreSyncKind.Request)
            {
                _send(senderId, _snapshot);
                if (_completion.Task.IsCompleted)
                    SendOutcome(senderId);
            }
            else if (packet.Kind == AstralRelicStoreSyncKind.Acknowledge && packet.Revision == _snapshot.Revision)
            {
                _acknowledged.Add(senderId);
                if (_completion.Task.IsCompleted)
                    SendOutcome(senderId);
                else
                    TryRelease();
            }
            else if (packet.Kind == AstralRelicStoreSyncKind.Abort && !_completion.Task.IsCompleted)
                Fail(packet.Error);
            return;
        }

        if (_completion.Task.IsCompleted)
            return;
        if (packet.Kind == AstralRelicStoreSyncKind.Snapshot && packet.State != null
            && packet.Revision >= _snapshot.Revision && packet.Revision >= _appliedRevision)
        {
            try
            {
                if (packet.Revision != _appliedRevision)
                {
                    _apply(packet.State);
                    _appliedRevision = packet.Revision;
                }
                _send(_hostId, new(AstralRelicStoreSyncKind.Acknowledge, Scope, _appliedRevision));
            }
            catch (Exception exception)
            {
                Fail(exception.Message);
            }
        }
        else if (packet.Kind == AstralRelicStoreSyncKind.Release && packet.Revision == _appliedRevision)
            _completion.TrySetResult();
        else if (packet.Kind == AstralRelicStoreSyncKind.Abort)
        {
            _failure = packet.Error;
            _completion.TrySetException(new InvalidOperationException(packet.Error));
        }
    }

    /// <summary>掉线玩家不再参与确认；本地断线由 Cancel 取消整个等待。</summary>
    public void RemovePeer(ulong peer)
    {
        _peers.Remove(peer);
        _acknowledged.Remove(peer);
        if (_isHost && !_completion.Task.IsCompleted)
            TryRelease();
    }

    /// <summary>等待期间重新连接的玩家也须确认；已经放行的轮次不再扩大确认集合。</summary>
    public void AddPeer(ulong peer)
    {
        if (_isHost && !_completion.Task.IsCompleted && _peers.Add(peer))
            _acknowledged.Remove(peer);
    }

    /// <summary>重连客户端确认同一版本的补齐快照后，可满足当前主机等待。</summary>
    public void ConfirmPeerFromCatchUp(ulong peer, int revision)
    {
        if (_isHost && _peers.Contains(peer) && revision == _snapshot.Revision && !_completion.Task.IsCompleted)
        {
            _acknowledged.Add(peer);
            TryRelease();
        }
    }

    public void Cancel() => _completion.TrySetCanceled();

    /// <summary>将超时或应用失败传达给其他端，阻止使用未确认的状态生成房间。</summary>
    public void Fail(string error)
    {
        if (_completion.Task.IsCompleted)
            return;
        _failure = error;
        _completion.TrySetException(new InvalidOperationException(error));
        if (_isHost)
        {
            foreach (var peer in _peers.Order())
                SendOutcome(peer);
        }
        else
            _send(_hostId, new(AstralRelicStoreSyncKind.Abort, Scope, _appliedRevision, Error: error));
    }

    private void TryRelease()
    {
        if (!_peers.IsSubsetOf(_acknowledged))
            return;
        _completion.TrySetResult();
        foreach (var peer in _peers.Order())
            SendOutcome(peer);
    }

    private void SendOutcome(ulong peer)
    {
        _send(peer, new(_failure == null ? AstralRelicStoreSyncKind.Release : AstralRelicStoreSyncKind.Abort,
            Scope, _snapshot.Revision, Error: _failure ?? ""));
    }
}
