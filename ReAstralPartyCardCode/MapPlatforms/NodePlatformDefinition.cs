// 用途：定义地块的稳定身份、显示资源与效果契约，扩展地块无需修改地图拖拽或网络协议。
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public abstract class NodePlatformDefinition
{
    public abstract string Id { get; }
    public virtual NodePlatformLayer Layer => NodePlatformLayer.Building;
    public virtual bool AllowsRoom(RoomType room) => true;
    public virtual string TexturePath => $"res://ReAstralPartyMod/images/platform/{Id}.png";
    public LocString Title => new("static_hover_tips", $"{Id}.title");
    public LocString Description => new("static_hover_tips", $"{Id}.description");
    public virtual MapPointType? ReplacementType => null;
    public virtual bool OpensEntireRow => false;
    public virtual bool AffectsNode(NodePlatformAddress source, NodePlatformAddress destination) => source == destination;

    /// <summary>在进入目标节点的同步 Hook 中执行；实现必须等待命令完成，不能自行启动后台结算。</summary>
    public virtual Task OnNodeEntered(NodePlatformEffectContext context) => Task.CompletedTask;

    /// <summary>仅在真实休息完成后调用，参数中的玩家是实际休息者。</summary>
    public virtual Task OnRested(NodePlatformEffectContext context) => Task.CompletedTask;

    public virtual IEnumerable<IHoverTip> HoverTips => [new HoverTip(Title, Description)];
}

public sealed record NodePlatformEffectContext(RunState Run, Player Player, NodePlatformPlacement Placement,
    NodePlatformAddress Destination, string TriggerKey, AbstractRoom? Room = null);

public static class NodePlatformRegistry
{
    private static readonly Dictionary<string, NodePlatformDefinition> Definitions = new(StringComparer.Ordinal);

    /// <summary>在初始化阶段注册稳定 ID；拒绝重复 ID，避免不同地块悄悄覆盖已有存档解释。</summary>
    public static void Register(NodePlatformDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.Id);
        if (!Definitions.TryAdd(definition.Id, definition))
            throw new InvalidOperationException($"Duplicate platform ID: {definition.Id}");
    }

    public static NodePlatformDefinition? Find(string id) => Definitions.GetValueOrDefault(id);
    public static IEnumerable<NodePlatformDefinition> All => Definitions.Values.OrderBy(item => item.Id, StringComparer.Ordinal);
}
