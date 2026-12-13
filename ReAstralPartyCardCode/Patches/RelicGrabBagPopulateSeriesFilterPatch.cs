using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

[HarmonyPatch(typeof(RelicGrabBag), nameof(RelicGrabBag.Populate),
    [typeof(Player), typeof(MegaCrit.Sts2.Core.Random.Rng)])]
internal static class RelicGrabBagPopulateSeriesFilterPatch
{
    [HarmonyPostfix]
    public static void Postfix(RelicGrabBag __instance, Player player)
    {
        if (player?.RunState == null)
            return;

        RemoveLockedSeriesRelics(__instance, player.RunState);
        AstralNeowDiagnosticHelper.ReportGrabBagRaritySnapshot(__instance, player);
    }

    private static void RemoveLockedSeriesRelics(RelicGrabBag grabBag, IRunState runState)
    {
        foreach (var relic in TokenRelicRegistry.GetCanonicalTokenRelics())
        {
            if (!TokenRelicRegistry.IsSeriesTokenRelic(relic))
                continue;
            if (TokenRelicRegistry.IsRelicAvailableForRun(runState, relic))
                continue;

            grabBag.Remove(relic);
        }

        foreach (var relic in BannedRelicRegistry.GetCanonicalBannableRelics())
        {
            if (AstralRelicAvailabilityHelper.IsRelicEnabledForRun(runState, relic))
                continue;

            grabBag.Remove(relic);
        }
    }
}

[HarmonyPatch(typeof(RelicGrabBag), nameof(RelicGrabBag.Populate),
    [typeof(IEnumerable<RelicModel>), typeof(MegaCrit.Sts2.Core.Random.Rng)])]
internal static class RelicGrabBagPopulateSharedSeriesFilterPatch
{
    /// <summary>原生洗牌结束后再清理本局共享袋，保留合法筹码的顺序和后续开局随机流。</summary>
    [HarmonyPostfix]
    public static void Postfix(RelicGrabBag __instance, List<RelicModel>? ____originalRelics)
    {
        var runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState == null || !ReferenceEquals(__instance, runState.SharedRelicGrabBag))
            return;

        // Remove 只清理当前队列。多人共享袋耗尽时还会从原始列表补货。
        foreach (var relic in TokenRelicRegistry.GetLockedSeriesRelics(runState))
        {
            __instance.Remove(relic);
            ____originalRelics?.RemoveAll(candidate => candidate.Id == relic.Id);
        }
    }
}
