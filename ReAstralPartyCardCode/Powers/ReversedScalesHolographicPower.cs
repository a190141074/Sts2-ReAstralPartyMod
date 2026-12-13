using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Powers;

public class ReversedScalesHolographicPower : AstralPartyPowerModel
{
    private const decimal DamageReductionPerStack = 1m;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override int DisplayAmount => (int)Amount;

    public override decimal ModifyHpLostBeforeOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
#if STS2_AT_LEAST_0_115_0
        CardModel? cardSource, DamagePreviewTiming timing)
#else
        CardModel? cardSource)
#endif
    {
        if (target != Owner)
            return amount;
        if (amount <= 0m || Amount <= 0m)
            return amount;
        if (dealer == null || dealer.Side == Owner?.Side)
            return amount;

        var reducedAmount = amount - Amount * DamageReductionPerStack;
        if (Owner?.Player == null)
            return Math.Max(reducedAmount, 1m);

        return Math.Max(reducedAmount, 0m);
    }
}
