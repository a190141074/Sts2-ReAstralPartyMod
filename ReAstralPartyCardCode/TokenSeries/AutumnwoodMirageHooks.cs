// 用途：在各端一致执行的原生 Hook 中发书、统计初始精英敌人并追加指定奖励。
// 单例只转发可等待的命令；RunSavedData 不充当网络广播，UI 不执行结算。
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.TokenSeries;

internal static class AutumnwoodMirageEffects
{
    private const int RequiredKills = 3;

    /// <summary>等待局内设置后冻结拓展包；仅首次激活向每位玩家发书，恢复不会补发已记录的玩家。</summary>
    internal static async Task EnterRoom(RunState run)
    {
        await ReAstralPartyRunSettingsSync.EnsureSyncedAsync(run);
        TokenSeriesSelectionState.Capture(run);
        if (!TokenSeriesAvailabilityHelper.TryGetState(run, out var series)
            || !series.OpenSeries.Contains(TokenSeriesAvailabilityHelper.TokenSeries.AutumnwoodMirage)) return;

        foreach (var player in run.Players.OrderBy(player => player.NetId).ToArray())
        {
            if (AutumnwoodMirageState.Read(run)?.GrantedPlayers.Contains(player.NetId) == true) continue;
            if (player.GetRelic<TokenMapEventsAutumnwoodMirage>() == null)
                await RelicCmd.Obtain(ModelDb.Relic<TokenMapEventsAutumnwoodMirage>().ToMutable(), player);
            AutumnwoodMirageState.Modify(run, data => data.GrantedPlayers.Add(player.NetId));
        }
        Refresh(run);
    }

    private static string CombatKey(RunState run, CombatState combat) =>
        $"{run.CurrentActIndex}/{run.TotalFloor}/{run.CurrentMapCoord}/{run.VisitedMapCoords.Count}/{run.CurrentMapPointHistoryEntry?.Rooms.Count ?? 0}/{combat.Encounter?.Id}";

    /// <summary>只快照遭遇原始名单，不把开场 Hook 或后续回合召唤的敌人加入任务。</summary>
    internal static void StartCombat(RunState run, CombatState combat)
    {
        var data = AutumnwoodMirageState.Read(run);
        if (data == null || data.Completed || data.GrantedPlayers.Count == 0 || combat.Encounter?.RoomType != RoomType.Elite)
            return;
        var key = CombatKey(run, combat);
        if (data.CombatKey == key) return;
        var ids = combat.Encounter.MonstersWithSlots.Select(item => item.Item1.Creature)
            .Where(creature => creature.Side == CombatSide.Enemy && creature.CombatId.HasValue)
            .Select(creature => creature.CombatId!.Value).Order().ToHashSet();
        AutumnwoodMirageState.Modify(run, state =>
        {
            state.CombatKey = key;
            state.InitialEnemyIds = ids;
            state.CountedEnemyIds.Clear();
        });
    }

    /// <summary>每个原始敌人仅计首次实际死亡；原版拒绝死亡也会转发此 Hook，必须排除该分支。</summary>
    internal static void AfterDeath(RunState run, CombatState combat, Creature target, bool wasRemovalPrevented)
    {
        var data = AutumnwoodMirageState.Read(run);
        if (data == null || data.Completed || wasRemovalPrevented || target.Side != CombatSide.Enemy || !target.IsDead
            || target.CombatId is not { } id || combat.Encounter?.RoomType != RoomType.Elite
            || data.CombatKey != CombatKey(run, combat) || !data.InitialEnemyIds.Contains(id)
            || data.CountedEnemyIds.Contains(id)) return;
        AutumnwoodMirageState.Modify(run, state =>
        {
            state.CountedEnemyIds.Add(id);
            state.Progress = Math.Min(RequiredKills, state.Progress + 1);
            if (state.Progress == RequiredKills)
            {
                state.Completed = true;
                state.CompletionCombatKey = state.CombatKey;
            }
        });
        Refresh(run);
        MainFile.Logger.Info($"[AutumnwoodMirage] kill | combat={data.CombatKey} | enemy={id} | progress={data.Progress}");
    }

    /// <summary>先保存每位玩家的固定结果，再交给原版奖励保存和领取；重复 Hook 不追加第二份。</summary>
    internal static void EndCombat(RunState run, CombatRoom room)
    {
        var data = AutumnwoodMirageState.Read(run);
        if (data?.Completed != true || data.CompletionCombatKey != CombatKey(run, room.CombatState)) return;
        RelicModel[] candidates = [ModelDb.Relic<TokenBuildFortuneTree>(), ModelDb.Relic<TokenBuildCelestialStarfruit>(),
            ModelDb.Relic<TokenBuildFragrantPeacht>(), ModelDb.Relic<TokenBuildSwiftshroom>()];
        foreach (var player in run.Players.OrderBy(player => player.NetId).ToArray())
        {
            if (data.QueuedRewards.Contains(player.NetId)) continue;
            if (!data.RewardIds.TryGetValue(player.NetId, out var rewardId))
            {
                rewardId = AstralStableRandom.Pick(candidates, relic => relic.Id.Entry, run,
                    "autumnwood_mirage", data.CompletionCombatKey, "completion_1", AstralStableRandom.PlayerKey(player))!.Id.Entry;
                AutumnwoodMirageState.Modify(run, state => state.RewardIds[player.NetId] = rewardId);
            }
            var reward = candidates.Single(relic => relic.Id.Entry == rewardId);
            room.AddExtraReward(player, new RelicReward(reward.ToMutable(), player));
            AutumnwoodMirageState.Modify(run, state => state.QueuedRewards.Add(player.NetId));
            MainFile.Logger.Info($"[AutumnwoodMirage] reward queued | player={player.NetId} | relic={rewardId}");
        }
    }

    private static void Refresh(RunState run)
    {
        foreach (var relic in run.Players.OrderBy(player => player.NetId)
                     .Select(player => player.GetRelic<TokenMapEventsAutumnwoodMirage>()).OfType<TokenMapEventsAutumnwoodMirage>())
            relic.RefreshProgress();
    }
}

[RegisterSingleton]
public sealed class AutumnwoodMirageRunHooks : HookedSingletonModel
{
    public AutumnwoodMirageRunHooks() : base(HookType.Run) { }
    public override Task BeforeRoomEntered(AbstractRoom room) => CurrentRunState is RunState run
        ? AutumnwoodMirageEffects.EnterRoom(run) : Task.CompletedTask;
}

[RegisterSingleton]
public sealed class AutumnwoodMirageCombatHooks : HookedSingletonModel
{
    public AutumnwoodMirageCombatHooks() : base(HookType.Combat) { }
    public override Task BeforeCombatStart()
    {
        if (CurrentRunState is RunState run && CurrentCombatState is { } combat)
            AutumnwoodMirageEffects.StartCombat(run, combat);
        return Task.CompletedTask;
    }

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature target,
#if STS2_AT_LEAST_0_113_0
        CardModel? source,
#endif
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (CurrentRunState is RunState run && CurrentCombatState is { } combat)
            AutumnwoodMirageEffects.AfterDeath(run, combat, target, wasRemovalPrevented);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (CurrentRunState is RunState run) AutumnwoodMirageEffects.EndCombat(run, room);
        return Task.CompletedTask;
    }
}
