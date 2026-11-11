// 用途：在本体地图生成完成和旧房间退出完成后，等待筹码商店同步。
// 本体 BeforeRoomEntered 在事件已经抽取后执行，无法用它阻止主客机抽取不同事件。
using System.Reflection;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using STS2RitsuLib.Patching.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class AstralRelicStoreTransitionSyncPatch : IPatchMethod
{
    public static string PatchId => "astral_relic_store_transition_sync_patch";
    public static bool IsCritical => true;
    public static string Description => "Confirm host store state before map travel and room generation";
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(RunManager), nameof(RunManager.GenerateMap)),
        new(typeof(RunManager), "ExitCurrentRooms")
    ];

    /// <summary>保留原任务和异常传播；调用方在同步完成前不能继续抽取房间。</summary>
    public static void Prefix(RunManager __instance, MethodBase __originalMethod, out bool __state) =>
        __state = __originalMethod.Name == "ExitCurrentRooms" && __instance.DebugOnlyGetState()?.CurrentRoom is RestSiteRoom;

    public static void Postfix(RunManager __instance, MethodBase __originalMethod, bool __state, ref Task __result)
    {
        var phase = __originalMethod.Name == nameof(RunManager.GenerateMap)
            ? AstralRelicStoreSyncPhase.MapReady : AstralRelicStoreSyncPhase.BeforeRoom;
        __result = AfterOriginal(__result, __instance, phase, __state);
    }

    private static async Task AfterOriginal(Task original, RunManager manager, AstralRelicStoreSyncPhase phase, bool exitRestSite)
    {
        await original;
        // 保障点赠送先进入最终状态，再同步整份地图快照；不依赖两个异步 Postfix 的注册顺序。
        if (exitRestSite && manager.DebugOnlyGetState() is { } checkpointRun)
            await BasePlatformEffects.ExitCheckpoint(checkpointRun);
        // 开局第一次退出尚无地图；其后的关口不按本地开关跳过，避免各端等待条件不同。
        if (manager.DebugOnlyGetState() is { } run && run.Map is not NullActMap)
            await AstralRelicStoreMapSync.EnsureSyncedAsync(run, phase);
    }
}
