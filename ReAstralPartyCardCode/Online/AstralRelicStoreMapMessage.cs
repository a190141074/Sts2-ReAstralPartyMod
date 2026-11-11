// 用途：序列化筹码商店同步消息，使用可靠传输并保留每次等待的完整身份。
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal struct AstralRelicStoreMapMessage : INetMessage, IPacketSerializable
{
    private const int SchemaVersion = 4;
    public AstralRelicStoreSyncPacket Packet { get; private set; }
    public AstralRelicStoreMapMessage(AstralRelicStoreSyncPacket packet) => Packet = packet;
    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    // 地图加载期间也必须处理握手，否则双方会等待缓冲区中尚未派发的消息。
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(SchemaVersion);
        writer.WriteInt((int)Packet.Kind);
        writer.WriteString(Packet.Scope.RunSeed ?? "");
        writer.WriteInt(Packet.Scope.ActIndex);
        writer.WriteInt(Packet.Scope.MapGeneration);
        writer.WriteInt(Packet.Scope.Sequence);
        writer.WriteInt((int)Packet.Scope.Phase);
        writer.WriteInt(Packet.Scope.Col);
        writer.WriteInt(Packet.Scope.Row);
        writer.WriteInt(Packet.Revision);
        writer.WriteString(Packet.Error);
        writer.WriteBool(Packet.CatchUp);
        writer.WriteInt(Packet.HostSequence);
        writer.WriteInt(Packet.HostMapGeneration);
        writer.WriteString(Packet.RunId);
        writer.WriteString(Packet.ClientSessionId);
        writer.WriteBool(Packet.State != null);
        if (Packet.State is not { } state)
            return;
        writer.WriteBool(state.Enabled);
        writer.WriteInt(state.Nodes.Length);
        foreach (var node in state.Nodes.OrderBy(static node => node.ActIndex))
        {
            writer.WriteInt(node.ActIndex);
            writer.WriteInt(node.Col);
            writer.WriteInt(node.Row);
        }
        writer.WriteInt(state.ConsumedActKeys.Length);
        foreach (var key in state.ConsumedActKeys)
            writer.WriteString(key);
        writer.WriteString(state.PlatformsJson);
    }

    public void Deserialize(PacketReader reader)
    {
        if (reader.ReadInt() != SchemaVersion)
            throw new InvalidOperationException("筹码商店同步协议版本不一致，请主客机使用相同版本的 Mod。");
        var kind = (AstralRelicStoreSyncKind)reader.ReadInt();
        var seed = reader.ReadString();
        var act = reader.ReadInt();
        var generation = reader.ReadInt();
        var sequence = reader.ReadInt();
        var phase = (AstralRelicStoreSyncPhase)reader.ReadInt();
        var scope = new AstralRelicStoreSyncScope(seed, act, generation, sequence, phase,
            reader.ReadInt(), reader.ReadInt());
        var revision = reader.ReadInt();
        var error = reader.ReadString();
        var catchUp = reader.ReadBool();
        var hostSequence = reader.ReadInt();
        var hostMapGeneration = reader.ReadInt();
        var runId = reader.ReadString();
        var clientSessionId = reader.ReadString();
        if (!Enum.IsDefined(kind) || !Enum.IsDefined(phase))
            throw new InvalidOperationException("筹码商店同步消息类型无效。");
        AstralRelicStoreSyncState? state = null;
        if (reader.ReadBool())
        {
            var enabled = reader.ReadBool();
            var nodes = new AstralRelicStoreNodeSnapshot[ReadCount(reader)];
            for (var i = 0; i < nodes.Length; i++)
                nodes[i] = new(reader.ReadInt(), reader.ReadInt(), reader.ReadInt());
            var keys = new string[ReadCount(reader)];
            for (var i = 0; i < keys.Length; i++)
                keys[i] = reader.ReadString();
            state = new(enabled, nodes, keys, reader.ReadString());
        }
        Packet = new(kind, scope, revision, state, error, catchUp, hostSequence, hostMapGeneration, runId, clientSessionId);
    }

    private static int ReadCount(PacketReader reader)
    {
        var count = reader.ReadInt();
        if (count is < 0 or > 256)
            throw new InvalidOperationException("筹码商店同步快照长度无效。");
        return count;
    }
}
