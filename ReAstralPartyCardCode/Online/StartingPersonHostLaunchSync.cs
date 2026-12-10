using System;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal static class StartingPersonHostLaunchSync
{
    private static readonly object Gate = new();
    private static Session? _session;

    /// <summary>将收包委托绑定到实际连接和准备房间；成功转场后保留这份注册。</summary>
    public static void Register(INetGameService? netService = null, StartRunLobby? lobby = null)
    {
        netService ??= RunManager.Instance?.NetService;
        if (netService == null || netService.Type is not (NetGameType.Host or NetGameType.Client))
            return;

        lock (Gate)
        {
            if (ReferenceEquals(_session?.NetService, netService) &&
                (lobby == null || ReferenceEquals(_session.Lobby, lobby)))
                return;

            UnregisterLocked();
            var session = new Session(netService, lobby);
            session.Handler = (message, sender) => HandleLaunchMessage(session, message, sender);
            session.Disconnected = _ => EndSession(session);
            // 注册可能立即投递本体已缓冲的消息，先发布身份再挂委托。
            _session = session;
            netService.Disconnected += session.Disconnected;
            netService.RegisterMessageHandler(session.Handler);
        }

        MainFile.Logger.Info("[StartingPersonHostLaunchSync] Registered host-launch message handler.");
    }

    public static void Unregister()
    {
        lock (Gate)
            UnregisterLocked();
    }

    /// <summary>只解除捕获房间的断开收尾；成功转场继续等待本局人格广播。</summary>
    internal static void EndLobby(StartRunLobby? lobby, bool disconnectSession)
    {
        if (!disconnectSession || lobby == null) return;
        lock (Gate)
            if (ReferenceEquals(_session?.Lobby, lobby)) UnregisterLocked();
    }

    /// <summary>捕获本次 StartRun 的连接及 RunState，旧异步任务不得完成新会话。</summary>
    internal static Bootstrap BeginBootstrap(RunState runState)
    {
        Register();
        lock (Gate)
        {
            var netService = RunManager.Instance?.NetService;
            if (_session != null && (!ReferenceEquals(_session.NetService, netService) ||
                                     netService?.Type is not (NetGameType.Host or NetGameType.Client)))
                UnregisterLocked();
            var bootstrap = new Bootstrap(_session, runState);
            if (_session != null)
            {
                if (_session.Bootstrap != null)
                {
                    _session.Bootstrap.Cancelled = true;
                    _session.PendingLaunch = null;
                }
                _session.Bootstrap = bootstrap;
                // 新 bootstrap 不等待旧界面的任务；旧任务仍完整 await，但失去写入本会话的资格。
                _session.LaunchTask = null;
                if (_session.PendingLaunch is { } pending && pending.RunKey != bootstrap.RunKey)
                    _session.PendingLaunch = null;
            }
            return bootstrap;
        }
    }

    internal static bool IsCurrentBootstrap(Bootstrap bootstrap)
    {
        lock (Gate) return IsCurrentBootstrapLocked(bootstrap);
    }

    internal static void CancelBootstrap(Bootstrap bootstrap)
    {
        lock (Gate)
        {
            if (!OwnsBootstrapLocked(bootstrap)) return;
            bootstrap.Cancelled = true;
            if (bootstrap.Session != null) bootstrap.Session.PendingLaunch = null;
        }
    }

    /// <summary>仅在设置同步与初始点命令完成后释放当前连接的一份匹配广播。</summary>
    internal static void MarkBootstrapReady(Bootstrap bootstrap)
    {
        lock (Gate)
        {
            if (!IsCurrentBootstrapLocked(bootstrap)) return;
            bootstrap.Ready = true;
            if (bootstrap.Session?.PendingLaunch is not { } pending) return;
            bootstrap.Session.PendingLaunch = null;
            DispatchLaunchLocked(bootstrap, pending);
        }
    }

    public static void BroadcastLaunch(RunState runState, IReadOnlyList<string> serializedRelicOptionIds)
    {
        ArgumentNullException.ThrowIfNull(runState);
        ArgumentNullException.ThrowIfNull(serializedRelicOptionIds);

        var netService = _session?.NetService ?? RunManager.Instance?.NetService;
        if (netService == null || netService.Type != NetGameType.Host || !netService.IsConnected)
            return;

        var runKey = StartingPersonRelicSelectionPatch.GetRunKey(runState);
        var relicOptionIds = serializedRelicOptionIds.ToList();
        netService.SendMessage(new StartingPersonHostLaunchMessage(runKey, relicOptionIds));
        MainFile.Logger.Info(
            $"[StartingPersonHostLaunchSync] Host broadcast persona-selection launch | runKey={runKey} options={relicOptionIds.Count} ids={FormatPayloadSummary(relicOptionIds)}.");
    }

    private static void HandleLaunchMessage(Session session, StartingPersonHostLaunchMessage message, ulong senderId)
    {
        lock (Gate)
        {
            if (!ReferenceEquals(_session, session) || !session.NetService.IsConnected ||
                session.NetService.Type != NetGameType.Client) return;
            var expectedHostNetId = LobbyGameplayNetRoleHelper.GetHostNetId(session.NetService);
            if (expectedHostNetId == 0UL || senderId != expectedHostNetId)
            {
                MainFile.Logger.Warn(
                    $"[StartingPersonHostLaunchSync] Rejected host-launch from non-host sender | runKey={message.RunKey} sender={senderId} expectedHost={expectedHostNetId}.");
                return;
            }

            var bootstrap = session.Bootstrap;
            if (bootstrap != null && (!OwnsBootstrapLocked(bootstrap) || message.RunKey != bootstrap.RunKey))
                return;
            // 消息结构含可变 List，缓冲及异步投递均使用接收时的独立副本。
            var pending = new StartingPersonHostLaunchMessage(message.RunKey, message.RelicOptionIds.ToList());
            MainFile.Logger.Info(
                $"[StartingPersonHostLaunchSync] Client received host-launch | runKey={message.RunKey} sender={senderId} options={pending.RelicOptionIds.Count} ids={FormatPayloadSummary(pending.RelicOptionIds)}.");
            if (bootstrap?.Ready != true)
                session.PendingLaunch = pending;
            else
                DispatchLaunchLocked(bootstrap, pending);
        }
    }

    private static bool OwnsBootstrapLocked(Bootstrap bootstrap) =>
        !bootstrap.Cancelled && ReferenceEquals(_session, bootstrap.Session) &&
        (bootstrap.Session == null ||
         ReferenceEquals(bootstrap.Session.Bootstrap, bootstrap));

    private static bool IsCurrentBootstrapLocked(Bootstrap bootstrap) =>
        OwnsBootstrapLocked(bootstrap) && (bootstrap.Session == null || bootstrap.Session.NetService.IsConnected) &&
        ReferenceEquals(RunManager.Instance?.DebugOnlyGetState(), bootstrap.RunState);

    private static void DispatchLaunchLocked(Bootstrap bootstrap, StartingPersonHostLaunchMessage message)
    {
        if (!IsCurrentBootstrapLocked(bootstrap) || message.RunKey != bootstrap.RunKey) return;
        var session = bootstrap.Session!;
        if (session.LaunchTask is { IsCompleted: false }) return;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.LaunchTask = completion.Task;
        _ = DispatchLaunchAsync(bootstrap, message, completion);
    }

    /// <summary>观察全部投递异常；关闭或失败释放原任务，后续广播可以重试。</summary>
    private static async Task DispatchLaunchAsync(Bootstrap bootstrap, StartingPersonHostLaunchMessage message,
        TaskCompletionSource<bool> completion)
    {
        try
        {
            var opened = await StartingPersonNeowReadyFlow.HandleReadyLaunchAsync(
                message.RunKey, "host_broadcast", message.RelicOptionIds, bootstrap.RunState);
            completion.TrySetResult(opened);
        }
        catch (Exception error)
        {
            MainFile.Logger.Error($"[StartingPersonHostLaunchSync] Host-launch delivery failed | runKey={message.RunKey}: {error}");
            completion.TrySetResult(false);
        }
        finally
        {
            lock (Gate)
                if (IsCurrentBootstrapLocked(bootstrap) &&
                    ReferenceEquals(bootstrap.Session!.LaunchTask, completion.Task))
                    bootstrap.Session.LaunchTask = null;
        }
    }

    private static void EndSession(Session session)
    {
        lock (Gate)
            if (ReferenceEquals(_session, session)) UnregisterLocked();
    }

    private static void UnregisterLocked()
    {
        if (_session is not { } session) return;
        _session = null;
        if (session.Bootstrap != null) session.Bootstrap.Cancelled = true;
        session.PendingLaunch = null;
        session.NetService.UnregisterMessageHandler(session.Handler);
        session.NetService.Disconnected -= session.Disconnected;
    }

    internal sealed class Session(INetGameService netService, StartRunLobby? lobby)
    {
        internal readonly INetGameService NetService = netService;
        internal readonly StartRunLobby? Lobby = lobby;
        internal MessageHandlerDelegate<StartingPersonHostLaunchMessage> Handler = null!;
        internal Action<NetErrorInfo> Disconnected = null!;
        internal Bootstrap? Bootstrap;
        internal StartingPersonHostLaunchMessage? PendingLaunch;
        internal Task<bool>? LaunchTask;
    }

    internal sealed class Bootstrap(Session? session, RunState runState)
    {
        internal readonly Session? Session = session;
        internal readonly RunState RunState = runState;
        internal readonly string RunKey = StartingPersonRelicSelectionPatch.GetRunKey(runState);
        internal bool Ready;
        internal bool Cancelled;
    }

    private static string FormatPayloadSummary(IReadOnlyList<string> serializedRelicOptionIds)
    {
        if (serializedRelicOptionIds.Count == 0)
            return "<empty>";

        const int limit = 4;
        var preview = string.Join(", ", serializedRelicOptionIds.Take(limit));
        return serializedRelicOptionIds.Count > limit
            ? $"{preview}, ... ({serializedRelicOptionIds.Count} total)"
            : preview;
    }
}

public struct StartingPersonHostLaunchMessage : INetMessage, IPacketSerializable
{
    private const int SchemaVersion = 2;

    public string RunKey { get; set; }
    public List<string> RelicOptionIds { get; set; }

    public StartingPersonHostLaunchMessage(string runKey, List<string>? relicOptionIds = null)
    {
        RunKey = runKey;
        RelicOptionIds = relicOptionIds ?? [];
    }

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(SchemaVersion);
        writer.WriteString(RunKey);
        writer.WriteInt(RelicOptionIds.Count);
        foreach (var relicOptionId in RelicOptionIds)
            writer.WriteString(relicOptionId);
    }

    public void Deserialize(PacketReader reader)
    {
        var version = reader.ReadInt();
        RunKey = reader.ReadString();
        RelicOptionIds = [];
        if (version < 2)
            return;

        var count = reader.ReadInt();
        for (var i = 0; i < count; i++)
            RelicOptionIds.Add(reader.ReadString());
    }
}
