using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

public static class PowerCmdCompat
{
    private static readonly PlayerChoiceContext DefaultChoiceContext = new ThrowingPlayerChoiceContext();

    public static Task<TPower?> Apply<TPower>(
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
        where TPower : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<TPower>(
            DefaultChoiceContext,
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task<TPower?> Apply<TPower>(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
        where TPower : PowerModel
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply<TPower>(
            choiceContext,
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    /// <summary>使用调用方的联机选择上下文，将已有能力模型应用到目标生物。</summary>
    public static Task Apply(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply(
            choiceContext,
            power,
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task Apply(
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Apply(
            DefaultChoiceContext,
            power,
            target,
            amount,
            applier,
            cardSource,
            silent);
    }

    public static Task SetAmount<TPower>(
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
        where TPower : PowerModel
    {
        var existing = target.GetPower<TPower>();
        if (amount <= 0m)
            return existing == null
                ? Task.CompletedTask
                : MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(existing);

        if (existing == null)
            return Apply<TPower>(target, amount, applier, cardSource, false);

        var delta = amount - existing.Amount;
        return delta == 0m
            ? Task.CompletedTask
            : MegaCrit.Sts2.Core.Commands.PowerCmd.ModifyAmount(
                DefaultChoiceContext,
                existing,
                delta,
                applier,
                cardSource,
                true);
    }

    public static Task SetAmount<TPower>(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
        where TPower : PowerModel
    {
        var existing = target.GetPower<TPower>();
        if (amount <= 0m)
            return existing == null ? Task.CompletedTask : MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(existing);
        if (existing == null)
            return Apply<TPower>(choiceContext, target, amount, applier, cardSource, false);
        var delta = amount - existing.Amount;
        return delta == 0m
            ? Task.CompletedTask
            : MegaCrit.Sts2.Core.Commands.PowerCmd.ModifyAmount(
                choiceContext, existing, delta, applier, cardSource, true);
    }

    public static Task<int> ModifyAmount(
        PowerModel power,
        decimal offset,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.ModifyAmount(
            DefaultChoiceContext,
            power,
            offset,
            applier,
            cardSource,
            silent);
    }

    public static Task<int> ModifyAmount(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal offset,
        Creature? applier,
        CardModel? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.ModifyAmount(
            choiceContext,
            power,
            offset,
            applier,
            cardSource,
            silent);
    }

    public static Task Decrement(PowerModel power)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Decrement(power);
    }

    public static Task Remove(PowerModel power)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(power);
    }

    public static Task Remove(Creature creature)
    {
        return RemoveAllPowersAsync(creature);
    }

    public static Task Remove<TPower>(Creature creature)
        where TPower : PowerModel
    {
        var power = creature.GetPower<TPower>();
        return power == null
            ? Task.CompletedTask
            : MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(power);
    }

    public static Task TickDownDuration(PowerModel power)
    {
        return MegaCrit.Sts2.Core.Commands.PowerCmd.TickDownDuration(power);
    }

    private static async Task RemoveAllPowersAsync(Creature creature)
    {
        foreach (var power in creature.Powers.ToList())
            await MegaCrit.Sts2.Core.Commands.PowerCmd.Remove(power);
    }
}

public static class CreatureCmdCompat
{
    public static Task<IEnumerable<DamageResult>> Damage(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Damage(
            choiceContext,
            target,
            amount,
            props,
            null,
            cardSource,
            null);
    }

    public static Task<IEnumerable<DamageResult>> Damage(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature dealer)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Damage(choiceContext, target, amount, props, dealer);
    }

    public static Task<IEnumerable<DamageResult>> Damage(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay = null)
    {
        // 保留显式伤害来源，并传递本次出牌；无来源的效果伤害不能进入依赖卡牌持有者的重载。
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Damage(
            choiceContext,
            target,
            amount,
            props,
            dealer,
            cardSource,
            cardPlay);
    }

    public static Task<IEnumerable<DamageResult>> Damage(
        PlayerChoiceContext choiceContext,
        IEnumerable<Creature> targets,
        decimal amount,
        ValueProp props,
        Creature dealer,
        CardModel? cardSource,
        CardPlay? cardPlay = null)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Damage(choiceContext, targets, amount, props, dealer,
            cardSource, cardPlay);
    }

    public static Task GainBlock(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardPlay? cardSource,
        bool silent = false)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.GainBlock(creature, amount, props, cardSource, silent);
    }

    public static Task LoseBlock(Creature creature, decimal amount)
    {
        creature.LoseBlockInternal(amount);
        return Task.CompletedTask;
    }

    public static Task GainMaxHp(Creature creature, decimal amount)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.GainMaxHp(creature, amount);
    }

    public static Task Heal(Creature creature, decimal amount, bool playAnim = true)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Heal(creature, amount, playAnim);
    }

    /// <summary>
    /// 保留选择上下文和实际卡牌来源；非卡牌效果传入空来源，旧版按来源是否存在映射原布尔参数。
    /// </summary>
    public static Task LoseMaxHp(
        PlayerChoiceContext choiceContext,
        Creature creature,
        decimal amount,
        CardModel? cardSource)
    {
#if STS2_AT_LEAST_0_113_0
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.LoseMaxHp(choiceContext, creature, amount, cardSource);
#else
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.LoseMaxHp(choiceContext, creature, amount, cardSource is not null);
#endif
    }

    public static Task SetCurrentHp(Creature creature, decimal amount)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.SetCurrentHp(creature, amount);
    }

    public static Task Stun(Creature creature)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Stun(creature, null!);
    }

    public static Task Stun(Creature creature, string nextMoveId)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.Stun(creature, nextMoveId);
    }

    public static Task TriggerAnim(Creature creature, string animName, float animDelay = 0f)
    {
        return MegaCrit.Sts2.Core.Commands.CreatureCmd.TriggerAnim(creature, animName, animDelay);
    }

    public static async Task<Creature> Add(MonsterModel monster, CombatState combatState, CombatSide side, string? slot)
    {
        var creature = combatState.CreateCreature(monster, side, slot);
        combatState.AddCreature(creature);
        CombatManager.Instance.AddCreature(creature);
        NCombatRoom.Instance?.AddCreature(creature);
        await creature.AfterAddedToRoom();
        await Hook.AfterCreatureAddedToCombat(combatState, creature);
        if (creature.Monster is { } addedMonster)
        {
            await addedMonster.BeforeCombatStart();
            addedMonster.InvokeExecutionFinished();
            await addedMonster.BeforeCombatStartLate();
            addedMonster.InvokeExecutionFinished();
        }

        return creature;
    }
}
