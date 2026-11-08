// 用途：维护筹码商店节点与外部地图兼容；兼容接口在首次局内调用时解析，不能逐帧扫描程序集。
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal static class AstralRelicStoreMapHelper
{
    private const string RngName = "astral_relic_store_map_nodes";
    private const string DeferredRngName = "astral_relic_store_deferred_map_node";

    // Mod 在进入跑局前已完成加载；缺失接口也缓存，地图是否临时等动态结果仍逐次查询。
    private static readonly Lazy<Type?> FirstEventPatch = new(() => AccessTools.TypeByName(
        "IntegratedStrategyEvents.Map.IntegratedStrategyFirstEventPatch"));
    private static readonly Lazy<MethodInfo?> SecondActOpeningMethod = new(() => FirstEventPatch.Value?.GetMethod(
        "ShouldForceSecondActOpeningEvent", BindingFlags.Public | BindingFlags.Static, null, [typeof(RunState)], null));
    private static readonly Lazy<MethodInfo?> TemporaryMapMethod = new(() => AccessTools.TypeByName(
        "IntegratedStrategyEvents.TreeHoles.IntegratedStrategyTreeHoleController")?.GetMethod(
        "IsTemporaryMap", BindingFlags.Public | BindingFlags.Static, null, [typeof(IRunState), typeof(ActMap)], null));
    private static readonly Lazy<MethodInfo?> SecretNodeMethod = new(() => AccessTools.TypeByName(
        "IntegratedStrategyEvents.Map.IntegratedStrategySecretMapNodeController")?.GetMethod(
        "IsSecretNode", BindingFlags.NonPublic | BindingFlags.Static, null, [typeof(RunState), typeof(MapPoint)], null));

    public static ActMap ModifyGeneratedMap(IRunState runState, ActMap map, int actIndex)
    {
        if (runState is not RunState state
            || !ReAstralPartyModSettingsManager.GetEnableStartingAstralRelicStore(state)
            || IsIntegratedStrategyTemporaryMap(state, map))
            return map;

        if (AstralRelicStore.TryGetStoreNode(state, actIndex, out var savedCoord)
            && map.GetPoint(savedCoord) is { PointType: MapPointType.Unknown } savedPoint
            && !IsIntegratedStrategySecretNodeAt(state, savedCoord))
        {
            MainFile.Logger.Info(
                $"AstralRelicStore map node restored | act={state.Acts[actIndex].Id.Entry} | actIndex={actIndex} | coord=({savedPoint.coord.col},{savedPoint.coord.row}) | pointType={savedPoint.PointType}");
            return map;
        }

        if (AstralRelicStore.TryGetStoreNode(state, actIndex, out _)
            && !CanAuthoritativelyChooseNode())
        {
            MainFile.Logger.Info(
                $"AstralRelicStore map node selection deferred | actIndex={actIndex} | role={LobbyGameplayNetRoleHelper.GetCurrentRole()} | reason=await_host_run_data");
            return map;
        }

        if (AstralRelicStore.TryGetStoreNode(state, actIndex, out _))
            AstralRelicStore.RemoveStoreNode(state, actIndex);

        if (!CanAuthoritativelyChooseNode())
            return map;

        var node = SelectNode(state, map, actIndex, null);
        if (node == null)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore map node unavailable | act={state.Acts[actIndex].Id.Entry} | actIndex={actIndex} | seed={state.Rng.Seed}");
            return map;
        }

        AstralRelicStore.SetStoreNode(state, actIndex, node.coord);
        MainFile.Logger.Info(
            $"AstralRelicStore map node selected | act={state.Acts[actIndex].Id.Entry} | actIndex={actIndex} | coord=({node.coord.col},{node.coord.row}) | pointType={node.PointType}");
        return map;
    }

    public static bool IsStoreNode(IRunState? runState, MapPoint? point)
    {
        if (runState is not RunState state
            || point == null
            || !ReAstralPartyModSettingsManager.GetEnableStartingAstralRelicStore(state)
            || IsIntegratedStrategyTemporaryMap(state, state.Map)
            || IsIntegratedStrategySecretNode(state))
            return false;

        return TryResolveStoreNode(state, state.CurrentActIndex, state.Map, out var coord)
               && coord.Equals(point.coord);
    }

    public static void TryHandleStoreEventPoolPostfix(RoomSet roomSet, RunState runState)
    {
        if (!ReAstralPartyModSettingsManager.GetEnableStartingAstralRelicStore(runState)
            || IsIntegratedStrategyTemporaryMap(runState, runState.Map)
            || !IsStoreNode(runState, runState.CurrentMapPoint)
            || IsIntegratedStrategySecretNode(runState))
            return;

        // 所有端都保留集成战略的开场剧情；节点顺延已经在入房前完成并确认。
        if (IsIntegratedStrategySecondActOpeningNode(runState))
            return;

        if (AstralRelicStore.HasBeenConsumedThisAct(runState)
            || roomSet.events.Count == 0)
            return;

        var storeEvent = ModelDb.Event<AstralRelicStore>();
        var currentIndex = roomSet.eventsVisited % roomSet.events.Count;
        var currentEvent = roomSet.events[currentIndex];
        if (currentEvent.Id == storeEvent.Id)
            return;

        RoomSet.SwapToOrCreateAtIndex<EventModel, AstralRelicStore>(roomSet.events, currentIndex);
        MainFile.Logger.Info(
            $"AstralRelicStore event pool slot replaced | actIndex={runState.CurrentActIndex} | coord=({runState.CurrentMapCoord?.col},{runState.CurrentMapCoord?.row}) | index={currentIndex} | original={currentEvent.Id.Entry} | replacement={storeEvent.Id.Entry}");
    }

    public static bool IsStoreNodeForMapIcon(IRunState? runState, MapPoint point)
    {
        if (runState is not RunState state
            || !ReAstralPartyModSettingsManager.GetEnableStartingAstralRelicStore(state)
            || point.PointType != MapPointType.Unknown)
            return false;

        // 先按保存坐标筛选，避免每个地图图标刷新都进行可选模组的反射查询。
        if (AstralRelicStore.TryGetStoreNode(state, state.CurrentActIndex, out var savedCoord))
        {
            if (!savedCoord.Equals(point.coord))
                return false;

            return !IsIntegratedStrategyTemporaryMap(state, state.Map)
                   && !IsIntegratedStrategySecretNodeAt(state, savedCoord);
        }

        return false;
    }

    private static MapPoint? SelectNode(
        RunState runState,
        ActMap map,
        int actIndex,
        int? afterRow)
    {
        var candidates = map.GetAllMapPoints()
            .Where(static point => point.PointType == MapPointType.Unknown && point.CanBeModified)
            .Where(point => afterRow == null || point.coord.row > afterRow.Value)
            .Where(point => !IsIntegratedStrategySecretNodeAt(runState, point.coord))
            .OrderBy(static point => point.coord.row)
            .ThenBy(static point => point.coord.col)
            .ToArray();
        if (candidates.Length == 0)
            return null;

        var rng = new MegaCrit.Sts2.Core.Random.Rng(
            runState.Rng.Seed + (uint)StringHelper.GetDeterministicHashCode(RngName) + (uint)actIndex);
        return candidates[rng.NextInt(candidates.Length)];
    }

    private static bool TryResolveStoreNode(RunState runState, int actIndex, ActMap map, out MapCoord coord)
    {
        // 查询只读取已经同步的保存坐标，不在 UI 或房间类型查询中补选节点。
        if (AstralRelicStore.TryGetStoreNode(runState, actIndex, out coord)
            && map.GetPoint(coord) is { PointType: MapPointType.Unknown }
            && !IsIntegratedStrategySecretNodeAt(runState, coord))
        {
            return true;
        }

        coord = default;
        return false;
    }

    /// <summary>在抽取事件之前由主机处理开场剧情冲突，随后由同步关口广播最终坐标。</summary>
    public static void PrepareBeforeRoom(RunState runState)
    {
        if (!CanAuthoritativelyChooseNode()
            || !IsStoreNode(runState, runState.CurrentMapPoint)
            || AstralRelicStore.HasBeenConsumedThisAct(runState)
            || !IsIntegratedStrategySecondActOpeningNode(runState))
            return;
        DeferStoreNode(runState, runState.CurrentMapPoint);
    }

    /// <summary>验证当前普通地图的商店坐标；临时地图保留原地图状态，不将其坐标用于临时层。</summary>
    internal static bool IsValidStoreCoord(RunState runState, MapCoord coord)
    {
        return IsIntegratedStrategyTemporaryMap(runState, runState.Map)
            || (runState.Map.GetPoint(coord) is { PointType: MapPointType.Unknown }
                && !IsIntegratedStrategySecretNodeAt(runState, coord));
    }

    private static void DeferStoreNode(RunState runState, MapPoint? openingPoint)
    {
        if (openingPoint == null)
            return;

        var visited = runState.VisitedMapCoords.ToHashSet();
        var candidates = runState.Map.GetAllMapPoints()
            .Where(point => point.PointType == MapPointType.Unknown
                            && point.coord.row > openingPoint.coord.row
                            && !point.coord.Equals(openingPoint.coord)
                            && !visited.Contains(point.coord)
                            && !IsIntegratedStrategySecretNodeAt(runState, point.coord))
            .Where(point => ReAstralPartyCardCode.MapPlatforms.NodePlatformState.At(runState, point.coord) == null)
            .OrderBy(static point => point.coord.row)
            .ThenBy(static point => point.coord.col)
            .ToArray();

        if (candidates.Length == 0)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore could not defer Act 2 store node | coord=({openingPoint.coord.col},{openingPoint.coord.row}) | reason=no_later_ordinary_unknown_node");
            AstralRelicStore.RemoveStoreNode(runState, runState.CurrentActIndex);
            return;
        }

        var rng = new MegaCrit.Sts2.Core.Random.Rng(
            runState.Rng.Seed + (uint)StringHelper.GetDeterministicHashCode(DeferredRngName) + (uint)runState.CurrentActIndex);
        var deferred = candidates[rng.NextInt(candidates.Length)];
        AstralRelicStore.SetStoreNode(runState, runState.CurrentActIndex, deferred.coord);
        MainFile.Logger.Info(
            $"AstralRelicStore map node deferred | actIndex={runState.CurrentActIndex} | from=({openingPoint.coord.col},{openingPoint.coord.row}) | to=({deferred.coord.col},{deferred.coord.row})");
    }

    private static bool CanAuthoritativelyChooseNode()
    {
        return LobbyGameplayNetRoleHelper.GetCurrentRole() is LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer;
    }

    private static bool IsIntegratedStrategySecondActOpeningNode(RunState runState)
    {
        if (runState.CurrentActIndex != 1
            || runState.CurrentMapPoint is not { PointType: MapPointType.Unknown }
            || !IsIntegratedStrategyInstalled()
            || IsIntegratedStrategySecretNode(runState))
            return false;

        var shouldForce = SecondActOpeningMethod.Value;
        // 当前兼容 API 的 false 也是明确结论，只有缺少该 API 才使用旧版历史兜底。
        if (shouldForce != null)
            return shouldForce.Invoke(null, [runState]) is true;

        if (runState.MapPointHistory.Count <= runState.CurrentActIndex)
            return true;

        var history = runState.MapPointHistory[runState.CurrentActIndex];
        return !history.Any(static entry =>
            entry.MapPointType == MapPointType.Unknown
            && entry.Rooms.Any(static room => room.RoomType == RoomType.Event && room.ModelId != null));
    }

    /// <summary>返回已加载的集成战略接口是否存在；缺失结果在本次进程内同样缓存。</summary>
    internal static bool IsIntegratedStrategyInstalled() => FirstEventPatch.Value != null;

    internal static bool IsIntegratedStrategyTemporaryMap(IRunState runState, ActMap? map)
    {
        if (map == null)
            return false;

        var method = TemporaryMapMethod.Value;
        if (method == null)
            return false;

        try
        {
            return method.Invoke(null, [runState, map]) is true;
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore temporary-map compatibility check failed | map={map.GetType().FullName} | error={exception.GetType().Name}");
            return true;
        }
    }

    private static bool IsIntegratedStrategySecretNode(RunState runState)
    {
        return runState.CurrentMapCoord.HasValue
               && IsIntegratedStrategySecretNodeAt(runState, runState.CurrentMapCoord.Value);
    }

    internal static bool IsIntegratedStrategySecretNodeAt(RunState runState, MapCoord coord)
    {
        var method = SecretNodeMethod.Value;
        if (method == null)
            return false;

        try
        {
            var point = runState.Map.GetPoint(coord);
            return point != null && method.Invoke(null, [runState, point]) is true;
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore secret-node compatibility check failed | error={exception.GetType().Name}");
            return true;
        }
    }
}
