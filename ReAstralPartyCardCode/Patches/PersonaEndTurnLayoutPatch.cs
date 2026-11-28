// 用途：仅为已换肤的原生结束回合实例适配布局坐标，不接管状态、输入或回合结算。
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class PersonaEndTurnShownPositionPatch
{
    /// <summary>原生私有只读坐标没有设置入口；仅调整换肤实例的布局锚点，使输入与圆形外观对齐。</summary>
    public static void Postfix(NEndTurnButton __instance, ref Vector2 __result)
    {
        if (PersonaEndTurnSkin.IsApplied(__instance)) __result += PersonaEndTurnSkin.DisplayOffset;
    }
}

public static class PersonaEndTurnHiddenPositionPatch
{
    /// <summary>保留原生隐藏阶段及禁用规则，只让换肤实例在敌方回合保持原版操作区位置。</summary>
    public static void Postfix(NEndTurnButton __instance, ref Vector2 __result)
    {
        if (PersonaEndTurnSkin.IsApplied(__instance))
            __result = __instance.Get(NEndTurnButton.PropertyName.ShowPos).AsVector2();
    }
}
