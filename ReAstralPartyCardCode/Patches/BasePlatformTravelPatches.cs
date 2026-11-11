// 用途：将地块通行附加到原生可达节点列表，继续使用原生投票和移动动作。
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using STS2RitsuLib.Patching.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class BasePlatformAssaultTravelPatch : IPatchMethod
{
    public static string PatchId => "base_platform_assault_travel";
    public static string Description => "Append assault destinations without replacing native map voting";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(MapTravel), nameof(MapTravel.GetTravelablePointsFrom))];
    public static void Postfix(IRunState runState, MapPoint currentPoint, ref IEnumerable<MapPoint> __result)
    {
        if (runState is not RunState run || run.CurrentMapCoord != currentPoint.coord) return;
        var extra = run.Map.GetAllMapPoints().Append(run.Map.BossMapPoint)
            .Where(point => NodePlatformCompatibility.AllowsAssault(run, point.coord));
        __result = __result.Concat(extra).DistinctBy(point => point.coord).OrderBy(point => point.coord.row)
            .ThenBy(point => point.coord.col).ToArray();
    }
}

