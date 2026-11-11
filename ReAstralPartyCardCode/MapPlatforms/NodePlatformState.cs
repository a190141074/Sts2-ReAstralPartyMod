// 用途：以 RitsuLib 跑局数据作为地块的唯一存档来源，地图作用域不依赖节点类型或 UI 对象。
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using STS2RitsuLib;
using STS2RitsuLib.RunData;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public static class NodePlatformState
{
    private static RunSavedData<NodePlatformRunData> _store = null!;
    private static readonly ConditionalWeakTable<ActMap, ScopeIdentity> Scopes = new();
    public static event Action<RunState, MapCoord?>? MapChanged;

    internal static void Register()
    {
        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
            _store = RitsuLibFramework.GetRunSavedDataStore(MainFile.ModId).Register("node_platforms",
                static () => new NodePlatformRunData(), new RunSavedDataOptions
                { SchemaVersion = 3, WritePolicy = RunSavedDataWritePolicy.WhenNonDefault,
                    Migrations = [new BuildingLayerMigration(), new PreparedMapsMigration()] });
    }

    public static NodePlatformRunData Get(RunState run) => _store.Get(run);

    /// <summary>仅由已验证房主身份的同步入口应用完整存档；显示不另存权威数据。</summary>
    internal static void ApplySnapshot(RunState run, NodePlatformRunData data) => _store.Set(run, data);

    internal static void Modify(RunState run, Action<NodePlatformRunData> update)
    {
        _store.Modify(run, data => { update(data); data.Revision++; });
        AstralRelicStoreMapSync.NotifyStateChanged(run);
    }

    /// <summary>结算完成后仅通知地图显示；显示订阅失败不能使已提交的建造被判为失败。</summary>
    internal static void NotifyMapChanged(RunState run, MapCoord? coord)
    {
        if (MapChanged == null) return;
        foreach (Action<RunState, MapCoord?> handler in MapChanged.GetInvocationList())
        {
            try { handler(run, coord); }
            catch (Exception exception) { MainFile.Logger.Error($"[NodePlatforms] map observer failed: {exception}"); }
        }
    }

    public static string Scope(RunState run) => Scopes.GetValue(run.Map, static map =>
    {
        // 读档将地图包装成 SavedActMap，所以不能将具体 CLR 类型放入身份。
        // 坐标和连线在本模组改房间类型之后保持不变；不使用对象哈希或玩法 RNG。
        var coordinates = map.GetAllMapPoints().Select(point => map.GetPoint(point.coord)!)
            .OrderBy(point => point.coord.row).ThenBy(point => point.coord.col)
            .Select(point => $"{point.coord.col},{point.coord.row}>" + string.Join(",",
                point.Children.OrderBy(child => child.coord.row).ThenBy(child => child.coord.col)
                    .Select(child => $"{child.coord.col}:{child.coord.row}")));
        var layout = "main-map-v1:" + string.Join(";", coordinates);
        return new ScopeIdentity(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(layout))));
    }).Value;

    public static NodePlatformAddress Address(RunState run, MapCoord coord) =>
        new(Scope(run), run.CurrentActIndex, coord.col, coord.row);

    public static NodePlatformPlacement? At(RunState run, MapCoord coord,
        NodePlatformLayer layer = NodePlatformLayer.Building)
    {
        var address = Address(run, coord);
        return Get(run).Platforms.FirstOrDefault(placement => placement.Address == address && placement.Layer == layer);
    }

    public static IEnumerable<NodePlatformPlacement> AtAll(RunState run, MapCoord coord)
    {
        var address = Address(run, coord);
        return Get(run).Platforms.Where(item => item.Address == address).OrderByDescending(item => item.Layer);
    }

    /// <summary>恢复已保存的类型变化，不生成新地图，不触发地块奖励，也不恢复未知地块的玩法。</summary>
    public static void RestoreMap(RunState run)
    {
        if (!NodePlatformCompatibility.IsSupportedMap(run)) return;
        var scope = Scope(run);
        foreach (var placement in Get(run).Platforms.Where(item => item.Address.Scope == scope && item.Address.Act == run.CurrentActIndex))
        {
            if (NodePlatformRegistry.Find(placement.PlatformId) == null || placement.ReplacementType is not { } type) continue;
            var point = run.Map.GetPoint(new MapCoord(placement.Address.Col, placement.Address.Row));
            if (point != null && NodePlatformCompatibility.IsOrdinaryType(point.PointType))
                point.PointType = (MapPointType)type;
        }
        NotifyMapChanged(run, null);
    }

    private sealed record ScopeIdentity(string Value);

    /// <summary>将旧路线标记为已生成，保留原地块、奖励和建造记录。</summary>
    private sealed class PreparedMapsMigration : IMigration
    {
        public int FromVersion => 2;
        public int ToVersion => 3;
        public bool Migrate(JsonObject data)
        {
            if (data["PreparedMaps"] != null) return true;
            var keys = (data["Routes"] as JsonArray ?? [])
                .OfType<JsonObject>().Select(route => NodePlatformRunData.PreparedKey(
                    route["Scope"]!.GetValue<string>(), route["Act"]!.GetValue<int>())).Distinct(StringComparer.Ordinal);
            var prepared = new JsonArray();
            foreach (var key in keys) prepared.Add(key);
            data["PreparedMaps"] = prepared;
            return true;
        }
    }

    private sealed class BuildingLayerMigration : IMigration
    {
        public int FromVersion => 1;
        public int ToVersion => 2;
        // 旧记录缺少 Layer 时使用 Building = 0；新增集合由模型初始化，保留所有旧结算记录。
        public bool Migrate(JsonObject data) => true;
    }
}
