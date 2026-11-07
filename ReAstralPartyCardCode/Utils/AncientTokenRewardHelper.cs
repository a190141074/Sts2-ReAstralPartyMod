// 用途：为卡包和初始点提供可由刷新历史重放的先古筹码小概率抽取。
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

/// <summary>标识一次筹码选择的来源、选择序号和来源实例；刷新不推进选择序号。</summary>
public readonly record struct AncientTokenRewardContext(string SourceEntry, int SelectionOrdinal, int SourceOrdinal = 0);

public static class AncientTokenRewardHelper
{
    public const int RollScale = 10000;
    public const int WinningRolls = 6;

    /// <summary>整数概率区间为 [0, 10000)，其中前六个值命中先古品质。</summary>
    public static bool IsWinningRoll(int roll) => roll >= 0 && roll < WinningRolls;

    /// <summary>仅在命中且存在未持有、未展示、未禁用候选时返回先古筹码，否则交回原品质流程。</summary>
    public static RelicModel? TryPick(Player owner, AncientTokenRewardContext context, int slotIndex,
        int rerollOrdinal, IReadOnlySet<ModelId> excludedIds)
    {
        object?[] seed =
        [
            MainFile.ModId, "ancient_token_reward", context.SourceEntry, owner.RunState.Rng.StringSeed,
            owner.RunState.CurrentActIndex, owner.RunState.TotalFloor, owner.NetId,
            context.SelectionOrdinal, context.SourceOrdinal, slotIndex, rerollOrdinal
        ];
        if (!IsWinningRoll(DeterministicMultiplayerChoiceHelper.RollDeterministically(0, RollScale, seed)))
            return null;

        var candidates = TokenRelicRegistry.GetAvailableAncientTokenRelics(owner.RunState)
            .Where(relic => !excludedIds.Contains(TokenRewardSelectionHelper.GetCanonicalId(relic)))
            .Where(relic => owner.Relics.All(owned =>
                TokenRewardSelectionHelper.GetCanonicalId(owned) != TokenRewardSelectionHelper.GetCanonicalId(relic)))
            .ToList();
        return DeterministicMultiplayerChoiceHelper.PickDeterministically(candidates,
            relic => relic.Id.Entry, [.. seed, "target"]);
    }
}
