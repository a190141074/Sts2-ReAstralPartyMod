// 用途：让失血修正只计算数值，把消耗、计数和表现留给本次实际采用的伤害结果。
// 0.115 的 GetDamageResults 是同步方法，作用域不能跨越 await 或持有上一场战斗的结果。
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Compat.Core;

internal sealed class HpLossEffects
{
#if STS2_AT_LEAST_0_115_0
    // 同一击在 BeforeDamageReceived 前后都用 None 计算。只有传给 ApplyDamageResults 的结果才应生效。
    private static readonly ConditionalWeakTable<DamageResult, Action> Pending = new();
    [ThreadStatic] private static HpLossEffects? _current;

    private readonly HpLossEffects? _previous = _current;
    private readonly bool _isPreview;
    private Action? _effects;
    private Dictionary<AbstractModel, int>? _ordinals;

    private HpLossEffects(DamagePreviewTiming timing) => _isPreview = timing != DamagePreviewTiming.None;

    /// <summary>为每次同步计算单独收集副作用，嵌套预览不能污染外层计算。</summary>
    internal static HpLossEffects Begin(DamagePreviewTiming timing) => _current = new HpLossEffects(timing);

    /// <summary>结构体复制后仍共享原始受击结果。未应用的试算随结果一起释放。</summary>
    internal void Attach(DamageResults results)
    {
        if (_effects != null && results.original != null)
            Pending.Add(results.original, _effects);
    }

    /// <summary>无论计算成功还是抛出异常，都恢复上层同步作用域。</summary>
    internal void End() => _current = _previous;

    /// <summary>先移除再执行，防止回调重入时再次提交同一击。</summary>
    internal static void Apply(DamageResults results)
    {
        if (Pending.TryGetValue(results.original, out var effects) && Pending.Remove(results.original))
            effects();
    }
#endif

    /// <summary>正式版只计算一次，沿用原时机。新版预览和未被采用的试算不改变模型状态。</summary>
    internal static void OnApply(Action effect)
    {
#if STS2_AT_LEAST_0_115_0
        if (_current is { _isPreview: false } calculation)
            calculation._effects += effect;
#else
        effect();
#endif
    }

    /// <summary>同次计算可能依次判定召唤物和本体，按原顺序试算序号，只有应用时才写回遗物。</summary>
    internal static int NextOrdinal(AbstractModel model, int committed)
    {
#if STS2_AT_LEAST_0_115_0
        if (_current != null)
        {
            var ordinals = _current._ordinals ??= new(ReferenceEqualityComparer.Instance);
            return ordinals[model] = ordinals.GetValueOrDefault(model, committed) + 1;
        }
#endif
        return committed + 1;
    }
}
