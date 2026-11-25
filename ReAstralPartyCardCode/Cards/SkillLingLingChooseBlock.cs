using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.CardPools;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

/// <summary>玲玲主动技能中“获得格挡”选项的隐藏选择牌。</summary>
[RegisterCard(typeof(PersonSkillCardPool))]
public sealed class SkillLingLingChooseBlock : PersonSkillCardModel
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [];

    protected override string DefaultPortraitPath => "res://ReAstralPartyMod/images/card_portraits/skill_reinforced_denial.png";

    public SkillLingLingChooseBlock() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self, false)
    {
    }

    protected override void OnUpgrade()
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}
