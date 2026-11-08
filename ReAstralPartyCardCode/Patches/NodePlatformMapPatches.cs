// 用途：仅适配地图重建完成、移动开始和拖拽投票抑制；建造规则与奖励不在补丁中实现。
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;
using STS2RitsuLib.Patching.Models;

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
