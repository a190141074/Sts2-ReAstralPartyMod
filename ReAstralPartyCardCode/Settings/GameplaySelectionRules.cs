// 用途：规范化准备房间的指定项，并以稳定顺序补齐拓展；不读取 UI，也不修改随机流或存档。
using ReAstralPartyMod.ReAstralPartyCardCode.Distortion;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using Series = ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenSeriesAvailabilityHelper.TokenSeries;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static class GameplaySelectionRules
{
    /// <summary>只接受稳定枚举名称，去重后按枚举顺序保留最多两个，避免点击顺序改变抽取结果。</summary>
    internal static List<string> NormalizeSeries(IEnumerable<string>? ids) => (ids ?? [])
        .Where(id => Enum.TryParse<Series>(id, out var series) && Enum.IsDefined(series) && series.ToString() == id)
        .Distinct(StringComparer.Ordinal).OrderBy(id => Enum.Parse<Series>(id)).Take(2).ToList();

    /// <summary>人机对决已经固定必带，不占指定名额；缺字段及未知值恢复不指定。</summary>
    internal static string NormalizeComponent(string? id) =>
        Enum.TryParse<FinalArenaDistortionComponent>(id, out var component)
        && Enum.IsDefined(component) && component.ToString() == id
        && component != FinalArenaDistortionComponent.HumanAiDuel ? id : string.Empty;

    internal static bool CanPinSeries(TokenSeriesMode mode, bool mechTide) =>
        mode == TokenSeriesMode.RandomTwo && !mechTide;

    internal static bool CanPinComponent(TokenSeriesMode mode, bool mechTide, IEnumerable<string>? series) =>
        mechTide || (CanPinSeries(mode, mechTide) && NormalizeSeries(series).Contains(nameof(Series.FinalArena)));

    /// <summary>固定一到两个指定拓展；不足部分仅从传入的普通候选池补齐，不改变无指定时的旧算法。</summary>
    internal static IReadOnlyList<Series> CompletePinnedSeries(IEnumerable<string> ids,
        IReadOnlyList<Series> candidates, string seed)
    {
        var pinned = NormalizeSeries(ids).Select(Enum.Parse<Series>).ToList();
        if (pinned.Count == 0) throw new ArgumentException("At least one pinned expansion is required.", nameof(ids));
        var remaining = candidates.Where(series => !pinned.Contains(series)).ToArray();
        var rolls = DeterministicSelectionHelper.PickDistinctIndices(2 - pinned.Count, remaining.Length,
            MainFile.ModId, TokenSeriesAvailabilityHelper.RunSelectionKey, seed, "pinned", string.Join(",", pinned));
        pinned.AddRange(rolls.Select(index => remaining[index]));
        return pinned.Order().ToArray();
    }
}
