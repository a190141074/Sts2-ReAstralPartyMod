using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool))]
public class PersonBlueWhale : CooldownPersonRelicBase
{
    private const int FateWeakImprintKillGold = 3;
    private const int ExactRoundRewardBase = 6;
    private const int ExactRoundRewardBonusPerRepeat = 2;
    private const int ExactRoundTarget = 6;
    private const int MinNodeValue = 1;
    private const int MaxNodeValue = 10;
    private const int NodeRewardTarget = 6;
    private const decimal NodeRewardStarLight = 6m;

    [SavedProperty] public int AstralParty_PersonBlueWhaleCounter { get; set; } = 1;

    [SavedProperty] public bool AstralParty_PersonBlueWhalePendingCombatStartCard { get; set; }

    [SavedProperty] public int AstralParty_PersonBlueWhaleExactRound6RewardCount { get; set; }

    private Dictionary<ulong, int> _pendingFateGuidanceByRecipientNetId = new();

    [SavedProperty]
    private string AstralParty_PersonBlueWhalePendingFateGuidanceByRecipientNetIdJson
    {
        get => JsonSerializer.Serialize(
            _pendingFateGuidanceByRecipientNetId.ToDictionary(
                entry => entry.Key.ToString(),
                entry => entry.Value,
                StringComparer.Ordinal));
        set => _pendingFateGuidanceByRecipientNetId = DeserializePendingFateGuidanceCounts(value);
    }

    protected override int CounterValue
    {
        get => AstralParty_PersonBlueWhaleCounter;
        set => AstralParty_PersonBlueWhaleCounter = value;
    }

    protected override bool PendingCombatStartCard
    {
        get => AstralParty_PersonBlueWhalePendingCombatStartCard;
        set => AstralParty_PersonBlueWhalePendingCombatStartCard = value;
    }

    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SkillFateWeakMprint>(),
        HoverTipFactory.FromPower<FateWeakImprintPower>(),
        HoverTipFactory.FromPower<BlueWhaleNodePower>(),
        HoverTipFactory.FromPower<EffectsStarlightPower>()
    ];

    public override async Task AfterObtained()
    {
        await base.AfterObtained();
        AstralParty_PersonBlueWhaleExactRound6RewardCount = 0;
        _pendingFateGuidanceByRecipientNetId.Clear();
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature target,
#if STS2_AT_LEAST_0_113_0
        CardModel? source,
#endif
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || Owner == null || Owner.Creature == null)
            return;

        if (target.Side == Owner.Creature.Side)
            return;

        if (!target.HasPower<FateWeakImprintPower>())
            return;

        Flash();
        await PersonMultiplayerEffectHelper.GainGoldDeterministic(FateWeakImprintKillGold, Owner);
    }

    protected override async Task BeforeAdvanceCounterAfterCombatEnd(CombatRoom room)
    {
        if (Owner == null)
            return;

        RecordPendingFateGuidanceFromHand(room.CombatState);

        if (room.CombatState.RoundNumber == ExactRoundTarget)
        {
            // Each exact-turn clear increases future payouts by 2 gold.
            AstralParty_PersonBlueWhaleExactRound6RewardCount++;
            var goldToGain =
                ExactRoundRewardBase
                + (AstralParty_PersonBlueWhaleExactRound6RewardCount - 1) * ExactRoundRewardBonusPerRepeat;
            Flash();
            await PersonMultiplayerEffectHelper.GainGoldDeterministic(goldToGain, Owner);
        }
    }

    protected override async Task GrantCooldownCard()
    {
        if (Owner?.Creature?.CombatState == null)
            return;

        Flash();
        var card = Owner.Creature.CombatState.CreateCard(ModelDb.Card<SkillFateWeakMprint>(), Owner);
        await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(card, true);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();

        if (Owner?.Creature == null)
            return;

        await PowerCmd.SetAmount<BlueWhaleNodePower>(Owner.Creature, MinNodeValue, Owner.Creature, null);

        if (Owner.Creature.CombatState == null || _pendingFateGuidanceByRecipientNetId.Count == 0)
            return;

        var pendingEntries = _pendingFateGuidanceByRecipientNetId
            .Where(entry => entry.Value > 0)
            .OrderBy(entry => entry.Key)
            .ToList();
        if (pendingEntries.Count == 0)
            return;

        foreach (var entry in pendingEntries)
        {
            var recipient = Owner.Creature.CombatState.Players.FirstOrDefault(player => player.NetId == entry.Key);
            if (recipient == null)
                continue;

            await FateGuidanceCompatibilityHelper.GrantFateGuidanceAsync(
                this,
                recipient,
                entry.Value,
                false);
            _pendingFateGuidanceByRecipientNetId[entry.Key] = 0;
        }

        RemoveZeroPendingFateGuidanceEntries();
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner?.Creature == null || player != Owner)
            return;

        var nextNode = NodePowerRollHelper.RollNodeValue(
            player,
            this,
            nameof(BlueWhaleNodePower),
            MinNodeValue,
            MaxNodeValue);
        if ((int)Owner.Creature.GetPowerAmount<BlueWhaleNodePower>() != nextNode)
            await PowerCmd.SetAmount<BlueWhaleNodePower>(Owner.Creature, nextNode, Owner.Creature, null);

        if (nextNode != NodeRewardTarget)
            return;

        Flash();
        await PowerCmd.Apply<EffectsStarlightPower>(Owner.Creature, NodeRewardStarLight, Owner.Creature, null, false);
    }

    internal void AddPendingFateGuidanceForRecipient(Player recipient, int amount)
    {
        if (recipient == null || amount <= 0)
            return;

        _pendingFateGuidanceByRecipientNetId.TryGetValue(recipient.NetId, out var existingAmount);
        _pendingFateGuidanceByRecipientNetId[recipient.NetId] = existingAmount + amount;
    }

    private void RecordPendingFateGuidanceFromHand(CombatState combatState)
    {
        if (Owner == null)
            return;

        foreach (var player in combatState.Players)
        {
            var count = player.PlayerCombatState?.Hand?.Cards
                            .OfType<SkillFateGuidance>()
                            .Count(card => card.AstralParty_FateGuidanceSourceBlueWhalePlayerNetId == Owner.NetId)
                        ?? 0;
            if (count <= 0)
                continue;

            AddPendingFateGuidanceForRecipient(player, count);
        }

        RemoveZeroPendingFateGuidanceEntries();
    }

    private void RemoveZeroPendingFateGuidanceEntries()
    {
        foreach (var key in _pendingFateGuidanceByRecipientNetId
                     .Where(entry => entry.Value <= 0)
                     .Select(entry => entry.Key)
                     .ToList())
            _pendingFateGuidanceByRecipientNetId.Remove(key);
    }

    private static Dictionary<ulong, int> DeserializePendingFateGuidanceCounts(string value)
    {
        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, int>>(value)
                      ?? new Dictionary<string, int>(StringComparer.Ordinal);
            return raw
                .Select(entry => (Success: ulong.TryParse(entry.Key, out var netId), NetId: netId, entry.Value))
                .Where(entry => entry.Success && entry.Value > 0)
                .ToDictionary(entry => entry.NetId, entry => entry.Value);
        }
        catch
        {
            return new Dictionary<ulong, int>();
        }
    }
}
