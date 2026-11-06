// 用途：保存鼠鼠β人格状态并处理持有者的战斗生命周期。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；新增六指令人格，补齐战斗中获得时的计数初始化。
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "person_mousy_lian_beta")]
public class PersonMousyLianBeta : PersonRelicBase
{
    [SavedProperty] public int AstralParty_MousyBetaPromotions { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaCompletedCombats { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaCombatSequence { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaRequestSequence { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaAidUsed { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaEnchantUsed { get; set; }
    [SavedProperty] public int AstralParty_MousyBetaConstructUsed { get; set; }
    [SavedProperty] public bool AstralParty_MousyBetaLockEnabled { get; set; }
    [SavedProperty] public bool AstralParty_MousyBetaLockPending { get; set; }
    [SavedProperty] public bool AstralParty_MousyBetaCombatActive { get; set; }

    public override RelicRarity Rarity => RelicRarity.Ancient;
    protected override string IconBasePath => "res://ReAstralPartyMod/images/relic/person_mousy_lian";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        Enum.GetValues<MousyBetaCommand>().Select(command => (IHoverTip)MousyBetaText.CommandTip(command, this));

    /// <summary>增加持有者的能量上限。入参为玩家和原上限，返回新上限，不主动抛出异常。</summary>
    public override decimal ModifyMaxEnergy(Player player, decimal amount) =>
        player == Owner ? amount + AstralParty_MousyBetaPromotions : amount;

    /// <summary>战斗中获得时登记当前战斗。无入参，返回完成任务；基类初始化异常向上传播。</summary>
    public override async Task AfterObtained()
    {
        await base.AfterObtained();
        if (Owner.Creature.CombatState != null && CombatManager.Instance.IsInProgress)
            await BeforeCombatStart();
    }

    /// <summary>开始新战斗并重置临时状态。无入参，返回完成任务，不主动抛出异常。</summary>
    public override Task BeforeCombatStart()
    {
        if (AstralParty_MousyBetaCombatActive) return Task.CompletedTask;
        AstralParty_MousyBetaCombatSequence++;
        AstralParty_MousyBetaCombatActive = true;
        ClearLock();
        ResetTurnCounts();
        return Task.CompletedTask;
    }

    /// <summary>锁定时阻止持有者的回合末弃牌。入参为玩家，返回是否弃牌，不主动抛出异常。</summary>
    public override bool ShouldFlush(Player player) => player != Owner || !AstralParty_MousyBetaLockEnabled;

    /// <summary>弃牌阶段结束后记录下回合补牌资格。入参为上下文、玩家和结算牌集合，返回完成任务，不主动抛出异常。</summary>
    public override Task AfterFlush(PlayerChoiceContext choiceContext, Player player,
        IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player == Owner)
            AstralParty_MousyBetaLockPending = AstralParty_MousyBetaLockEnabled;
        return Task.CompletedTask;
    }

    /// <summary>将锁定后的起手抽牌替换为补齐数量。入参为玩家和原数量，返回实际数量，不主动抛出异常。</summary>
    public override decimal ModifyHandDrawLate(Player player, decimal amount)
    {
        // 必须在其他起手数量修正之后替换，才能准确满足能量上限加二的目标。
        if (player != Owner || !AstralParty_MousyBetaLockPending || player.PlayerCombatState == null)
            return amount;
        return Math.Max(0, player.PlayerCombatState.MaxEnergy + 2 - player.PlayerCombatState.Hand.Cards.Count);
    }

    /// <summary>持有者起手结算后关闭锁定并重置限额。入参为上下文和玩家，返回完成任务，不主动抛出异常。</summary>
    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner)
        {
            ClearLock();
            ResetTurnCounts();
        }
        return Task.CompletedTask;
    }

    /// <summary>战斗结束后累计降费并清理临时状态。入参为房间，返回完成任务，不主动抛出异常。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (AstralParty_MousyBetaCombatActive)
            AstralParty_MousyBetaCompletedCombats++;
        AstralParty_MousyBetaCombatActive = false;
        ClearLock();
        ResetTurnCounts();
        return Task.CompletedTask;
    }

    /// <summary>清除本人格的锁定状态。无入参、无返回值，不主动抛出异常。</summary>
    private void ClearLock()
    {
        AstralParty_MousyBetaLockEnabled = false;
        AstralParty_MousyBetaLockPending = false;
    }

    /// <summary>重置持有者自身回合的独立次数。无入参、无返回值，不主动抛出异常。</summary>
    private void ResetTurnCounts()
    {
        AstralParty_MousyBetaAidUsed = 0;
        AstralParty_MousyBetaEnchantUsed = 0;
        AstralParty_MousyBetaConstructUsed = 0;
    }
}
