using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.Compat.Windchaser;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Compat.Core;

internal static class CompatContentGate
{
    public static bool IsExternalCompatRelic(RelicModel? relic)
    {
        if (relic == null)
            return false;

        var canonicalRelic = relic.CanonicalInstance ?? relic;
        return canonicalRelic switch
        {
            VariantPersonWindchaserThePlaneswalker => true,
            VariantPersonManosabaLinHiro => true,
            _ => false
        };
    }

    public static bool IsGameplayRelicAvailable(RelicModel? relic)
    {
        if (relic == null)
            return false;

        var canonicalRelic = relic.CanonicalInstance ?? relic;
        return canonicalRelic switch
        {
            VariantPersonWindchaserThePlaneswalker => WindchaserCompat.IsLoaded(),
            // 保留模型身份解析旧存档，统一关闭新局候选、自然获取、设置列表与图鉴入口。
            VariantPersonManosabaLinHiro => false,
            _ => true
        };
    }

    public static bool IsGameplayCardAvailable(CardModel? card)
    {
        if (card == null)
            return false;

        return card switch
        {
            SkillFateFirewoodStick or SkillFateFirewoodStickRen or SkillFateFirewoodStickYi => false,
            SkillGrantSpark => WindchaserCompat.IsLoaded(),
            _ => true
        };
    }

    public static bool IsCompendiumCardVisible(CardModel? card) => IsGameplayCardAvailable(card);

    public static bool ShouldForceStartingVariantPersonaForRun(RunStateLike runState)
    {
        return WindchaserCompat.IsLoaded()
               && runState.Players.Any(WindchaserCompat.IsCharacter);
    }

    internal readonly record struct RunStateLike(IReadOnlyList<MegaCrit.Sts2.Core.Entities.Players.Player> Players);
}
