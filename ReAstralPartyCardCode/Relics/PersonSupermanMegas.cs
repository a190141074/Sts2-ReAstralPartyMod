using System;
using System.Threading.Tasks;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool))]
public class PersonSupermanMegas : LegacyCooldownPersonRelicBase
{
    private const int NextTurnDrawThreshold = 5;

    [SavedProperty]
    public int AstralParty_PersonSupermanMegasCounter
    {
        get => GetCanonicalCounter();
        set => SetCanonicalCounter(value);
    }

    [SavedProperty]
    public bool AstralParty_PersonSupermanMegasPendingCombatStartCard
    {
        get => GetCanonicalPendingCombatStartCard();
        set => SetCanonicalPendingCombatStartCard(value);
    }

    // Preserve legacy wire/save names so older Superman Megas runs still hydrate correctly.
    public int AncientCard
    {
        get => default;
        set => SetLegacyCounterAliasIfMissing(value);
    }

    public bool StarterCard
    {
        get => default;
        set => SetLegacyPendingAliasIfMissing(value);
    }

    public int FurCoatCoordCols
    {
        get => default;
        set => SetLegacyCounterAliasIfMissing(value);
    }

    public bool FurCoatCoordRows
    {
        get => default;
        set => SetLegacyPendingAliasIfMissing(value);
    }

    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SkillSolarBombardment>(),
        HoverTipFactory.FromPower<DrawCardsNextTurnPower>()
    ];

    public override int ModifyMaxHandSize(Player player, int currentMaxHandSize)
    {
        var modifiedHandSize = base.ModifyMaxHandSize(player, currentMaxHandSize);
        if (player != Owner)
            return modifiedHandSize;

        return modifiedHandSize + 3;
    }

    protected override async Task BeforeAdvanceCounterOnTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (PileType.Hand.GetPile(Owner).Cards.Count < NextTurnDrawThreshold)
        {
            Flash();
            await PowerCmd.Apply<DrawCardsNextTurnPower>(Owner.Creature, 1m, Owner.Creature, null);
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        DrawAfterSolarBombardment(choiceContext, cardPlay);

    protected override Task AfterButtonSkillActivated(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        DrawAfterSolarBombardment(choiceContext, cardPlay);

    /// <summary>仅在持有者完成轨道轰炸后补抽一张牌，供原卡牌和独立技能入口共同使用。</summary>
    private async Task DrawAfterSolarBombardment(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner?.Creature?.CombatState == null)
            return;

        if (cardPlay.Card.Owner != Owner)
            return;

        if (cardPlay.Card.CanonicalInstance is not SkillSolarBombardment)
            return;

        Flash();
        await CardGainAttribution.RunWithSource(this, () => CardPileCmd.Draw(choiceContext, 1m, Owner));
    }

    protected override async Task GrantCooldownCard()
    {
        if (Owner?.Creature?.CombatState == null)
            return;

        Flash();
        var card = Owner.Creature.CombatState.CreateCard(ModelDb.Card<SkillSolarBombardment>(), Owner);
        await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(card, true, CardPilePosition.Top, this);
    }
}
