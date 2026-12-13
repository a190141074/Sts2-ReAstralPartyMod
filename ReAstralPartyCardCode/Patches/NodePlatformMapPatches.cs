// 用途：适配地图重建、移动、建造入队和拖拽投票抑制。建造规则与奖励由地块模块处理。
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;
using STS2RitsuLib.Patching.Models;
#if STS2_AT_LEAST_0_115_0
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class NodePlatformMapRestorePatch : IPatchMethod
{
    public static string PatchId => "node_platform_map_restore";
    public static string Description => "Restore persisted node platforms after map generation";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(RunManager), nameof(RunManager.GenerateMap)), new(typeof(RunManager), nameof(RunManager.EnterMapCoord))];

    [HarmonyPriority(Priority.Last)]
    public static void Postfix(RunManager __instance, MethodBase __originalMethod, ref Task __result) =>
        __result = Complete(__result, __instance, __originalMethod.Name == nameof(RunManager.GenerateMap));

    private static async Task Complete(Task original, RunManager manager, bool restore)
    {
        try
        {
            await original;
            if (restore && manager.DebugOnlyGetState() is { } run) NodePlatformState.RestoreMap(run);
        }
        finally
        {
            if (!restore && manager.DebugOnlyGetState() is { } run) NodePlatformTravelState.End(run);
        }
    }
}

public sealed class NodePlatformTravelBeginPatch : IPatchMethod
{
    public static string PatchId => "node_platform_travel_begin";
    public static string Description => "Close construction before asynchronous map travel";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(MoveToMapCoordAction), "ExecuteAction")];
    public static void Prefix(Player ____player) => NodePlatformTravelState.Begin((RunState)____player.RunState);
}

public sealed class NodePlatformMapReleasePatch : IPatchMethod
{
    public static string PatchId => "node_platform_map_release";
    public static string Description => "Prevent construction release from casting a map vote";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NMapPoint), "OnRelease")];
    public static bool Prefix() => !BuildingTokenMapController.CapturesMapInput;
}

#if STS2_AT_LEAST_0_115_0
internal sealed class NodePlatformBuildQueuePatch : IPatchMethod
{
    public static string PatchId => "node_platform_build_queue";
    public static string Description => "保持已同步的地块建造动作在战斗期间正常入队。";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(ActionQueueSynchronizer), "EnqueueOrHoldUntilCombatEnd", [typeof(GameAction)])];

    /// <summary>仅在原生同步完成后的入队环节处理建造，其他动作沿用原版暂存规则。</summary>
    public static bool Prefix(ActionQueueSynchronizer __instance, GameAction action, ActionQueueSet ____actionQueueSet,
        List<GameAction> ____outOfCombatActionsWaitingForCombatEnd)
    {
        if (__instance.CombatState == ActionSynchronizerCombatState.NotInCombat || !NodePlatformBuildAction.IsBuildAction(action))
            return true;

        // 不能越过先到的暂存动作，否则主客机处于不同阶段时会分配不同的动作编号。
        // 队列重置后也交回原生流程，等战斗结束时取消已经失去归属的请求。
        if (____actionQueueSet.WasReset || ____outOfCombatActionsWaitingForCombatEnd.Count != 0)
            return true;

        // 仅在队列可用且没有前序暂存动作时恢复原来的建造时机，保留 Any 的回合收尾语义。
        ____actionQueueSet.EnqueueWithoutSynchronizing(action);
        return false;
    }
}
#endif
