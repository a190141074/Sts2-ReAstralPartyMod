// 用途：标记已开始但尚未完成的地图移动，防止异步转场期间接受旧地图上的建造请求。
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

internal static class NodePlatformTravelState
{
    private static readonly ConditionalWeakTable<RunState, Marker> Markers = new();
    public static bool IsTransitioning(RunState run) => Markers.TryGetValue(run, out var marker) && marker.Active;
    public static void Begin(RunState run) => Markers.GetOrCreateValue(run).Active = true;
    public static void End(RunState run) => Markers.Remove(run);
    private sealed class Marker { public bool Active; }
}
