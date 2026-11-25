// 用途：结算与保留技能牌不同的主动效果，复用联机按钮动作提供的真实选择上下文。
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;

internal static class PersonSkillSpecialEffects
{
    /// <summary>返回人格独立主动效果；普通按钮技能返回空值以执行原有牌效果。</summary>
    internal static Func<PlayerChoiceContext, CardPlay, Task>? GetEffect(CooldownPersonRelicBase relic,
        AstralPartyCardModel card, int sequence) => relic switch
    {
        PersonDeityLin => (_, _) => ActivateSurveyFinds(card),
        PersonFengShui => (_, play) => ActivateBaiZeBlessing(card, play.Target),
        PersonLingLing => (context, play) => ActivateLingLing(context, card, play, sequence),
        _ => null
    };

    private static async Task ActivateSurveyFinds(AstralPartyCardModel card)
    {
        var creature = card.Owner?.Creature;
        if (creature?.CombatState == null
            || card.Owner?.GetRelic<PersonalityDerivativeLivingFolio>() is not { } folio)
            throw new InvalidOperationException("凛缺少有效战斗或活体书页资源遗物。");

        folio.AddStacksCapped(1);
        await PowerCmd.Apply<SurveyFindsPower>(creature, 1m, creature, card, false);
    }

    private static async Task ActivateBaiZeBlessing(AstralPartyCardModel card, Creature? target)
    {
        var owner = card.Owner;
        var creature = owner?.Creature;
        if (creature?.CombatState is not { } combat || target is not { IsAlive: true, Player: not null }
            || !ReferenceEquals(target.CombatState, combat))
            throw new InvalidOperationException("白泽赐福的目标必须是本场战斗的存活玩家。");
        if (owner?.GetRelic<PersonalityDerivativeFortuneMischance>() is not { } fortune)
            throw new InvalidOperationException("风水缺少福祸相依资源遗物。");

        await PowerCmd.Apply<BaiZeBlessingPower>(target, 1m, creature, card, false);
        fortune.AddStacksCapped(1);
    }

    private static async Task ActivateLingLing(PlayerChoiceContext context, AstralPartyCardModel card, CardPlay play,
        int sequence)
    {
        var owner = card.Owner;
        var creature = owner?.Creature;
        if (owner == null || creature?.CombatState is not { } combat)
            throw new InvalidOperationException("玲玲技能当前没有有效战斗持有者。");

        CardModel[] options =
        [
            combat.CreateCard(ModelDb.Card<SkillLingLingChooseBlock>(), owner),
            combat.CreateCard(ModelDb.Card<SkillLingLingChooseVigor>(), owner)
        ];
        var selected = await DeterministicMultiplayerChoiceHelper.SelectCanonicalCardForPlayer(
            context, owner, options, false, $"ling_ling_active.{sequence}");
        if (selected == null || !creature.IsAlive || !ReferenceEquals(creature.CombatState, combat)
            || CombatManager.Instance.IsOverOrEnding)
            throw new InvalidOperationException("玲玲技能选择未完成或战斗已结束。");

        if (selected.Id == ModelDb.GetId<SkillLingLingChooseBlock>())
            await CreatureCmd.GainBlock(creature, 6m, ValueProp.Move, play);
        else if (selected.Id == ModelDb.GetId<SkillLingLingChooseVigor>())
            await PowerCmd.Apply<VigorPower>(creature, 6m, creature, card, false);
        else
            throw new InvalidOperationException($"玲玲技能收到未知选项：{selected.Id}");

        // 逐端按稳定身份快照敌人，每个敌人单独使用一次战斗随机流，不能共用全场结果。
        var rolls = combat.GetOpponentsOf(creature)
            .Where(enemy => enemy.IsAlive)
            .OrderBy(enemy => enemy.CombatId ?? uint.MaxValue)
            .ThenBy(enemy => enemy.ModelId.ToString(), StringComparer.Ordinal)
            .ThenBy(enemy => enemy.SlotName ?? string.Empty, StringComparer.Ordinal)
            .Select(enemy => (Enemy: enemy, Amount: owner.RunState.Rng.CombatTargets.NextInt(2)))
            .ToArray();
        foreach (var (enemy, amount) in rolls)
            if (enemy.IsAlive && amount > 0)
                await PowerCmd.Apply<VulnerablePower>(enemy, amount, creature, card, false);
    }
}
