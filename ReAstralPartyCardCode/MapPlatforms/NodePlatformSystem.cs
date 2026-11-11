// 用途：编排地块定义、存档、网络动作及 Godot 附加节点注册；不改动人格或设置启动链。
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public static class NodePlatformSystem
{
    private static bool _registered;
    public static void Register()
    {
        if (_registered) return;
        NodePlatformState.Register();
        NodePlatformRegistry.Register(new FortuneTreePlatform());
        NodePlatformRegistry.Register(new CelestialStarfruitPlatform());
        NodePlatformRegistry.Register(new FragrantPeachtPlatform());
        NodePlatformRegistry.Register(new SwiftshroomPlatform());
        foreach (var kind in Enum.GetValues<BasePlatformKind>())
            NodePlatformRegistry.Register(new BasePlatformDefinition(kind));
        NodePlatformBuildAction.Register();
        var attachments = ModNodeAttachmentRegistry.For(MainFile.ModId);
        attachments.RegisterReadyChild<NMapScreen, NodePlatformRouteVisual>("node_platform_route",
            static _ => new(), static (parent, child) => child.Bind(parent),
            new NodeAttachmentOptions { Name = "AstralPlatformRoute", DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName });
        attachments.RegisterReadyChild<NNormalMapPoint, NodePlatformVisual>("node_platform_visual",
            static _ => new(), static (parent, child) => child.Bind(parent),
            new NodeAttachmentOptions { Name = "AstralNodePlatform", ChildIndex = 0,
                DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName });
        attachments.RegisterReadyChild<NMapScreen, BuildingTokenMapController>("building_token_map",
            static _ => new(), static (parent, child) => child.Bind(parent),
            new NodeAttachmentOptions { Name = "AstralBuildingTokenMap", DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName });
        attachments.RegisterReadyChild<NRelicInventoryHolder, BuildingTokenInventoryDecoration>("building_token_inventory",
            static _ => new(), static (parent, child) => child.Bind(parent),
            new NodeAttachmentOptions { Name = "AstralBuildingTokenInventory", ChildIndex = 0,
                DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName });
        RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(static evt =>
        {
            if (MegaCrit.Sts2.Core.Runs.RunManager.Instance.DebugOnlyGetState() is { } run)
                NodePlatformState.RestoreMap(run);
        }, false);
        _registered = true;
    }
}
