using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.CardPools;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

/// <summary>玲玲主动技能中“获得活力”选项的隐藏选择牌。</summary>
[RegisterCard(typeof(PersonSkillCardPool))]
public sealed class SkillLingLingChooseVigor : PersonSkillCardModel
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [];

    protected override string DefaultPortraitPath => "res://ReAstralPartyMod/images/card_portraits/skill_reinforced_denial.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VigorPower>()];

    public SkillLingLingChooseVigor() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self, false)
    {
    }

    protected override void OnUpgrade()
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}
