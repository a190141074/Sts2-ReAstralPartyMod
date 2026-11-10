using System.Collections.Generic;
using System.Threading.Tasks;
using ReAstralPartyMod.ReAstralPartyCardCode.Keywords;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

[RegisterCard(typeof(PersonSkillCardPool))]
public class SkillUnstoppable : AstralPartyCardModel
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [AstralKeywords.AstralUnique];

    protected override bool ShouldAutoApplyCooldownEnchantment => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ReadyToStrikePower>(),
        HoverTipFactory.FromCard<SkillMudTruckCrash>()
    ];

    public SkillUnstoppable() : base(0, CardType.Skill, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override void OnUpgrade()
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        RecordTelemetryOnPlay();
        if (Owner?.Creature == null)
            return;

        var persona = Owner.GetRelic<PersonMidnightFlash>();
        if (persona != null)
            await persona.ResolveOptionalDiscard(choiceContext, this);

        var power = await PowerCmd.Apply<ReadyToStrikePower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (power != null)
            await power.ResolveEntry(choiceContext, this);

        // 能力先完成弃牌、抽牌与额外奖励，再发放技能本身的泥头车，避免新生成的攻击牌被开场弃置。
        var mudTruck = MidnightFlashHelper.CreateMudTruckCard(Owner);
        if (mudTruck != null)
            await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(
                mudTruck, true, CardPilePosition.Top, this);
    }
}
