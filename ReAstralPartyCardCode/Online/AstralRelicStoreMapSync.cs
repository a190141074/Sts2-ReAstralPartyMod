using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal static class AstralRelicStoreMapSync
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
                _registeredNetService.UnregisterMessageHandler<AstralRelicStoreMapMessage>(HandleMessage);

            netService.RegisterMessageHandler<AstralRelicStoreMapMessage>(HandleMessage);
            _registeredNetService = netService;
        }

        MainFile.Logger.Info("[AstralRelicStoreMapSync] Registered host map-node handler.");
    }

    public static void BroadcastNode(RunState runState, int actIndex, MapCoord coord)
    {
        var netService = _registeredNetService ?? RunManager.Instance?.NetService;
        if (netService == null || netService.Type != NetGameType.Host || !netService.IsConnected)
            return;

        netService.SendMessage(new AstralRelicStoreMapMessage(
            runState.Rng.StringSeed,
            actIndex,
            coord.col,
            coord.row));
        MainFile.Logger.Info(
            $"[AstralRelicStoreMapSync] Host broadcast node | actIndex={actIndex} | coord=({coord.col},{coord.row})");
    }

    private static void HandleMessage(AstralRelicStoreMapMessage message, ulong senderId)
    {
        var netService = _registeredNetService ?? RunManager.Instance?.NetService;
        if (netService == null)
            return;

        var expectedHost = LobbyGameplayNetRoleHelper.GetHostNetId(netService);
        if (expectedHost == 0UL || senderId != expectedHost)
        {
            MainFile.Logger.Warn(
                $"[AstralRelicStoreMapSync] Rejected map node from non-host | sender={senderId} expectedHost={expectedHost}");
            return;
        }

        if (RunManager.Instance?.DebugOnlyGetState() is not RunState runState
            || !string.Equals(runState.Rng.StringSeed, message.RunSeed, StringComparison.Ordinal))
            return;

        AstralRelicStore.SetStoreNode(
            runState,
            message.ActIndex,
            new MapCoord { col = message.Col, row = message.Row });
        MainFile.Logger.Info(
            $"[AstralRelicStoreMapSync] Client applied host node | actIndex={message.ActIndex} | coord=({message.Col},{message.Row})");
    }
}

internal struct AstralRelicStoreMapMessage : INetMessage, IPacketSerializable
{
    private const int SchemaVersion = 1;

    public AstralRelicStoreMapMessage(string runSeed, int actIndex, int col, int row)
    {
        RunSeed = runSeed;
        ActIndex = actIndex;
        Col = col;
        Row = row;
    }

    public string RunSeed { get; private set; }
    public int ActIndex { get; private set; }
    public int Col { get; private set; }
    public int Row { get; private set; }

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(SchemaVersion);
        writer.WriteString(RunSeed ?? string.Empty);
        writer.WriteInt(ActIndex);
        writer.WriteInt(Col);
        writer.WriteInt(Row);
    }

    public void Deserialize(PacketReader reader)
    {
        var version = reader.ReadInt();
        if (version != SchemaVersion)
            throw new InvalidOperationException(
                $"{MainFile.ModId} received unsupported Astral Relic Store map schema {version}.");

        RunSeed = reader.ReadString();
        ActIndex = reader.ReadInt();
        Col = reader.ReadInt();
        Row = reader.ReadInt();
    }
}
