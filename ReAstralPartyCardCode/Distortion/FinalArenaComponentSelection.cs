// 用途：纯确定性的畸变组合生成；保留五组件结构、原随机上下文和总难度约束。
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Distortion;

internal static class FinalArenaComponentSelection
{
    private const string DistortionComponentsKey = "final_arena_distortion_components";
    private static readonly FinalArenaDistortionComponent[] RequiredAttentionComponents =
    [
        FinalArenaDistortionComponent.RefereeAttentionOne,
        FinalArenaDistortionComponent.RefereeAttentionTwo
    ];

    private static readonly FinalArenaDistortionComponent[] OptionalComponents =
    [
        FinalArenaDistortionComponent.ThreeThousandAstrolabe,
        FinalArenaDistortionComponent.ChaosFlood,
        FinalArenaDistortionComponent.PirateKingsOrder,
        FinalArenaDistortionComponent.Thundercloud,
        FinalArenaDistortionComponent.Rainstorm,
        FinalArenaDistortionComponent.Seasickness,
        FinalArenaDistortionComponent.EnergyDisorder,
        FinalArenaDistortionComponent.CopyCard,
        FinalArenaDistortionComponent.WideAreaMark,
        FinalArenaDistortionComponent.Robbery,
        FinalArenaDistortionComponent.Gale,
        FinalArenaDistortionComponent.Dexterity,
        FinalArenaDistortionComponent.Overload,
        FinalArenaDistortionComponent.Arbitrage,
        FinalArenaDistortionComponent.PreciseSelection,
        FinalArenaDistortionComponent.FlashOfInsight,
        FinalArenaDistortionComponent.MysteriousTreasure,
        FinalArenaDistortionComponent.UnexpectedWealth,
        FinalArenaDistortionComponent.Baton
    ];

    internal static int GetDifficulty(FinalArenaDistortionComponent component)
    {
        return component switch
        {
            FinalArenaDistortionComponent.HumanAiDuel => 0,
            FinalArenaDistortionComponent.RefereeAttentionOne => -1,
            FinalArenaDistortionComponent.RefereeAttentionTwo => -2,
            FinalArenaDistortionComponent.ThreeThousandAstrolabe => -3,
            FinalArenaDistortionComponent.ChaosFlood => 3,
            FinalArenaDistortionComponent.PirateKingsOrder => -2,
            FinalArenaDistortionComponent.Thundercloud => -2,
            FinalArenaDistortionComponent.Rainstorm => -1,
            FinalArenaDistortionComponent.Seasickness => -1,
            FinalArenaDistortionComponent.EnergyDisorder => 0,
            FinalArenaDistortionComponent.CopyCard => 0,
            FinalArenaDistortionComponent.WideAreaMark => 0,
            FinalArenaDistortionComponent.Robbery => 1,
            FinalArenaDistortionComponent.Gale => 1,
            FinalArenaDistortionComponent.Dexterity => 1,
            FinalArenaDistortionComponent.Overload => 0,
            FinalArenaDistortionComponent.Arbitrage => 1,
            FinalArenaDistortionComponent.PreciseSelection => 1,
            FinalArenaDistortionComponent.FlashOfInsight => 2,
            FinalArenaDistortionComponent.MysteriousTreasure => 2,
            FinalArenaDistortionComponent.UnexpectedWealth => 2,
            FinalArenaDistortionComponent.Baton => 2,
            _ => 0
        };
    }

    /// <summary>按种子筛选合法五组件；指定只收窄候选组合，未指定时保持旧算法结果，不消耗游戏随机流。</summary>
    internal static IReadOnlyList<FinalArenaDistortionComponent> Generate(
        string baseSeed, string? pinnedId = null, string? seedSuffix = null)
    {
        var seed = string.IsNullOrWhiteSpace(seedSuffix)
            ? baseSeed
            : $"{baseSeed}:{seedSuffix}";
        var attentionIndex = DeterministicMultiplayerChoiceHelper.RollDeterministically(
            0,
            RequiredAttentionComponents.Length,
            MainFile.ModId,
            DistortionComponentsKey,
            seed,
            "attention");
        var attention = RequiredAttentionComponents[attentionIndex];
        var normalized = GameplaySelectionRules.NormalizeComponent(pinnedId);
        var pinned = Enum.TryParse<FinalArenaDistortionComponent>(normalized, out var selected)
            ? (FinalArenaDistortionComponent?)selected : null;
        if (pinned.HasValue && RequiredAttentionComponents.Contains(pinned.Value)) attention = pinned.Value;

        var validCombinations = BuildValidOptionalCombinations(attention)
            .Where(combo => !pinned.HasValue || RequiredAttentionComponents.Contains(pinned.Value) || combo.Contains(pinned.Value))
            .OrderBy(combo => DeterministicMultiplayerChoiceHelper.RollDeterministically(
                0,
                int.MaxValue,
                MainFile.ModId,
                DistortionComponentsKey,
                seed,
                "optional",
                string.Join(",", combo.Select(static item => item.ToString()))))
            .ThenBy(combo => string.Join(",", combo.Select(static item => item.ToString())), StringComparer.Ordinal)
            .ToList();

        if (validCombinations.Count == 0)
            throw new InvalidOperationException("No valid Grand Final Arena distortion component combination exists.");

        return new[]
            {
                FinalArenaDistortionComponent.HumanAiDuel,
                attention
            }
            .Concat(validCombinations[0])
            .ToArray();
    }

    private static IEnumerable<IReadOnlyList<FinalArenaDistortionComponent>> BuildValidOptionalCombinations(
        FinalArenaDistortionComponent attention)
    {
        for (var i = 0; i < OptionalComponents.Length - 2; i++)
        for (var j = i + 1; j < OptionalComponents.Length - 1; j++)
        for (var k = j + 1; k < OptionalComponents.Length; k++)
        {
            var combo = new[]
            {
                OptionalComponents[i],
                OptionalComponents[j],
                OptionalComponents[k]
            };
            var totalDifficulty = GetDifficulty(FinalArenaDistortionComponent.HumanAiDuel)
                                  + GetDifficulty(attention)
                                  + combo.Sum(GetDifficulty);
            if (totalDifficulty is 0 or -1)
                yield return combo;
        }
    }

}
