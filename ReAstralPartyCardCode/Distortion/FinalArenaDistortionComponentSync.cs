using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Distortion;

internal static class FinalArenaDistortionComponentSync
{
    private static readonly object Gate = new();
    private static INetGameService? _registeredNetService;

    public static void Register(INetGameService? netService = null)
    {
        netService ??= RunManager.Instance?.NetService;
        if (netService == null || netService.Type is NetGameType.None or NetGameType.Singleplayer)
            return;

        lock (Gate)
        {
            if (ReferenceEquals(_registeredNetService, netService))
                return;

            if (_registeredNetService != null)
                _registeredNetService.UnregisterMessageHandler<FinalArenaDistortionComponentMessage>(HandleMessage);

            netService.RegisterMessageHandler<FinalArenaDistortionComponentMessage>(HandleMessage);
            _registeredNetService = netService;
        }
    }

    public static void BroadcastState(RunState runState)
    {
        var netService = _registeredNetService ?? RunManager.Instance?.NetService;
        if (netService == null ||
            netService.Type != NetGameType.Host ||
            !netService.IsConnected)
            return;

        if (!FinalArenaSeriesHelper.TryGetRunDataSnapshot(runState, out var components, out var runData))
            return;

        netService.SendMessage(new FinalArenaDistortionComponentMessage(runState, components, runData));
    }

    private static void HandleMessage(FinalArenaDistortionComponentMessage message, ulong senderId)
    {
        var netService = _registeredNetService ?? RunManager.Instance?.NetService;
        if (netService == null)
            return;

        var hostNetId = LobbyGameplayNetRoleHelper.GetHostNetId(netService);
        if (hostNetId == 0UL || senderId != hostNetId)
        {
            MainFile.Logger.Warn(
                $"[FinalArenaDistortionComponentSync] Rejected non-host payload from {senderId} (expected {hostNetId}).");
            return;
        }

        if (RunManager.Instance?.DebugOnlyGetState() is not RunState runState)
            return;

        _ = ApplyHostStateAsync(runState, message);
    }

    private static async Task ApplyHostStateAsync(
        RunState runState,
        FinalArenaDistortionComponentMessage message)
    {
        try
        {
            await FinalArenaSeriesHelper.WithHumanAiDuelSyncGate(runState, async () =>
            {
                await FinalArenaSeriesHelper.ReconcileSyncedGoldGrantsAsync(
                    runState,
                    message.GetRobberyGoldGrantedPlayerNetIds(),
                    message.GetThreeThousandAstrolabeGoldGrantedPlayerNetIds());
                FinalArenaSeriesHelper.ApplySyncedComponents(
                    runState,
                    message.GetComponents(),
                    message.HumanAiDuelApplied,
                    message.GetHumanAiDuelGrantedPlayerNetIds(),
                    message.GetHumanAiDuelRecordedMindStacks(),
                    message.GetChaosFloodAppliedPlayerNetIds(),
                    message.GetChaosFloodTargetMaxPotionCounts(),
                    message.GetChaosFloodTargetPersonChestCounts(),
                    message.RobberyGoldGranted,
                    message.GetRobberyGoldGrantedPlayerNetIds(),
                    message.ThreeThousandAstrolabeGoldGranted,
                    message.GetThreeThousandAstrolabeGoldGrantedPlayerNetIds(),
                    message.RobberyNextCombatPending,
                    message.MysteriousTreasureInitialized,
                    message.MysteriousTreasureNextCombatPending,
                    message.MysteriousTreasureCombatCounter,
                    message.ArbitrageLastFloor,
                    message.GetArbitrageLastPaidFloorByPlayer(),
                    message.GetUnexpectedWealthTriggerSequences(),
                    message.GlobalPlayerTurnCounter);

                var grantedPlayerNetIds = message.GetHumanAiDuelGrantedPlayerNetIds();
                MainFile.Logger.Info(
                    $"[FinalArenaDistortionComponentSync] Applied host state | components={string.Join(',', message.GetComponents())} human_ai_duel_grants=[{string.Join(',', grantedPlayerNetIds)}].");
                await FinalArenaSeriesHelper.ReconcileSyncedHumanAiDuelAsync(
                    runState,
                    grantedPlayerNetIds,
                    message.GetHumanAiDuelCurrentMindStacks());
                await FinalArenaSeriesHelper.ReconcileSyncedChaosFloodAsync(
                    runState,
                    message.GetChaosFloodAppliedPlayerNetIds(),
                    message.GetChaosFloodTargetMaxPotionCounts(),
                    message.GetChaosFloodTargetPersonChestCounts());
            });
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"[FinalArenaDistortionComponentSync] Failed to apply host state: {ex}");
        }
    }
}

