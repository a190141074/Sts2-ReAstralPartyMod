// 用途：在准备房间实际进入时确定展示所有者，不在初始化阶段缓存模组加载状态。
#if ASTRAL_UI_STANDALONE
using AstralUI.Scripts;
#else
using STS2RitsuLib.Compat;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal static class LobbyCharacterRuntime
{
    private const string HostModId = "ReAstralPartyMod";

    /// <summary>原模组始终保留功能；独立 UI 只在原模组未成功加载时接管准备房间。</summary>
    internal static bool ShouldAttach => MainFile.ModId == HostModId ||
#if ASTRAL_UI_STANDALONE
        !AstralUiNativeRuntime.IsModLoaded(HostModId);
#else
        !RitsuModManager.IsModLoaded(HostModId);
#endif
}
