using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib;
using STS2RitsuLib.RunData;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Events;

[RegisterActEvent(typeof(Overgrowth))]
[RegisterActEvent(typeof(Hive))]
[RegisterActEvent(typeof(Underdocks))]
[RegisterActEvent(typeof(Glory))]
public sealed class AstralRelicStore : AstralPartyEventModel
{
    private const decimal MinimumGoldRequiredPerPlayer = 120m;
    private const decimal BluePackCost = 60m;
    private const decimal PurplePackCost = 120m;
    private const decimal GoldPackCost = 180m;
    private const decimal InitialPointCost = 1m;
    private const string RunDataKey = "astral_relic_store";
    private static RunSavedData<AstralRelicStoreRunData> _runData = null!;
    private static bool _registered;

    public static void Register()
    {
        if (_registered)
            return;

        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
        {
            _runData = RitsuLibFramework.GetRunSavedDataStore(MainFile.ModId).Register(
                RunDataKey,
                static () => new AstralRelicStoreRunData(),
                new RunSavedDataOptions { WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });
        }

        RitsuLibFramework.SubscribeLifecycle<MapGeneratedEvent>(static evt =>
        {
            AstralRelicStoreMapHelper.ModifyGeneratedMap(evt.RunState, evt.Map, evt.ActIndex);
        }, false);

        _registered = true;
    }

    public override bool IsAllowed(IRunState runState)
    {
        return !HasBeenConsumedThisAct(runState)
               && runState.Players.All(player => player.Gold >= MinimumGoldRequiredPerPlayer);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        MarkConsumedForCurrentAct();
        MainFile.Logger.Info(
            $"AstralRelicStore GenerateInitialOptions | owner={Owner?.NetId.ToString() ?? "null"} | gold={Owner?.Gold.ToString() ?? "null"}");

        return [new EventOption(this, OpenStorefront, InitialOptionKey("FOUND_ONE_GOLD"))];
    }

    private async Task OpenStorefront()
    {
        ArgumentNullException.ThrowIfNull(Owner);
        var owner = Owner;

        MainFile.Logger.Info(
            $"AstralRelicStore OpenStorefront begin | owner={owner.NetId} | gold_before={owner.Gold}");

        await PersonMultiplayerEffectHelper.GainGoldDeterministic(1m, owner);

        MainFile.Logger.Info(
            $"AstralRelicStore OpenStorefront success | owner={owner.NetId} | gold_after={owner.Gold}");

        SetEventState(PageDescription("STOREFRONT"), CreateStorefrontOptions());
    }

    private IReadOnlyList<EventOption> CreateStorefrontOptions()
    {
        return
        [
            CreatePurchaseOption<PackRandomTokenBlue>(BluePackCost, BuyBluePack, "BLUE_PACK"),
            CreatePurchaseOption<PackRandomTokenPurple>(PurplePackCost, BuyPurplePack, "PURPLE_PACK"),
            CreatePurchaseOption<PackRandomTokenGold>(GoldPackCost, BuyGoldPack, "GOLD_PACK"),
            CreatePurchaseOption<TokenGoldInitialPoint>(InitialPointCost, BuyInitialPoint, "INITIAL_POINT")
        ];
    }

    private EventOption CreatePurchaseOption<TRelic>(decimal cost, Func<Task> onChosen, string optionKey)
        where TRelic : RelicModel
    {
        var canAfford = Owner != null && Owner.Gold >= cost;

        MainFile.Logger.Info(
            $"AstralRelicStore CreatePurchaseOption | relic={typeof(TRelic).Name} | cost={cost} | option={optionKey} | can_afford={canAfford}");

        return new EventOption(this, canAfford ? onChosen : null, ModOptionKey("STOREFRONT", optionKey));
    }

    private Task BuyBluePack()
    {
        return CompletePurchase<PackRandomTokenBlue>(BluePackCost, "BLUE_PACK_FINISH");
    }

    private Task BuyGoldPack()
    {
        return CompletePurchase<PackRandomTokenGold>(GoldPackCost, "GOLD_PACK_FINISH");
    }

    private Task BuyPurplePack()
    {
        return CompletePurchase<PackRandomTokenPurple>(PurplePackCost, "PURPLE_PACK_FINISH");
    }

    private Task BuyInitialPoint()
    {
        return CompletePurchase<TokenGoldInitialPoint>(InitialPointCost, "INITIAL_POINT_FINISH");
    }

    private async Task CompletePurchase<TRelic>(decimal goldCost, string finishPageName)
        where TRelic : RelicModel
    {
        ArgumentNullException.ThrowIfNull(Owner);
        var owner = Owner;

        MainFile.Logger.Info(
            $"AstralRelicStore CompletePurchase begin | owner={owner.NetId} | relic={typeof(TRelic).Name} | gold_before={owner.Gold} | cost={goldCost}");

        if (owner.Gold < goldCost)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore CompletePurchase insufficient gold | owner={owner.NetId} | relic={typeof(TRelic).Name} | gold_before={owner.Gold} | cost={goldCost}");
            SetEventState(PageDescription("STOREFRONT"), CreateStorefrontOptions());
            return;
        }

