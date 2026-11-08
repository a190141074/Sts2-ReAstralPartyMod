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
