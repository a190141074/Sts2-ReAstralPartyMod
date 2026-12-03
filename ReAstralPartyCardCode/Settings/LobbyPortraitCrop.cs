// 用途：以稳定整型刻度描述准备房间的人像取景，不参与玩法状态或游戏存档。
namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal readonly record struct LobbyPortraitCrop(int X, int Y, int Zoom)
{
    internal const int Units = 10000;
    internal static readonly LobbyPortraitCrop Default = new(8333, 5000, Units);

    /// <summary>将本机编辑及本地偏好收敛到显示允许的中心与缩放范围。</summary>
    internal LobbyPortraitCrop Normalize() => new(
        Math.Clamp(X, 0, Units), Math.Clamp(Y, 0, Units), Math.Clamp(Zoom, 3333, 30000));
}
