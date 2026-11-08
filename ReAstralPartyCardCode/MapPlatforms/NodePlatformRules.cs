// 用途：集中可独立验证的地块范围、占用与建造请求去重规则。
namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public static class NodePlatformRules
{
    public static bool CoversFortuneTree(NodePlatformAddress tree, NodePlatformAddress destination) =>
        tree.Scope == destination.Scope && tree.Act == destination.Act
        && Math.Abs((long)tree.Row - destination.Row) <= 5;

    public static bool IsFutureRow(int currentRow, int destinationRow) => destinationRow > currentRow;

    public static bool IsNextRow(int currentRow, int destinationRow) => destinationRow == currentRow + 1;

    public static bool IsOccupied(NodePlatformRunData data, NodePlatformAddress address) =>
        data.Platforms.Any(placement => placement.Address == address);

    /// <summary>先完成全部校验，再同时登记地块与请求；重复请求不能占用另一个节点。</summary>
    public static bool TryCommit(NodePlatformRunData data, string requestId, NodePlatformPlacement placement,
        int currentRow, int availableCount)
    {
        if (availableCount <= 0 || !IsFutureRow(currentRow, placement.Address.Row)
            || data.ProcessedBuilds.Contains(requestId) || IsOccupied(data, placement.Address))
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
