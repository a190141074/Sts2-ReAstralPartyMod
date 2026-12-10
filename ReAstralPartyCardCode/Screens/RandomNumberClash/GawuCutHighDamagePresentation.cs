// 用途：只在嘎呜切拼点达到20时播放原版全屏演出；展示不读取随机流或修改联机状态。
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

internal static class GawuCutHighDamagePresentation
{
    internal static bool ShouldPlay(int value) => value >= 20;

    /// <summary>正常拼点结束后按同一次结果播放演出；退出战斗或资源失败时结束等待，原伤害继续。</summary>
    public static async Task Show(int value)
    {
        if (!ShouldPlay(value) || TestMode.IsOn) return;
        GawuCutHighDamageVfx? vfx = null;
        try
        {
            var container = NCombatRoom.Instance?.CombatVfxContainer;
            if (!GodotObject.IsInstanceValid(container) || !container!.IsInsideTree() ||
                container.IsQueuedForDeletion()) return;
            vfx = new GawuCutHighDamageVfx();
            container.AddChildSafely(vfx);
            await vfx.Completion;
        }
        catch (Exception exception)
        {
            Log.Warn($"[{MainFile.ModId}] 嘎呜切高伤害演出失败，继续原卡牌结算。\n{exception}");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(vfx) && !vfx!.IsQueuedForDeletion())
                vfx.QueueFree();
        }
    }
}
