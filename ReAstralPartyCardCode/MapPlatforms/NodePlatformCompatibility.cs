// 用途：约束地块建造和通行扩展的地图边界，保留现有筹码商店、任务及外部剧情节点。
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public static class NodePlatformCompatibility
{
    public static bool IsOrdinaryType(MapPointType type) => type is MapPointType.Monster or MapPointType.Elite
        or MapPointType.Unknown or MapPointType.Shop or MapPointType.RestSite or MapPointType.Treasure;

    public static bool IsSupportedMap(RunState run) => run.Map is not NullActMap
        && !AstralRelicStoreMapHelper.IsIntegratedStrategyTemporaryMap(run, run.Map);

    public static bool IsProtectedPoint(RunState run, MapPoint point) => !IsOrdinaryType(point.PointType)
        || point.Quests.Count > 0 || AstralRelicStoreMapHelper.IsStoreNode(run, point)
        || AstralRelicStoreMapHelper.IsIntegratedStrategySecretNodeAt(run, point.coord)
        || (run.CurrentActIndex == 1 && point.PointType == MapPointType.Unknown && point.coord.row <= 1
            && AstralRelicStoreMapHelper.IsIntegratedStrategyInstalled());

    public static bool CanBuild(RunState run, BuildingTokenRelicBase? token, MapCoord destination)
    {
        if (token?.Owner?.RunState != run || token.Quantity <= 0 || !IsSupportedMap(run)
            || RunManager.Instance.IsCleaningUp || RunManager.Instance.IsGameOver) return false;
        var point = run.Map.GetPoint(destination);
        return point != null && !IsProtectedPoint(run, point)
            && NodePlatformRules.IsFutureRow(run.CurrentMapCoord?.row ?? -1, destination.row)
            && !NodePlatformRules.IsOccupied(NodePlatformState.Get(run), NodePlatformState.Address(run, destination));
    }

    /// <summary>只放宽下一横排，不改变连线，也不允许跨幕、跳层或绕过特殊地图。</summary>
    public static bool AllowsFreeTravel(RunState run, MapCoord destination)
    {
        if (!IsSupportedMap(run) || !NodePlatformRules.IsNextRow(run.CurrentMapCoord?.row ?? -1, destination.row)
            || run.Map.GetPoint(destination) is not { } point || !IsOrdinaryType(point.PointType)) return false;
        var scope = NodePlatformState.Scope(run);
        return NodePlatformState.Get(run).Platforms.Any(placement => placement.Address.Scope == scope
            && placement.Address.Act == run.CurrentActIndex && placement.Address.Row == destination.row
            && NodePlatformRegistry.Find(placement.PlatformId)?.OpensEntireRow == true);
    }

    /// <summary>突击只扩展当前节点的下一次选点；保留原连线，允许前方两行内的 Boss。</summary>
    public static bool AllowsAssault(RunState run, MapCoord destination)
    {
        if (!IsSupportedMap(run) || run.CurrentMapCoord is not { } current
            || !BasePlatformEffects.IsAt(run, BasePlatformKind.Assault)
            || !NodePlatformRules.IsAssaultRow(current.row, destination.row)) return false;
        var point = run.Map.GetPoint(destination);
        return point != null && point.PointType is MapPointType.Monster or MapPointType.Elite or MapPointType.Boss
            && (point.PointType == MapPointType.Boss || !IsProtectedPoint(run, point));
    }
}