        await PersonMultiplayerEffectHelper.LoseGoldDeterministic(goldCost, owner, GoldLossType.Spent);
        await GrantStorePurchase(owner, ModelDb.Relic<TRelic>());
        MainFile.Logger.Info(
            $"AstralRelicStore CompletePurchase success | owner={owner.NetId} | relic={typeof(TRelic).Name} | gold_after={owner.Gold}");
        SetEventFinished(PageDescription(finishPageName));
    }

    private static async Task GrantStorePurchase(Player owner, RelicModel relic)
    {
        var canonicalRelic = relic.CanonicalInstance ?? relic;
        if (PersonMultiplayerEffectHelper.IsRelicBannedForOwner(owner, canonicalRelic))
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore skipped banned store relic '{canonicalRelic.Id.Entry}' for player {owner.NetId}.");
            return;
        }

        if (canonicalRelic.Id == ModelDb.GetId<TokenGoldInitialPoint>())
        {
            if (owner.GetRelic<TokenGoldInitialPoint>() != null)
                await ObtainDuplicateInitialPointFallbackAsReward(owner);
            else
                await PersonMultiplayerEffectHelper.ObtainRelicDeterministic(owner, canonicalRelic);

            return;
        }

        await RewardsCmd.OfferCustom(owner, [new RelicReward(canonicalRelic.ToMutable(), owner)]);
    }

    private static async Task<RelicModel> ObtainDuplicateInitialPointFallbackAsReward(Player owner)
    {
        var eternalStarlight = owner.GetRelic<TokenEternalStarlight>();
        if (eternalStarlight == null)
            eternalStarlight =
                await PersonMultiplayerEffectHelper.ObtainRelicDeterministic(owner,
                        ModelDb.Relic<TokenEternalStarlight>())
                    as TokenEternalStarlight
                ?? owner.GetRelic<TokenEternalStarlight>();

        if (eternalStarlight != null)
        {
            await CardGainAttribution.RunWithSource(null, () =>
            {
                eternalStarlight.AddStacks(3);
                return Task.CompletedTask;
            });
            return eternalStarlight;
        }

        return owner.GetRelic<TokenGoldInitialPoint>()!;
    }

    internal static bool HasBeenConsumedThisAct(IRunState? runState)
    {
        if (runState == null)
            return false;

        Register();
        return Get(runState).ConsumedActKeys.Contains(GetCurrentActConsumptionKey(runState));
    }

    internal static void MarkConsumedForCurrentAct(IRunState? runState)
    {
        if (runState == null)
            return;

        Register();
        var data = Get(runState);
        var key = GetCurrentActConsumptionKey(runState);
        if (!data.ConsumedActKeys.Contains(key))
        {
            data.ConsumedActKeys.Add(key);
            _runData.Set((RunState)runState, data);
        }
    }

    private void MarkConsumedForCurrentAct()
    {
        MarkConsumedForCurrentAct(Owner?.RunState);
    }

    private static string GetCurrentActConsumptionKey(IRunState runState)
    {
        return $"{runState.Rng.StringSeed}|act:{runState.CurrentActIndex}";
    }

    private static AstralRelicStoreRunData Get(IRunState runState)
    {
        Register();
        var data = _runData.TryGet((RunState)runState, out var saved) && saved != null
            ? saved
            : new AstralRelicStoreRunData();
        return data;
    }

    internal static bool TryGetStoreNode(RunState runState, int actIndex, out MapCoord coord)
    {
        Register();
        if (_runData.TryGet(runState, out var data)
            && data != null
            && data.StoreNodesByAct.TryGetValue(actIndex, out var saved)
            && saved != null)
        {
            coord = new MapCoord { col = saved.Col, row = saved.Row };
            return true;
        }

        coord = default;
        return false;
    }

    internal static void SetStoreNode(RunState runState, int actIndex, MapCoord coord)
    {
        Register();
        var data = Get(runState);
        data.StoreNodesByAct[actIndex] = new AstralRelicStoreMapNodeData
        {
            Col = coord.col,
            Row = coord.row
        };
        _runData.Set(runState, data);
    }

    internal static void RemoveStoreNode(RunState runState, int actIndex)
    {
        Register();
        var data = Get(runState);
        if (!data.StoreNodesByAct.Remove(actIndex))
            return;

        _runData.Set(runState, data);
    }
}

public sealed class AstralRelicStoreRunData
{
    public List<string> ConsumedActKeys { get; set; } = [];
    public Dictionary<int, AstralRelicStoreMapNodeData> StoreNodesByAct { get; set; } = [];
}

public sealed class AstralRelicStoreMapNodeData
{
    public int Col { get; set; }
    public int Row { get; set; }
}
