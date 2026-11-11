// 用途：在真实游戏程序集和隔离 Godot 中覆盖星辉生成、地块效果、双层保存及临时卡牌限制。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

public partial class Harness
{
    private static object? BaseCall(string type, string method, params object[] args) => ModAssembly
        .GetType("ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms." + type, true)!
        .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args);
    private static Task BaseEffect(string method, params object[] args) => (Task)BaseCall("BasePlatformEffects", method, args)!;
    private static Task CombatEffect(string method, params object[] args) => (Task)BaseCall("BasePlatformCombatEffects", method, args)!;

    private async Task CheckBasePlatforms(LocManager loc)
    {
        CombatManager.Instance.Reset(true);
        var service = new NetSingleplayerGameService();
        var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, service.NetId);
        var teammate = Player.CreateForNewRun<Ironclad>(UnlockState.all, service.NetId + 1);
        var run = RunState.CreateForNewRun([player, teammate], [ModelDb.Act<Overgrowth>().ToMutable()], [], GameMode.Standard, 0, "ASTERISM_CHECK");
        typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(RunManager.Instance, null);
        RunManager.Instance.SetUpTest(run, service);
        run.Map = new AsterismCheckMap();
        _settings.Set(run, new ReAstralPartyRunSettingsSnapshot());
        BaseCall("NodePlatformGeneration", "Prepare", run);
        Check(NodePlatformState.Get(run).Routes.Count == 0, "星辉默认关闭");
        _settings.Set(run, new ReAstralPartyRunSettingsSnapshot { EnableAsterism = true });
        var rng = run.Rng.Niche.Counter;
        BaseCall("NodePlatformGeneration", "Prepare", run);
        var data = NodePlatformState.Get(run);
        var route = data.Routes.Single();
        Check(route.Nodes.Count == 10 && data.Platforms.Count == 8, "单路线含起终点但仅普通节点有基础地块");
        for (var i = 1; i < route.Nodes.Count; i++)
        {
            var a = route.Nodes[i - 1]; var b = route.Nodes[i];
            Check(run.Map.GetPoint(new(a.Col, a.Row))!.Children.Any(child => child.coord == new MapCoord(b.Col, b.Row)), "路线沿原连线");
        }
        foreach (var placement in data.Platforms)
            Check(((BasePlatformDefinition)NodePlatformRegistry.Find(placement.PlatformId)!).AllowsPoint((MapPointType)placement.OriginalType), "生成房间约束");
        var snapshot = JsonSerializer.Serialize(data);
        BaseCall("NodePlatformGeneration", "Prepare", run);
        run.Map = new SavedActMap(SerializableActMap.FromActMap(run.Map));
        NodePlatformState.RestoreMap(run);
        BaseCall("NodePlatformGeneration", "Prepare", run);
        Check(JsonSerializer.Serialize(data) == snapshot && run.Rng.Niche.Counter == rng, "重复准备与读档不重抽且不推进Niche");
        foreach (var language in new[] { "zhs", "eng", "jpn" })
        {
            loc.SetLanguage(language);
            foreach (var definition in NodePlatformRegistry.All.OfType<BasePlatformDefinition>())
            {
                Check(!string.IsNullOrEmpty(definition.Title.GetFormattedText()) && !string.IsNullOrEmpty(definition.Description.GetFormattedText()), "基础地块三语格式化");
                Check(GD.Load<Texture2D>(definition.TexturePath) != null && definition.HoverTips.Any(), "基础地块实际纹理及悬停");
            }
            var fortune = ModelDb.Card<SkillMiracleOverflowingFortune>();
            Check(fortune.Title.Length > 0 && GD.Load<Texture2D>(fortune.PortraitPath) != null, "吉星高照三语及实际资源");
            Check(fortune.Rarity == CardRarity.Ancient && fortune.EnergyCost.Canonical == 1
                && fortune.Keywords.SetEquals([CardKeyword.Exhaust, CardKeyword.Ethereal]), "吉星高照费用品质及关键词");
        }
        loc.SetLanguage("zhs");
        data.Platforms.Clear(); data.EnteredNodes.Clear();
        NodePlatformPlacement Place(BasePlatformKind kind, int row, int col = 0)
        {
            var address = NodePlatformState.Address(run, new(col, row));
            data.Platforms.RemoveAll(item => item.Address == address && item.Layer == NodePlatformLayer.Base);
            var definition = new BasePlatformDefinition(kind);
            var placement = new NodePlatformPlacement(address, definition.Id, (int)run.Map.GetPoint(new(col, row))!.PointType, null, 0, NodePlatformLayer.Base);
            data.Platforms.Add(placement); return placement;
        }
        void Move(int row, AbstractRoom room, int col = 0)
        {
            while (run.CurrentRoomCount > 0) run.PopCurrentRoom();
            run.AddVisitedMapCoord(new(col, row)); run.PushRoom(room);
        }
        Place(BasePlatformKind.SuddenCalamity, 0); Move(0, new MerchantRoom());
        player.Creature.SetCurrentHpInternal(1); teammate.Creature.SetCurrentHpInternal(20);
        await Effect("EnterNode", run, run.CurrentRoom!); await Effect("EnterNode", run, run.CurrentRoom!);
        Check(player.Creature.CurrentHp == 1 && teammate.Creature.CurrentHp == 17, "天打雷劈每玩家一次且最低一血");
        Place(BasePlatformKind.WindfallHits, 1); Move(1, new MerchantRoom());
        var beforeGold = player.Gold; await Effect("EnterNode", run, run.CurrentRoom!);
        Check(new[] { 6, 12, 18, 30, 60 }.Contains(player.Gold - beforeGold), "天降之财合法金额");
        var hospital = Place(BasePlatformKind.Hospital, 2); Move(2, new RestSiteRoom());
        data.Platforms.Add(new(hospital.Address, CelestialStarfruitPlatform.PlatformId, (int)MapPointType.RestSite, null, player.NetId));
        var maxHp = player.Creature.MaxHp;
        await Effect("EnterNode", run, run.CurrentRoom!);
        Check(player.Creature.MaxHp == maxHp + 6 && data.PendingRewards[player.NetId].Hospital == 1, $"医院调用原版休息并联动星果树 max={player.Creature.MaxHp} before={maxHp} hospital={data.PendingRewards[player.NetId].Hospital} rests={JsonSerializer.Serialize(data.RestCounts)}");
        Check(NodePlatformState.AtAll(run, new(0, 2)).Count() == 2, "双层共存查询");
        Place(BasePlatformKind.Haste, 3);
        Check(NodePlatformCompatibility.AllowsFreeTravel(run, new(1, 3)), "疾跑提前开放同行未连线节点");
        Move(3, new MerchantRoom()); await Effect("EnterNode", run, run.CurrentRoom!);
        Place(BasePlatformKind.Assault, 4); Move(4, new MerchantRoom()); await Effect("EnterNode", run, run.CurrentRoom!);
        IEnumerable<MapPoint> destinations = run.CurrentMapPoint!.Children;
        BasePlatformAssaultTravelPatch.Postfix(run, run.CurrentMapPoint, ref destinations);
        Check(destinations.Any(point => point.coord == new MapCoord(1, 6)), "突击补入跨两行战斗节点");
        Place(BasePlatformKind.Assault, 6); Move(6, new MerchantRoom());
        Check(NodePlatformCompatibility.AllowsAssault(run, run.Map.BossMapPoint.coord), "突击允许前方两行Boss");
        Place(BasePlatformKind.CheckPoint, 7); Move(7, new RestSiteRoom());
        await RelicCmd.Obtain(ModelDb.Relic<TokenGoldInitialPoint>().ToMutable(), player);
        await Effect("EnterNode", run, run.CurrentRoom!);
        Check((bool)BaseCall("BasePlatformEffects", "FreeAscension", player)! && !(bool)BaseCall("BasePlatformEffects", "FreeAscension", teammate)!, "进入时持有初始点才获得免费资格");
        Check(player.GetRelic<TokenGoldInitialPoint>()!.BuildRestSiteDescription(player).GetFormattedText().Contains("免费"), "免费升星文案");
        BaseCall("BasePlatformEffects", "ConsumeAscension", player);
        Check(!(bool)BaseCall("BasePlatformEffects", "FreeAscension", player)!, "免费资格消费一次");
        await BaseEffect("ExitCheckpoint", run); await BaseEffect("ExitCheckpoint", run);
        Check(teammate.GetRelic<TokenGoldInitialPoint>() != null && data.Checkpoints.Count == 0, "离开赠送及重复退出幂等");
        var gift = Place(BasePlatformKind.Gift, 5);
        var giftContext = new NodePlatformEffectContext(run, player, gift, gift.Address, "gift-a");
        var giftDefinition = NodePlatformRegistry.Find(gift.PlatformId)!;
        for (var i = 0; i < 4; i++) await giftDefinition.OnNodeEntered(giftContext with { TriggerKey = "gift-" + i });
        Check(!data.GiftHolders.Contains(player.NetId) && data.GiftReturns[player.NetId] == 2
            && data.GiftRolls.Values.Sum(list => list.Count) == 3 && !data.GiftReturns.ContainsKey(teammate.NetId), "礼物领取归还交替且玩家独立");
        data.PendingRewards[player.NetId].Gifts.Clear();
        data.PendingRewards[player.NetId].Gifts.AddRange([PlatformGiftReward.Heal, PlatformGiftReward.Starlight, PlatformGiftReward.StrengthDexterity, PlatformGiftReward.Draw, PlatformGiftReward.Fortune]);
        data.PendingCannons = 1;
        var combat = new CombatState(runState: run); combat.AddPlayer(player); combat.AddPlayer(teammate);
        var enemy = combat.CreateCreature(ModelDb.Monsters.First().ToMutable(), CombatSide.Enemy, null);
        enemy.SetMaxHpInternal(100); enemy.SetCurrentHpInternal(100); combat.AddCreature(enemy);
        CombatManager.Instance.SetUpCombat(combat);
        typeof(CombatManager).GetProperty(nameof(CombatManager.IsInProgress))!.SetValue(CombatManager.Instance, true);
        await Effect("StartCombat", run, ModelDb.Relic<TokenBuildSwiftshroom>().ToMutable()); await Effect("StartCombat", run, ModelDb.Relic<TokenBuildSwiftshroom>().ToMutable());
        Check(enemy.CurrentHp == 75 && enemy.MaxHp == 100 && data.PendingCannons == 0, "共享炮台只扣一次当前生命");
        Check(player.Creature.GetPowerAmount<DexterityPower>() == 4 && player.Creature.GetPowerAmount<RingingPower>() == 1
            && player.Creature.GetPowerAmount<IntangiblePower>() == 1, "下战疾跑医院及礼物敏捷");
        Check(player.Creature.GetPowerAmount<EffectsHealPower>() == 6 && player.Creature.GetPowerAmount<EffectsStarlightPower>() == 18
            && player.Creature.GetPowerAmount<StrengthPower>() == 2, "礼物状态数值");
        var context = new ThrowingPlayerChoiceContext();
        for (var i = 0; i < 5; i++) await CardPileCmd.Add(combat.CreateCard(ModelDb.AllCards.First(card => card.Type == CardType.Attack && card.Rarity == CardRarity.Basic), player), PileType.Draw);
        var handBefore = player.PlayerCombatState!.Hand.Cards.Count;
        await CombatEffect("OpeningHand", run, player, context); await CombatEffect("OpeningHand", run, player, context);
        Check(player.PlayerCombatState.Hand.Cards.Count == handBefore + 3 && player.PlayerCombatState.Hand.Cards.OfType<SkillMiracleOverflowingFortune>().Count() == 1, "开局后抽二并生成吉星高照只执行一次");
        await CheckAssaultAndFortune(run, combat, player, teammate, context);
        CombatManager.Instance.Reset(true);
        Place(BasePlatformKind.Shop, 0, 1); Move(0, new MerchantRoom(), 1);
        var price = Hook.ModifyMerchantPrice(run, player, new MerchantCardRemovalEntry(player), 100m);
        Check(price == 66m, "商店地块原生删牌价格六六折");
        Place(BasePlatformKind.Recover, 1, 1); Move(1, new MerchantRoom(), 1);
        player.Creature.SetCurrentHpInternal(10);
        await Effect("EnterNode", run, run.CurrentRoom!);
        Check(player.Creature.CurrentHp == 16, "恢复地块实际回复六点");
        Place(BasePlatformKind.Event, 2, 1); Move(2, new MerchantRoom(), 1);
        var roomTypes = Hook.ModifyUnknownMapPointRoomTypes(run,
            new System.Collections.Generic.HashSet<RoomType> { RoomType.Monster, RoomType.Elite, RoomType.Event, RoomType.Shop });
        Check(!roomTypes.Contains(RoomType.Monster) && roomTypes.Contains(RoomType.Elite)
            && roomTypes.Contains(RoomType.Event) && roomTypes.Contains(RoomType.Shop), "事件地块只排除问号滚动的普通战斗");
        Place(BasePlatformKind.Gift, 3, 1); Move(3, new MerchantRoom(), 1);
        var giftsBefore = JsonSerializer.Serialize(data.GiftHolders);
        await Effect("EnterNode", run, run.CurrentRoom!);
        Check(JsonSerializer.Serialize(data.GiftHolders) == giftsBefore && NodePlatformState.AtAll(run, new(1, 3)).Any(),
            "建筑改为非战斗房时礼物跳过但地块保留");
        var rewardRow = 4;
        foreach (var roomType in new[] { RoomType.Monster, RoomType.Elite, RoomType.Boss })
        {
            var rewardRoom = new CombatRoom(ModelDb.AllEncounters.First(item => item.RoomType == roomType).ToMutable(), run);
            Place(BasePlatformKind.CardBounce, rewardRow, 1);
            Move(rewardRow++, rewardRoom, 1);
            BaseCall("BasePlatformCombatEffects", "EndCombat", run, rewardRoom);
            BaseCall("BasePlatformCombatEffects", "EndCombat", run, rewardRoom);
            Check(rewardRoom.ExtraRewards.Count == 2 && rewardRoom.ExtraRewards.Values.All(rewards => rewards.Count == 2),
                "弹卡每玩家两组且重复结算不增发 " + roomType);
            var expected = CardCreationOptions.ForRoom(player, roomType);
            foreach (var reward in rewardRoom.ExtraRewards[player].Cast<CardReward>())
            {
                var save = reward.ToSerializable();
                Check(save.RarityOdds == expected.RarityOdds && save.Source == expected.Source && save.OptionCount == 3,
                    "弹卡使用当前房间原生随机品质及三选一 " + roomType);
                var restored = (CardReward)Reward.FromSerializable(save, player);
                restored.Populate();
                Check(restored.Cards.Count() == 3 && restored.ToSerializable().RarityOdds == expected.RarityOdds,
                    "弹卡奖励原生存取及实际选项生成 " + roomType);
            }
            rewardRoom.MarkPreFinished();
            var restoredRoom = CombatRoom.FromSerializable(rewardRoom.ToSerializable(), run);
            Check(restoredRoom.ExtraRewards.Values.All(rewards => rewards.Count == 2), "弹卡战后房间原生保存恢复 " + roomType);
        }
    }

    private async Task CheckAssaultAndFortune(RunState run, CombatState combat, Player player, Player teammate, PlayerChoiceContext context)
    {
        var assault = player.Creature.GetPower<PlatformAssaultPower>()!;
        var regular = ModelDb.AllCards.First(card => card.Type == CardType.Attack && card.Rarity == CardRarity.Basic && !card.EnergyCost.CostsX);
        var attack = combat.CreateCard(regular, player); await CardPileCmd.Add(attack, PileType.Hand);
        Check(attack.EnergyCost.GetResolved() == 0, "突击实际费用为零");
        var costFour = combat.CreateCard(regular, player); costFour.EnergyCost.SetUntilPlayed(4); await CardPileCmd.Add(costFour, PileType.Hand);
        Check(costFour.EnergyCost.GetResolved() == 4, "突击不能通过自身零费放行四费牌");
        var before = assault.Amount;
        await assault.AfterCardPlayed(context, TestPlay(attack, true));
        Check(assault.Amount == before, "自动打出不消耗突击次数");
        await attack.SpendResources();
        await assault.AfterCardPlayed(context, TestPlay(attack));
        Check(player.Creature.GetPower<PlatformAssaultPower>() == null && attack.EnergyCost.GetResolved() == regular.EnergyCost.Canonical, "手动打出消费一次并恢复费用");
        var fortune = player.PlayerCombatState!.Hand.Cards.OfType<SkillMiracleOverflowingFortune>().Single();
        var beforeEnergy = player.PlayerCombatState.Energy; var beforeGold = player.Gold;
        var strength = player.Creature.GetPowerAmount<StrengthPower>();
        player.Creature.SetMaxHpInternal(200); player.Creature.SetCurrentHpInternal(1);
        teammate.Creature.SetMaxHpInternal(200); teammate.Creature.SetCurrentHpInternal(1);
        var play = typeof(SkillMiracleOverflowingFortune).GetMethod("OnPlay", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)play.Invoke(fortune, [context, TestPlay(fortune)])!;
        await (Task)play.Invoke(fortune, [context, TestPlay(fortune, true)])!;
        Check(player.Gold == beforeGold + 888 && player.PlayerCombatState.Energy == beforeEnergy + 8
            && player.Creature.GetPowerAmount<StrengthPower>() == strength + 8, "吉星高照效果顺序数值且多次调用只结算一次");
        Check(player.Creature.CurrentHp == 89 && teammate.Creature.CurrentHp == 89, "吉星高照全队治疗88");
        Check(!(bool)BaseCall("BasePlatformCombatEffects", "CanPlayFortune", player)!
            && (bool)BaseCall("BasePlatformCombatEffects", "CanPlayFortune", teammate)!, "每玩家独立限用资格");
        var data = NodePlatformState.Get(run);
        Check(JsonSerializer.Deserialize<NodePlatformRunData>(JsonSerializer.Serialize(data))!.FortunePlays.SetEquals(data.FortunePlays), "吉星高照已用资格保存恢复");
        Check(!player.Deck.Cards.Any(card => card is SkillMiracleOverflowingFortune), "吉星高照不进入永久牌组");
        run.AddVisitedMapCoord(new(1, 7));
        Check((bool)BaseCall("BasePlatformCombatEffects", "CanPlayFortune", player)!, "下一战重新开放资格");
    }

    private static CardPlay TestPlay(CardModel card, bool auto = false) => new()
    {
        Card = card, Target = null, ResultPile = PileType.Discard, Resources = default,
        IsAutoPlay = auto, PlayIndex = 0, PlayCount = 1
    };
}

internal sealed class AsterismCheckMap : ActMap
{
    protected override MapPoint?[,] Grid { get; } = new MapPoint?[2, 8];
    public override MapPoint StartingMapPoint { get; } = new(0, -1) { PointType = MapPointType.Ancient };
    public override MapPoint BossMapPoint { get; } = new(0, 8) { PointType = MapPointType.Boss };
    public AsterismCheckMap()
    {
        for (var row = 0; row < 8; row++)
            for (var col = 0; col < 2; col++)
            {
                Grid[col, row] = new(col, row) { PointType = row == 2 || row == 7 ? MapPointType.RestSite : MapPointType.Monster };
                if (row > 0) Grid[col, row - 1]!.AddChildPoint(Grid[col, row]!);
            }
        StartingMapPoint.AddChildPoint(Grid[0, 0]!); StartingMapPoint.AddChildPoint(Grid[1, 0]!);
        Grid[0, 7]!.AddChildPoint(BossMapPoint); Grid[1, 7]!.AddChildPoint(BossMapPoint);
    }
}
