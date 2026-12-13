// 用途：通过 RitsuLib 托管动作队列同步建造；UI 只发送意图，最终执行再次检查地图与持有状态。
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using STS2RitsuLib.Networking.ManagedActions;
#if STS2_AT_LEAST_0_115_0
using MegaCrit.Sts2.Core.GameActions;
using STS2RitsuLib.Networking.Sidecar;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed record NodePlatformBuildRequest(string RequestId, NodePlatformAddress Address, string TokenId,
    string Origin, int MapGeneration, int RunScope);

internal static class NodePlatformBuildAction
{
    private static readonly RitsuLibManagedNetActionDescriptor<NodePlatformBuildRequest> Descriptor = new(
        MainFile.ModId, "node_platform_build_v1", static request => JsonSerializer.SerializeToUtf8Bytes(request),
        static bytes => JsonSerializer.Deserialize<NodePlatformBuildRequest>(bytes)
            ?? throw new FormatException("建筑请求载荷为空。"), Execute, GameActionType.Any);

    public static event Action<string, bool>? Completed;

    internal static void Register() => RitsuLibManagedNetActions.Register(Descriptor);

#if STS2_AT_LEAST_0_115_0
    private static readonly ulong BuildOpcode = RitsuLibSidecarOpcodes.For(Descriptor.ModuleId, Descriptor.ActionKey);

    /// <summary>仅识别本模组的地块建造托管动作，不读取载荷或改变队列状态。</summary>
    internal static bool IsBuildAction(GameAction action) =>
        action is RitsuLibManagedGameAction { ActionType: GameActionType.Any } managed
        && managed.DescriptorOpcode == BuildOpcode;
#endif

    internal static NodePlatformBuildRequest Create(RunState run, BuildingTokenRelicBase token, MapCoord coord) =>
        new(Guid.NewGuid().ToString("N"), NodePlatformState.Address(run, coord), token.Id.ToString(),
            run.CurrentMapCoord?.ToString() ?? "", RunManager.Instance.MapSelectionSynchronizer.MapGenerationCount,
            AstralChoiceProtocol.ComputeRunScopeHash(run));

    internal static bool Request(NodePlatformBuildRequest request) =>
        RitsuLibManagedNetActions.Request(RunManager.Instance, Descriptor, request);

    private static async Task Execute(RitsuLibManagedNetActionContext<NodePlatformBuildRequest> context)
    {
        var request = context.Message;
        var run = (RunState)context.Player.RunState;
        var token = context.Player.Relics.OfType<BuildingTokenRelicBase>()
            .FirstOrDefault(relic => relic.Id.ToString() == request.TokenId);
        var coord = new MapCoord(request.Address.Col, request.Address.Row);
        var requestKey = $"{context.Player.NetId}/{request.RequestId}";
        var success = false;
        try
        {
            if (NodePlatformState.Get(run).ProcessedBuilds.Contains(requestKey)) { success = true; return; }
            if (request.RunScope != AstralChoiceProtocol.ComputeRunScopeHash(run)
                || request.Address != NodePlatformState.Address(run, coord)
                || request.Origin != (run.CurrentMapCoord?.ToString() ?? "")
                || request.MapGeneration != RunManager.Instance.MapSelectionSynchronizer.MapGenerationCount
                || NodePlatformTravelState.IsTransitioning(run)
                || !NodePlatformCompatibility.CanBuild(run, token, coord)
                || NodePlatformRegistry.Find(token!.PlatformId) is not { } definition) return;

            var point = run.Map.GetPoint(coord)!;
            var placement = new NodePlatformPlacement(request.Address, definition.Id, (int)point.PointType,
                definition.ReplacementType is { } type ? (int)type : null, context.Player.NetId, definition.Layer);
            var committed = false;
            NodePlatformState.Modify(run, data =>
            {
                committed = NodePlatformRules.TryCommit(data, requestKey, placement,
                    run.CurrentMapCoord?.row ?? -1, token.Quantity);
                if (!committed) return;
                // 三项玩法状态在同一个同步提交中更新，过程中不让出执行、不通知显示观察者。
                token.ConsumeOneForBuild();
                if (definition.ReplacementType is { } replacement) point.PointType = replacement;
            });
            if (!committed) return;
            success = true;
            await token.FinishBuildConsumption();
            NodePlatformState.NotifyMapChanged(run, coord);
            MainFile.Logger.Info($"[NodePlatforms] built | player={context.Player.NetId} | request={request.RequestId} | node={request.Address.Key} | platform={definition.Id}");
        }
        finally
        {
            // UI 只接收发起者自己的结果，观察者异常不能中断原版动作队列。
            if (context.Player.NetId == RunManager.Instance.NetService.NetId && Completed != null)
                foreach (Action<string, bool> handler in Completed.GetInvocationList())
                    try { handler(request.RequestId, success); }
                    catch (Exception exception) { MainFile.Logger.Error($"[NodePlatforms] result observer failed: {exception}"); }
        }
    }
}
