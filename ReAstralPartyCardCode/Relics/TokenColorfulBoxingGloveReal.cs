using MegaCrit.Sts2.Core.Entities.Cards;
// 用途：提供仅能通过先古筹码专用入口获得的真·拳击手套。
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.ValueProps;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_colorful_boxing_glove_real")]
public sealed class TokenColorfulBoxingGloveReal : AstralPartyRelicModel
{
    public const int AttackAmplification = 5;

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool ShouldReceiveCombatHooks => true;

    /// <summary>沿用普通瞄具的持有者、敌方目标与正伤害攻击牌判定，各端直接计算固定加伤。</summary>
    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!IsMutable || Owner?.Creature == null)
            return 0m;
        if (dealer != Owner.Creature)
            return 0m;
        if (target == null || target.Side == Owner.Creature.Side)
            return 0m;
        if (amount <= 0m)
            return 0m;
        if (cardSource?.Owner != Owner)
            return 0m;

        return WarforgeEnchantmentHelper.CountsAsAttack(cardSource) ? AttackAmplification : 0m;
    }
}
