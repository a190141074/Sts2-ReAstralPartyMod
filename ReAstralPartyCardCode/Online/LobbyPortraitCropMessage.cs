// 用途：定义两款 UI 共用的可选取景消息，不参与本体消息编号或玩法状态。
using System.Text.Json;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal enum LobbyPortraitCropOperation { Request, Proposal, Snapshot }

internal readonly record struct LobbyPortraitCropEntry(
    ulong PlayerId, string CharacterId, LobbyPortraitCrop Crop, int Revision);

internal struct LobbyPortraitCropMessage
{
    internal const int Schema = 1;
    public int Version { get; set; } = Schema;
    public LobbyPortraitCropOperation Operation { get; set; }
    public string RoomSession { get; set; } = "";
    public string PeerSession { get; set; } = "";
    public int RequestRevision { get; set; }
    public int Revision { get; set; }
    public LobbyPortraitCropEntry[] Entries { get; set; } = [];

    public LobbyPortraitCropMessage() { }

    internal readonly byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this);

    /// <summary>按稳定 JSON 协议解码，并在进入房间状态机前检查版本、数量及整型范围。</summary>
    internal static LobbyPortraitCropMessage Deserialize(ReadOnlySpan<byte> payload)
    {
        if (payload.Length > 131072) throw new InvalidDataException("取景同步消息过长。");
        var message = JsonSerializer.Deserialize<LobbyPortraitCropMessage>(payload);
        if (message.Version != Schema || !Enum.IsDefined(message.Operation) ||
            message.RoomSession == null || message.RoomSession.Length > 32 || message.PeerSession?.Length != 32 ||
            message.RequestRevision <= 0 || message.Revision < 0 || message.Entries == null || message.Entries.Length > 256)
            throw new InvalidDataException("取景同步消息头无效。");
        foreach (var entry in message.Entries)
            if (string.IsNullOrWhiteSpace(entry.CharacterId) || entry.CharacterId.Length > 256 ||
                entry.Crop != entry.Crop.Normalize() || entry.Revision < 0)
                throw new InvalidDataException("取景同步条目无效。");
        return message;
    }
}
