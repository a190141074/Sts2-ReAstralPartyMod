// 用途：可靠传输准备房间的显示取景；会话、请求轮次与所有者序号共同隔离旧消息。
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal enum LobbyPortraitCropOperation { Request, Proposal, Snapshot }

internal readonly record struct LobbyPortraitCropEntry(
    ulong PlayerId, string CharacterId, LobbyPortraitCrop Crop, int Revision);

internal struct LobbyPortraitCropMessage : INetMessage, IPacketSerializable
{
    internal const int Schema = 1;
    internal LobbyPortraitCropOperation Operation;
    internal string RoomSession;
    internal string PeerSession;
    internal int RequestRevision;
    internal int Revision;
    internal LobbyPortraitCropEntry[] Entries;
    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(Schema);
        writer.WriteInt((int)Operation);
        writer.WriteString(RoomSession ?? "");
        writer.WriteString(PeerSession ?? "");
        writer.WriteInt(RequestRevision);
        writer.WriteInt(Revision);
        writer.WriteInt(Entries?.Length ?? 0);
        foreach (var entry in Entries ?? [])
        {
            writer.WriteULong(entry.PlayerId);
            writer.WriteString(entry.CharacterId);
            writer.WriteInt(entry.Crop.X);
            writer.WriteInt(entry.Crop.Y);
            writer.WriteInt(entry.Crop.Zoom);
            writer.WriteInt(entry.Revision);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        if (reader.ReadInt() != Schema) throw new InvalidOperationException("取景同步协议版本不一致。");
        Operation = (LobbyPortraitCropOperation)reader.ReadInt();
        RoomSession = reader.ReadString();
        PeerSession = reader.ReadString();
        RequestRevision = reader.ReadInt();
        Revision = reader.ReadInt();
        var count = reader.ReadInt();
        if (!Enum.IsDefined(Operation) || RoomSession.Length > 32 || PeerSession.Length != 32 ||
            RequestRevision <= 0 || Revision < 0 || count is < 0 or > 256)
            throw new InvalidOperationException("取景同步消息头无效。");
        Entries = new LobbyPortraitCropEntry[count];
        for (var index = 0; index < count; index++)
        {
            var id = reader.ReadULong();
            var character = reader.ReadString();
            var crop = new LobbyPortraitCrop(reader.ReadInt(), reader.ReadInt(), reader.ReadInt());
            var revision = reader.ReadInt();
            if (string.IsNullOrWhiteSpace(character) || character.Length > 256 || crop != crop.Normalize() || revision < 0)
                throw new InvalidOperationException("取景同步条目无效。");
            Entries[index] = new(id, character, crop, revision);
        }
    }
}
