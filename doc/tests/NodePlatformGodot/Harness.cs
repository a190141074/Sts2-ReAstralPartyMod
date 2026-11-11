// 用途：在隔离 Godot 进程验证地块模型、资源、原生命令和恢复；不连接真实联机房间。
using Godot;
using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Networking.ManagedActions;
using Environment = System.Environment;

public partial class Harness : Node
{
    private int _checks;
    private static readonly Type Effects = typeof(TokenBuildFortuneTree).Assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms.NodePlatformEffects", true)!;
    private static readonly Type Builds = typeof(TokenBuildFortuneTree).Assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.NodePlatformBuildAction", true)!;

    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            var root = Environment.GetEnvironmentVariable("NODE_PLATFORM_TEST_ROOT")!;
            Check(ProjectSettings.LoadResourcePack(Environment.GetEnvironmentVariable("NODE_PLATFORM_GAME_PCK")!), "挂载原版资源");
            Check(ProjectSettings.LoadResourcePack(System.IO.Path.Combine(root, "_build_out/ReAstralPartyMod/lib/0.107.1/ReAstralPartyMod.pck")), "挂载实际导出资源");
            var loc = InitializeModels(root);
            NodePlatformSystem.Register();
            var service = new NetSingleplayerGameService();
            var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, service.NetId);
            var teammate = Player.CreateForNewRun<Ironclad>(UnlockState.all, service.NetId + 1);
            var run = RunState.CreateForNewRun([player, teammate],
                [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
                [], GameMode.Standard, 0, "NODE_PLATFORM_CHECK");
            _settings.Set(run, new ReAstralPartyRunSettingsSnapshot());
            RunManager.Instance.SetUpTest(run, service);
            LocalContext.NetId = service.NetId;
            run.Map = new CheckMap();
            run.AddVisitedMapCoord(new(0, 0));
            CheckResources(loc, run, player);
            await CheckBuilding(run, player, teammate);
            await CheckEffects(run, player, teammate);
            CheckRunDataRestore(run);
            await CheckBasePlatforms(loc);
            CheckAsterismModes();
            GD.Print($"NODE_PLATFORM_GODOT_PASS checks={_checks}; isolated runtime, no live multiplayer or mouse interaction");
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PrintErr("NODE_PLATFORM_GODOT_FAIL " + exception);
            GetTree().Quit(1);
        }
    }

    private void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        _checks++;
    }

    private void CheckResources(LocManager loc, RunState run, Player player)
    {
        BuildingTokenRelicBase[] tokens = [ModelDb.Relic<TokenBuildFortuneTree>(), ModelDb.Relic<TokenBuildCelestialStarfruit>(),
            ModelDb.Relic<TokenBuildFragrantPeacht>(), ModelDb.Relic<TokenBuildSwiftshroom>()];
        foreach (var token in tokens)
        {
            Check(token.Rarity == RelicRarity.Ancient && token.IsStackable, "先古且可堆叠");
            Check(!token.IsAllowed(run) && !token.IsAllowedAtNeow(player) && !token.IsAllowedInShops, "原版获取入口隔离");
            Check(!TokenRelicRegistry.GetCanonicalTokenRelics().Any(item => item.Id == token.Id), "筹码池与选择列表排除");
            Check(!TokenRelicRegistry.GetAvailableAncientTokenRelics(run).Any(item => item.Id == token.Id), "先古奖励池排除");
            var mutable = (BuildingTokenRelicBase)token.ToMutable();
            mutable.AstralParty_BuildingQuantity = 7;
            Check(((BuildingTokenRelicBase)RelicModel.FromSerializable(mutable.ToSerializable())).Quantity == 7, "整数数量原生存档往返");
            Check(token.Icon != null && GD.Load<Texture2D>(NodePlatformRegistry.Find(token.PlatformId)!.TexturePath) != null, "两类图片加载");
            foreach (var language in new[] { "zhs", "eng", "jpn" })
            {
                loc.SetLanguage(language);
                Check(!token.Title.GetFormattedText().Contains("RE_ASTRAL_PARTY"), "三语标题可格式化");
                Check(token.HoverTips.Count() >= 3, "真实地块与操作提示存在");
                Check(!NodePlatformRegistry.Find(token.PlatformId)!.Description.GetFormattedText().Contains("\\n"), "地块描述没有字面转义换行");
            }
        }
        loc.SetLanguage("zhs");
        Check(GD.Load<Texture2D>("res://ReAstralPartyMod/images/ui/relic_real_colorful.png") != null, "炫彩底图");
        Check(!NodePlatformCompatibility.IsOrdinaryType(MapPointType.Boss) && !NodePlatformCompatibility.IsOrdinaryType(MapPointType.Ancient), "首领与先古排除");
    }

    private static object Request(RunState run, BuildingTokenRelicBase token, MapCoord coord) =>
        Builds.GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [run, token, coord])!;

    private static Task Execute(object request, Player player)
    {
        // 此处只执行真实结算器；空 Action/Context 不模拟网络传输，不能据此声称队列或双端已验收。
        var contextType = typeof(RitsuLibManagedNetActionContext<>).MakeGenericType(request.GetType());
        var context = Activator.CreateInstance(contextType, [request, player, null, null]);
        return (Task)Builds.GetMethod("Execute", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [context])!;
    }

    private async Task CheckBuilding(RunState run, Player player, Player teammate)
    {
        var token = await BuildingTokenService.GrantAsync<TokenBuildFortuneTree>(player, 2);
        await BuildingTokenService.GrantAsync<TokenBuildFortuneTree>(player, 1);
        Check(token.Quantity == 3 && player.Relics.OfType<TokenBuildFortuneTree>().Count() == 1, "指定发放合并数量");
        var duplicate = (TokenBuildFortuneTree)ModelDb.Relic<TokenBuildFortuneTree>().ToMutable();
        await RelicCmd.Obtain(duplicate, player);
        Check(token.Quantity == 4 && player.Relics.OfType<TokenBuildFortuneTree>().Count() == 1, "原生重复获得同样合并");
        Check(!NodePlatformCompatibility.CanBuild(run, token, new(0, 0)), "当前层不可建造");
        var other = await BuildingTokenService.GrantAsync<TokenBuildFortuneTree>(teammate);
        var first = Request(run, token, new(0, 1));
        var race = Request(run, other, new(0, 1));
        await Execute(first, player);
        await Execute(race, teammate);
        await Execute(first, player);
        Check(token.Quantity == 3 && other.Quantity == 1, "争抢及重复结算只扣成功者一次");
        Check(run.Map.GetPoint(new(0, 1))!.PointType == MapPointType.Shop && NodePlatformState.Get(run).Platforms.Count == 1, "节点类型和地块一起提交");
        await Execute(Request(run, other, new(1, 1)), teammate);
        Check(!teammate.Relics.Contains(other), "归零后原生命令移除");
        var scope = NodePlatformState.Scope(run);
        run.Map = new SavedActMap(SerializableActMap.FromActMap(run.Map));
        Check(NodePlatformState.Scope(run) == scope, "SavedActMap 恢复保持地图身份");
        run.Map.GetPoint(new(0, 1))!.PointType = MapPointType.Monster;
        NodePlatformState.RestoreMap(run);
        Check(run.Map.GetPoint(new(0, 1))!.PointType == MapPointType.Shop && token.Quantity == 3, "恢复类型不消费筹码");
    }

    private static Task Effect(string name, params object[] args) =>
        (Task)Effects.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args)!;

    private void CheckRunDataRestore(RunState original)
    {
        var registry = typeof(STS2RitsuLib.RitsuLibFramework).Assembly.GetType("STS2RitsuLib.RunData.RunSavedDataRegistry", true)!;
        var document = registry.GetMethod("BuildDocumentFromRun")!.Invoke(null, [original]);
        var save = Activator.CreateInstance(typeof(SerializableRun));
        registry.GetMethod("AttachDocument")!.Invoke(null, [save, document]);
        // 使用与原生读档相同的 RitsuLib 导入入口，验证 JSON 数据槽的实际序列化契约。
        var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 71);
        var restored = RunState.CreateForNewRun([player], [ModelDb.Act<Overgrowth>().ToMutable()], [], GameMode.Standard, 0, "RESTORE");
        Check(NodePlatformState.Get(restored).Platforms.Count == 0, "旧存档缺少数据为空");
        registry.GetMethod("Import")!.Invoke(null, [save, restored]);
        var data = NodePlatformState.Get(restored);
        Check(data.Platforms.SequenceEqual(NodePlatformState.Get(original).Platforms), "RitsuLib 地块数据槽导出导入");
        Check(data.ProcessedBuilds.SetEquals(NodePlatformState.Get(original).ProcessedBuilds), "RitsuLib 建造幂等记录恢复");
        Check(data.RestCounts.Values.Single() == 2 && data.OpeningBlocks.Count == 1, "休息记录及其他玩家待发格挡恢复");
    }

    private async Task CheckEffects(RunState run, Player player, Player teammate)
    {
        var star = await BuildingTokenService.GrantAsync<TokenBuildCelestialStarfruit>(player);
        var peach = await BuildingTokenService.GrantAsync<TokenBuildFragrantPeacht>(player);
        var mushroom = await BuildingTokenService.GrantAsync<TokenBuildSwiftshroom>(player, 2);
        await Execute(Request(run, star, new(0, 2)), player);
        await Execute(Request(run, peach, new(0, 3)), player);
        await Execute(Request(run, mushroom, new(0, 4)), player);
        await Execute(Request(run, mushroom, new(0, 5)), player);
        run.AddVisitedMapCoord(new(0, 1));
        run.PushRoom(new MerchantRoom());
        var gold = player.Gold;
        var allyGold = teammate.Gold;
        await Effect("EnterNode", run, run.CurrentRoom!);
        await Effect("EnterNode", run, run.CurrentRoom!);
        Check(player.Gold == gold + 12 && teammate.Gold == allyGold + 12, "两棵树全队叠加且重复进入 Hook 幂等");
        run.PopCurrentRoom();
        run.AddVisitedMapCoord(new(0, 2));
        run.PushRoom(new RestSiteRoom());
        var max = player.Creature.MaxHp;
        var allyMax = teammate.Creature.MaxHp;
        await Effect("Rest", run, player, true);
        Check(player.Creature.MaxHp == max, "模拟休息排除");
        await Effect("Rest", run, player, false);
        await Effect("Rest", run, player, false);
        Check(player.Creature.MaxHp == max + 12 && teammate.Creature.MaxHp == allyMax, "实际休息每次加六且不替队友结算");
        var runHooks = new NodePlatformRunHooks();
        typeof(STS2RitsuLib.Models.HookedSingletonModel).GetMethod("RunSubModels", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(runHooks, [run]);
        Check(runHooks.ModifyExtraRestSiteHealText(player, []).Count == 1, "休息选项追加收益文本");
        run.PopCurrentRoom();
        run.AddVisitedMapCoord(new(0, 3));
        run.PushRoom(new MerchantRoom());
        player.Creature.SetCurrentHpInternal(20);
        var placement = NodePlatformState.At(run, new(0, 3))!;
        var context = new NodePlatformEffectContext(run, player, placement, placement.Address, "peach-test");
        var definition = NodePlatformRegistry.Find(placement.PlatformId)!;
        await definition.OnNodeEntered(context);
        Check(player.Creature.CurrentHp == 30, "无诅咒只回血");
        var curse = run.CreateCard(ModelDb.AllCards.First(card => card.Type == CardType.Curse && !card.Keywords.Contains(CardKeyword.Eternal)), player);
        var eternal = run.CreateCard(ModelDb.AllCards.First(card => card.Type == CardType.Curse && card.Keywords.Contains(CardKeyword.Eternal)), player);
        await CardPileCmd.Add(curse, player.Deck);
        await CardPileCmd.Add(eternal, player.Deck);
        await definition.OnNodeEntered(context with { TriggerKey = "peach-mixed" });
        Check(!player.Deck.Cards.Contains(curse) && player.Deck.Cards.Contains(eternal), "混合牌组先移除非永恒");
        await definition.OnNodeEntered(context with { TriggerKey = "peach-eternal" });
        Check(!player.Deck.Cards.Contains(eternal), "全永恒仍可移除一张");
        Check(NodePlatformCompatibility.AllowsFreeTravel(run, new(1, 4)) && !NodePlatformCompatibility.AllowsFreeTravel(run, new(1, 5)), "疾行菇仅开放下一横排");
        run.PopCurrentRoom();
        foreach (var row in new[] { 4, 5 })
        {
            run.AddVisitedMapCoord(new(0, row));
            run.PushRoom(new MerchantRoom());
            await Effect("EnterNode", run, run.CurrentRoom!);
            run.PopCurrentRoom();
        }
        Check(NodePlatformState.Get(run).PendingSwiftshrooms.Values.All(stacks => stacks == 2), "两次经过累计下一战奖励");
        var combat = new CombatState(runState: run);
        combat.AddPlayer(player);
        combat.AddPlayer(teammate);
        var enemy = combat.CreateCreature(ModelDb.Monsters.First().ToMutable(), CombatSide.Enemy, null);
        enemy.SetMaxHpInternal(100);
        enemy.SetCurrentHpInternal(100);
        combat.AddCreature(enemy);
        CombatManager.Instance.SetUpCombat(combat);
        typeof(CombatManager).GetProperty(nameof(CombatManager.IsInProgress))!.SetValue(CombatManager.Instance, true);
        await Effect("StartCombat", run, ModelDb.Relic<TokenBuildSwiftshroom>().ToMutable());
        Check(player.Creature.GetPowerAmount<DexterityPower>() == 4 && teammate.Creature.GetPowerAmount<DexterityPower>() == 4,
            $"下一战全队获得累计敏捷，实际 {player.Creature.GetPowerAmount<DexterityPower>()}/{teammate.Creature.GetPowerAmount<DexterityPower>()}，待发 {JsonSerializer.Serialize(NodePlatformState.Get(run).PendingSwiftshrooms)}");
        await Effect("OpeningBlock", run, player, new ThrowingPlayerChoiceContext());
        await Effect("OpeningBlock", run, player, new ThrowingPlayerChoiceContext());
        Check(player.Creature.Block == 6, "一次性格挡固定六且不额外吃四敏捷");
        Check(NodePlatformState.Get(run).PendingSwiftshrooms.Count == 0, "触发后清空待发增益");
    }
}

// 测试地图保留实际 ActMap/MapPoint 行为，只固定布局以便重复验证。
internal sealed class CheckMap : ActMap
{
    protected override MapPoint?[,] Grid { get; } = new MapPoint?[2, 8];
    public override MapPoint StartingMapPoint { get; } = new(0, -1) { PointType = MapPointType.Ancient };
    public override MapPoint BossMapPoint { get; } = new(0, 8) { PointType = MapPointType.Boss };
    public CheckMap()
    {
        for (var row = 0; row < 8; row++)
            for (var col = 0; col < 2; col++)
            {
                Grid[col, row] = new(col, row) { PointType = MapPointType.Monster };
                if (row > 0) Grid[col, row - 1]!.AddChildPoint(Grid[col, row]!);
            }
    }
}
