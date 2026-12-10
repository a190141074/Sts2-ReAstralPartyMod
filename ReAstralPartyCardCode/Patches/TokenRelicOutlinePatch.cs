// 用途：原生 NRelic 重载后仅对三档筹码应用品质描边，复用为其他模型时恢复局部颜色。
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

internal static class TokenRelicOutlinePatch
{
    private sealed record OriginalOutline(Color Color);
    private static readonly ConditionalWeakTable<NRelic, OriginalOutline> Originals = new();

    /// <summary>模型绑定后仅设置已适配轮廓的局部调制色；原生首次入树尚未绑定模型时跳过。</summary>
    public static void Postfix(NRelic __instance, RelicModel? ____model)
    {
        if (____model == null || !__instance.IsNodeReady() || !GodotObject.IsInstanceValid(__instance.Outline)) return;
        var outline = __instance.Outline;
        var concealed = false;
        for (var parent = __instance.GetParent(); parent != null; parent = parent.GetParent())
            if (parent is NRelicCollectionEntry entry)
            {
                concealed = entry.ModelVisibility != ModelVisibility.Visible;
                break;
            }
        if (!concealed && outline.Visible && TokenRelicOutlineHelper.TryGetColor(____model, out var color)
            && TokenRelicOutlineHelper.GetOutline(____model) is { } mask && outline.Texture == mask)
        {
            Originals.GetValue(__instance, _ => new OriginalOutline(outline.SelfModulate));
            outline.SelfModulate = color;
        }
        else if (Originals.TryGetValue(__instance, out var original))
        {
            outline.SelfModulate = original.Color;
            Originals.Remove(__instance);
        }
    }
}
