// 用途：校验并结算鼠鼠β的费用、刷新、升变和援助。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，新增同步指令业务逻辑。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Commands;

internal static class MousyBetaCommands
{
    private static readonly int[] PromotionCosts = [5, 6, 8, 11, 15];

    /// <summary>计算下一档升变费用。入参为已升变次数及完成战斗数，返回费用；超过五档返回零，不主动抛出异常。</summary>
    internal static int PromotionCost(int promotions, int completedCombats) =>
        promotions is >= 0 and < 5 ? Math.Max(0, PromotionCosts[promotions] - completedCombats) : 0;

    /// <summary>计算指令费用。入参为人格和指令，返回非负费用，不主动抛出异常。</summary>
    public static int Cost(PersonMousyLianBeta relic, MousyBetaCommand command) => command switch
    {
        MousyBetaCommand.Lock => 0,
        MousyBetaCommand.Promote => PromotionCost(relic.AstralParty_MousyBetaPromotions,
            relic.AstralParty_MousyBetaCompletedCombats),
        _ => 1
    };

    /// <summary>判断队友是否可接收能量。入参为持有者与目标，返回资格，不主动抛出异常。</summary>
    public static bool CanAid(Player owner, Player? target) => target != null && target != owner
        && target.Creature is { IsDead: false } && target.PlayerCombatState != null
        && target.Creature.CombatState == owner.Creature.CombatState
        && MegaCrit.Sts2.Core.Runs.RunManager.Instance.RunLobby?.ConnectedPlayerIds.Contains(target.NetId) == true;

    /// <summary>检查指令当前可用性。入参为人格和指令，返回不可用原因键，空字符串表示可用，不主动抛出异常。</summary>
    public static string UnavailableReason(PersonMousyLianBeta relic, MousyBetaCommand command)
    {
        var player = relic.Owner;
        var state = player?.PlayerCombatState;
        if (player?.Creature is not { IsDead: false } || !player.Relics.Contains(relic) || state?.Phase != PlayerTurnPhase.Play
            || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsPlayerReadyToEndTurn(player))
            return "not_play_phase";
        if (command == MousyBetaCommand.Promote && relic.AstralParty_MousyBetaPromotions >= 5)
            return "promotion_limit";
        if (state.Energy < Cost(relic, command))
            return "energy_low";
        if (command == MousyBetaCommand.Aid)
        {
            if (relic.AstralParty_MousyBetaAidUsed >= 3) return "turn_limit";
            if (!player.RunState.Players.Any(target => CanAid(player, target))) return "no_teammate";
        }
        if (command == MousyBetaCommand.Enchant)
        {
            if (relic.AstralParty_MousyBetaEnchantUsed >= state.MaxEnergy) return "turn_limit";
            if (!state.Hand.Cards.Any(MousyBetaCardCommands.CanEnchant)) return "no_enchant_card";
        }
        if (command == MousyBetaCommand.Construct)
        {
            if (relic.AstralParty_MousyBetaConstructUsed >= state.MaxEnergy) return "turn_limit";
            if (MousyBetaCardCommands.HandIsFull(player)) return "hand_full";
        }
        if (command is MousyBetaCommand.Refresh or MousyBetaCommand.Construct && state.Hand.Cards.Count == 0)
            return "hand_empty";
        return "";
    }

    /// <summary>执行已入队指令。入参为选择上下文、人格、指令、目标及锁定值，返回完成任务；命令异常交由动作队列处理。</summary>
    public static async Task Execute(PlayerChoiceContext context, PersonMousyLianBeta relic,
        MousyBetaCommand command, ulong targetNetId, bool lockEnabled)
    {
        if (UnavailableReason(relic, command) != "") return;
        var player = relic.Owner;
        switch (command)
        {
            case MousyBetaCommand.Refresh:
                var hand = player.PlayerCombatState!.Hand.Cards.ToArray();
                await PlayerCmd.LoseEnergy(1, player);
                await CardCmd.Discard(context, hand);
                await PersonMultiplayerEffectHelper.DrawCardsForPlayer(context, hand.Length, player, relic);
                break;
            case MousyBetaCommand.Lock:
                relic.AstralParty_MousyBetaLockEnabled = lockEnabled;
                break;
            case MousyBetaCommand.Promote:
                await PlayerCmd.LoseEnergy(Cost(relic, command), player);
                relic.AstralParty_MousyBetaPromotions++;
                break;
            case MousyBetaCommand.Aid:
                var target = player.RunState.Players.FirstOrDefault(p => p.NetId == targetNetId);
                if (!CanAid(player, target)) return;
                await PlayerCmd.LoseEnergy(1, player);
                await PlayerCmd.GainEnergy(1, target!);
                relic.AstralParty_MousyBetaAidUsed++;
                break;
            case MousyBetaCommand.Enchant:
                await MousyBetaCardCommands.Enchant(context, relic);
                break;
            case MousyBetaCommand.Construct:
                await MousyBetaCardCommands.Construct(context, relic);
                break;
        }
        relic.Flash();
    }
}
