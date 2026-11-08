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
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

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

        RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(static _ => AstralRelicStoreMapSync.Register(), false);
        RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(static _ => AstralRelicStoreMapSync.RegisterForLoadedRun(), false);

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
            AstralRelicStoreMapSync.NotifyStateChanged((RunState)runState);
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
        if (LobbyGameplayNetRoleHelper.GetCurrentRole() is not (LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer))
            throw new InvalidOperationException("只有主机或单机可以选择筹码商店节点。");
        Register();
        var data = Get(runState);
        if (data.StoreNodesByAct.TryGetValue(actIndex, out var previous)
            && previous.Col == coord.col && previous.Row == coord.row)
            return;
        data.StoreNodesByAct[actIndex] = new AstralRelicStoreMapNodeData
        {
            Col = coord.col,
            Row = coord.row
        };
        _runData.Set(runState, data);
        AstralRelicStoreMapSync.NotifyStateChanged(runState);
    }

    internal static void RemoveStoreNode(RunState runState, int actIndex)
    {
        if (LobbyGameplayNetRoleHelper.GetCurrentRole() is not (LobbyGameplayNetRole.Host or LobbyGameplayNetRole.Singleplayer))
            throw new InvalidOperationException("只有主机或单机可以移除筹码商店节点。");
        Register();
        var data = Get(runState);
        if (!data.StoreNodesByAct.Remove(actIndex))
            return;

        _runData.Set(runState, data);
        AstralRelicStoreMapSync.NotifyStateChanged(runState);
    }

    /// <summary>复制当前保存状态供一轮确认使用，不共享可修改的集合。</summary>
    internal static AstralRelicStoreSyncState CaptureSyncState(RunState runState)
    {
        var data = Get(runState);
        return new(ReAstralPartyModSettingsManager.GetEnableStartingAstralRelicStore(runState),
            data.StoreNodesByAct.OrderBy(static pair => pair.Key)
                .Select(static pair => new AstralRelicStoreNodeSnapshot(pair.Key, pair.Value.Col, pair.Value.Row)).ToArray(),
            data.ConsumedActKeys.ToArray());
    }

    /// <summary>客机将已验证的主机快照整体写入原保存槽位，清除主机已删除的旧节点。</summary>
    internal static void ApplySyncState(RunState runState, AstralRelicStoreSyncState state)
    {
        var nodes = new Dictionary<int, AstralRelicStoreMapNodeData>();
        foreach (var node in state.Nodes)
        {
            var coord = new MapCoord { col = node.Col, row = node.Row };
            if (node.ActIndex < 0 || node.ActIndex >= runState.Acts.Count
                || !nodes.TryAdd(node.ActIndex, new() { Col = node.Col, Row = node.Row })
                || (node.ActIndex == runState.CurrentActIndex
                    && !AstralRelicStoreMapHelper.IsValidStoreCoord(runState, coord)))
                throw new InvalidOperationException("主客机筹码商店地图节点不一致，已停止本次房间流程。");
        }
        if (state.ConsumedActKeys.Any(key => !key.StartsWith(runState.Rng.StringSeed + "|act:", StringComparison.Ordinal)))
            throw new InvalidOperationException("筹码商店快照属于其他游戏局。");
        if (!ReAstralPartyModSettingsManager.TryGetRunSnapshot(runState, out var settings))
            throw new InvalidOperationException("筹码商店同步前未建立局内设置快照。");
        var updatedSettings = settings.Clone();
        updatedSettings.EnableStartingAstralRelicStore = state.Enabled;
        ReAstralPartyModSettingsManager.StoreRunSettingsSnapshot(runState, updatedSettings);
        _runData.Set(runState, new AstralRelicStoreRunData
        {
            StoreNodesByAct = nodes,
            ConsumedActKeys = state.ConsumedActKeys.ToList()
        });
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
