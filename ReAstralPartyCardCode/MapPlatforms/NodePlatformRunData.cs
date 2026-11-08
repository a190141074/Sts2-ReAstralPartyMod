// 用途：保存地块、建造去重记录和跨房间奖励；不保存 Godot 节点或派生界面状态。
namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public sealed record NodePlatformAddress(string Scope, int Act, int Col, int Row)
{
    public string Key => $"{Scope}/{Act}/{Col}/{Row}";
}

public sealed record NodePlatformPlacement(NodePlatformAddress Address, string PlatformId, int OriginalType,
    int? ReplacementType, ulong BuilderId);

public sealed record NodePlatformCombatReward(string CombatKey, int Stacks);

public sealed class NodePlatformRunData
{
    public int Revision { get; set; }
    public List<NodePlatformPlacement> Platforms { get; set; } = [];
    public HashSet<string> EnteredNodes { get; set; } = [];
    public Dictionary<string, int> RestCounts { get; set; } = [];
    public HashSet<string> ProcessedBuilds { get; set; } = [];
    public Dictionary<ulong, int> PendingSwiftshrooms { get; set; } = [];
    public Dictionary<ulong, NodePlatformCombatReward> OpeningBlocks { get; set; } = [];
    public HashSet<string> StartedCombats { get; set; } = [];
}
