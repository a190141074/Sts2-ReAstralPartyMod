using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

public abstract class CooldownPersonRelicBase : PersonRelicBase
{
    [SavedProperty] public int AstralParty_PersonSkillRequestSequence { get; set; }
    [SavedProperty] public int AstralParty_PersonSkillCombatSequence { get; set; }
    [SavedProperty] public bool AstralParty_PersonSkillUsedThisTurn { get; set; }

    protected abstract int CounterValue { get; set; }
    protected abstract bool PendingCombatStartCard { get; set; }
    protected virtual int BaseMaxCounter => 4;

    internal bool HasButtonSkill => PersonSkillCatalog.GetCanonicalSkill(this) != null;

    /// <summary>读取按钮剩余冷却；最短冷却仍须经过下一次持有者回合，避免同回合无限发动。</summary>
    internal int ButtonSkillCooldownRemaining => !HasButtonSkill ? 0
        : AstralParty_PersonSkillUsedThisTurn && GetMaxCounter() == 1 ? 1
        : PendingCombatStartCard ? 0 : GetMaxCounter() - GetClampedCounter();

    internal bool IsButtonSkillReady => HasButtonSkill && ButtonSkillCooldownRemaining == 0;

    public override bool ShowCounter => Owner?.Creature?.CombatState != null;

    public override bool ShouldReceiveCombatHooks => true;

    public override int DisplayAmount => GetClampedCounter();

    public override async Task AfterObtained()
    {
        await base.AfterObtained();
        CounterValue = 1;
        PendingCombatStartCard = true;
        OnCooldownStateInitialized();
        RefreshCooldownDisplay();
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        CombatState combatState)
    {
        var owner = Owner;
        if (owner?.Creature?.CombatState == null || side != owner.Creature.Side)
            return;

        if (!ParticipatesInButtonSkillTurn())
            return;

        await BeforeCooldownCardCheck(choiceContext, owner);

        if (HasButtonSkill)
        {
            // 只替换普通周期技能的发牌步骤，原有回合被动与跨战斗计数继续生效。
            AstralParty_PersonSkillUsedThisTurn = false;
            RefreshCooldownDisplay();
            return;
        }

        if (PendingCombatStartCard)
        {
            await GrantCooldownCard();
            PendingCombatStartCard = false;
            RefreshCooldownDisplay();
            return;
        }

        if (GetClampedCounter() < GetMaxCounter())
            return;

        await GrantCooldownCard();
        CounterValue = 1;
        PendingCombatStartCard = false;
        RefreshCooldownDisplay();
    }

    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (Owner?.Creature?.CombatState == null || side != Owner.Creature.Side)
            return;

        if (!ParticipatesInButtonSkillTurn())
            return;

        await BeforeAdvanceCounterOnTurnEnd(choiceContext, side);
        AdvanceCounter();
        await AfterAdvanceCounterOnTurnEnd(choiceContext, side);
        RefreshCooldownDisplay();
    }

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        await BeforeAdvanceCounterAfterCombatEnd(room);
        AdvanceCounterAfterCombatEnd();
        await AfterAdvanceCounterAfterCombatEnd(room);
        if (HasButtonSkill)
        {
            AstralParty_PersonSkillCombatSequence++;
            AstralParty_PersonSkillUsedThisTurn = false;
        }
        RefreshCooldownDisplay();
    }

    /// <summary>建立本次技能的冷却基线；执行期间产生的加速直接作用于该基线，成功后不会被重置抹掉。</summary>
    internal ButtonSkillCooldownCheckpoint BeginButtonSkillActivation()
    {
        if (!IsButtonSkillReady)
            throw new InvalidOperationException("人格技能尚未就绪。");
        var checkpoint = new ButtonSkillCooldownCheckpoint(CounterValue, PendingCombatStartCard,
            AstralParty_PersonSkillUsedThisTurn);
        CounterValue = 1;
        PendingCombatStartCard = false;
        AstralParty_PersonSkillUsedThisTurn = true;
        RefreshCooldownDisplay();
        return checkpoint;
    }

    /// <summary>失败时恢复本次发动前的冷却；目标选择取消在请求之前处理，不进入此步骤。</summary>
    internal void RestoreButtonSkillActivation(ButtonSkillCooldownCheckpoint checkpoint)
    {
        CounterValue = checkpoint.Counter;
        PendingCombatStartCard = checkpoint.Pending;
        AstralParty_PersonSkillUsedThisTurn = checkpoint.Used;
        RefreshCooldownDisplay();
    }

    /// <summary>只执行该人格明确绑定的技能后续效果，不广播普通出牌 Hook。</summary>
    internal Task NotifyButtonSkillActivated(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        AfterButtonSkillActivated(choiceContext, cardPlay);

    protected virtual Task AfterButtonSkillActivated(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        Task.CompletedTask;

    protected virtual void OnCooldownStateInitialized()
    {
    }

    protected virtual Task BeforeCooldownCardCheck(PlayerChoiceContext choiceContext, Player player)
    {
        return Task.CompletedTask;
    }

    /// <summary>旧桥接不传原生参与者列表，普通按钮人格按同步额外回合归属只推进持有者自身回合。</summary>
    private bool ParticipatesInButtonSkillTurn()
    {
        if (!HasButtonSkill) return true;
        var participants = CombatManager.Instance.PlayersTakingExtraTurn;
        return participants.Count == 0 || participants.Contains(Owner);
    }

    protected virtual Task BeforeAdvanceCounterOnTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        return Task.CompletedTask;
    }

    protected virtual Task AfterAdvanceCounterOnTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        return Task.CompletedTask;
    }

    protected virtual Task BeforeAdvanceCounterAfterCombatEnd(CombatRoom room)
    {
        return Task.CompletedTask;
    }

    protected virtual Task AfterAdvanceCounterAfterCombatEnd(CombatRoom room)
    {
        return Task.CompletedTask;
    }

    protected int GetClampedCounter()
    {
        return Math.Clamp(CounterValue, 1, GetMaxCounter());
    }

    protected int GetMaxCounter()
    {
        return ExtraBatteryRelicHelper.GetAdjustedCooldownMaxCounter(Owner, BaseMaxCounter, this);
    }

    protected void AdvanceCounter()
    {
        CounterValue = Math.Min(GetClampedCounter() + 1, GetMaxCounter());
    }

    protected void AdvanceCounterAfterCombatEnd()
    {
        if (PendingCombatStartCard)
            return;

        if (GetClampedCounter() >= GetMaxCounter() - 1)
        {
            CounterValue = 1;
            PendingCombatStartCard = true;
            return;
        }

        AdvanceCounter();
    }

    protected void RefreshCooldownDisplay()
    {
        InvokeDisplayAmountChanged();
    }

    protected void ReduceCooldownProgress(int amount)
    {
        if (amount <= 0 || PendingCombatStartCard)
            return;

        CounterValue = Math.Min(GetClampedCounter() + amount, GetMaxCounter());
        RefreshCooldownDisplay();
    }

    internal void AdvanceCooldownProgressFromExternalEffect(int amount)
    {
        if (amount <= 0)
            return;

        CounterValue = Math.Min(GetClampedCounter() + amount, GetMaxCounter());
        RefreshCooldownDisplay();
    }

    internal void ReduceCooldownProgressForExternalEffect(int amount)
    {
        if (amount <= 0 || PendingCombatStartCard) return;
        CounterValue = Math.Max(1, CounterValue - amount);
        RefreshCooldownDisplay();
    }

    protected abstract Task GrantCooldownCard();
}

internal readonly record struct ButtonSkillCooldownCheckpoint(int Counter, bool Pending, bool Used);
