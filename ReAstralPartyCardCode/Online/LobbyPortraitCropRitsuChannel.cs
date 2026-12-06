// 用途：封装可选 RitsuLib Sidecar，独立 UI 将本文件编译到按需加载的通信适配程序集。
#if !ASTRAL_UI_STANDALONE
using MegaCrit.Sts2.Core.Multiplayer.Game;
using STS2RitsuLib.Networking.Sidecar;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

/// <summary>使用两款模组共用的字节协议，不注册原生消息编号或要求队友安装。</summary>
public sealed class LobbyPortraitCropRitsuChannel : ILobbyPortraitCropChannel
{
    private static readonly RitsuLibSidecarMessageDescriptor<byte[]> Descriptor = new(
        ModuleId: "AstralUI", MessageKey: "lobby_portrait_crop_v1",
        Serialize: static payload => payload, Deserialize: static payload => payload.ToArray(),
        Delivery: RitsuLibSidecarDeliverySemantics.StableSync, Required: false);
    private readonly INetGameService _net;
    private readonly IDisposable _subscription;
    private volatile bool _disposed;

    public LobbyPortraitCropRitsuChannel(INetGameService net, Action<byte[], ulong> receive)
    {
        _net = net;
        _subscription = RitsuLibSidecarTypedMessageRegistry.Subscribe(Descriptor, context =>
        {
            if (!_disposed) receive(context.Message, context.SenderNetId);
        });
    }

    public bool SendToHost(byte[] payload, ulong hostId) =>
        !_disposed && _net.IsConnected && RitsuLibSidecarSessionManager.CanSendToPeer(hostId) &&
        RitsuLibSidecarTypedMessageRegistry.SendToHost(_net, Descriptor, payload);

    public bool SendToPeer(byte[] payload, ulong peerId) =>
        !_disposed && _net.IsConnected && RitsuLibSidecarSessionManager.CanSendToPeer(peerId) &&
        RitsuLibSidecarTypedMessageRegistry.SendToPeer(_net, peerId, Descriptor, payload);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscription.Dispose();
    }
}
#endif
