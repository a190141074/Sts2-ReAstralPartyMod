using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

/// <summary>摩托的战斗衍生状态牌，在早期抽牌回调中减冷却并弃置，先于无可阻挡的普通抽牌判定。</summary>
[RegisterCard(typeof(PersonSkillCardPool))]
public sealed class StatusReadyToStrike : AstralPartyCardModel
{
    public override int MaxUpgradeLevel => 0;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Eternal, CardKeyword.Unplayable];

    protected override string PortraitBasePath => "res://ReAstralPartyMod/images/card_portraits/skill_unstoppable";

    public StatusReadyToStrike() : base(-1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    /// <summary>每次从抽牌进入手中只执行一次；仅推进同一持有者的摩托遗物冷却，随后走原生弃牌命令。</summary>
    public override async Task AfterCardDrawnEarly(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this || Owner?.Creature?.CombatState == null || Pile?.Type != PileType.Hand)
            return;

        Owner.GetRelic<PersonMidnightFlash>()?.ReduceCooldownWhenReadyToStrikeDrawn();
        await CardCmd.Discard(choiceContext, this);
    }
}
