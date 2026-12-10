// 用途：以生产 DLL 和真实 NetMessageBus 核验人格入口运输与 bootstrap 生命周期。
// 约束：仅替代传输接口并观测最终界面方法，不证明真实 Steam 联机或人格界面效果。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;

/// <summary>失败保留原异常并退出非零；所有业务转换均调用生产方法。</summary>
public partial class Harness : Node
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly Assembly Mod = typeof(StartingPersonHostLaunchMessage).Assembly;
    private static readonly Type Sync = Mod.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.StartingPersonHostLaunchSync", true)!;
    private static readonly Type Flow = Mod.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.StartingPersonNeowReadyFlow", true)!;
    private static readonly Type Selection = typeof(StartingPersonRelicSelectionPatch);
    private static readonly Harmony Patches = new("persona_entry_checks");
    private static readonly List<(RunState? Run, string[] Ids)> Deliveries = [];
    private static Task<bool> _deliveryResult = Task.FromResult(false);
    private static Task<bool> _openResult = Task.FromResult(false);
    private static RunState? _lastOpenedRun;
    private static int _opens;
    private static int _deliveryErrors;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            VerifyWireAndGlobalBuffer();
            Patches.Patch(Method(Flow, "HandleReadyLaunchAsync"), prefix: Hook(nameof(ObserveDelivery)));
            await VerifyTransportAsync();
            await VerifyEntryMountsAsync();
            Patches.Unpatch(Method(Flow, "HandleReadyLaunchAsync"), Method(typeof(Harness), nameof(ObserveDelivery)));
            Patches.Patch(Method(Selection, "OpenSelectionOverlayAsync"), prefix: Hook(nameof(ObserveOpen)));
            await VerifyRealTaskLifecycleAsync();
            await VerifyLateRunCompletionAsync();
            await VerifyStaleUiWaitsAsync();
            Invoke(Sync, "Unregister");
            GD.Print($"PERSONA_ENTRY_GODOT_PASS checks={_checks} dll={Mod.Location}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("PERSONA_ENTRY_GODOT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>核对 Schema 2 消息体及消费者注册前的真实全局缓冲。</summary>
    private void VerifyWireAndGlobalBuffer()
    {
        var message = new StartingPersonHostLaunchMessage("early-run", ["first", "second"]);
        var writer = new PacketWriter();
        message.Serialize(writer);
        byte[] bytes = writer.Buffer[..writer.BytePosition];
        var reader = new PacketReader();
        reader.Reset(bytes);
        Check(reader.ReadInt() == 2 && reader.ReadString() == message.RunKey && reader.ReadInt() == 2, "Schema 2 格式改变。");
        Check(reader.ReadString() == "first" && reader.ReadString() == "second", "payload 次序改变。");
        GD.Print("PERSONA_WIRE_SHA256=" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        Check(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() ==
              "8a4efa8edf502d89ecbbd602ce810baa70cc6c9021848a14a871b3e1b33b8f13", "消息体与 195 红色样本不一致。");
        var bus = new NetMessageBus(new PacketReader(), new PacketWriter());
        int received = 0;
        bus.SetBufferMessages(true);
        bus.SendMessageToAllHandlers(message, 7);
        bus.RegisterMessageHandler<StartingPersonHostLaunchMessage>((_, _) => received++);
        Check(received == 0, "全局缓冲期间提前投递。");
        bus.SetBufferMessages(false);
        GD.Print($"EARLY_BROADCAST shouldBuffer={message.ShouldBuffer} received={received}");
        Check(received == 1, "消费者注册前到达的生产广播被丢弃。");
    }

    /// <summary>调用真实 Register、Begin、MarkReady 和捕获委托，不镜像人格投递规则。</summary>
    private async Task VerifyTransportAsync()
    {
        var (service, transport) = NetworkDouble.Create();
        var run = FreshRun("transport-ready");
        SetCurrent(service, run);
        var lobby = FreshLobby(service);
        var ids = new List<string> { "first", "second" };
        transport.Bus.SetBufferMessages(true);
        transport.Bus.SendMessageToAllHandlers(new StartingPersonHostLaunchMessage(Key(run), ids), 7);
        Invoke(Sync, "Register", service, lobby);
        transport.Bus.SetBufferMessages(false);
        ids[0] = "mutated";
        Check(Deliveries.Count == 0, "bootstrap 前提前投递。");
        var pendingMessage = (StartingPersonHostLaunchMessage)Field(CurrentSession()!, "PendingLaunch")!;
        Check(pendingMessage.RelicOptionIds[0] == "first", "bootstrap 前消息没有保留独立 List。");
        var bootstrap = Invoke(Sync, "BeginBootstrap", run)!;
        SetCurrent(service, null);
        var bootIds = new List<string> { "first", "second" };
        Send(transport, run, bootIds);
        bootIds[0] = "mutated-after-bootstrap";
        Invoke(Sync, "MarkBootstrapReady", bootstrap);
        Check(Deliveries.Count == 0, "RunState 未可读时释放广播。");
        SetCurrent(service, run);
        Invoke(Sync, "MarkBootstrapReady", bootstrap);
        Check(Deliveries.Count == 1 && ReferenceEquals(Deliveries[0].Run, run), "未投递捕获的 RunState。");
        Check(Deliveries[0].Ids.SequenceEqual(new[] { "first", "second" }), "payload 副本或次序错误。");
        var pending = new TaskCompletionSource<bool>();
        _deliveryResult = pending.Task;
        Send(transport, run);
        int count = Deliveries.Count;
        Send(transport, run);
        Check(Deliveries.Count == count, "重复广播未复用运行任务。");
        pending.SetResult(false);
        await DrainAsync();
        _deliveryResult = Task.FromResult(false);
        Send(transport, run);
        Check(Deliveries.Count == count + 1, "关闭或失败后不能重试。");
        var loggerError = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Logging.Logger), "Error");
        Patches.Patch(loggerError, prefix: Hook(nameof(ObserveExpectedDeliveryError)));
        _deliveryResult = Task.FromException<bool>(new InvalidOperationException("expected-delivery-error"));
        Send(transport, run);
        Check(_deliveryErrors == 1, "运输异步异常未由生产投递链观察并记录。");
        _deliveryResult = Task.FromResult(false);
        int afterException = Deliveries.Count;
        Send(transport, run);
        Check(Deliveries.Count == afterException + 1, "运输异常后无法重试。");
        Patches.Unpatch(loggerError, Method(typeof(Harness), nameof(ObserveExpectedDeliveryError)));
        count = Deliveries.Count;
        transport.Bus.SendMessageToAllHandlers(new StartingPersonHostLaunchMessage(Key(run), ["bad"]), 99);
        transport.Bus.SendMessageToAllHandlers(new StartingPersonHostLaunchMessage("old-run", ["bad"]), 7);
        Check(Deliveries.Count == count, "非房主或不匹配 runKey 被投递。");

        var staleRun = FreshRun("same-seed-pending");
        SetCurrent(service, staleRun);
        var staleBootstrap = Invoke(Sync, "BeginBootstrap", staleRun)!;
        Send(transport, staleRun);
        var freshRun = FreshRun("same-seed-pending");
        SetCurrent(service, freshRun);
        var freshBootstrap = Invoke(Sync, "BeginBootstrap", freshRun)!;
        Invoke(Sync, "MarkBootstrapReady", freshBootstrap);
        Invoke(Sync, "MarkBootstrapReady", staleBootstrap);
        Check(Deliveries.Count == count, "新 bootstrap 继承了旧同 seed pending。");
        Send(transport, freshRun);
        Check(ReferenceEquals(Deliveries.Last().Run, freshRun), "同 seed 新局使用了旧对象。");
        var oldTask = new TaskCompletionSource<bool>();
        _deliveryResult = oldTask.Task;
        Send(transport, freshRun);
        var nextRun = FreshRun("next-bootstrap");
        SetCurrent(service, nextRun);
        var nextBootstrap = Invoke(Sync, "BeginBootstrap", nextRun)!;
        Invoke(Sync, "MarkBootstrapReady", nextBootstrap);
        _deliveryResult = Task.FromResult(false);
        Send(transport, nextRun);
        Check(ReferenceEquals(Deliveries.Last().Run, nextRun), "旧任务阻塞新 bootstrap。");
        oldTask.SetResult(false);
        await DrainAsync();

        var cancelRun = FreshRun("cancel-run");
        SetCurrent(service, cancelRun);
        var cancelled = Invoke(Sync, "BeginBootstrap", cancelRun)!;
        Send(transport, cancelRun);
        SetCurrent(service, null);
        Invoke(Sync, "CancelBootstrap", cancelled);
        Check(Field(CurrentSession()!, "PendingLaunch") == null, "失败清空 RunState 后 pending 未清理。");
        SetCurrent(service, cancelRun);
        count = Deliveries.Count;
        Invoke(Sync, "MarkBootstrapReady", cancelled);
        Check(Deliveries.Count == count, "已取消 bootstrap 仍能投递。");

        var oldHandler = transport.RegisteredCallbacks.OfType<MessageHandlerDelegate<StartingPersonHostLaunchMessage>>().Last();
        var oldDisconnect = transport.Disconnected!;
        var (newService, newTransport) = NetworkDouble.Create();
        var newRun = FreshRun("new-service");
        SetCurrent(newService, newRun);
        var newLobby = FreshLobby(newService);
        Invoke(Sync, "Register", newService, newLobby);
        var newBootstrap = Invoke(Sync, "BeginBootstrap", newRun)!;
        Invoke(Sync, "MarkBootstrapReady", newBootstrap);
        oldHandler(new StartingPersonHostLaunchMessage(Key(newRun), ["old"]), 7);
        oldDisconnect(default!);
        Invoke(Sync, "CancelBootstrap", cancelled);
        Invoke(Sync, "EndLobby", lobby, true);
        Check(Deliveries.Count == count && CurrentSession() != null, "旧连接或房间触碰了新会话。");
        Invoke(Sync, "EndLobby", newLobby, false);
        Send(newTransport, newRun);
        Check(Deliveries.Count == count + 1, "成功 transfer(false) 解绑了人格注册。");
        var replacement = FreshLobby(newService);
        Invoke(Sync, "Register", newService, replacement);
        Check(Field(CurrentSession()!, "Bootstrap") == null && Field(CurrentSession()!, "PendingLaunch") == null, "新房间未清旧缓存。");
        Invoke(Sync, "EndLobby", newLobby, true);
        Check(CurrentSession() != null, "旧房间 cleanup 清掉新房间。");
        newTransport.DisconnectNow();
        Check(CurrentSession() == null, "Disconnected 未解除注册。");
        var (hostService, hostTransport) = NetworkDouble.Create(NetGameType.Host);
        var hostRun = FreshRun("host-role");
        SetCurrent(hostService, hostRun);
        Invoke(Sync, "Register", hostService, FreshLobby(hostService));
        count = Deliveries.Count;
        Send(hostTransport, hostRun);
        Invoke(Sync, "BroadcastLaunch", hostRun, new List<string> { "host" });
        Check(Deliveries.Count == count && hostTransport.SentMessages.Count == 1, "房主收发角色边界错误。");
        Invoke(Sync, "Unregister");
        var (noneService, _) = NetworkDouble.Create(NetGameType.None);
        Invoke(Sync, "Register", noneService, null);
        Check(CurrentSession() == null, "Pending 角色允许注册。");
    }

    /// <summary>实际 Handle 负责去重与失败释放，只拦截最终覆盖层方法。</summary>
    private async Task VerifyRealTaskLifecycleAsync()
    {
        var (service, _) = NetworkDouble.Create();
        var run = FreshRun("real-task");
        SetCurrent(service, run);
        var open = new TaskCompletionSource<bool>();
        _openResult = open.Task;
        Task<bool> first = Launch(run);
        Check(ReferenceEquals(first, Launch(run)) && _opens == 1, "生产 Handle 未复用正在运行的 Task。");
        CompletedKeys().Add(Key(run));
        Check(ReferenceEquals(first, Launch(run)), "发放后 UI 收尾期间未复用原 Task。");
        CompletedKeys().Remove(Key(run));
        open.SetResult(false);
        Check(!await first, "关闭未返回 false。");
        await DrainAsync();
        _openResult = Task.FromResult(false);
        Task<bool> retry = Launch(run);
        Check(!ReferenceEquals(first, retry) && !await retry && _opens == 2, "失败未释放 Task 去重槽。");
        _openResult = Task.FromException<bool>(new InvalidOperationException("expected-open-error"));
        try { await Launch(run); throw new InvalidOperationException("异常未传播。"); }
        catch (InvalidOperationException error) when (error.Message == "expected-open-error") { Check(true, "异常被观察。"); }
        await DrainAsync();
        _openResult = Task.FromResult(true);
        Check(await Launch(run), "失败重试的成功结果丢失。");
        CompletedKeys().Add(Key(run));
        int count = _opens;
        Check(!await Launch(run) && _opens == count, "已完成重复绕过原 CompletedRunKeys。");
        CompletedKeys().Remove(Key(run));
    }

    /// <summary>同 seed 旧任务不得恢复新页或清除新任务。</summary>
    private async Task VerifyLateRunCompletionAsync()
    {
        var (service, _) = NetworkDouble.Create();
        var oldRun = FreshRun("same-seed-late");
        var newRun = FreshRun("same-seed-late");
        SetCurrent(service, oldRun);
        var oldOpen = new TaskCompletionSource<bool>();
        _openResult = oldOpen.Task;
        Task<bool> oldTask = Launch(oldRun);
        SetCurrent(service, newRun);
        var newOpen = new TaskCompletionSource<bool>();
        _openResult = newOpen.Task;
        Task<bool> newTask = Launch(newRun);
        Check(ReferenceEquals(_lastOpenedRun, newRun), "最终界面没有收到本次 RunState。");
        var pages = (IDictionary)Flow.GetField("ReadyPages", All)!.GetValue(null)!;
        var ancient = (Neow)RuntimeHelpers.GetUninitializedObject(typeof(Neow));
        var constructor = Flow.GetNestedType("ReadyPageState", BindingFlags.NonPublic)!.GetConstructors(All)
            .Single(item => item.GetParameters().Length == 7);
        var kind = Activator.CreateInstance(constructor.GetParameters()[4].ParameterType);
        pages.Add(ancient, constructor.Invoke([Key(newRun), newRun, Array.Empty<EventOption>(), null, kind, false, false]));
        oldOpen.SetResult(false);
        Check(!await oldTask && pages.Contains(ancient), "旧同 seed 收尾恢复了新页。");
        Check(ReferenceEquals(newTask, Launch(newRun)), "旧 finally 清除了新任务槽。");
        pages.Remove(ancient);
        newOpen.SetResult(false);
        Check(!await newTask, "新任务没有完整等待。");
        Check(!await (Task<bool>)Invoke(Flow, "HandleReadyLaunchAsync", Key(newRun), "stale", new List<string>(), oldRun)!, "旧 expectedRunState 被接受。");
    }

    private static bool ObserveDelivery(string runKey, string sourceTag, IReadOnlyList<string>? serializedRelicOptionIds, RunState? expectedRunState, ref Task<bool> __result)
    {
        Deliveries.Add((expectedRunState, serializedRelicOptionIds?.ToArray() ?? []));
        __result = _deliveryResult;
        return false;
    }
    private static bool ObserveOpen(RunState runState, ref Task<bool> __result)
    {
        _lastOpenedRun = runState;
        _opens++;
        __result = _openResult;
        return false;
    }
    private static bool ObserveExpectedDeliveryError(string __0)
    {
        if (!__0.Contains("Host-launch delivery failed", StringComparison.Ordinal) ||
            !__0.Contains("expected-delivery-error", StringComparison.Ordinal)) return true;
        _deliveryErrors++;
        GD.Print("EXPECTED_PERSONA_DELIVERY_ERROR_OBSERVED");
        return false;
    }
    private static Task<bool> Launch(RunState run) => (Task<bool>)Invoke(Flow, "HandleReadyLaunchAsync", Key(run), "isolated", new List<string>(), run)!;
    private static string Key(RunState run) => (string)Invoke(Selection, "GetRunKey", run)!;
    private static HashSet<string> CompletedKeys() => (HashSet<string>)Selection.GetField("CompletedRunKeys", All)!.GetValue(null)!;
    private static void Send(NetworkDouble transport, RunState run, List<string>? ids = null) => transport.Bus.SendMessageToAllHandlers(new StartingPersonHostLaunchMessage(Key(run), ids ?? ["first"]), 7);
    private static object? CurrentSession() => Sync.GetField("_session", All)!.GetValue(null);
    private static object? Field(object target, string name) => target.GetType().GetField(name, All)!.GetValue(target);
    private static MethodInfo Method(Type type, string name) => type.GetMethod(name, All)!;
    private static HarmonyMethod Hook(string name) => new(Method(typeof(Harness), name));
    private static object? Invoke(Type type, string name, params object?[] args) => Method(type, name).Invoke(null, args);
    private static RunState FreshRun(string seed)
    {
        var run = (RunState)RuntimeHelpers.GetUninitializedObject(typeof(RunState));
        AccessTools.Field(typeof(RunState), "_players").SetValue(run, new List<Player>());
        AccessTools.Field(typeof(RunState), "<Rng>k__BackingField").SetValue(run, new RunRngSet(seed));
        AccessTools.Field(typeof(RunState), "_currentRooms").SetValue(run, new List<MegaCrit.Sts2.Core.Rooms.AbstractRoom>());
        return run;
    }
    private static StartRunLobby FreshLobby(INetGameService service)
    {
        var lobby = (StartRunLobby)RuntimeHelpers.GetUninitializedObject(typeof(StartRunLobby));
        AccessTools.Field(typeof(StartRunLobby), "<NetService>k__BackingField").SetValue(lobby, service);
        return lobby;
    }
    private static void SetCurrent(INetGameService service, RunState? run)
    {
        AccessTools.Property(typeof(RunManager), "NetService").SetValue(RunManager.Instance, service);
        AccessTools.Property(typeof(RunManager), "State").SetValue(RunManager.Instance, run);
    }
    private async Task DrainAsync() { for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); _checks++; }
}
