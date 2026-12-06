// 用途：适配两个受支持版本的阻塞屏枚举，确保裁切操作不穿透暂停或其他上层界面。
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
#if !STS2_AT_LEAST_0_114_0
using HarmonyLib;
using System.Reflection;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal static class LobbyCharacterInput
{
#if !STS2_AT_LEAST_0_114_0
    // 0.111.1 的真实 NHotkeyManager 用此字典记录阻塞屏，尚未公开 BlockingScreens。
    private static readonly FieldInfo BlockingScreensField = AccessTools.Field(typeof(NHotkeyManager), "_blockingScreens");
#endif

    /// <summary>仅观察仍在树内且可见的阻塞屏，不改写原生输入栈。</summary>
    internal static bool HasVisibleBlockingScreen()
    {
        var manager = NHotkeyManager.Instance;
        if (!GodotObject.IsInstanceValid(manager)) return false;
#if STS2_AT_LEAST_0_114_0
        var screens = manager!.BlockingScreens;
#else
        var screens = (BlockingScreensField.GetValue(manager) as Dictionary<Node, Action>)?.Keys;
#endif
        return screens?.Any(node => GodotObject.IsInstanceValid(node) && node.IsInsideTree() &&
            (node is not CanvasItem canvas || canvas.IsVisibleInTree())) == true;
    }
}
