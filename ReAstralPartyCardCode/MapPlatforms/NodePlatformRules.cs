// 用途：集中可独立验证的地块范围、占用与建造请求去重规则。
namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public static class NodePlatformRules
{
    public static bool CoversFortuneTree(NodePlatformAddress tree, NodePlatformAddress destination) =>
        tree.Scope == destination.Scope && tree.Act == destination.Act
        && Math.Abs((long)tree.Row - destination.Row) <= 5;

    public static bool IsFutureRow(int currentRow, int destinationRow) => destinationRow > currentRow;

    public static bool IsNextRow(int currentRow, int destinationRow) => destinationRow == currentRow + 1;

    public static bool IsOccupied(NodePlatformRunData data, NodePlatformAddress address,
        NodePlatformLayer layer = NodePlatformLayer.Building) =>
        data.Platforms.Any(placement => placement.Address == address && placement.Layer == layer);

    public static bool IsAssaultRow(int currentRow, int destinationRow) =>
        (long)destinationRow - currentRow is >= 1 and <= 2;

    public static int CalamityHp(int currentHp) => currentHp <= 0 ? 0 : Math.Max(1, currentHp - 3);

    /// <summary>使用整数刻度：三格占五千格，即 0.06%；其余奖励另行等概率抽取。</summary>
    public static PlatformGiftReward GiftReward(int rareRoll, int ordinaryRoll) =>
        rareRoll < 3 ? PlatformGiftReward.Fortune : (PlatformGiftReward)(ordinaryRoll % 5);

    /// <summary>先完成全部校验，再同时登记地块与请求；重复请求不能占用另一个节点。</summary>
    public static bool TryCommit(NodePlatformRunData data, string requestId, NodePlatformPlacement placement,
        int currentRow, int availableCount)
    {
        if (availableCount <= 0 || !IsFutureRow(currentRow, placement.Address.Row)
            || data.ProcessedBuilds.Contains(requestId) || IsOccupied(data, placement.Address, placement.Layer))
            return false;
        data.ProcessedBuilds.Add(requestId);
        data.Platforms.Add(placement);
        return true;
    }

    /// <summary>非永恒诅咒存在时只在该组抽取，否则允许从永恒诅咒中选择。</summary>
    public static IReadOnlyList<T> PreferNonEternal<T>(IReadOnlyList<T> curses, Func<T, bool> isEternal)
    {
        var ordinary = curses.Where(card => !isEternal(card)).ToArray();
        return ordinary.Length > 0 ? ordinary : curses;
    }
}
