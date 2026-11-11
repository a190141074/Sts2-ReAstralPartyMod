// 用途：连接筹码商店的保存状态、纯协议轮次和当前局网络生命周期。
// 等待使用异步任务并保留 Godot 主线程上下文，不能阻塞网络 Update 或跨局保留消息。
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using System.Text.Json;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal static class AstralRelicStoreMapSync
{
    private static Session? _session;

    /// <summary>在局初始化时绑定网络服务，并在换局或换服务时解除旧订阅。</summary>
    public static void Register(INetGameService? netService = null)
    {
        var manager = RunManager.Instance;
        var run = manager?.DebugOnlyGetState();
        var lobby = manager?.RunLobby;
        netService ??= manager?.NetService;
        if (run == null || netService == null || lobby == null)
            return;
        if (_session is { } existing && ReferenceEquals(existing.Run, run)
            && ReferenceEquals(existing.Net, netService) && !existing.IsDisposed)
            return;
        _session?.Dispose();
        _session = null;
        if (netService.Type is not (NetGameType.Host or NetGameType.Client))
            return;
        _session = new(run, netService, lobby);
        MainFile.Logger.Info($"[AstralRelicStoreMapSync] Registered | role={netService.Type} | seed={run.Rng.StringSeed}");
    }

    /// <summary>标记主机保存数据的变化；完整快照在下一个可等待的关口统一发布。</summary>
    public static void NotifyStateChanged(RunState run)
    {
        if (_session is { } session && ReferenceEquals(session.Run, run) && session.Net.Type == NetGameType.Host)
            session.Revision++;
    }

    /// <summary>读档客户端在重建房间期间允许向仍在局内的主机请求补齐状态。</summary>
    public static void RegisterForLoadedRun()
    {
        Register();
        if (_session is { Net.Type: NetGameType.Client } session)
            session.IsLoading = true;
    }

    /// <summary>重连恢复结束后对齐主机轮次，随后重新参与所有玩家的房间同步。</summary>
    public static void CompleteLoad()
    {
        if (_session is not { } session)
            return;
        session.IsLoading = false;
        session.IsCatchUpRound = false;
        if (session.CatchUpSequence is { } sequence)
            session.Sequence = sequence;
    }

    /// <summary>地图准备或退出旧房间后确认整份主机状态，失败时阻止调用方继续生成房间。</summary>
    public static async Task EnsureSyncedAsync(RunState run, AstralRelicStoreSyncPhase phase)
    {
        var manager = RunManager.Instance;
        // 回放读取既有保存状态，不参与选点、设置同步或主客机握手。
        if (manager?.NetService?.Type == NetGameType.Replay)
        {
            AstralRelicStoreMapIconPatch.RefreshMapIcons();
            return;
        }
        Register();
        await ReAstralPartyRunSettingsSync.EnsureSyncedAsync(run);
        if (manager?.NetService.Type == NetGameType.Singleplayer)
        {
            PrepareState(run, phase);
            AstralRelicStoreMapIconPatch.RefreshMapIcons();
            return;
        }
        var session = _session;
        if (session == null || !ReferenceEquals(session.Run, run))
            throw new InvalidOperationException("筹码商店同步尚未绑定当前局网络服务。");

        await session.Transitions.WaitAsync(session.Cancellation.Token);
        try
        {
            session.Cancellation.Token.ThrowIfCancellationRequested();
            var isHost = session.Net.Type == NetGameType.Host;
            if (isHost)
                PrepareState(run, phase);
            var coord = run.CurrentMapCoord;
            var scope = new AstralRelicStoreSyncScope(run.Rng.StringSeed, run.CurrentActIndex,
                manager!.MapSelectionSynchronizer.MapGenerationCount + session.MapGenerationOffset, ++session.Sequence,
                phase, coord?.col ?? -1, coord?.row ?? -1);
            var hostId = LobbyGameplayNetRoleHelper.GetHostNetId(session.Net);
            if (hostId == 0)
                throw new InvalidOperationException("筹码商店同步未取得房主身份。");
            var round = new AstralRelicStoreSyncRound(isHost, hostId, scope,
                isHost ? session.Revision : session.AppliedRevision,
                session.Lobby.ConnectedPlayerIds.Where(id => id != session.Net.NetId),
                isHost ? CaptureState(run) : null,
                session.Send, state =>
                {
                    AstralRelicStore.ApplySyncState(run, state);
                    ApplyPlatforms(run, state);
                    AstralRelicStoreMapIconPatch.RefreshMapIcons();
                });
            session.PreviousRound = session.Round;
            session.Round = round;
            session.IsCatchUpRound = false;
            MainFile.Logger.Info($"[AstralRelicStoreMapSync] Begin | role={session.Net.Type} | scope={scope} | revision={session.Revision}");
            foreach (var queued in session.EarlyPackets.Where(pair => pair.Value.Packet.Scope == scope).ToArray())
            {
                session.EarlyPackets.Remove(queued.Key);
                session.ReceiveForRound(queued.Value.Packet, queued.Key);
            }
            round.Retry();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(session.Cancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                while (!round.Completion.IsCompleted)
                {
                    await Task.WhenAny(round.Completion, Task.Delay(1000, timeout.Token));
                    timeout.Token.ThrowIfCancellationRequested();
                    round.Retry();
                }
                await round.Completion;
            }
            catch (OperationCanceledException) when (!session.Cancellation.IsCancellationRequested)
            {
                round.Fail("筹码商店同步超过 30 秒，已停止本次房间流程，请确认主客机 Mod 版本及网络连接。");
                await round.Completion;
            }
            session.AppliedRevision = Math.Max(session.AppliedRevision, round.AppliedRevision);
            AstralRelicStoreMapIconPatch.RefreshMapIcons();
            MainFile.Logger.Info($"[AstralRelicStoreMapSync] Released | scope={scope} | revision={round.AppliedRevision}");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            MainFile.Logger.Error($"[AstralRelicStoreMapSync] Failed: {exception}");
            AstralNotificationService.ShowError(AstralNotificationModule.Multiplayer, exception.Message, "筹码商店同步失败");
            throw;
        }
        finally
        {
            session.Transitions.Release();
        }
    }

    private static void PrepareState(RunState run, AstralRelicStoreSyncPhase phase)
    {
        if (phase == AstralRelicStoreSyncPhase.MapReady)
        {
            AstralRelicStoreMapHelper.ModifyGeneratedMap(run, run.Map, run.CurrentActIndex);
            NodePlatformGeneration.Prepare(run);
        }
        else
            AstralRelicStoreMapHelper.PrepareBeforeRoom(run);
    }

    // 地块搭乘同一次地图准备屏障；沿用已验证的重试、会话身份和重连流程，不再增加互相等待的第二轮协议。
    private static AstralRelicStoreSyncState CaptureState(RunState run) =>
        AstralRelicStore.CaptureSyncState(run) with { PlatformsJson = JsonSerializer.Serialize(NodePlatformState.Get(run)) };

    private static void ApplyPlatforms(RunState run, AstralRelicStoreSyncState snapshot)
    {
        var platforms = JsonSerializer.Deserialize<NodePlatformRunData>(snapshot.PlatformsJson)
            ?? throw new InvalidOperationException("房主地块快照为空。");
        NodePlatformState.ApplySnapshot(run, platforms);
        NodePlatformState.RestoreMap(run);
    }

    private sealed class Session : IDisposable
    {
        public readonly RunState Run;
        public readonly INetGameService Net;
        public readonly RunLobby Lobby;
        public readonly CancellationTokenSource Cancellation = new();
        public readonly SemaphoreSlim Transitions = new(1, 1);
        // 每个发送方只保留下一轮的最后一条消息，不建立另一份可修改的玩法状态。
        public readonly Dictionary<ulong, AstralRelicStoreMapMessage> EarlyPackets = [];
        public AstralRelicStoreSyncRound? Round;
        public AstralRelicStoreSyncRound? PreviousRound;
        public int Sequence;
        public int Revision;
        public int AppliedRevision;
        public int MapGenerationOffset;
        public int? CatchUpSequence;
        public bool IsLoading;
        public bool IsCatchUpRound;
        private readonly HashSet<ulong> _rejoinedPeers = [];
        private readonly Dictionary<ulong, AstralRelicStoreSyncRound> _catchUpRounds = [];
        // 会话身份不参与玩法 RNG；同种子重新开局时，旧快照也不能满足新客户端的请求。
        private readonly string _sessionId = Guid.NewGuid().ToString("N");
        private readonly Dictionary<ulong, string> _clientSessions = [];
        private string? _hostRunId;
        public bool IsDisposed { get; private set; }

        public Session(RunState run, INetGameService net, RunLobby lobby)
        {
            Run = run;
            Net = net;
            Lobby = lobby;
            net.RegisterMessageHandler<AstralRelicStoreMapMessage>(Receive);
            net.Disconnected += OnDisconnected;
            lobby.RemotePlayerDisconnected += OnPeerDisconnected;
            lobby.PlayerRejoined += OnPlayerRejoined;
        }

        public void Send(ulong peer, AstralRelicStoreSyncPacket packet)
        {
            if (IsDisposed || !Net.IsConnected)
                return;
            packet = Net.Type == NetGameType.Host
                ? packet with { RunId = _sessionId, ClientSessionId = _clientSessions.GetValueOrDefault(peer, "") }
                : packet with { RunId = _hostRunId ?? "", ClientSessionId = _sessionId };
            if (Net.Type == NetGameType.Client
                && ((packet.Kind == AstralRelicStoreSyncKind.Request && IsLoading) || IsCatchUpRound))
                packet = packet with { CatchUp = true };
            var message = new AstralRelicStoreMapMessage(packet);
            if (Net.Type == NetGameType.Host)
                Net.SendMessage(message, peer);
            else
                Net.SendMessage(message);
        }

        private void Receive(AstralRelicStoreMapMessage message, ulong sender)
        {
            var packet = message.Packet;
            if (IsDisposed || packet.Scope.RunSeed != Run.Rng.StringSeed)
                return;
            var hostId = LobbyGameplayNetRoleHelper.GetHostNetId(Net);
            if (Net.Type == NetGameType.Client ? sender != hostId : !Lobby.ConnectedPlayerIds.Contains(sender))
                return;
            if (Net.Type == NetGameType.Client)
            {
                if (packet.ClientSessionId != _sessionId || string.IsNullOrEmpty(packet.RunId)
                    || (_hostRunId != null && packet.RunId != _hostRunId))
                    return;
                _hostRunId ??= packet.RunId;
            }
            else
            {
                if (packet.RunId != _sessionId
                    && (packet.Kind != AstralRelicStoreSyncKind.Request || packet.RunId.Length != 0))
                    return;
                if (packet.Kind == AstralRelicStoreSyncKind.Request && packet.ClientSessionId.Length != 0)
                    _clientSessions[sender] = packet.ClientSessionId;
                else if (!_clientSessions.TryGetValue(sender, out var clientSession)
                    || packet.ClientSessionId != clientSession)
                    return;
            }
            if (Net.Type == NetGameType.Client && packet.CatchUp && !IsLoading)
                return;
            // 新加入的客户端会独自重建已存在的地图和房间；主机无需再次运行这些本体流程。
            if (Net.Type == NetGameType.Host && packet.CatchUp && _rejoinedPeers.Contains(sender)
                && (_catchUpRounds.TryGetValue(sender, out var catchUp) && catchUp.Scope == packet.Scope
                    || Round?.Scope != packet.Scope))
            {
                if (packet.Kind == AstralRelicStoreSyncKind.Request)
                {
                    if (catchUp == null || catchUp.Scope != packet.Scope)
                    {
                        var hostSequence = Sequence;
                        var hostGeneration = RunManager.Instance.MapSelectionSynchronizer.MapGenerationCount;
                        var pending = Round is { Completion.IsCompleted: false } ? Round : null;
                        catchUp = new(true, hostId, packet.Scope, pending?.AppliedRevision ?? Revision, [sender],
                            pending?.State ?? CaptureState(Run),
                            (peer, response) => Send(peer, response with
                            { CatchUp = true, HostSequence = hostSequence, HostMapGeneration = hostGeneration }), _ => { });
                        _catchUpRounds[sender] = catchUp;
                    }
                }
                catchUp?.Receive(packet, sender);
                if (catchUp?.Completion.IsCompletedSuccessfully == true)
                    Round?.ConfirmPeerFromCatchUp(sender, catchUp.AppliedRevision);
                return;
            }
            if (Round?.Scope == packet.Scope)
            {
                ReceiveForRound(packet, sender);
                return;
            }
            if (PreviousRound?.Scope == packet.Scope)
            {
                PreviousRound.Receive(packet, sender);
                return;
            }
            // 对端可以先完成加载；等本端进入同一关口后再校验地图并应用快照。
            if (packet.Scope.Sequence == Sequence + 1
                && packet.Scope.ActIndex >= Run.CurrentActIndex
                && packet.Kind is AstralRelicStoreSyncKind.Request or AstralRelicStoreSyncKind.Snapshot)
                EarlyPackets[sender] = message;
        }

        public void ReceiveForRound(AstralRelicStoreSyncPacket packet, ulong sender)
        {
            if (Net.Type == NetGameType.Client && packet.CatchUp)
            {
                IsCatchUpRound = true;
                CatchUpSequence = packet.HostSequence;
                MapGenerationOffset = packet.HostMapGeneration
                    - RunManager.Instance.MapSelectionSynchronizer.MapGenerationCount;
            }
            Round?.Receive(packet, sender);
        }

        private void OnPlayerRejoined(ulong peer)
        {
            _rejoinedPeers.Add(peer);
            Round?.AddPeer(peer);
        }

        private void OnPeerDisconnected(ulong peer)
        {
            EarlyPackets.Remove(peer);
            Round?.RemovePeer(peer);
            if (_catchUpRounds.Remove(peer, out var catchUp))
                catchUp.Cancel();
            _rejoinedPeers.Remove(peer);
            _clientSessions.Remove(peer);
        }
        private void OnDisconnected(NetErrorInfo _) => Dispose();

        public void Dispose()
        {
            if (IsDisposed)
                return;
            IsDisposed = true;
            Cancellation.Cancel();
            Round?.Cancel();
            PreviousRound?.Cancel();
            EarlyPackets.Clear();
            foreach (var catchUp in _catchUpRounds.Values)
                catchUp.Cancel();
            _catchUpRounds.Clear();
            _rejoinedPeers.Clear();
            _clientSessions.Clear();
            Net.UnregisterMessageHandler<AstralRelicStoreMapMessage>(Receive);
            Net.Disconnected -= OnDisconnected;
            Lobby.RemotePlayerDisconnected -= OnPeerDisconnected;
            Lobby.PlayerRejoined -= OnPlayerRejoined;
            _ = ReleaseResourcesAsync();
        }

        private async Task ReleaseResourcesAsync()
        {
            // 活跃任务的 finally 仍需释放信号量，因此等取消后的等待全部退出再销毁资源。
            await Transitions.WaitAsync();
            Cancellation.Dispose();
            Transitions.Dispose();
        }
    }
}
