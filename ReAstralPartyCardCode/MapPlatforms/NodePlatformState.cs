// 用途：以 RitsuLib 跑局数据作为地块的唯一存档来源，地图作用域不依赖节点类型或 UI 对象。
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.RunData;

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
                { SchemaVersion = 1, WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });
    }

    public static NodePlatformRunData Get(RunState run) => _store.Get(run);

    internal static void Modify(RunState run, Action<NodePlatformRunData> update)
    {
        _store.Modify(run, data => { update(data); data.Revision++; });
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

    public static NodePlatformPlacement? At(RunState run, MapCoord coord)
    {
        var address = Address(run, coord);
        return Get(run).Platforms.FirstOrDefault(placement => placement.Address == address);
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
}
