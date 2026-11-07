// 用途：保留 0.6.87 存档中的旧能力身份，实际增伤由真拳套遗物计算。
using MegaCrit.Sts2.Core.Entities.Powers;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Powers;

/// <summary>旧存档兼容模型；保留注册身份和隐藏显示，不参与伤害结算或维护额外增幅状态。</summary>
public sealed class TrueBoxingGloveAttackBoostPower : AstralPartyPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;

    protected override string ResolveIconPath() =>
        "res://ReAstralPartyMod/images/temp_power/universal_amplification_power.png";
}
