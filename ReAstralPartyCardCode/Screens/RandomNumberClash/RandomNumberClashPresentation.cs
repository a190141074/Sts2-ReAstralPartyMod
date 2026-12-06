// 用途：在战斗界面中上方播放纯本机拼点，不依赖卡牌节点或改变随机结果与联机上下文。
using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

internal static class RandomNumberClashPresentation
{
    /// <summary>在战斗界面中上方展示确定数值并等待结束；退出战斗时由脱树唤醒，原结算继续。</summary>
    public static Task Show(int value, int minimumDigits = 2) => ShowCore(value, minimumDigits, false, false);

    /// <summary>显式播放保留备用的特殊拼点；普通卡牌入口不会自动调用。</summary>
    public static Task ShowSpecial(int value, int minimumDigits = 2, int? maximumValue = null) =>
        ShowCore(value, minimumDigits, true, maximumValue == value);

    private static async Task ShowCore(int value, int minimumDigits, bool specialEffects, bool isMaximum)
    {
        if (TestMode.IsOn) return;
        RandomNumberClashVfx? vfx = null;
        try
        {
            var container = NCombatRoom.Instance?.CombatVfxContainer;
            if (!GodotObject.IsInstanceValid(container) || !container!.IsInsideTree() ||
                container.IsQueuedForDeletion()) return;
            vfx = specialEffects
                ? new RandomNumberClashVfx(value, minimumDigits, isMaximum)
                : new RandomNumberClashVfx(value, minimumDigits);
            vfx.Size = NCard.defaultSize;
            // 使用视口中上方的固定落点，卡牌离开牌堆或展示节点回收都不影响播放。
            vfx.Position = container.GetGlobalTransformWithCanvas().AffineInverse() *
                (container.GetViewportRect().Size * new Vector2(0.5f, 0.24f) -
                 new Vector2(NCard.defaultSize.X * 0.5f, 0));
            container.AddChildSafely(vfx);
            await vfx.Completion;
        }
        catch (Exception exception)
        {
            Log.Warn($"[{MainFile.ModId}] 随机数拼点展示失败，继续原卡牌结算。\n{exception}");
        }
        finally
        {
            // 每次播放独立清理，避免战斗容器中残留数字或影响后续出牌。
            if (GodotObject.IsInstanceValid(vfx) && !vfx!.IsQueuedForDeletion())
                vfx.QueueFree();
        }
    }
}
