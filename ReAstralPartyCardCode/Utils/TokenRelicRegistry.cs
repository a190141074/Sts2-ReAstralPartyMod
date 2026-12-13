using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

public static class TokenRelicRegistry
{
    private static readonly Type[] TokenRelicTypes =
    [
        typeof(TokenMapEventsAutumnwoodMirage),
        typeof(TokenColorfulBoxingGloveReal),
        typeof(TokenBlueAtm),
        typeof(TokenBlueBankCardGeneral),
        typeof(TokenBlueBattleBookBasic),
        typeof(TokenBlueBookmark),
        typeof(TokenBlueBoxingGloveGeneral),
        typeof(TokenBlueDie10),
        typeof(TokenBlueDie12),
        typeof(TokenBlueDie20),
        typeof(TokenBlueDie4),
        typeof(TokenBlueDie6),
        typeof(TokenBlueDie8),
        typeof(TokenBlueElegantFeather),
        typeof(TokenBlueEnergyRecycler),
        typeof(TokenBlueElectricBlade),
        typeof(TokenBlueFlashlightGeneral),
        typeof(TokenBlueGiantAnchor),
        typeof(TokenBlueHandheldFanSmall),
        typeof(TokenBlueMarkSprayCan),
        typeof(TokenBlueMedicalKitEmergencyTreatment),
        typeof(TokenBlueMotorcycleHelmetGeneral),
        typeof(TokenBluePiggyBank),
        typeof(TokenBlueSandwichBiscuitGeneral),
        typeof(TokenBlueSpeedRollerGeneral),
        typeof(TokenBlueTargetBoard),
        typeof(TokenBlueWarpEngine),
        typeof(TokenEternalStarlight),
        typeof(TokenExclusiveAncientWand),
        typeof(TokenExclusiveAdaptiveCore),
        typeof(TokenExclusiveBoutiqueSwordShield),
        typeof(TokenExclusiveBronzeGong),
        typeof(TokenExclusiveCandyMembershipCard),
        typeof(TokenExclusiveCrossedTwinCarp),
        typeof(TokenExclusiveCursedSword),
        typeof(TokenExclusiveDreamshipModel),
        typeof(TokenExclusiveEntertainmentTerminal),
        typeof(TokenExclusiveFitnessTracker),
        typeof(TokenExclusiveInfiniteSnake),
        typeof(TokenExclusiveLittleCarpDoll),
        typeof(TokenExclusiveLittleSnakeDoll),
        typeof(TokenExclusiveOriginalConsciousness),
        typeof(TokenExclusivePiercingGun),
        typeof(TokenExclusivePsychedelicSeafoodSoup),
        typeof(TokenExclusiveStunGun),
        typeof(TokenExclusiveStormTalisman),
        typeof(TokenExclusiveTimePocketWatch),
        typeof(TokenExclusiveTimer),
        typeof(TokenExclusiveTrident),
        typeof(TokenExclusiveVengeanceHalberd),
        typeof(TokenExclusiveZuoTeaCake),
        typeof(TokenGoldAdrenalineEfficient),
        typeof(TokenGoldArtKnifeEnchanted),
        typeof(TokenGoldArtKnifeSharp),
        typeof(TokenGoldBankCardPremium),
        typeof(TokenGoldBattleBookMid),
        typeof(TokenGoldBigStewBowl),
        typeof(TokenGoldBoxingGlovePremium),
        typeof(TokenGoldColorfulSprayCan),
        typeof(TokenGoldBufferShield),
        typeof(TokenGoldEagleEyeScope),
        typeof(TokenGoldExplorationSatellite),
        typeof(TokenGoldExtraBattery),
        typeof(TokenGoldFlashlightFlashburst),
        typeof(TokenGoldFlyingStar),
        typeof(TokenGoldInitialPoint),
        typeof(TokenGoldArcaneCodex),
        typeof(TokenGoldMagicQuiver),
        typeof(TokenGoldMedicalKitCompleteTreatment),
        typeof(TokenGoldMotorcycleHelmetPremium),
        typeof(TokenGoldNinjaShuriken),
        typeof(TokenGoldPerpetualMotionMachine),
        typeof(TokenGoldElectromagneticGun),
        typeof(TokenGoldSandwichBiscuitPremium),
        typeof(TokenGoldSpeedRollerPremium),
        typeof(TokenGoldStarCoinHammer),
        typeof(TokenGoldVitamin),
        typeof(TokenPurpleAdrenalineGeneral),
        typeof(TokenPurpleArtKnifeBeginner),
        typeof(TokenPurpleBankCardIntermediate),
        typeof(TokenPurpleBasicScope),
        typeof(TokenPurpleBigBackpack),
        typeof(TokenPurpleBoxingGloveIntermediate),
        typeof(TokenPurpleFlashlightStronglight),
        typeof(TokenPurpleFlyingStar),
        typeof(TokenPurpleFriendshipBadge),
        typeof(TokenPurpleHandheldFanLarge),
        typeof(TokenPurpleAirBag),
        typeof(TokenPurpleShockGloves),
        typeof(TokenPurpleElectricCore),
        typeof(TokenPurpleMembersReferencePremium),
        typeof(TokenPurpleMotorcycleHelmetIntermediate),
        typeof(TokenPurpleSandwichBiscuitIntermediate),
        typeof(TokenPurpleSandwichBiscuitMouse),
        typeof(TokenPurpleSharpeningStone),
        typeof(TokenPurpleSmartWatch),
        typeof(TokenPurpleSpeedRollerIntermediate),
        typeof(TokenPurpleTastyCandy)
    ];

