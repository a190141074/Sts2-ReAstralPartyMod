// 用途：定义展示通信边界，让基础 UI 在缺少可选通信库时仍可正常加载。
namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

/// <summary>可选取景字节通道；发送未成功入队时返回 false，由房间状态机决定重试。</summary>
public interface ILobbyPortraitCropChannel : IDisposable
{
    bool SendToHost(byte[] payload, ulong hostId);
    bool SendToPeer(byte[] payload, ulong peerId);
}