internal struct FinalArenaDistortionComponentMessage : INetMessage, IPacketSerializable
{
    private const int SchemaVersion = 6;

    private List<FinalArenaDistortionComponent> _components;
    private List<ulong> _humanAiDuelGrantedPlayerNetIds;
    private Dictionary<ulong, int> _humanAiDuelRecordedMindStacks;
    private Dictionary<ulong, int> _humanAiDuelCurrentMindStacks;
    private List<ulong> _chaosFloodAppliedPlayerNetIds;
    private Dictionary<ulong, int> _chaosFloodTargetMaxPotionCounts;
    private Dictionary<ulong, int> _chaosFloodTargetPersonChestCounts;
    private List<ulong> _robberyGoldGrantedPlayerNetIds;
    private List<ulong> _threeThousandAstrolabeGoldGrantedPlayerNetIds;
    private Dictionary<ulong, int> _arbitrageLastPaidFloorByPlayer;
    private Dictionary<ulong, int> _unexpectedWealthTriggerSequences;

    public FinalArenaDistortionComponentMessage(
        RunState runState,
        IReadOnlyList<FinalArenaDistortionComponent> components,
        FinalArenaSeriesRunData runData)
    {
        _components = [.. components];
        HumanAiDuelApplied = runData.HumanAiDuelApplied;
        _humanAiDuelGrantedPlayerNetIds = [.. runData.HumanAiDuelGrantedPlayerNetIds];
        _humanAiDuelRecordedMindStacks = new Dictionary<ulong, int>(runData.HumanAiDuelRecordedMindStacks);
        _humanAiDuelCurrentMindStacks = [];
        var grantedPlayerNetIds = _humanAiDuelGrantedPlayerNetIds.ToHashSet();
        foreach (var player in runState.Players)
            if (grantedPlayerNetIds.Contains(player.NetId))
                _humanAiDuelCurrentMindStacks[player.NetId] =
                    Math.Max(0, StunGunMindSyncHelper.GetRecordedMindStacks(player));
        _chaosFloodAppliedPlayerNetIds = [.. runData.ChaosFloodAppliedPlayerNetIds];
        _chaosFloodTargetMaxPotionCounts = new Dictionary<ulong, int>(runData.ChaosFloodTargetMaxPotionCounts);
        _chaosFloodTargetPersonChestCounts = new Dictionary<ulong, int>(runData.ChaosFloodTargetPersonChestCounts);
        RobberyGoldGranted = runData.RobberyGoldGranted;
        _robberyGoldGrantedPlayerNetIds = [.. runData.RobberyGoldGrantedPlayerNetIds];
        ThreeThousandAstrolabeGoldGranted = runData.ThreeThousandAstrolabeGoldGranted;
        _threeThousandAstrolabeGoldGrantedPlayerNetIds = [.. runData.ThreeThousandAstrolabeGoldGrantedPlayerNetIds];
        RobberyNextCombatPending = runData.RobberyNextCombatStunPending;
        MysteriousTreasureInitialized = runData.MysteriousTreasureInitialized;
        MysteriousTreasureNextCombatPending = runData.MysteriousTreasureNextCombatPending;
        MysteriousTreasureCombatCounter = runData.MysteriousTreasureCombatCounter;
        ArbitrageLastFloor = runData.ArbitrageLastFloor;
        _arbitrageLastPaidFloorByPlayer = new Dictionary<ulong, int>(runData.ArbitrageLastPaidFloorByPlayer);
        _unexpectedWealthTriggerSequences = new Dictionary<ulong, int>(runData.UnexpectedWealthTriggerSequences);
        GlobalPlayerTurnCounter = runData.GlobalPlayerTurnCounter;
    }

    public bool HumanAiDuelApplied { get; private set; }
    public bool RobberyGoldGranted { get; private set; }
    public bool ThreeThousandAstrolabeGoldGranted { get; private set; }
    public bool RobberyNextCombatPending { get; private set; }
    public bool MysteriousTreasureInitialized { get; private set; }
    public bool MysteriousTreasureNextCombatPending { get; private set; }
    public int MysteriousTreasureCombatCounter { get; private set; }
    public int ArbitrageLastFloor { get; private set; }
    public int GlobalPlayerTurnCounter { get; private set; }

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => false;

    public IReadOnlyList<FinalArenaDistortionComponent> GetComponents()
    {
        return _components ?? [];
    }

