// 用途：独立计算每幕地块配额及合法分配；随机入口由房主提供，不依赖 Godot 或玩法随机流。
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public enum BasePlatformKind { WindfallHits, SuddenCalamity, Haste, Assault, Shop, Hospital, CardBounce, Recover, Gift, Event, Cannon, CheckPoint }

internal sealed record BasePlatformGenerationNode(NodePlatformAddress Address, BasePlatformKind[] AllowedKinds,
    NodePlatformAddress[] Neighbors);

internal static class BasePlatformGenerationRules
{
    internal static int Multiplier(AsterismMode mode) => mode switch { AsterismMode.Plus => 2, AsterismMode.Max => 4, _ => 1 };

    internal static (int Min, int Max) Range(BasePlatformKind kind, AsterismMode mode)
    {
        var range = kind switch
        {
            BasePlatformKind.WindfallHits => (2, 4),
            BasePlatformKind.SuddenCalamity or BasePlatformKind.Haste or BasePlatformKind.Recover or BasePlatformKind.Event => (2, 3),
            BasePlatformKind.Shop => (1, 1),
            _ => (1, 2)
        };
        if (kind is BasePlatformKind.Hospital or BasePlatformKind.Gift) return range;
        var multiplier = Multiplier(mode);
        return (Math.Min(range.Item1 * multiplier, kind == BasePlatformKind.CheckPoint ? 2 : int.MaxValue),
            Math.Min(range.Item2 * multiplier, kind == BasePlatformKind.CheckPoint ? 2 : int.MaxValue));
    }

    /// <summary>Max 按总容量统一回退保证档位，医院、礼物和保障点按各自硬上限计算。</summary>
    internal static int Guarantee(AsterismMode mode, int capacity)
    {
        if (mode != AsterismMode.Max) return mode == AsterismMode.Plus ? 2 : 1;
        var guarantee = 3;
        while (guarantee > 1 && Enum.GetValues<BasePlatformKind>().Sum(kind => Math.Min(guarantee, Range(kind, mode).Max)) > capacity)
            guarantee--;
        return guarantee;
    }

    /// <summary>先保证种类，再补下限和上限；仅天降之财和天打雷劈用于越过配额的剩余节点。</summary>
    internal static IReadOnlyDictionary<NodePlatformAddress, BasePlatformKind> Allocate(
        IReadOnlyList<BasePlatformGenerationNode> source, AsterismMode mode, Func<int, string, string, int> roll)
    {
        var nodes = source.OrderBy(node => node.Address.Row).ThenBy(node => node.Address.Col).ToArray();
        var assigned = new Dictionary<NodePlatformAddress, BasePlatformKind>();
        var kinds = Enum.GetValues<BasePlatformKind>();
        var counts = kinds.ToDictionary(kind => kind, _ => 0);
        var ranges = kinds.ToDictionary(kind => kind, kind => Range(kind, mode));
        var sequence = 0;

        bool Legal(BasePlatformGenerationNode node, BasePlatformKind kind) => !assigned.ContainsKey(node.Address)
            && node.AllowedKinds.Contains(kind)
            && (!HardNonAdjacent(kind)
                || !node.Neighbors.Any(address => assigned.TryGetValue(address, out var neighbor) && neighbor == kind));

        int AdjacentCount(BasePlatformGenerationNode node, BasePlatformKind kind) =>
            node.Neighbors.Count(address => assigned.TryGetValue(address, out var neighbor) && neighbor == kind);

        BasePlatformGenerationNode[] Candidates(BasePlatformKind kind) => nodes.Where(node => Legal(node, kind)).ToArray();

        void Place(BasePlatformKind kind, BasePlatformGenerationNode[] candidates, IReadOnlyDictionary<BasePlatformKind, int> goals)
        {
            var adjacency = candidates.Min(node => AdjacentCount(node, kind));
            candidates = candidates.Where(node => AdjacentCount(node, kind) == adjacency).ToArray();
            // 避免通用地块占用其他尚未满足配额的稀缺房间；同类邻接限制也纳入位置选择。
            int Cost(BasePlatformGenerationNode node) => node.AllowedKinds.Count(other => other != kind && counts[other] < goals[other])
                + node.Neighbors.Count(address => candidates.Any(candidate => candidate.Address == address));
            var minimum = candidates.Min(Cost);
            var best = candidates.Where(node => Cost(node) == minimum).ToArray();
            var chosen = best[roll(best.Length, "node", $"{sequence++}/{kind}")];
            assigned.Add(chosen.Address, kind);
            counts[kind]++;
        }

        void Fill(IReadOnlyDictionary<BasePlatformKind, int> goals, bool scarceFirst)
        {
            while (assigned.Count < nodes.Length)
            {
                var options = kinds.Where(kind => counts[kind] < goals[kind])
                    .Select(kind => (Kind: kind, Nodes: Candidates(kind))).Where(option => option.Nodes.Length > 0).ToArray();
                if (options.Length == 0) break;
                if (scarceFirst)
                {
                    var minimum = options.Min(option => option.Nodes.Length);
                    options = options.Where(option => option.Nodes.Length == minimum).ToArray();
                }
                // 稀缺度按硬合法候选计算；同一优先级内先处理能避开同类连线的类型。
                var separated = options.Where(option => option.Nodes.Any(node => AdjacentCount(node, option.Kind) == 0)).ToArray();
                if (separated.Length > 0) options = separated;
                var selected = options[roll(options.Length, "kind", sequence.ToString())];
                Place(selected.Kind, selected.Nodes, goals);
            }
        }

        var guarantee = Guarantee(mode, nodes.Length);
        // 逐轮保证种类，不能先把某个通用类型的多份额度填完后才轮到其他类型。
        for (var amount = 1; amount <= guarantee; amount++)
            Fill(kinds.ToDictionary(kind => kind, kind => Math.Min(amount, ranges[kind].Max)), true);
        Fill(kinds.ToDictionary(kind => kind, kind => ranges[kind].Min), true);
        Fill(kinds.ToDictionary(kind => kind, kind => ranges[kind].Max), false);
        foreach (var node in nodes.Where(node => !assigned.ContainsKey(node.Address)))
        {
            var fallback = new[] { BasePlatformKind.WindfallHits, BasePlatformKind.SuddenCalamity }.Where(node.AllowedKinds.Contains).ToArray();
            if (fallback.Length == 0) throw new InvalidOperationException("常规节点缺少星辉兜底地块。");
            var minimum = fallback.Min(kind => AdjacentCount(node, kind));
            fallback = fallback.Where(kind => AdjacentCount(node, kind) == minimum).ToArray();
            assigned.Add(node.Address, fallback[roll(fallback.Length, "overflow", node.Address.Key)]);
        }
        ImproveAdjacency(nodes, assigned, roll);
        return assigned;
    }

