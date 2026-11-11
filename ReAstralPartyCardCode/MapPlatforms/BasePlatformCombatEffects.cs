// 用途：消费跨房间奖励、生成战后卡牌奖励及执行吉星高照的每玩家每战限制。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using NativeCreatureCmd = MegaCrit.Sts2.Core.Commands.CreatureCmd;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class BasePlatformCombatEffects
{
    internal static async Task Start(RunState run, AbstractModel source)
    {
        var data = NodePlatformState.Get(run);
        var key = NodePlatformEffects.CombatKey(run);
        var pending = data.PendingRewards.OrderBy(pair => pair.Key).ToArray();
        var cannons = data.PendingCannons;
        NodePlatformState.Modify(run, state =>
        {
            state.PendingRewards.Clear(); state.PendingCannons = 0; state.OpeningHands.Clear();
        });
        foreach (var (playerId, reward) in pending)
        {
            var player = run.Players.FirstOrDefault(item => item.NetId == playerId);
            if (player?.Creature.IsAlive != true) continue;
            var context = new HookPlayerChoiceContext(source, RunManager.Instance.NetService.NetId,
                player.Creature.CombatState!, GameActionType.Combat);
            if (reward.Haste > 0) await PowerCmd.Apply<DexterityPower>(context, player.Creature, reward.Haste * 2m, player.Creature, null);
            if (reward.Assault > 0) await PowerCmd.Apply<PlatformAssaultPower>(context, player.Creature, reward.Assault, player.Creature, null);
            if (reward.Hospital > 0)
            {
                await PowerCmd.Apply<RingingPower>(context, player.Creature, reward.Hospital, player.Creature, null);
                await PowerCmd.Apply<IntangiblePower>(context, player.Creature, reward.Hospital, player.Creature, null);
            }
            foreach (var gift in reward.Gifts)
            {
                switch (gift)
                {
                    case PlatformGiftReward.EternalStarlight: await TokenEternalStarlight.GrantStacks(player, 6); break;
                    case PlatformGiftReward.Heal: await PowerCmd.Apply<EffectsHealPower>(context, player.Creature, 6, player.Creature, null); break;
                    case PlatformGiftReward.Starlight: await PowerCmd.Apply<EffectsStarlightPower>(context, player.Creature, 18, player.Creature, null); break;
                    case PlatformGiftReward.StrengthDexterity:
                        await PowerCmd.Apply<StrengthPower>(context, player.Creature, 2, player.Creature, null);
                        await PowerCmd.Apply<DexterityPower>(context, player.Creature, 2, player.Creature, null);
                        break;
                }
            }
            var draw = reward.Gifts.Count(item => item == PlatformGiftReward.Draw) * 2;
            var fortune = reward.Gifts.Count(item => item == PlatformGiftReward.Fortune);
            if (draw + fortune > 0)
                NodePlatformState.Modify(run, state => state.OpeningHands[playerId] = new(key, draw, fortune));
        }
        // 炮台属于共享地图奖励，不能放进玩家循环；快照避免死亡命令改动正在枚举的敌人集合。
        if (cannons > 0 && run.Players.FirstOrDefault()?.Creature.CombatState is { } combat)
            foreach (var enemy in combat.Enemies.OrderBy(item => item.CombatId).ToArray())
                if (enemy.IsAlive)
                    await NativeCreatureCmd.SetCurrentHp(enemy, Math.Max(0m, enemy.CurrentHp - Math.Floor(enemy.MaxHp * 0.25m) * cannons));
    }

    internal static async Task OpeningHand(RunState run, Player player, PlayerChoiceContext context)
    {
        if (!NodePlatformState.Get(run).OpeningHands.TryGetValue(player.NetId, out var reward)
            || reward.CombatKey != NodePlatformEffects.CombatKey(run)) return;
        NodePlatformState.Modify(run, state => state.OpeningHands.Remove(player.NetId));
        if (!player.Creature.IsAlive) return;
        if (reward.Draw > 0) await CardPileCmd.Draw(context, reward.Draw, player);
        for (var i = 0; i < reward.Fortune; i++)
        {
            var card = player.Creature.CombatState!.CreateCard<SkillMiracleOverflowingFortune>(player);
            await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(card);
        }
    }

    internal static void EndCombat(RunState run, CombatRoom room)
    {
        if (!BasePlatformEffects.IsAt(run, BasePlatformKind.CardBounce)
            || room.RoomType is not (RoomType.Monster or RoomType.Elite or RoomType.Boss)) return;
        var data = NodePlatformState.Get(run);
        foreach (var player in run.Players.OrderBy(item => item.NetId).ToArray())
        {
            if (!player.Creature.IsAlive) continue;
            var key = $"{NodePlatformEffects.CombatKey(run)}/{player.NetId}";
            if (data.AddedCardRewards.Contains(key)) continue;
            for (var i = 0; i < 2; i++)
                room.AddExtraReward(player, new CardReward(CardCreationOptions.ForRoom(player, room.RoomType), 3, player));
            NodePlatformState.Modify(run, state => state.AddedCardRewards.Add(key));
        }
    }

    internal static bool CanPlayFortune(Player? player) => player?.RunState is RunState run
        && !NodePlatformState.Get(run).FortunePlays.Contains($"{NodePlatformEffects.CombatKey(run)}/{player.NetId}");

    internal static bool UseFortune(Player player)
    {
        if (!CanPlayFortune(player)) return false;
        var run = (RunState)player.RunState;
        NodePlatformState.Modify(run, data => data.FortunePlays.Add($"{NodePlatformEffects.CombatKey(run)}/{player.NetId}"));
        return true;
    }
}
