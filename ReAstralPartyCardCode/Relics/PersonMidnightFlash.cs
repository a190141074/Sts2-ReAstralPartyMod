using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool))]
public class PersonMidnightFlash : CooldownPersonRelicBase
{
    private const int CooldownReductionOnDraw = 2;
    private const int MaximumDiscardStrength = 5;

    [SavedProperty] public int AstralParty_PersonMidnightFlashCounter { get; set; } = 1;
    [SavedProperty] public bool AstralParty_PersonMidnightFlashPendingCombatStartCard { get; set; }

    protected override int CounterValue
    {
        get => AstralParty_PersonMidnightFlashCounter;
        set => AstralParty_PersonMidnightFlashCounter = value;
    }

    protected override bool PendingCombatStartCard
    {
        get => AstralParty_PersonMidnightFlashPendingCombatStartCard;
        set => AstralParty_PersonMidnightFlashPendingCombatStartCard = value;
    }

    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SkillUnstoppable>(),
        HoverTipFactory.FromCard<StatusReadyToStrike>(),
        HoverTipFactory.FromPower<ReadyToStrikePower>(),
        HoverTipFactory.FromCard<SkillMudTruckCrash>()
    ];

    /// <summary>每场战斗开始时，向持有者抽牌堆底部生成一张蓄势待发，不重置既有冷却进度。</summary>
    public override async Task BeforeCombatStart()
    {
        if (Owner?.Creature?.CombatState == null)
            return;

        Flash();
        var card = Owner.Creature.CombatState.CreateCard(ModelDb.Card<StatusReadyToStrike>(), Owner);
        await CardGainAttribution.RunWithSource(this,
            () => CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, Owner, CardPilePosition.Bottom));
    }

    /// <summary>抽到蓄势待发时，只推进本人格遗物的冷却，保留基类的开场待发牌保护。</summary>
    internal void ReduceCooldownWhenReadyToStrikeDrawn()
    {
        Flash();
        ReduceCooldownProgress(CooldownReductionOnDraw);
    }

    /// <summary>进入无可阻挡前，由持有者同步选择至多一张攻击牌，弃置并按当前耗能获得临时力量。</summary>
    internal async Task ResolveOptionalDiscard(PlayerChoiceContext choiceContext, CardModel source)
    {
        if (Owner?.Creature?.CombatState == null || source.Owner != Owner)
            return;
        if (!PileType.Hand.GetPile(Owner).Cards.Any(WarforgeEnchantmentHelper.CountsAsAttack))
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{source.Id.Entry}.select_prompt"), 0, 1)
        {
            Cancelable = true
        };
        var selected = await DeterministicMultiplayerChoiceHelper.SelectHandCardsForPlayer(
            choiceContext, Owner, prefs, WarforgeEnchantmentHelper.CountsAsAttack, source);
        var card = selected.FirstOrDefault();
        if (card?.Owner != Owner || card.Pile?.Type != PileType.Hand
            || !WarforgeEnchantmentHelper.CountsAsAttack(card))
            return;

        // 弃牌触发器可能改变能量或费用，必须在弃置前取得本次收益；X费使用当前能量而非历史打出值。
        var strength = GetDiscardStrengthBonus(card);
        await CardCmd.Discard(choiceContext, card);
        if (strength > 0)
            await AstralTemporaryStrengthPower.Apply(choiceContext, Owner.Creature, strength, this,
                Owner.Creature, source);
    }

    internal static int GetDiscardStrengthBonus(CardModel card)
    {
        return Math.Clamp(card.EnergyCost.GetAmountToSpend(), 0, MaximumDiscardStrength);
    }

    protected override async Task GrantCooldownCard()
    {
        if (Owner?.Creature?.CombatState == null)
            return;

        Flash();
        var card = Owner.Creature.CombatState.CreateCard(ModelDb.Card<SkillUnstoppable>(), Owner);
        await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(card, true, CardPilePosition.Top, this);
    }
}
