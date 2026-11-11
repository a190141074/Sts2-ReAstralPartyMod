// 用途：突击门的整场单次免费攻击；费用预览不消费次数，实际手动打出后消费。
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.CardPools;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Powers;

public sealed class PlatformAssaultPower : AstralPartyPowerModel
{
    private bool _checkingCost;
    private CardModel? _pending;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override string ResolveIconPath() => "res://ReAstralPartyMod/images/platform/platform_base_assault.png";

    private bool Eligible(CardModel card) => card.Owner == Owner?.Player && card.Type == CardType.Attack
        && !card.EnergyCost.CostsX && card.Rarity is CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
        && card.Pool is not (PersonSkillCardPool or AstralEventCardPool);

    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (_checkingCost || _pending != null || Amount <= 0 || card.Pile?.Type != PileType.Hand
            || !Eligible(card) || !WithinCostLimit(card)) return false;
        modifiedCost = 0;
        return true;
    }

    private bool WithinCostLimit(CardModel card)
    {
        // 排除本效果后重算完整费用链，不能让自身的零费使高费牌满足上限。
        _checkingCost = true;
        try { return card.EnergyCost.GetWithModifiers(CostModifiers.All) is >= 0 and <= 3; }
        finally { _checkingCost = false; }
    }

    public override Task AfterEnergySpent(CardModel card, int amount)
    {
        // 原生 SpendResources 仍在手牌区调用此 Hook；这里只记录候选，在带上下文的出牌结束 Hook 消费。
        if (amount == 0 && Amount > 0 && _pending == null && card.Pile?.Type == PileType.Hand
            && Eligible(card) && WithinCostLimit(card)) _pending = card;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!ReferenceEquals(_pending, cardPlay.Card) || !cardPlay.IsFirstInSeries) return;
        _pending = null;
        if (cardPlay.IsAutoPlay) return;
        await PowerCmd.ModifyAmount(choiceContext, this, -1, Owner, cardPlay.Card);
        RefreshHand();
    }

    private void RefreshHand()
    {
        if (Owner?.Player?.PlayerCombatState is not { } state) return;
        foreach (var card in state.Hand.Cards.ToArray()) card.InvokeEnergyCostChanged();
    }

    public override Task AfterRemoved(Creature? oldOwner)
    {
        if (oldOwner?.Player?.PlayerCombatState is { } state)
            foreach (var card in state.Hand.Cards.ToArray()) card.InvokeEnergyCostChanged();
        return Task.CompletedTask;
    }
}
