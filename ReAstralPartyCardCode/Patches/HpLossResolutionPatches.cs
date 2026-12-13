// 用途：在 0.115 的同步伤害试算与实际应用之间传递本模组的失血副作用，不替换原生伤害算法。
#if STS2_AT_LEAST_0_115_0
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ReAstralPartyMod.ReAstralPartyCardCode.Compat.Core;
using STS2RitsuLib.Patching.Models;
using NativeCreatureCmd = MegaCrit.Sts2.Core.Commands.CreatureCmd;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

internal sealed class HpLossCalculationPatch : IPatchMethod
{
    public static string PatchId => "astral_hp_loss_calculation";
    public static bool IsCritical => true;
    public static string Description => "按单次伤害计算隔离失血修正的副作用。";
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NativeCreatureCmd), "GetDamageResults",
            [typeof(IRunState), typeof(ICombatState), typeof(Creature), typeof(decimal), typeof(ValueProp),
                typeof(Creature), typeof(CardModel), typeof(DamagePreviewTiming)])
    ];

    public static void Prefix(DamagePreviewTiming timing, out HpLossEffects __state) =>
        __state = HpLossEffects.Begin(timing);

    public static void Postfix(DamageResults __result, HpLossEffects? __state) => __state?.Attach(__result);

    public static void Finalizer(HpLossEffects? __state) => __state?.End();
}

internal sealed class HpLossApplicationPatch : IPatchMethod
{
    public static string PatchId => "astral_hp_loss_application";
    public static bool IsCritical => true;
    public static string Description => "在原生扣血和修正后回调之前提交实际采用的失血副作用。";
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NativeCreatureCmd), "ApplyDamageResults",
            [typeof(IRunState), typeof(ICombatState), typeof(DamageResults)])
    ];

    public static void Prefix(DamageResults results) => HpLossEffects.Apply(results);
}
#endif