    private static readonly IReadOnlyList<RelicModel> CanonicalTokenRelics = TokenRelicTypes
        .Select(type => ModelDb.GetById<RelicModel>(ModelDb.GetId(type)))
        .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
        .ToList();

    private static readonly HashSet<ModelId> TokenRelicIds = CanonicalTokenRelics
        .Select(relic => relic.CanonicalInstance?.Id ?? relic.Id)
        .ToHashSet();

    private static readonly HashSet<ModelId> ExcludedFromRandomTokenPools =
    [
        ModelDb.GetId<TokenMapEventsAutumnwoodMirage>(),
        ModelDb.GetId<TokenEternalStarlight>(),
        ModelDb.GetId<TokenGoldInitialPoint>()
    ];

    public static IReadOnlyList<RelicModel> GetCanonicalTokenRelics()
    {
        return CanonicalTokenRelics;
    }

    public static IReadOnlyList<RelicModel> GetTokenRelicsByRarity(RelicRarity rarity)
    {
        return GetCanonicalTokenRelics()
            .Where(relic => relic.Rarity == rarity)
            .Where(IsTokenRelicPoolCandidate)
            .Where(relic => !BannedRelicRegistry.IsBanned(
                ReAstralPartyModSettingsManager.BannedRelicIds,
                relic))
            .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<RelicModel> GetAvailableTokenRelicsByRarity(
        IRunState? runState,
        RelicRarity rarity,
        bool excludeDice = false,
        bool includeChargeTokens = false)
    {
        return GetCanonicalTokenRelics()
            .Where(relic => relic.Rarity == rarity)
            .Where(IsTokenRelicPoolCandidate)
            .Where(relic => !excludeDice || !DiceSeriesHelper.IsDiceSeriesRelic(relic))
            .Where(relic => includeChargeTokens || !ChargeTokenRegistry.IsChargeToken(relic))
            .Where(relic => TokenSeriesAvailabilityHelper.IsRelicAvailableForRun(runState, relic))
            .Where(relic => !BannedRelicRegistry.IsBanned(
                ReAstralPartyModSettingsManager.GetBannedRelicIds(runState),
                relic))
            .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<RelicModel> GetNonDiceTokenRelicsByRarity(RelicRarity rarity)
    {
        return GetCanonicalTokenRelics()
            .Where(relic => relic.Rarity == rarity)
            .Where(IsTokenRelicPoolCandidate)
            .Where(relic => !DiceSeriesHelper.IsDiceSeriesRelic(relic))
            .Where(relic => !BannedRelicRegistry.IsBanned(
                ReAstralPartyModSettingsManager.BannedRelicIds,
                relic))
            .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<RelicModel> GetAvailableNonDiceTokenRelicsByRarity(IRunState? runState,
        RelicRarity rarity, bool includeChargeTokens = false)
    {
        return GetAvailableTokenRelicsByRarity(runState, rarity, true, includeChargeTokens);
    }

    public static bool IsTokenRelic(RelicModel relic)
    {
        var id = relic.CanonicalInstance?.Id ?? relic.Id;
        return TokenRelicIds.Contains(id);
    }

    public static bool IsTokenRelicPoolCandidate(RelicModel relic)
    {
        var id = relic.CanonicalInstance?.Id ?? relic.Id;
        return !ExcludedFromRandomTokenPools.Contains(id)
               && !IsAncientTokenRelic(relic)
               && !ExclusiveRelicUnlockHelper.IsExclusiveSourceRelic(relic);
    }

    /// <summary>先古筹码属于筹码分类，但只允许专用选择和突破入口生成。</summary>
    public static bool IsAncientTokenRelic(RelicModel relic) =>
        relic.Rarity == RelicRarity.Ancient && IsTokenRelic(relic);

    /// <summary>返回当前局允许的先古筹码，不经过普通随机筹码池的品质隔离过滤。</summary>
    public static IReadOnlyList<RelicModel> GetAvailableAncientTokenRelics(IRunState? runState) =>
        GetCanonicalTokenRelics()
            .Where(IsAncientTokenRelic)
            .Where(relic => IsRelicAvailableForRun(runState, relic))
            .Where(relic => AstralRelicAvailabilityHelper.IsRelicEnabledForRun(runState, relic))
            .OrderBy(relic => relic.Id.Entry, StringComparer.Ordinal)
            .ToList();

    public static bool IsSeriesTokenRelic(RelicModel relic)
    {
        return TokenSeriesAvailabilityHelper.IsSeriesTokenRelic(relic);
    }

    public static bool IsDiceSeriesRelic(RelicModel relic)
    {
        return DiceSeriesHelper.IsDiceSeriesRelic(relic);
    }

    public static bool IsBankCardTokenRelic(RelicModel relic)
    {
        var id = relic.CanonicalInstance?.Id ?? relic.Id;
        return id == ModelDb.GetId<TokenBlueBankCardGeneral>()
               || id == ModelDb.GetId<TokenPurpleBankCardIntermediate>()
               || id == ModelDb.GetId<TokenGoldBankCardPremium>()
               || id == ModelDb.GetId<TokenPurpleFlashlightStronglight>()
               || id == ModelDb.GetId<TokenGoldFlashlightFlashburst>()
               || id == ModelDb.GetId<TokenGoldStarCoinHammer>();
    }

    public static RelicModel? GetRandomTokenRelicForTreasure(IRunState? runState, RelicRarity rolledRarity, Rng rng)
    {
        var candidates = GetFallbackCandidates(runState, rolledRarity);
        return candidates.Count == 0 ? null : candidates[rng.NextInt(candidates.Count)];
    }

    public static bool IsRelicAvailableForRun(IRunState? runState, RelicModel relic)
    {
        return TokenSeriesAvailabilityHelper.IsRelicAvailableForRun(runState, relic)
               && !BannedRelicRegistry.IsBanned(ReAstralPartyModSettingsManager.GetBannedRelicIds(runState), relic);
    }

    /// <summary>按同一份本局开放结果枚举锁定筹码，设置尚不可用时不永久删改筹码池。</summary>
    internal static IEnumerable<RelicModel> GetLockedSeriesRelics(IRunState runState)
    {
        if (!TokenSeriesAvailabilityHelper.TryGetState(runState, out var state))
            yield break;

        foreach (var relic in GetCanonicalTokenRelics())
            if (TokenSeriesAvailabilityHelper.TryGetSeriesForRelic(relic, out var series)
                && !state.OpenSeries.Contains(series))
                yield return relic;
    }

    /// <summary>读档不经过填池，只从已恢复的袋中删除未开放系列，保留剩余顺序、已消耗项和玩家持有的遗物。</summary>
    internal static void RemoveLockedSeriesFromLoadedBags(RunState runState)
    {
        foreach (var relic in GetLockedSeriesRelics(runState))
        {
            runState.SharedRelicGrabBag.Remove(relic);
            foreach (var player in runState.Players)
                player.RelicGrabBag.Remove(relic);
        }
    }

    private static IReadOnlyList<RelicModel> GetFallbackCandidates(IRunState? runState, RelicRarity rolledRarity)
    {
        foreach (var rarity in GetRarityFallbackOrder(rolledRarity))
        {
            var candidates = GetAvailableTokenRelicsByRarity(runState, rarity);
            if (candidates.Count > 0)
                return candidates;
        }

        return TokenSeriesAvailabilityHelper.FilterAvailableForRun(runState, GetCanonicalTokenRelics())
            .Where(IsTokenRelicPoolCandidate)
            .Where(relic => !BannedRelicRegistry.IsBanned(
                ReAstralPartyModSettingsManager.GetBannedRelicIds(runState),
                relic))
            .ToList();
    }

    private static IEnumerable<RelicRarity> GetRarityFallbackOrder(RelicRarity rolledRarity)
    {
        yield return rolledRarity;

        foreach (var fallback in new[] { RelicRarity.Uncommon, RelicRarity.Common, RelicRarity.Rare })
            if (fallback != rolledRarity)
                yield return fallback;
    }
}
