// 用途：在房主地图准备关口沿原有连线冻结一条星辉路线，不修改连线或推进玩法随机流。
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class NodePlatformGeneration
{
    internal static void Prepare(RunState run)
    {
        if (RunManager.Instance.NetService.Type is not (NetGameType.Host or NetGameType.Singleplayer)
            || !ReAstralPartyModSettingsManager.GetEnableAsterism(run) || !NodePlatformCompatibility.IsSupportedMap(run)) return;
        var scope = NodePlatformState.Scope(run);
        if (NodePlatformState.Get(run).Routes.Any(item => item.Act == run.CurrentActIndex && item.Scope == scope)) return;
        var nodes = new List<NodePlatformAddress> { NodePlatformState.Address(run, run.Map.StartingMapPoint.coord) };
        var placements = new List<NodePlatformPlacement>();
        var reachable = new Dictionary<MapCoord, bool>();
        bool ReachesBoss(MapPoint point)
        {
            if (point == run.Map.BossMapPoint) return true;
            if (reachable.TryGetValue(point.coord, out var found)) return found;
            reachable[point.coord] = false;
            return reachable[point.coord] = point.Children.Where(child => child.coord.row > point.coord.row).Any(ReachesBoss);
        }
        var current = run.Map.StartingMapPoint;
        while (current != run.Map.BossMapPoint)
        {
            var next = current.Children.Where(child => child.coord.row > current.coord.row && ReachesBoss(child))
                .OrderBy(child => child.coord.row).ThenBy(child => child.coord.col).ToArray();
            if (next.Length == 0) throw new InvalidOperationException("星辉路线无法沿当前地图连线到达终点。");
            var index = Roll(run, scope, next.Length, "route", current.coord.ToString());
            current = next[index];
            var address = NodePlatformState.Address(run, current.coord);
            nodes.Add(address);
            if (NodePlatformCompatibility.IsProtectedPoint(run, current)) continue;
            var candidates = NodePlatformRegistry.All.OfType<BasePlatformDefinition>().Where(item => item.AllowsPoint(current.PointType)).ToArray();
            if (candidates.Length == 0) continue;
            var definition = candidates[Roll(run, scope, candidates.Length, "platform", address.Key)];
            placements.Add(new(address, definition.Id, (int)current.PointType, null, 0, NodePlatformLayer.Base));
        }
        NodePlatformState.Modify(run, data =>
        {
            data.Routes.Add(new(scope, run.CurrentActIndex, nodes));
            foreach (var placement in placements)
                if (!NodePlatformRules.IsOccupied(data, placement.Address, NodePlatformLayer.Base)) data.Platforms.Add(placement);
        });
        NodePlatformState.NotifyMapChanged(run, null);
        MainFile.Logger.Info($"[NodePlatforms] asterism route | act={run.CurrentActIndex} | scope={scope} | nodes={nodes.Count}");
    }

    private static int Roll(RunState run, string scope, int count, string purpose, string key) =>
        DeterministicMultiplayerChoiceHelper.RollDeterministically(0, count, MainFile.ModId, "asterism_v1",
            run.Rng.StringSeed, run.CurrentActIndex, scope, purpose, key);
}
