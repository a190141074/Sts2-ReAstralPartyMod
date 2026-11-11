// 用途：礼物地块生成的先古技能牌；使用资格保存在本局地块状态中，所有副本共享每战一次限制。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.CardPools;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

[RegisterCard(typeof(PlatformRewardCardPool), StableEntryStem = "skill_miracle_overflowing_fortune")]
public sealed class SkillMiracleOverflowingFortune : AstralPartyCardModel
{
    public SkillMiracleOverflowingFortune() : base(1, CardType.Skill, CardRarity.Ancient, TargetType.Self) { }
    protected override string DefaultPortraitPath =>
        "res://ReAstralPartyMod/images/card_portraits/skill_miracle_overflowing_fortune.png";
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, CardKeyword.Ethereal];
    protected override bool IsPlayable => BasePlatformCombatEffects.CanPlayFortune(Owner);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<StrengthPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!BasePlatformCombatEffects.UseFortune(Owner)) return;
        await PlayerCmd.GainEnergy(8m, Owner);
        await PlayerCmd.GainGold(888m, Owner);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 8m, Owner.Creature, this);
        foreach (var player in Owner.RunState.Players.OrderBy(item => item.NetId).ToArray())
            if (player.Creature.IsAlive) await CreatureCmd.Heal(player.Creature, 88m);
    }
}
