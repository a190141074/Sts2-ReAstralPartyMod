// 用途：在房主地图准备关口冻结星辉路线及地块分配；不修改连线，不推进玩法随机流。
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class NodePlatformGeneration
{
    /// <summary>每幕每种地图作用域只提交一次；客户端、回放及重复准备仅使用已同步的结果。</summary>
    internal static void Prepare(RunState run)
    {
        if (RunManager.Instance.NetService.Type is not (NetGameType.Host or NetGameType.Singleplayer)
            || !ReAstralPartyModSettingsManager.GetEnableAsterism(run) || !NodePlatformCompatibility.IsSupportedMap(run)) return;
        var scope = NodePlatformState.Scope(run);
        var state = NodePlatformState.Get(run);
        var preparedKey = NodePlatformRunData.PreparedKey(scope, run.CurrentActIndex);
        // 旧同步快照也可能缺少新字段；已有路线必须继续视为冻结结果，不能重新分配地块。
        if (state.PreparedMaps.Contains(preparedKey) || state.Routes.Any(item => item.Act == run.CurrentActIndex && item.Scope == scope)) return;
        var mode = ReAstralPartyModSettingsManager.GetAsterismMode(run);
        int Roll(int count, string purpose, string key) => DeterministicMultiplayerChoiceHelper.RollDeterministically(
            0, count, MainFile.ModId, "asterism_v2", run.Rng.StringSeed, run.CurrentActIndex, scope, (int)mode, purpose, key);
        var reachable = new Dictionary<MapCoord, bool>();
        bool ReachesBoss(MapPoint point)
        {
            if (point == run.Map.BossMapPoint) return true;
            if (reachable.TryGetValue(point.coord, out var found)) return found;
            reachable[point.coord] = false;
            return reachable[point.coord] = point.Children.Where(child => child.coord.row > point.coord.row).Any(ReachesBoss);
        }
        MapPoint[] Next(MapPoint point) => point.Children.Where(child => child.coord.row > point.coord.row && ReachesBoss(child))
            .OrderBy(child => child.coord.row).ThenBy(child => child.coord.col).ToArray();
        List<MapPoint> FinishRoute(List<MapPoint> route, int index)
        {
            while (route[^1] != run.Map.BossMapPoint)
            {
                var current = route[^1];
                var next = Next(current);
                if (next.Length == 0) throw new InvalidOperationException("星辉路线无法沿当前地图连线到达终点。");
                route.Add(next[Roll(next.Length, "route", $"{index}/{current.coord}")]);
            }
            return route;
        }

        var routes = new List<List<MapPoint>>();
        if (mode != AsterismMode.Max)
        {
            var first = FinishRoute([run.Map.StartingMapPoint], 0);
            routes.Add(first);
            if (mode == AsterismMode.Plus)
            {
                var branches = Enumerable.Range(0, first.Count - 1)
                    .Select(index => (Index: index, Choices: Next(first[index]).Where(point => point.coord != first[index + 1].coord).ToArray()))
                    .Where(branch => branch.Choices.Length > 0).ToArray();
                if (branches.Length > 0)
                {
                    var branch = branches[Roll(branches.Length, "branch", "second")];
                    var second = first.Take(branch.Index + 1).ToList();
                    second.Add(branch.Choices[Roll(branch.Choices.Length, "branch-child", branch.Index.ToString())]);
                    routes.Add(FinishRoute(second, 1));
                }
            }
        }
        var allPoints = run.Map.GetAllMapPoints().Select(point => run.Map.GetPoint(point.coord)!)
            .OrderBy(point => point.coord.row).ThenBy(point => point.coord.col).ToArray();
        var targets = (mode == AsterismMode.Max ? allPoints : routes.SelectMany(route => route))
            .DistinctBy(point => point.coord).Where(point => !NodePlatformCompatibility.IsProtectedPoint(run, point))
            .OrderBy(point => point.coord.row).ThenBy(point => point.coord.col).ToArray();
        var definitions = NodePlatformRegistry.All.OfType<BasePlatformDefinition>().OrderBy(definition => definition.Kind).ToArray();
        var neighbors = targets.ToDictionary(point => point.coord, _ => new HashSet<MapCoord>());
        foreach (var point in targets)
            foreach (var child in point.Children)
                if (neighbors.TryGetValue(child.coord, out var other))
                {
                    neighbors[point.coord].Add(child.coord);
                    other.Add(point.coord);
                }
        var candidates = targets.Select(point => new BasePlatformGenerationNode(NodePlatformState.Address(run, point.coord),
            definitions.Where(definition => definition.AllowsPoint(point.PointType)).Select(definition => definition.Kind).ToArray(),
            neighbors[point.coord].OrderBy(coord => coord.row).ThenBy(coord => coord.col)
                .Select(coord => NodePlatformState.Address(run, coord)).ToArray())).ToArray();
        var allocation = BasePlatformGenerationRules.Allocate(candidates, mode, Roll);
        var placements = targets.Select(point =>
        {
            var address = NodePlatformState.Address(run, point.coord);
            return new NodePlatformPlacement(address, definitions.Single(definition => definition.Kind == allocation[address]).Id,
                (int)point.PointType, null, 0, NodePlatformLayer.Base);
        }).ToArray();
        NodePlatformState.Modify(run, data =>
        {
            data.PreparedMaps.Add(preparedKey);
            data.Routes.AddRange(routes.Select(route => new NodePlatformRoute(scope, run.CurrentActIndex,
                route.Select(point => NodePlatformState.Address(run, point.coord)).ToList())));
            foreach (var placement in placements)
                if (!NodePlatformRules.IsOccupied(data, placement.Address, NodePlatformLayer.Base)) data.Platforms.Add(placement);
        });
        NodePlatformState.NotifyMapChanged(run, null);
        MainFile.Logger.Info($"[NodePlatforms] asterism prepared | act={run.CurrentActIndex} | scope={scope} | mode={mode} | routes={routes.Count} | nodes={targets.Length} | guarantee={BasePlatformGenerationRules.Guarantee(mode, targets.Length)} | counts="
            + string.Join(",", allocation.Values.GroupBy(kind => kind).OrderBy(group => group.Key).Select(group => $"{group.Key}:{group.Count()}")));
    }

}
