using HarmonyLib;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using STS2RitsuLib.Patching.Models;
#if STS2_AT_LEAST_0_113_0
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class ProphecySoulDevourSmithRestSitePatch : IPatchMethod
{
    public static string PatchId => "prophecy_soul_devour_smith_rest_site";

    public static string Description => "Intercept Smith rest-site resolution for Prophecy Soul Devour Ancient Ruins";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets()
    {
        return
        [
            new ModPatchTarget(
                typeof(SmithRestSiteOption),
                nameof(SmithRestSiteOption.OnSelect),
                [])
        ];
    }

    public static bool Prefix(SmithRestSiteOption __instance, ref Task<bool> __result)
    {
        var owner = Traverse.Create(__instance).Property("Owner").GetValue<Player>();
        if (owner == null)
            return true;

        var relic = owner.GetRelic<ProphecySoulDevour>();
        if (relic == null)
            return true;

        if (relic.ShouldInterceptSmithRestSiteOption())
        {
            __result = relic.ResolveAncientRuinsSmithAsync();
            return false;
        }

#if STS2_AT_LEAST_0_113_0
        if (relic.AstralParty_ProphecySoulDevourPendingSmithBonusCounter > 0)
        {
            __result = ResolveBonusSmithAsync(__instance, owner, relic,
                1 + relic.AstralParty_ProphecySoulDevourPendingSmithBonusCounter);
            return false;
        }
#endif
        return true;
    }

#if STS2_AT_LEAST_0_113_0
    /// <summary>
    /// 沿用原生同步选牌和强化顺序，并保留原生选中集合供成功后的特效读取。
    /// 全部强化和成功 Hook 完成后消费本次预言次数，取消或异常时不消费。
    /// </summary>
    private static async Task<bool> ResolveBonusSmithAsync(
        SmithRestSiteOption option, Player owner, ProphecySoulDevour relic, int count)
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, count)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var selection = (await CardSelectCmd.FromDeckForUpgrade(owner, prefs)).ToArray();
        // 原生 DoLocalPostSelectVfx 使用此字段；不能另维护一份独立的选中集合。
        Traverse.Create(option).Field("_selection").SetValue(selection);
        if (selection.Length == 0)
            return false;

        foreach (var card in selection)
            CardCmd.Upgrade(card, CardPreviewStyle.None);

        await Hook.AfterRestSiteSmith(owner.RunState, owner);
        // 此收尾原来没有注册调用；新版额外锻造链只在完整成功后复用它消费次数。
        relic.OnRestSiteOptionResolved(option);
        return true;
    }
#endif
}
