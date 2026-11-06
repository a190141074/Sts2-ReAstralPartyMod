using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal static class AstralRelicStoreMapHelper
{
    private const string RngName = "astral_relic_store_map_nodes";
    private const string DeferredRngName = "astral_relic_store_deferred_map_node";
    private static readonly ConditionalWeakTable<RunState, StoreNodeCache> LocalStoreNodes = new();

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
            CacheStoreNode(state, actIndex, savedCoord);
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
        CacheStoreNode(state, actIndex, node.coord);
        AstralRelicStoreMapSync.BroadcastNode(state, actIndex, node.coord);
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

        // The host selects and syncs the map coordinate. Each peer then maps
        // that same coordinate to the store in its local event pool. Only the
        // host may move the node when IntegratedStrategy reserves its opening.
        if (CanAuthoritativelyChooseNode() && IsIntegratedStrategySecondActOpeningNode(runState))
        {
            DeferStoreNode(runState, runState.CurrentMapPoint);
            MainFile.Logger.Info(
                $"AstralRelicStore deferred after IntegratedStrategy opening node | actIndex={runState.CurrentActIndex} | coord=({runState.CurrentMapCoord?.col},{runState.CurrentMapCoord?.row})");
            return;
        }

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

        // Map points refresh independently and UpdateIcon is called for every
        // point. Filter by the persisted coordinate before doing optional-mod
        // reflection checks; otherwise map entry repeats those checks per node.
        if (AstralRelicStore.TryGetStoreNode(state, state.CurrentActIndex, out var savedCoord))
        {
            if (!savedCoord.Equals(point.coord))
                return false;

            return !IsIntegratedStrategyTemporaryMap(state, state.Map)
                   && !IsIntegratedStrategySecretNodeAt(state, savedCoord);
        }

        if (!CanAuthoritativelyChooseNode() || IsIntegratedStrategyTemporaryMap(state, state.Map))
            return false;

        return TryResolveStoreNode(state, state.CurrentActIndex, state.Map, out var coord)
               && coord.Equals(point.coord)
               && !IsIntegratedStrategySecretNodeAt(state, coord);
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
        // Always prefer the persisted run value: the host can move an Act 2
        // collision off the forced opening node while clients still hold a
        // local map cache from the earlier map refresh.
        if (AstralRelicStore.TryGetStoreNode(runState, actIndex, out coord)
            && map.GetPoint(coord) is { PointType: MapPointType.Unknown }
            && !IsIntegratedStrategySecretNodeAt(runState, coord))
        {
            CacheStoreNode(runState, actIndex, coord);
            return true;
        }

        // UI and room-type queries can run on every peer. A peer without the
        // host's saved coordinate must wait for run-data synchronization; it
        // must never invent a local choice, even with a deterministic seed.
        if (!CanAuthoritativelyChooseNode())
        {
            coord = default;
            return false;
        }

        var selected = SelectNode(runState, map, actIndex, null);
        if (selected == null)
        {
            coord = default;
            return false;
        }

        coord = selected.coord;
        CacheStoreNode(runState, actIndex, coord);
        AstralRelicStore.SetStoreNode(runState, actIndex, coord);
        return true;
    }

    private static void CacheStoreNode(RunState runState, int actIndex, MapCoord coord)
    {
        LocalStoreNodes.GetOrCreateValue(runState).CoordsByAct[actIndex] = coord;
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
        CacheStoreNode(runState, runState.CurrentActIndex, deferred.coord);
        if (CanAuthoritativelyChooseNode())
            AstralRelicStore.SetStoreNode(runState, runState.CurrentActIndex, deferred.coord);
        MainFile.Logger.Info(
            $"AstralRelicStore map node deferred | actIndex={runState.CurrentActIndex} | from=({openingPoint.coord.col},{openingPoint.coord.row}) | to=({deferred.coord.col},{deferred.coord.row})");
    }

    private sealed class StoreNodeCache
    {
        public Dictionary<int, MapCoord> CoordsByAct { get; } = [];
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

        var firstEventPatch = AccessTools.TypeByName(
            "IntegratedStrategyEvents.Map.IntegratedStrategyFirstEventPatch");
        var shouldForce = firstEventPatch?.GetMethod(
            "ShouldForceSecondActOpeningEvent",
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(RunState)],
            null);
        if (shouldForce?.Invoke(null, [runState]) is true)
            return true;

        if (runState.MapPointHistory.Count <= runState.CurrentActIndex)
            return true;

        var history = runState.MapPointHistory[runState.CurrentActIndex];
        return !history.Any(static entry =>
            entry.MapPointType == MapPointType.Unknown
            && entry.Rooms.Any(static room => room.RoomType == RoomType.Event && room.ModelId != null));
    }

    private static bool IsIntegratedStrategyInstalled()
    {
        return AccessTools.TypeByName(
                   "IntegratedStrategyEvents.Map.IntegratedStrategyFirstEventPatch") != null;
    }

    private static bool IsIntegratedStrategyTemporaryMap(IRunState runState, ActMap? map)
    {
        if (map == null)
            return false;

        var controller = AccessTools.TypeByName(
            "IntegratedStrategyEvents.TreeHoles.IntegratedStrategyTreeHoleController");
        var method = controller?.GetMethod(
            "IsTemporaryMap",
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(IRunState), typeof(ActMap)],
            null);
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

    private static bool IsIntegratedStrategySecretNodeAt(RunState runState, MapCoord coord)
    {
        var controller = AccessTools.TypeByName(
            "IntegratedStrategyEvents.Map.IntegratedStrategySecretMapNodeController");
        var method = controller?.GetMethod(
            "IsSecretNode",
            BindingFlags.NonPublic | BindingFlags.Static,
            null,
            [typeof(RunState), typeof(MapPoint)],
            null);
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
