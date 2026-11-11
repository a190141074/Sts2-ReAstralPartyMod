// 用途：独立验证实际地块规则源码和 JSON 往返，不替代原版引擎及双人联机验收。
using System.Text.Json;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    checks++;
}
var tree = new NodePlatformAddress("main", 0, 3, 10);
foreach (var delta in new[] { -6, -5, 0, 5, 6 })
    Check(NodePlatformRules.CoversFortuneTree(tree, tree with { Col = 6, Row = 10 + delta }) == (Math.Abs(delta) <= 5), $"范围 {delta}");
Check(!NodePlatformRules.CoversFortuneTree(tree, tree with { Act = 1 }), "不同幕不覆盖");
Check(!NodePlatformRules.CoversFortuneTree(tree, tree with { Scope = "temporary" }), "临时地图不串用");
Check(!NodePlatformRules.IsFutureRow(10, 10) && !NodePlatformRules.IsFutureRow(10, 9), "本层与过去层拒绝");
Check(NodePlatformRules.IsFutureRow(10, 11), "下一层可建");
Check(NodePlatformRules.IsNextRow(10, 11) && !NodePlatformRules.IsNextRow(10, 12), "疾行菇不跳层");
var data = new NodePlatformRunData();
var placement = new NodePlatformPlacement(tree, "platform_build_fortune_tree", 1, 4, 101);
Check(!NodePlatformRules.TryCommit(data, "101/invalid", placement, 9, 0), "没有筹码不占用");
Check(data.Platforms.Count == 0 && data.ProcessedBuilds.Count == 0, "拒绝不修改结算记录");
Check(NodePlatformRules.TryCommit(data, "101/first", placement, 9, 1), "先提交者成功");
Check(!NodePlatformRules.TryCommit(data, "202/race", placement with { BuilderId = 202 }, 9, 2), "同节点争抢后提交者失败");
Check(!NodePlatformRules.TryCommit(data, "101/first", placement with { Address = tree with { Col = 2 } }, 9, 1), "重复请求不能再建另一节点");
Check(data.Platforms.Count == 1, "争抢和重试只登记一个地块");
Check(NodePlatformRules.TryCommit(data, "101/second", placement with { Address = tree with { Col = 2 } }, 9, 1), "同横排可有两棵树");
Check(data.Platforms.Count(p => NodePlatformRules.CoversFortuneTree(p.Address, tree)) * 6 == 12, "多树叠加");
Check(NodePlatformRules.PreferNonEternal(Array.Empty<bool>(), x => x).Count == 0, "无诅咒");
Check(NodePlatformRules.PreferNonEternal(new[] { true, false, true }, x => x).SequenceEqual([false]), "混合诅咒优先非永恒");
Check(NodePlatformRules.PreferNonEternal(new[] { true, true }, x => x).Count == 2, "全永恒允许移除");
data.EnteredNodes.Add("main/0/3/10/11");
data.RestCounts["main/0/3/10/101"] = 2;
data.PendingSwiftshrooms[101] = 2;
data.OpeningBlocks[202] = new("combat", 3);
data.StartedCombats.Add("combat");
var loaded = JsonSerializer.Deserialize<NodePlatformRunData>(JsonSerializer.Serialize(data))!;
Check(loaded.Platforms.SequenceEqual(data.Platforms), "地块地址与类型 JSON 往返");
Check(loaded.ProcessedBuilds.SetEquals(data.ProcessedBuilds), "请求幂等记录往返");
Check(loaded.EnteredNodes.SetEquals(data.EnteredNodes) && loaded.RestCounts.Values.Single() == 2, "结算记录往返");
Check(loaded.PendingSwiftshrooms[101] == 2 && loaded.OpeningBlocks[202].Stacks == 3, "累计及待发奖励往返");
Check(loaded.StartedCombats.Contains("combat"), "开战记录往返");
var oldSave = JsonSerializer.Deserialize<NodePlatformRunData>("{}")!;
Check(oldSave.Platforms.Count == 0 && oldSave.PendingSwiftshrooms.Count == 0 && oldSave.RestCounts.Count == 0, "旧档空状态默认值");
Console.WriteLine($"NODE_PLATFORM_RULES_PASS checks={checks}");