    public IReadOnlyList<ulong> GetHumanAiDuelGrantedPlayerNetIds()
    {
        return _humanAiDuelGrantedPlayerNetIds ?? [];
    }

    public IReadOnlyDictionary<ulong, int> GetHumanAiDuelRecordedMindStacks()
    {
        return _humanAiDuelRecordedMindStacks ?? new Dictionary<ulong, int>();
    }

    public IReadOnlyDictionary<ulong, int> GetHumanAiDuelCurrentMindStacks()
    {
        return _humanAiDuelCurrentMindStacks ?? new Dictionary<ulong, int>();
    }

    public IReadOnlyList<ulong> GetChaosFloodAppliedPlayerNetIds()
    {
        return _chaosFloodAppliedPlayerNetIds ?? [];
    }

    public IReadOnlyList<ulong> GetRobberyGoldGrantedPlayerNetIds()
    {
        return _robberyGoldGrantedPlayerNetIds ?? [];
    }

    public IReadOnlyList<ulong> GetThreeThousandAstrolabeGoldGrantedPlayerNetIds()
    {
        return _threeThousandAstrolabeGoldGrantedPlayerNetIds ?? [];
    }

    public IReadOnlyDictionary<ulong, int> GetArbitrageLastPaidFloorByPlayer()
    {
        return _arbitrageLastPaidFloorByPlayer ?? new Dictionary<ulong, int>();
    }

    public IReadOnlyDictionary<ulong, int> GetUnexpectedWealthTriggerSequences()
    {
        return _unexpectedWealthTriggerSequences ?? new Dictionary<ulong, int>();
    }

    public IReadOnlyDictionary<ulong, int> GetChaosFloodTargetMaxPotionCounts()
    {
        return _chaosFloodTargetMaxPotionCounts ?? new Dictionary<ulong, int>();
    }

    public IReadOnlyDictionary<ulong, int> GetChaosFloodTargetPersonChestCounts()
    {
        return _chaosFloodTargetPersonChestCounts ?? new Dictionary<ulong, int>();
    }

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(SchemaVersion);
        writer.WriteInt((_components ?? []).Count);
        foreach (var component in _components ?? [])
            writer.WriteEnum(component);

        writer.WriteBool(HumanAiDuelApplied);
        writer.WriteInt((_humanAiDuelGrantedPlayerNetIds ?? []).Count);
        foreach (var playerNetId in _humanAiDuelGrantedPlayerNetIds ?? [])
            writer.WriteULong(playerNetId);
        writer.WriteInt((_humanAiDuelRecordedMindStacks ?? []).Count);
        foreach (var entry in (_humanAiDuelRecordedMindStacks ?? new Dictionary<ulong, int>()).OrderBy(entry =>
                     entry.Key))
        {
            writer.WriteULong(entry.Key);
            writer.WriteInt(entry.Value);
        }

        writer.WriteInt((_humanAiDuelCurrentMindStacks ?? []).Count);
        foreach (var entry in (_humanAiDuelCurrentMindStacks ?? new Dictionary<ulong, int>()).OrderBy(
                     entry => entry.Key))
        {
            writer.WriteULong(entry.Key);
            writer.WriteInt(entry.Value);
        }

