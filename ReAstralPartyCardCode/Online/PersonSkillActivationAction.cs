// 用途：将普通人格按钮技能送入既有联机动作队列，逐端验证并结算独立技能效果。
using System.Text.Json;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Networking.ManagedActions;
using STS2RitsuLib;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed record PersonSkillActivationRequest(string RelicId, int Combat, int Turn, int Sequence,
    uint? TargetCombatId, int RunScope);

internal static class PersonSkillActivationAction
{
    private static readonly RitsuLibManagedNetActionDescriptor<PersonSkillActivationRequest> Descriptor = new(
        MainFile.ModId, "person_skill_activation_v1", Serialize, Deserialize, Execute,
        GameActionType.CombatPlayPhaseOnly);
    private static bool _registered;
    private static readonly Dictionary<CooldownPersonRelicBase, PersonSkillActivationRequest> PendingRequests = new();
    private static readonly HashSet<CooldownPersonRelicBase> ExecutingRelics = [];

    /// <summary>注册一次技能动作描述，不在界面刷新期间改动注册或玩法状态。</summary>
    internal static void Register()
    {
        if (_registered) return;
        RitsuLibManagedNetActions.Register(Descriptor);
        RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ => ClearLocalState(), false);
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => ClearLocalState(), false);
        _registered = true;
    }

    /// <summary>本地待结算标记只用于输入反馈；权威冷却与序号由人格存档字段持有。</summary>
    internal static bool Pending(CooldownPersonRelicBase relic) => ExecutingRelics.Contains(relic)
        || PendingRequests.TryGetValue(relic, out var request)
        && request.Combat == relic.AstralParty_PersonSkillCombatSequence
        && request.Turn == relic.Owner.PlayerCombatState?.TurnNumber
        && request.Sequence > relic.AstralParty_PersonSkillRequestSequence;

    private static void ClearLocalState()
    {
        PendingRequests.Clear();
        ExecutingRelics.Clear();
    }

    /// <summary>读取技能自身资格，不调用包含费用与普通出牌上限的 CardModel.CanPlay。</summary>
    internal static bool CanRequest(CooldownPersonRelicBase relic)
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.PlayerActionsDisabled
            || !relic.IsButtonSkillReady || Pending(relic) || !SharedTurnAllowed(relic.Owner)
            || relic.Owner?.Creature is not { IsAlive: true, CombatState: not null }
            || relic.Owner.PlayerCombatState?.Phase != PlayerTurnPhase.Play) return false;
        return HasIntrinsicConditions(relic);
    }

    /// <summary>逐端读取结束回合准备与额外回合归属，不能用本机的输入禁用状态判断远端玩家。</summary>
    private static bool SharedTurnAllowed(Player player)
    {
        var manager = CombatManager.Instance;
        return !manager.IsPlayerReadyToEndTurn(player)
            && (manager.PlayersTakingExtraTurn.Count == 0 || manager.PlayersTakingExtraTurn.Contains(player));
    }

    private static bool HasIntrinsicConditions(CooldownPersonRelicBase relic) => relic switch
    {
        PersonProprietress => relic.Owner.Gold >= 5,
        PersonZhao => BaseAbilityHelper.HasOtherLivingPlayerTarget(relic.Owner),
        VariantPersonShadowScion => relic.Owner.GetRelic<PersonalityDerivativeFallenHeavenlyKing>()
                ?.AstralParty_FallenHeavenlyKingDeckReplaced != true
            && BaseAbilityHelper.HasOtherLivingPlayerTarget(relic.Owner),
        _ => true
    };

    internal static bool RequiresTargetSelection(CooldownPersonRelicBase relic) =>
        PersonSkillCatalog.GetTargetType(relic) is { } target
        && target is not (TargetType.None or TargetType.Self or TargetType.AllEnemies or TargetType.RandomEnemy);

    /// <summary>检查目标仍属于当前战斗且符合技能目标类型，自定义偷天换日沿用已有目标规则。</summary>
    internal static bool IsLegalTarget(CooldownPersonRelicBase relic, Creature target)
    {
        var owner = relic.Owner;
        if (owner?.Creature?.CombatState is not { } combat || !target.IsAlive || target.IsPet
            || !ReferenceEquals(target.CombatState, combat)) return false;
        var card = PersonSkillCatalog.GetCanonicalSkill(relic);
        if (card is SkillSleightOfHand)
            return CandyPotionTargetingHelper.IsOtherLivingPlayerOrEnemy(target, owner);
        return PersonSkillCatalog.GetTargetType(relic) switch
        {
            TargetType.AnyEnemy => target.Side != owner.Creature.Side,
            TargetType.AnyAlly => target.Player != null && target.Player != owner,
            TargetType.AnyPlayer => target.Player != null,
            TargetType.Self => ReferenceEquals(target, owner.Creature),
            _ => false
        };
    }

    /// <summary>只为本机持有者发送意图；成功返回表示请求入队，不能作为技能效果或联机一致性证明。</summary>
    internal static bool Request(CooldownPersonRelicBase relic, Creature? target)
    {
        var manager = RunManager.Instance;
        if (manager.NetService.NetId != relic.Owner.NetId || !CanRequest(relic)
            || RequiresTargetSelection(relic) && (target?.CombatId == null || !IsLegalTarget(relic, target))) return false;
        if (!RequiresTargetSelection(relic)) target = null;
        var request = new PersonSkillActivationRequest(relic.Id.ToString(), relic.AstralParty_PersonSkillCombatSequence,
            relic.Owner.PlayerCombatState!.TurnNumber, checked(relic.AstralParty_PersonSkillRequestSequence + 1),
            target?.CombatId, AstralChoiceProtocol.ComputeRunScopeHash(relic.Owner.RunState as RunState));
        if (!RitsuLibManagedNetActions.Request(manager, Descriptor, request)) return false;
        PendingRequests[relic] = request;
        return true;
    }

    private static byte[] Serialize(PersonSkillActivationRequest request) => JsonSerializer.SerializeToUtf8Bytes(request);
    private static PersonSkillActivationRequest Deserialize(ReadOnlySpan<byte> bytes) =>
        JsonSerializer.Deserialize<PersonSkillActivationRequest>(bytes)
        ?? throw new FormatException("人格技能请求载荷为空。");

    /// <summary>主机入队后逐端重验身份和资格；旧请求推进已消费序号但不重放技能。</summary>
    private static async Task Execute(RitsuLibManagedNetActionContext<PersonSkillActivationRequest> context)
    {
        var request = context.Message;
        var relic = context.Player.Relics.OfType<CooldownPersonRelicBase>()
            .FirstOrDefault(item => item.HasButtonSkill && item.Id.ToString() == request.RelicId);
        if (relic == null || request.RunScope != AstralChoiceProtocol.ComputeRunScopeHash(context.Player.RunState as RunState)
            || request.Sequence <= relic.AstralParty_PersonSkillRequestSequence) return;
        relic.AstralParty_PersonSkillRequestSequence = request.Sequence;
        if (request.Combat != relic.AstralParty_PersonSkillCombatSequence
            || request.Turn != context.Player.PlayerCombatState?.TurnNumber
            || !CombatManager.Instance.IsInProgress || !relic.IsButtonSkillReady || !SharedTurnAllowed(context.Player)
            || context.Player.Creature is not { IsAlive: true, CombatState: { } combat }
            || context.Player.PlayerCombatState?.Phase != PlayerTurnPhase.Play || !HasIntrinsicConditions(relic)) return;
        var target = request.TargetCombatId is { } targetId
            ? combat.Creatures.FirstOrDefault(creature => creature.CombatId == targetId) : null;
        if (RequiresTargetSelection(relic) && (target == null || !IsLegalTarget(relic, target))) return;
        if (!RequiresTargetSelection(relic) && request.TargetCombatId.HasValue) return;
        if (PersonSkillCatalog.GetCanonicalSkill(relic) is not { } canonical) return;
        var card = (AstralPartyCardModel)combat.CreateCard(canonical, context.Player);
        target ??= PersonSkillCatalog.GetTargetType(relic) == TargetType.Self ? context.Player.Creature : null;
#if STS2_AT_LEAST_0_113_0
        var branching = new BranchingPlayerChoiceContext(card, RunManager.Instance.NetService.NetId,
            context.PlayerChoiceContext);
#else
        // 旧版分支选择要求显式动作阶段，沿用技能描述符的出牌阶段限制及原选择上下文。
        var branching = new BranchingPlayerChoiceContext(card, RunManager.Instance.NetService.NetId,
            GameActionType.CombatPlayPhaseOnly, context.PlayerChoiceContext);
#endif
        // 跨玩家选择产生分支动作；完整效果任务自行持有临时牌及收尾，暂停时不会提前释放。
        await branching.AssignTaskAndWaitForPauseOrCompletion(ResolveSkill(relic, card, branching, target, request));
    }

    private static async Task ResolveSkill(CooldownPersonRelicBase relic, AstralPartyCardModel card,
        PlayerChoiceContext choiceContext, Creature? target, PersonSkillActivationRequest request)
    {
        var checkpoint = relic.BeginButtonSkillActivation();
        var local = relic.Owner.NetId == RunManager.Instance.NetService.NetId;
        if (local) ExecutingRelics.Add(relic);
        try
        {
            relic.Flash();
            await card.ExecutePersonSkillEffect(choiceContext, target, request.Sequence,
                play => relic.NotifyButtonSkillActivated(choiceContext, play),
                PersonSkillSpecialEffects.GetEffect(relic, card, request.Sequence));
            MainFile.Logger.Info($"[人格技能] 发动成功：玩家={relic.Owner.NetId} 人格={relic.Id} "
                + $"战斗={request.Combat} 回合={request.Turn} 序号={request.Sequence} 冷却={relic.ButtonSkillCooldownRemaining}");
        }
        catch (Exception error)
        {
            relic.RestoreButtonSkillActivation(checkpoint);
            MainFile.Logger.Error($"[人格技能] 发动失败：人格={relic.Id} 序号={request.Sequence} 原因={error}");
        }
        finally
        {
            if (local) ExecutingRelics.Remove(relic);
            if (PendingRequests.TryGetValue(relic, out var pending) && pending.Sequence == request.Sequence)
                PendingRequests.Remove(relic);
        }
    }
}