var basePlacement = placement with { PlatformId = "platform_base_gift", Layer = NodePlatformLayer.Base };
Check(NodePlatformRules.TryCommit(data, "base", basePlacement, 9, 1), "基础和建筑共存");
Check(!NodePlatformRules.TryCommit(data, "base-duplicate", basePlacement, 9, 1), "同层不能重复占用");
Check(NodePlatformRules.IsOccupied(data, tree) && NodePlatformRules.IsOccupied(data, tree, NodePlatformLayer.Base), "两层独立查询");
var legacy = JsonSerializer.Deserialize<NodePlatformRunData>("{\"Platforms\":[{\"Address\":{\"Scope\":\"main\",\"Act\":0,\"Col\":3,\"Row\":10},\"PlatformId\":\"platform_build_fortune_tree\",\"OriginalType\":1,\"BuilderId\":101}]}")!;
Check(legacy.Platforms.Single().Layer == NodePlatformLayer.Building && legacy.Routes.Count == 0, "旧档缺省建筑层和空路线");
Check(NodePlatformRules.CalamityHp(1) == 1 && NodePlatformRules.CalamityHp(3) == 1 && NodePlatformRules.CalamityHp(9) == 6
    && NodePlatformRules.CalamityHp(0) == 0, "天打雷劈不致死也不复活");
foreach (var delta in new[] { -1, 0, 1, 2, 3 })
    Check(NodePlatformRules.IsAssaultRow(8, 8 + delta) == (delta is 1 or 2), "突击行边界");
var distribution = Enumerable.Range(0, 5000).SelectMany(rare => Enumerable.Range(0, 5)
    .Select(ordinary => NodePlatformRules.GiftReward(rare, ordinary))).GroupBy(item => item).ToDictionary(group => group.Key, group => group.Count());
Check(distribution[PlatformGiftReward.Fortune] == 15, "吉星高照概率严格为15/25000");
Check(distribution.Where(pair => pair.Key != PlatformGiftReward.Fortune).All(pair => pair.Value == 4997), "五项普通礼物等分剩余概率");
data.Routes.Add(new("main", 0, [tree]));
data.GiftHolders.Add(101); data.GiftReturns[202] = 3;
data.GiftRolls["return"] = [PlatformGiftReward.Draw, PlatformGiftReward.Fortune];
data.PendingRewards[101] = new() { Haste = 2, Assault = 1, Hospital = 1, Gifts = [PlatformGiftReward.Heal] };
data.PendingCannons = 2; data.OpeningHands[202] = new("combat", 2, 1);
data.Checkpoints[101] = new("entry", tree, true); data.FreeAscensions.Add("entry/101");
data.FortunePlays.Add("combat/101"); data.AddedCardRewards.Add("combat/101");
loaded = JsonSerializer.Deserialize<NodePlatformRunData>(JsonSerializer.Serialize(data))!;
Check(loaded.Routes.Single().Nodes.Single() == tree && loaded.Platforms.Count == 3, "路线及双层保存往返");
Check(loaded.GiftHolders.Contains(101) && loaded.GiftReturns[202] == 3 && loaded.GiftRolls["return"].Count == 2, "礼物跨幕状态及随机结果恢复");
Check(loaded.PendingRewards[101].Haste == 2 && loaded.PendingCannons == 2 && loaded.OpeningHands[202].Fortune == 1, "下一战与开局抽牌奖励恢复");
Check(loaded.FreeAscensions.Contains("entry/101") && loaded.Checkpoints[101].HadInitialPoint && loaded.FortunePlays.Contains("combat/101"), "免费资格及每战限用记录恢复");
Check(loaded.AddedCardRewards.Contains("combat/101"), "额外奖励发放去重恢复");
checks += PlatformSyncChecks.Run(JsonSerializer.Serialize(data));
checks += BasePlatformGenerationChecks.Run();
Console.WriteLine($"ASTERISM_RULES_PASS checks={checks}");