        writer.WriteInt((_chaosFloodAppliedPlayerNetIds ?? []).Count);
        foreach (var playerNetId in (_chaosFloodAppliedPlayerNetIds ?? []).OrderBy(static netId => netId))
            writer.WriteULong(playerNetId);
        WritePlayerTargets(writer, _chaosFloodTargetMaxPotionCounts);
        WritePlayerTargets(writer, _chaosFloodTargetPersonChestCounts);
        writer.WriteBool(RobberyGoldGranted);
        writer.WriteInt((_robberyGoldGrantedPlayerNetIds ?? []).Count);
        foreach (var id in (_robberyGoldGrantedPlayerNetIds ?? []).OrderBy(static id => id)) writer.WriteULong(id);
        writer.WriteBool(ThreeThousandAstrolabeGoldGranted);
        writer.WriteInt((_threeThousandAstrolabeGoldGrantedPlayerNetIds ?? []).Count);
        foreach (var id in (_threeThousandAstrolabeGoldGrantedPlayerNetIds ?? []).OrderBy(static id => id))
            writer.WriteULong(id);
        writer.WriteBool(RobberyNextCombatPending);
        writer.WriteBool(MysteriousTreasureInitialized);
        writer.WriteBool(MysteriousTreasureNextCombatPending);
        writer.WriteInt(MysteriousTreasureCombatCounter);
        writer.WriteInt(ArbitrageLastFloor);
        WritePlayerTargets(writer, _arbitrageLastPaidFloorByPlayer);
        WritePlayerTargets(writer, _unexpectedWealthTriggerSequences);
        writer.WriteInt(GlobalPlayerTurnCounter);
    }

    public void Deserialize(PacketReader reader)
    {
        var schemaVersion = reader.ReadInt();
        if (schemaVersion != SchemaVersion)
            throw new InvalidOperationException(
                $"{MainFile.ModId} received unsupported Grand Final Arena distortion schema {schemaVersion}.");

        var count = reader.ReadInt();
        _components = new List<FinalArenaDistortionComponent>(Math.Max(0, count));
        for (var i = 0; i < count; i++)
        {
            var component = reader.ReadEnum<FinalArenaDistortionComponent>();
            if (Enum.IsDefined(component))
                _components.Add(component);
        }

        HumanAiDuelApplied = reader.ReadBool();
        var grantedCount = reader.ReadInt();
        _humanAiDuelGrantedPlayerNetIds = new List<ulong>(Math.Max(0, grantedCount));
        for (var i = 0; i < grantedCount; i++)
            _humanAiDuelGrantedPlayerNetIds.Add(reader.ReadULong());

        var recordedMindCount = reader.ReadInt();
        _humanAiDuelRecordedMindStacks = new Dictionary<ulong, int>(Math.Max(0, recordedMindCount));
        for (var i = 0; i < recordedMindCount; i++)
            _humanAiDuelRecordedMindStacks[reader.ReadULong()] = reader.ReadInt();
        var currentMindCount = reader.ReadInt();
        _humanAiDuelCurrentMindStacks = new Dictionary<ulong, int>(Math.Max(0, currentMindCount));
        for (var i = 0; i < currentMindCount; i++)
            _humanAiDuelCurrentMindStacks[reader.ReadULong()] = reader.ReadInt();
        var chaosFloodAppliedCount = reader.ReadInt();
        _chaosFloodAppliedPlayerNetIds = new List<ulong>(Math.Max(0, chaosFloodAppliedCount));
        for (var i = 0; i < chaosFloodAppliedCount; i++)
            _chaosFloodAppliedPlayerNetIds.Add(reader.ReadULong());
        _chaosFloodTargetMaxPotionCounts = ReadPlayerTargets(reader);
        _chaosFloodTargetPersonChestCounts = ReadPlayerTargets(reader);
        RobberyGoldGranted = reader.ReadBool();
        var robberyGrantedCount = reader.ReadInt();
        _robberyGoldGrantedPlayerNetIds = new List<ulong>(Math.Max(0, robberyGrantedCount));
        for (var i = 0; i < robberyGrantedCount; i++) _robberyGoldGrantedPlayerNetIds.Add(reader.ReadULong());
        ThreeThousandAstrolabeGoldGranted = reader.ReadBool();
        var astrolabeGrantedCount = reader.ReadInt();
        _threeThousandAstrolabeGoldGrantedPlayerNetIds = new List<ulong>(Math.Max(0, astrolabeGrantedCount));
        for (var i = 0; i < astrolabeGrantedCount; i++)
            _threeThousandAstrolabeGoldGrantedPlayerNetIds.Add(reader.ReadULong());
        RobberyNextCombatPending = reader.ReadBool();
        MysteriousTreasureInitialized = reader.ReadBool();
        MysteriousTreasureNextCombatPending = reader.ReadBool();
        MysteriousTreasureCombatCounter = reader.ReadInt();
        ArbitrageLastFloor = reader.ReadInt();
        _arbitrageLastPaidFloorByPlayer = ReadPlayerTargets(reader);
        _unexpectedWealthTriggerSequences = ReadPlayerTargets(reader);
        GlobalPlayerTurnCounter = reader.ReadInt();
    }

    private static void WritePlayerTargets(PacketWriter writer, Dictionary<ulong, int>? targets)
    {
        writer.WriteInt((targets ?? []).Count);
        foreach (var entry in (targets ?? []).OrderBy(entry => entry.Key))
        {
            writer.WriteULong(entry.Key);
            writer.WriteInt(entry.Value);
        }
    }

    private static Dictionary<ulong, int> ReadPlayerTargets(PacketReader reader)
    {
        var count = reader.ReadInt();
        var targets = new Dictionary<ulong, int>(Math.Max(0, count));
        for (var i = 0; i < count; i++)
            targets[reader.ReadULong()] = reader.ReadInt();
        return targets;
    }
}
