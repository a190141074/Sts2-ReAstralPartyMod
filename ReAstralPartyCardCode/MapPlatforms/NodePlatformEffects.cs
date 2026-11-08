// 用途：在原生同步 Hook 内按稳定顺序结算地块，保存去重与下一战奖励，不从显示节点触发玩法。
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class NodePlatformEffects
{
    internal static async Task EnterNode(RunState run, AbstractRoom room)
    {
        if (room is MapRoom || !NodePlatformCompatibility.IsSupportedMap(run)
            || run.CurrentMapCoord is not { } coord || run.CurrentRoomCount > 1) return;
        var destination = NodePlatformState.Address(run, coord);
        var data = NodePlatformState.Get(run);
        var entryKey = $"{destination.Key}/{run.VisitedMapCoords.Count}";
        if (data.EnteredNodes.Contains(entryKey)) return;
        var placements = data.Platforms.Where(placement =>
                NodePlatformRegistry.Find(placement.PlatformId)?.AffectsNode(placement.Address, destination) == true)
            .OrderBy(placement => placement.Address.Key, StringComparer.Ordinal).ToArray();
        // 即使当前没有覆盖，也记录真实进入；稍后建造不能追补已经走过节点的奖励。
        NodePlatformState.Modify(run, state => state.EnteredNodes.Add(entryKey));
        foreach (var player in run.Players.OrderBy(player => player.NetId).ToArray())
        {
            foreach (var placement in placements)
            {
                await NodePlatformRegistry.Find(placement.PlatformId)!.OnNodeEntered(
                    new(run, player, placement, destination, entryKey));
                MainFile.Logger.Info($"[NodePlatforms] entered | player={player.NetId} | node={destination.Key} | platform={placement.PlatformId}");
            }
        }
    }

    internal static async Task Rest(RunState run, Player player, bool mimicked)
    {
        if (mimicked || run.CurrentRoom is not RestSiteRoom || run.CurrentMapCoord is not { } coord
            || !NodePlatformCompatibility.IsSupportedMap(run)) return;
        var placement = NodePlatformState.At(run, coord);
        if (placement == null || NodePlatformRegistry.Find(placement.PlatformId) is not { } definition) return;
        var key = $"{placement.Address.Key}/{player.NetId}";
        var sequence = 0;
        // 原版加湿器使用此 Hook；读档恢复不会调用它，每次真实休息均应结算。
        NodePlatformState.Modify(run, data =>
            sequence = data.RestCounts[key] = checked(data.RestCounts.GetValueOrDefault(key) + 1));
        await definition.OnRested(new(run, player, placement, placement.Address, $"{key}/{sequence}"));
    }

    internal static string CombatKey(RunState run) =>
        $"{NodePlatformState.Scope(run)}/{run.CurrentActIndex}/{run.CurrentMapCoord}/{run.VisitedMapCoords.Count}/{run.CurrentMapPointHistoryEntry?.Rooms.Count ?? 0}";

    internal static async Task StartCombat(RunState run, AbstractModel source)
    {
        var data = NodePlatformState.Get(run);
        var key = CombatKey(run);
        if (data.StartedCombats.Contains(key)) return;
        var rewards = data.PendingSwiftshrooms.OrderBy(pair => pair.Key).ToArray();
        NodePlatformState.Modify(run, state =>
        {
            state.StartedCombats.Add(key);
            state.OpeningBlocks.Clear();
            foreach (var (playerId, stacks) in rewards)
                state.OpeningBlocks[playerId] = new(key, stacks);
            state.PendingSwiftshrooms.Clear();
        });
        foreach (var (playerId, stacks) in rewards)
        {
            var player = run.Players.FirstOrDefault(candidate => candidate.NetId == playerId);
            if (player?.Creature.IsAlive != true || stacks <= 0) continue;
            var context = new HookPlayerChoiceContext(source, RunManager.Instance.NetService.NetId,
                player.Creature.CombatState!, GameActionType.Combat);
            await PowerCmd.Apply<DexterityPower>(context, player.Creature, stacks * 2m, player.Creature, null);
        }
    }

    internal static async Task OpeningBlock(RunState run, Player player, PlayerChoiceContext choiceContext)
    {
        var rewards = NodePlatformState.Get(run).OpeningBlocks;
        if (!rewards.TryGetValue(player.NetId, out var reward) || reward.CombatKey != CombatKey(run)) return;
        NodePlatformState.Modify(run, data => data.OpeningBlocks.Remove(player.NetId));
        if (!player.Creature.IsAlive || reward.Stacks <= 0) return;
        // 在首个自身回合的清格挡之后发放，避免开战动画阶段获得的格挡被立即清空。
        // Unpowered 保证固定格挡不额外吃敏捷；保留原生异步命令与传入 Hook 的执行链。
        await MegaCrit.Sts2.Core.Commands.CreatureCmd.GainBlock(player.Creature, reward.Stacks * 3m,
            ValueProp.Unpowered, null);
        MainFile.Logger.Info($"[NodePlatforms] swiftshroom | player={player.NetId} | combat={reward.CombatKey} | stacks={reward.Stacks}");
    }
}

[RegisterSingleton]
public sealed class NodePlatformRunHooks : HookedSingletonModel
{
    public NodePlatformRunHooks() : base(HookType.Run) { }
    public override bool ShouldAllowFreeTravel() => CurrentRunState is RunState run
        && run.Map.GetPointsInRow((run.CurrentMapCoord?.row ?? -1) + 1)
            .Any(point => NodePlatformCompatibility.AllowsFreeTravel(run, point.coord));
    public override Task BeforeRoomEntered(AbstractRoom room) => CurrentRunState is RunState run
        ? NodePlatformEffects.EnterNode(run, room) : Task.CompletedTask;
    public override Task AfterRestSiteHeal(Player player, bool isMimicked) => CurrentRunState is RunState run
        ? NodePlatformEffects.Rest(run, player, isMimicked) : Task.CompletedTask;

    public override IReadOnlyList<LocString> ModifyExtraRestSiteHealText(Player player, IReadOnlyList<LocString> currentExtraText)
    {
        if (CurrentRunState is not RunState run || run.CurrentRoom is not RestSiteRoom
            || !NodePlatformCompatibility.IsSupportedMap(run) || run.CurrentMapCoord is not { } coord
            || NodePlatformState.At(run, coord)?.PlatformId != CelestialStarfruitPlatform.PlatformId)
            return currentExtraText;
        return [.. currentExtraText, new LocString("static_hover_tips", "node_platform.extra_rest_heal")];
    }
}

[RegisterSingleton]
public sealed class NodePlatformCombatHooks : HookedSingletonModel
{
    public NodePlatformCombatHooks() : base(HookType.Combat) { }
    public override Task BeforeCombatStart() => CurrentRunState is RunState run
        ? NodePlatformEffects.StartCombat(run, this) : Task.CompletedTask;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player) => CurrentRunState is RunState run
        ? NodePlatformEffects.OpeningBlock(run, player, choiceContext) : Task.CompletedTask;
}
