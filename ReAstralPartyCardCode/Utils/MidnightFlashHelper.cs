using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

/// <summary>在持有者当前战斗中生成摩托的泥头车衍生牌。</summary>
public static class MidnightFlashHelper
{
    /// <summary>生成绑定持有者的泥头车；不在战斗中时返回空，不修改任何牌堆。</summary>
    public static CardModel? CreateMudTruckCard(Player owner)
    {
        var combatState = owner.Creature?.CombatState;
        if (combatState == null)
            return null;

        return combatState.CreateCard(ModelDb.Card<SkillMudTruckCrash>(), owner);
    }
}
