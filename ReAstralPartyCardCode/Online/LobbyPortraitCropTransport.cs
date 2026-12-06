// 用途：通过可选 Sidecar 通道交换展示取景，未安装 UI 的队友不需要注册本体消息。
// 生命周期：只由当前负责 UI 的房间会话订阅，关闭会话即退订。
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed class LobbyPortraitCropTransport : IDisposable
{
    private readonly ILobbyPortraitCropChannel? _channel;
    private volatile bool _disposed;

    internal LobbyPortraitCropTransport(INetGameService net, Action<LobbyPortraitCropMessage, ulong> receive)
    {
        Action<byte[], ulong> onPayload = (payload, sender) =>
        {
            if (_disposed) return;
            LobbyPortraitCropMessage message;
            try { message = LobbyPortraitCropMessage.Deserialize(payload); }
            catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidDataException)
            {
                MainFile.Logger.Warn($"[LobbyPortraitCrop] 忽略无效展示消息：{exception.Message}");
                return;
            }
            // StableSync 只保证可靠传输，房间快照和展示状态仍必须在 Godot 主线程访问。
            Callable.From(() =>
            {
                if (!_disposed) receive(message, sender);
            }).CallDeferred();
        };
#if ASTRAL_UI_STANDALONE
        _channel = AstralUI.Compat.OptionalPortraitCropChannel.Create(net, onPayload);
#else
        _channel = new LobbyPortraitCropRitsuChannel(net, onPayload);
#endif
    }

    /// <summary>只向 Sidecar 已确认可达的房主发送；未安装前置或 UI 时保留本地显示。</summary>
    internal bool SendToHost(LobbyPortraitCropMessage message, ulong hostId) =>
        !_disposed && _channel?.SendToHost(message.Serialize(), hostId) == true;

    internal bool SendToPeer(LobbyPortraitCropMessage message, ulong peerId) =>
        !_disposed && _channel?.SendToPeer(message.Serialize(), peerId) == true;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _channel?.Dispose();
    }
}
