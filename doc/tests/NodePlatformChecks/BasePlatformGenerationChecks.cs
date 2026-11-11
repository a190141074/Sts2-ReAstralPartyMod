// 用途：验证三档配额、稀缺房间、硬限制及容量回退；使用生产分配源码，不替代联机实机。
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static class BasePlatformGenerationChecks
{
    internal static int Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            checks++;
        }
        var kinds = Enum.GetValues<BasePlatformKind>();
        var expected = new[] { (2,4), (2,3), (2,3), (1,2), (1,1), (1,2), (1,2), (2,3), (1,2), (2,3), (1,2), (1,2) };
        foreach (var mode in Enum.GetValues<AsterismMode>())
            foreach (var kind in kinds)
            {
                var original = expected[(int)kind];
                var multiplier = mode == AsterismMode.Standard ? 1 : mode == AsterismMode.Plus ? 2 : 4;
                var limit = kind == BasePlatformKind.CheckPoint ? 2 : int.MaxValue;
                var range = kind is BasePlatformKind.Hospital or BasePlatformKind.Gift ? original
                    : (Math.Min(original.Item1 * multiplier, limit), Math.Min(original.Item2 * multiplier, limit));
                Check(BasePlatformGenerationRules.Range(kind, mode) == range, $"配额 {mode}/{kind}");
            }
        Check(BasePlatformGenerationRules.Guarantee(AsterismMode.Max, 33) == 3, "33个节点允许保证3个，三类硬上限除外");
        Check(BasePlatformGenerationRules.Guarantee(AsterismMode.Max, 32) == 2, "32个节点回退2个");
        Check(BasePlatformGenerationRules.Guarantee(AsterismMode.Max, 24) == 2, "24个节点允许保证2个");
        Check(BasePlatformGenerationRules.Guarantee(AsterismMode.Max, 23) == 1, "23个节点回退1个");

        BasePlatformGenerationNode[] Nodes(int count, bool adjacent = false) => Enumerable.Range(0, count)
            .Select(index => new BasePlatformGenerationNode(new("main", 0, 0, index), kinds,
                adjacent ? new[] { index - 1, index + 1 }.Where(row => row >= 0 && row < count)
                    .Select(row => new NodePlatformAddress("main", 0, 0, row)).ToArray() : [])).ToArray();
        IReadOnlyDictionary<NodePlatformAddress, BasePlatformKind> Allocate(BasePlatformGenerationNode[] nodes, AsterismMode mode, int seed)
        {
            var random = new Random(seed);
            return BasePlatformGenerationRules.Allocate(nodes, mode, (count, _, _) => random.Next(count));
        }
        foreach (var capacity in new[] { 33, 32, 24, 23 })
            for (var seed = 0; seed < 20; seed++)
            {
                var nodes = Nodes(capacity, true);
                var assigned = Allocate(nodes, AsterismMode.Max, seed);
                var guarantee = capacity >= 33 ? 3 : capacity >= 24 ? 2 : 1;
                Check(assigned.Count == capacity, "Max容量边界覆盖全部目标节点");
                foreach (var kind in kinds)
                    Check(assigned.Values.Count(value => value == kind) >= Math.Min(guarantee,
                        kind is BasePlatformKind.Hospital or BasePlatformKind.Gift or BasePlatformKind.CheckPoint ? 2 : int.MaxValue),
                        $"Max实际分配满足容量保证 {capacity}/{kind}");
            }
        foreach (var mode in Enum.GetValues<AsterismMode>())
            for (var seed = 0; seed < 60; seed++)
            {
                var nodes = Nodes(seed % 3 == 0 ? 100 : mode == AsterismMode.Max ? 33 : mode == AsterismMode.Plus ? 24 : 12, true);
                var assigned = Allocate(nodes, mode, seed);
                Check(assigned.Count == nodes.Length, "目标节点全部覆盖");
                foreach (var kind in kinds)
                {
                    var count = assigned.Values.Count(value => value == kind);
                    var range = BasePlatformGenerationRules.Range(kind, mode);
                    if (kind is not (BasePlatformKind.WindfallHits or BasePlatformKind.SuddenCalamity))
                        Check(count <= range.Max, $"普通配额不能溢出 {mode}/{kind}");
                    var guarantee = Math.Min(BasePlatformGenerationRules.Guarantee(mode, nodes.Length), range.Max);
                    Check(count >= guarantee, $"容量足够时保留每种保证数量 {mode}/{kind}");
                }
                foreach (var node in nodes)
                    if (BasePlatformGenerationRules.HardNonAdjacent(assigned[node.Address]))
                        Check(!node.Neighbors.Any(address => assigned[address] == assigned[node.Address]), "三类硬限制同类连线不能相邻");
                var reversed = Allocate(nodes.Reverse().ToArray(), mode, seed);
                Check(assigned.All(pair => reversed[pair.Key] == pair.Value), "输入顺序不影响稳定分配");
            }

        var scarce = Nodes(40);
        var common = kinds.Except([BasePlatformKind.Shop, BasePlatformKind.CheckPoint, BasePlatformKind.Event]).ToArray();
        scarce = scarce.Select((node, index) => node with { AllowedKinds = index switch
        {
            0 => [..common, BasePlatformKind.Shop],
            1 => [..common, BasePlatformKind.CheckPoint],
            2 => [..common, BasePlatformKind.Event],
            _ => common
        }}).ToArray();
        for (var seed = 0; seed < 50; seed++)
        {
            var assigned = Allocate(scarce, AsterismMode.Max, seed);
            Check(assigned[scarce[0].Address] == BasePlatformKind.Shop && assigned[scarce[1].Address] == BasePlatformKind.CheckPoint
                && assigned[scarce[2].Address] == BasePlatformKind.Event, "稀缺房间优先分给受限地块");
            Check(assigned.Count == scarce.Length, "受限房间不足仍覆盖全图");
        }
        var empty = Allocate([], AsterismMode.Max, 0);
        Check(empty.Count == 0, "空地图也能完成生成");
        var fallbackOnly = Nodes(80).Select(node => node with
            { AllowedKinds = [BasePlatformKind.WindfallHits, BasePlatformKind.SuddenCalamity] }).ToArray();
        var overflow = Allocate(fallbackOnly, AsterismMode.Standard, 0);
        Check(overflow.Count == 80 && overflow.Values.All(kind => kind is BasePlatformKind.WindfallHits or BasePlatformKind.SuddenCalamity),
            "只有两种兜底允许突破上限");
        var chain = Nodes(80, true).Select(node => node with
            { AllowedKinds = [BasePlatformKind.WindfallHits, BasePlatformKind.SuddenCalamity] }).ToArray();
        var chainAssigned = Allocate(chain, AsterismMode.Standard, 3);
        Check(chain.All(node => node.Neighbors.All(neighbor => chainAssigned[neighbor] != chainAssigned[node.Address])),
            "可交替的二色路线在配额和溢出后均避免同类相邻");
        var forced = chain.Select(node => node with { AllowedKinds = [BasePlatformKind.WindfallHits] }).ToArray();
        var forcedAssigned = Allocate(forced, AsterismMode.Max, 2);
        Check(forcedAssigned.Count == forced.Length && forcedAssigned.Values.All(kind => kind == BasePlatformKind.WindfallHits),
            "只有一种合法兜底时允许软邻接回退并覆盖全部节点");
        foreach (var kind in new[] { BasePlatformKind.Hospital, BasePlatformKind.Gift, BasePlatformKind.CheckPoint })
        {
            var constrained = Nodes(2, true).Select(node => node with
                { AllowedKinds = [kind, BasePlatformKind.WindfallHits] }).ToArray();
            var result = Allocate(constrained, AsterismMode.Max, 1);
            Check(result.Values.Count(value => value == kind) == 1, "相连的稀缺位置不能借软回退突破硬邻接 " + kind);
        }
        var swapNodes = Nodes(4, true).Select(node => node with
            { AllowedKinds = [BasePlatformKind.WindfallHits, BasePlatformKind.SuddenCalamity] }).ToArray();
        var swapAssigned = swapNodes.ToDictionary(node => node.Address, node => node.Address.Row < 2
            ? BasePlatformKind.WindfallHits : BasePlatformKind.SuddenCalamity);
        BasePlatformGenerationRules.ImproveAdjacency(swapNodes, swapAssigned, (count, _, _) => 0);
        Check(swapNodes.All(node => node.Neighbors.All(neighbor => swapAssigned[neighbor] != swapAssigned[node.Address]))
            && swapAssigned.Values.Count(value => value == BasePlatformKind.WindfallHits) == 2,
            "合法交换将AABB改为交替排列并保持数量");
        var blockedSwap = swapNodes.Select(node => node with { AllowedKinds = [node.Address.Row < 2
            ? BasePlatformKind.WindfallHits : BasePlatformKind.SuddenCalamity] }).ToArray();
        var blockedAssigned = blockedSwap.ToDictionary(node => node.Address, node => node.AllowedKinds[0]);
        var blockedBefore = blockedAssigned.ToArray();
        BasePlatformGenerationRules.ImproveAdjacency(blockedSwap, blockedAssigned, (count, _, _) => 0);
        Check(blockedBefore.All(pair => blockedAssigned[pair.Key] == pair.Value), "不能通过交换违反房间合法类型");
        Console.WriteLine($"ASTERISM_GENERATION_RULES_PASS checks={checks}");
        return checks;
    }
}
