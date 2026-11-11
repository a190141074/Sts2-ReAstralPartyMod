// 用途：保存地块、建造去重记录和跨房间奖励；不保存 Godot 节点或派生界面状态。
namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public sealed record NodePlatformAddress(string Scope, int Act, int Col, int Row)
{
    public string Key => $"{Scope}/{Act}/{Col}/{Row}";
}

public enum NodePlatformLayer { Building = 0, Base = 1 }

public sealed record NodePlatformPlacement(NodePlatformAddress Address, string PlatformId, int OriginalType,
    int? ReplacementType, ulong BuilderId, NodePlatformLayer Layer = NodePlatformLayer.Building);

public sealed record NodePlatformCombatReward(string CombatKey, int Stacks);

public sealed record NodePlatformRoute(string Scope, int Act, List<NodePlatformAddress> Nodes);

public enum PlatformGiftReward { EternalStarlight, Heal, Starlight, Draw, StrengthDexterity, Fortune }

public sealed class PlatformPlayerRewards
{
    public int Haste { get; set; }
    public int Assault { get; set; }
    public int Hospital { get; set; }
    public List<PlatformGiftReward> Gifts { get; set; } = [];
}

public sealed record PlatformOpeningHand(string CombatKey, int Draw, int Fortune);
public sealed record PlatformCheckpoint(string EntryKey, NodePlatformAddress Address, bool HadInitialPoint);

public sealed class NodePlatformRunData
{
    public static string PreparedKey(string scope, int act) => $"{scope}/{act}";
    public HashSet<string> PreparedMaps { get; set; } = [];
    public int Revision { get; set; }
    public List<NodePlatformPlacement> Platforms { get; set; } = [];
    public HashSet<string> EnteredNodes { get; set; } = [];
    public Dictionary<string, int> RestCounts { get; set; } = [];
    public HashSet<string> ProcessedBuilds { get; set; } = [];
    public Dictionary<ulong, int> PendingSwiftshrooms { get; set; } = [];
    public Dictionary<ulong, NodePlatformCombatReward> OpeningBlocks { get; set; } = [];
    public HashSet<string> StartedCombats { get; set; } = [];
    public List<NodePlatformRoute> Routes { get; set; } = [];
    public Dictionary<ulong, PlatformPlayerRewards> PendingRewards { get; set; } = [];
    public Dictionary<ulong, PlatformOpeningHand> OpeningHands { get; set; } = [];
    public int PendingCannons { get; set; }
    public HashSet<ulong> GiftHolders { get; set; } = [];
    public Dictionary<ulong, int> GiftReturns { get; set; } = [];
    public Dictionary<string, List<PlatformGiftReward>> GiftRolls { get; set; } = [];
    public HashSet<string> FortunePlays { get; set; } = [];
    public Dictionary<ulong, PlatformCheckpoint> Checkpoints { get; set; } = [];
    public HashSet<string> FreeAscensions { get; set; } = [];
    public HashSet<string> AddedCardRewards { get; set; } = [];
}
