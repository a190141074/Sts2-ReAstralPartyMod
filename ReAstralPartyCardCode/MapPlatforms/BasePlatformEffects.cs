// 用途：结算基础地块入场、礼物循环及保障点；不在界面或网络收包回调中执行游戏命令。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class BasePlatformEffects
{
    private static readonly AsyncLocal<Player?> HospitalRest = new();
    internal static bool IsHospitalRest(Player player) => HospitalRest.Value == player;

    internal static bool IsAt(RunState run, BasePlatformKind kind) => run.CurrentMapCoord is { } coord
        && NodePlatformState.At(run, coord, NodePlatformLayer.Base) is { } placement
        && NodePlatformRegistry.Find(placement.PlatformId) is BasePlatformDefinition definition && definition.Kind == kind;

    internal static PlatformPlayerRewards Pending(NodePlatformRunData data, ulong player)
    {
        if (!data.PendingRewards.TryGetValue(player, out var pending)) data.PendingRewards[player] = pending = new();
        return pending;
    }

    internal static async Task Enter(BasePlatformKind kind, NodePlatformEffectContext context)
    {
        var (run, player, placement, _, key, _) = context;
        if (!player.Creature.IsAlive) return;
        switch (kind)
        {
            case BasePlatformKind.WindfallHits:
                int[] amounts = [6, 12, 18, 30, 60];
                await PlayerCmd.GainGold(amounts[Roll(context, 5, "windfall")], player);
                break;
            case BasePlatformKind.SuddenCalamity:
                await CreatureCmd.SetCurrentHp(player.Creature, NodePlatformRules.CalamityHp(player.Creature.CurrentHp));
                break;
            case BasePlatformKind.Recover:
                await CreatureCmd.Heal(player.Creature, 6m);
                break;
            case BasePlatformKind.Haste:
                NodePlatformState.Modify(run, data => Pending(data, player.NetId).Haste++);
                break;
            case BasePlatformKind.Assault:
                NodePlatformState.Modify(run, data => Pending(data, player.NetId).Assault++);
                break;
            case BasePlatformKind.Hospital:
                NodePlatformState.Modify(run, data => Pending(data, player.NetId).Hospital++);
                var previous = HospitalRest.Value;
                HospitalRest.Value = player;
                try { await HealRestSiteOption.ExecuteRestSiteHeal(player, false); }
                finally { HospitalRest.Value = previous; }
                break;
            case BasePlatformKind.Gift:
                NodePlatformState.Modify(run, data =>
                {
                    if (data.GiftHolders.Add(player.NetId)) return;
                    data.GiftHolders.Remove(player.NetId);
                    var count = checked(data.GiftReturns.GetValueOrDefault(player.NetId) + 1);
                    data.GiftReturns[player.NetId] = count;
                    var rollKey = $"{key}/{player.NetId}";
                    if (!data.GiftRolls.TryGetValue(rollKey, out var rolls))
                    {
                        rolls = Enumerable.Range(0, count).Select(index => NodePlatformRules.GiftReward(
                            Roll(context, 5000, "gift_rare", count, index), Roll(context, 5, "gift_ordinary", count, index))).ToList();
                        data.GiftRolls[rollKey] = rolls;
                    }
                    Pending(data, player.NetId).Gifts.AddRange(rolls);
                });
                break;
            case BasePlatformKind.CheckPoint:
                NodePlatformState.Modify(run, data => data.Checkpoints[player.NetId] =
                    new(key, placement.Address, player.GetRelic<TokenGoldInitialPoint>() != null));
                break;
        }
    }

    private static int Roll(NodePlatformEffectContext context, int count, params object[] salt) =>
        DeterministicMultiplayerChoiceHelper.RollDeterministically(0, count, MainFile.ModId, "base_platform",
            context.Run.Rng.StringSeed, context.Placement.Address.Key, context.TriggerKey, context.Player.NetId, string.Join("/", salt));

    /// <summary>免费资格属于本次休息节点；成功升星后消费，关闭选择窗口不消费。</summary>
    internal static bool FreeAscension(Player player)
    {
        if (player.RunState is not RunState run || run.CurrentMapCoord is not { } coord) return false;
        var data = NodePlatformState.Get(run);
        return data.Checkpoints.TryGetValue(player.NetId, out var checkpoint) && checkpoint.HadInitialPoint
            && checkpoint.Address == NodePlatformState.Address(run, coord)
            && !data.FreeAscensions.Contains($"{checkpoint.EntryKey}/{player.NetId}");
    }

    internal static void ConsumeAscension(Player player)
    {
        var run = (RunState)player.RunState;
        if (!FreeAscension(player)) return;
        NodePlatformState.Modify(run, data => data.FreeAscensions.Add($"{data.Checkpoints[player.NetId].EntryKey}/{player.NetId}"));
    }

    /// <summary>旧休息房退出完毕后、保存及新房间生成之前发放；从地图重建或读档不补发。</summary>
    internal static async Task ExitCheckpoint(RunState run)
    {
        foreach (var (playerId, checkpoint) in NodePlatformState.Get(run).Checkpoints.OrderBy(pair => pair.Key).ToArray())
        {
            NodePlatformState.Modify(run, data => data.Checkpoints.Remove(playerId));
            var player = run.Players.FirstOrDefault(item => item.NetId == playerId);
            if (player?.Creature.IsAlive == true && !checkpoint.HadInitialPoint && player.GetRelic<TokenGoldInitialPoint>() == null)
                await PersonMultiplayerEffectHelper.ObtainRelicDeterministic(player, ModelDb.Relic<TokenGoldInitialPoint>());
        }
    }
}