    internal static bool HardNonAdjacent(BasePlatformKind kind) =>
        kind is BasePlatformKind.Hospital or BasePlatformKind.Gift or BasePlatformKind.CheckPoint;

    /// <summary>在不改变配额及房间合法性的前提下交换位置；只接受严格减少同类连线的交换，有限步内结束。</summary>
    internal static void ImproveAdjacency(IReadOnlyList<BasePlatformGenerationNode> nodes,
        IDictionary<NodePlatformAddress, BasePlatformKind> assigned, Func<int, string, string, int> roll)
    {
        var ordered = nodes.OrderBy(node => node.Address.Row).ThenBy(node => node.Address.Col).ToArray();
        var indices = ordered.Select((node, index) => (node.Address, index)).ToDictionary(item => item.Address, item => item.index);
        var edges = ordered.SelectMany((node, index) => node.Neighbors.Where(indices.ContainsKey)
            .Select(address => (First: Math.Min(index, indices[address]), Second: Math.Max(index, indices[address]))))
            .Where(edge => edge.First != edge.Second).Distinct().OrderBy(edge => edge.First).ThenBy(edge => edge.Second).ToArray();
        var sequence = 0;
        while (true)
        {
            var bestGain = 0;
            var best = new List<(int First, int Second)>();
            for (var first = 0; first < ordered.Length; first++)
                for (var second = first + 1; second < ordered.Length; second++)
                {
                    var left = assigned[ordered[first].Address];
                    var right = assigned[ordered[second].Address];
                    if (left == right || !ordered[first].AllowedKinds.Contains(right) || !ordered[second].AllowedKinds.Contains(left)) continue;
                    BasePlatformKind Before(int index) => assigned[ordered[index].Address];
                    BasePlatformKind After(int index) => index == first ? right : index == second ? left : Before(index);
                    var gain = 0;
                    var legal = true;
                    foreach (var edge in edges.Where(edge => edge.First == first || edge.Second == first || edge.First == second || edge.Second == second))
                    {
                        var same = After(edge.First) == After(edge.Second);
                        if (same && HardNonAdjacent(After(edge.First))) { legal = false; break; }
                        gain += (Before(edge.First) == Before(edge.Second) ? 1 : 0) - (same ? 1 : 0);
                    }
                    if (!legal || gain <= 0 || gain < bestGain) continue;
                    if (gain > bestGain) { bestGain = gain; best.Clear(); }
                    best.Add((first, second));
                }
            if (best.Count == 0) return;
            var chosen = best[roll(best.Count, "swap", (sequence++).ToString())];
            var firstAddress = ordered[chosen.First].Address;
            var secondAddress = ordered[chosen.Second].Address;
            (assigned[firstAddress], assigned[secondAddress]) = (assigned[secondAddress], assigned[firstAddress]);
        }
    }
}
