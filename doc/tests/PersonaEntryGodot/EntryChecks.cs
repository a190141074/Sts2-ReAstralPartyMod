// 用途：核对生产注册器真实挂点、StartRun 等待顺序，以及旧局跨异步 UI 等待的退出边界。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using STS2RitsuLib.Patching.Builders;

public partial class Harness
{
    private static Task _settingsResult = Task.CompletedTask;
    private static Task _grantResult = Task.CompletedTask;
    private static Task _framesResult = Task.CompletedTask;
    private static Task<NOverlayStack?> _overlayResult = Task.FromResult<NOverlayStack?>(null);
    private static int _settingsCalls;
    private static int _grantCalls;
    private static int _uiRefreshCalls;

    /// <summary>从实际 registrar 获取挂点并执行实际 AfterInitialized 入口；仅屏蔽原生控件主体。</summary>
    private async Task VerifyEntryMountsAsync()
    {
        var registrar = Mod.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Patches.CharacterSelectGameplayPreviewPatchRegistrar", true)!;
        var builder = new DynamicPatchBuilder("persona_entry_fixture");
        if (!ProjectSettings.LoadResourcePack(System.Environment.GetEnvironmentVariable("PERSONA_ENTRY_GAME_PCK")!) ||
            !ProjectSettings.LoadResourcePack(System.Environment.GetEnvironmentVariable("PERSONA_ENTRY_MOD_PCK")!))
            throw new InvalidOperationException("入口检查无法加载指定真实游戏及 Mod 资源包。");
        STS2RitsuLib.RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(RunManager).Assembly);
        STS2RitsuLib.RitsuLibFramework.EnsureGodotScriptsRegistered(Mod);
        Invoke(registrar, "TryRegister", builder);
        var initialized = builder.Patches.Where(patch => patch.OriginalMethod.Name == "AfterInitialized").ToArray();
        Check(initialized.Length == 2, "普通或恐惧 AfterInitialized 入口未挂载。");
        Check(builder.Patches.Count(patch => patch.OriginalMethod.Name == "CleanUpLobby") == 2,
            "真实 CleanUpLobby 清理入口未挂载。");
        Check(builder.Patches.Any(patch => patch.OriginalMethod.DeclaringType!.Name == "NMultiplayerLoadGameScreen" &&
                                          patch.OriginalMethod.Name == "_Process" && patch.Prefix != null),
            "读档帧收包前入口未挂载。");
        var settings = Mod.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Settings.LobbyGameplaySettingsSync", true)!;
        Patches.Patch(Method(settings, "BeginLobby"), prefix: Hook(nameof(SkipOriginal)));
        foreach (var patch in initialized)
        {
            Patches.Patch(patch.OriginalMethod, prefix: Hook(nameof(SkipOriginal)), postfix: patch.Postfix);
            var screen = (Control)Activator.CreateInstance(patch.OriginalMethod.DeclaringType!, true)!;
            var (service, _) = NetworkDouble.Create();
            var run = FreshRun("entry-" + patch.OriginalMethod.DeclaringType!.Name);
            SetCurrent(service, run);
            var lobby = FreshLobby(service);
            var lobbyField = screen.GetType().GetFields(All).Single(field => field.FieldType == lobby.GetType());
            lobbyField.SetValue(screen, lobby);
            patch.OriginalMethod.Invoke(screen, null);
            Check(ReferenceEquals(Field(CurrentSession()!, "Lobby"), lobby), "真实初始化入口没有绑定人格房间身份。");
            screen.Free();
        }
        await VerifyBootstrapWaitOrderAsync();
    }

    /// <summary>通过生产 Postfix 验证原始 StartRun、设置同步和初始点依次完成才释放广播。</summary>
    private async Task VerifyBootstrapWaitOrderAsync()
    {
        var settings = Mod.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Settings.ReAstralPartyRunSettingsSync", true)!;
        Patches.Patch(Method(settings, "EnsureSyncedAsync"), prefix: Hook(nameof(ObserveSettings)));
        Patches.Patch(Method(Selection, "GrantStartingInitialPointIfEnabledAsync"), prefix: Hook(nameof(ObserveGrant)));
        var (service, transport) = NetworkDouble.Create();
        var run = FreshRun("wrapper-order");
        SetCurrent(service, run);
        var original = new TaskCompletionSource();
        var settingsDone = new TaskCompletionSource();
        var grantDone = new TaskCompletionSource();
        _settingsResult = settingsDone.Task;
        _grantResult = grantDone.Task;
        Task wrapper = original.Task;
        StartingPersonRelicSelectionPatch.Postfix(run, ref wrapper);
        Check(CurrentSession() != null && !wrapper.IsCompleted && _settingsCalls == 0,
            "StartRun 等待前未注册，或设置同步越过本体等待。");
        int count = Deliveries.Count;
        Send(transport, run);
        Check(Deliveries.Count == count, "原 StartRun 尚未结束时提前投递。");
        original.SetResult();
        await DrainAsync();
        Check(_settingsCalls == 1 && _grantCalls == 0 && Deliveries.Count == count, "设置同步等待顺序错误。");
        settingsDone.SetResult();
        await DrainAsync();
        Check(_grantCalls == 1 && Deliveries.Count == count, "初始点未完成就释放广播。");
        grantDone.SetResult();
        await wrapper;
        Check(Deliveries.Count == count + 1 && ReferenceEquals(Deliveries.Last().Run, run),
            "生产 bootstrap 完成后未释放捕获广播。");
        Patches.Unpatch(Method(settings, "EnsureSyncedAsync"), Method(typeof(Harness), nameof(ObserveSettings)));
        Patches.Unpatch(Method(Selection, "GrantStartingInitialPointIfEnabledAsync"), Method(typeof(Harness), nameof(ObserveGrant)));
    }

    /// <summary>实际旧 UI 等待恢复后校验身份；不构造游戏界面或取消原生命令。</summary>
    private async Task VerifyStaleUiWaitsAsync()
    {
        var (service, _) = NetworkDouble.Create();
        var oldRun = FreshRun("stale-ui");
        var newRun = FreshRun("stale-ui");
        SetCurrent(service, oldRun);
        var frames = new TaskCompletionSource();
        _framesResult = frames.Task;
        Patches.Patch(Method(Flow, "AwaitFramesAsync"), prefix: Hook(nameof(ObserveFrames)));
        Patches.Patch(Method(Flow, "RefreshRestoredNeowUiAsync"), prefix: Hook(nameof(ObserveUiRefresh)));
        var barrier = (Task)Invoke(Flow, "RefreshRestoredNeowUiAfterOverlayClosedAsync", oldRun, Key(oldRun), "stale-check")!;
        SetCurrent(service, newRun);
        frames.SetResult();
        await barrier;
        Check(_uiRefreshCalls == 0, "旧局经过帧等待后刷新了新局 UI。");
        Patches.Unpatch(Method(Flow, "AwaitFramesAsync"), Method(typeof(Harness), nameof(ObserveFrames)));
        Patches.Unpatch(Method(Flow, "RefreshRestoredNeowUiAsync"), Method(typeof(Harness), nameof(ObserveUiRefresh)));

        Patches.Unpatch(Method(Selection, "OpenSelectionOverlayAsync"), Method(typeof(Harness), nameof(ObserveOpen)));
        Patches.Patch(Method(Selection, "ShouldOpenStartingPersonaRelicSelection"), prefix: Hook(nameof(AllowSelection)));
        Patches.Patch(Method(Selection, "WaitForOverlayStackAsync"), prefix: Hook(nameof(ObserveOverlayWait)));
        var overlay = new TaskCompletionSource<NOverlayStack?>();
        _overlayResult = overlay.Task;
        SetCurrent(service, oldRun);
        var open = (Task<bool>)Invoke(Selection, "OpenSelectionOverlayAsync", oldRun, "stale-wait", null)!;
        SetCurrent(service, newRun);
        overlay.SetResult(null);
        Check(!await open, "旧局覆盖层等待返回后继续打开。");
        var active = (HashSet<string>)Selection.GetField("ActiveRunKeys", All)!.GetValue(null)!;
        Check(!active.Contains(Key(oldRun)), "旧覆盖层等待退出没有释放 processing。");
    }

    private static bool SkipOriginal() => false;
    private static bool ObserveSettings(ref Task __result) { _settingsCalls++; __result = _settingsResult; return false; }
    private static bool ObserveGrant(ref Task __result) { _grantCalls++; __result = _grantResult; return false; }
    private static bool ObserveFrames(ref Task __result) { __result = _framesResult; return false; }
    private static bool ObserveUiRefresh(ref Task __result) { _uiRefreshCalls++; __result = Task.CompletedTask; return false; }
    private static bool ObserveOverlayWait(ref Task<NOverlayStack?> __result) { __result = _overlayResult; return false; }
    private static bool AllowSelection(ref string reason, ref bool __result)
    {
        reason = "isolated-ui-wait";
        __result = true;
        return false;
    }
}
