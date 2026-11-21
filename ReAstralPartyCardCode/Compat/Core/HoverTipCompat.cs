using MegaCrit.Sts2.Core.HoverTips;
#if STS2_AT_LEAST_0_113_0
using System.Reflection;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Compat.Core;

/// <summary>
/// 保留原生悬停提示的标识及实例化语义，兼容 0.113 移除公开赋值入口后的结构体布局。
/// </summary>
internal static class HoverTipCompat
{
#if STS2_AT_LEAST_0_113_0
    private static readonly FieldInfo IdField = ResolveField("<Id>k__BackingField");
    private static readonly FieldInfo IsInstancedField = ResolveField("<IsInstanced>k__BackingField");

    private static FieldInfo ResolveField(string name)
    {
        return typeof(HoverTip).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
               ?? throw new MissingFieldException(typeof(HoverTip).FullName, name);
    }
#endif

    /// <summary>
    /// 返回携带指定标识和去重规则的提示副本，不改动标题、正文或图标。
    /// </summary>
    public static HoverTip WithIdentity(HoverTip tip, string id, bool isInstanced = true)
    {
#if STS2_AT_LEAST_0_113_0
        // 与 RitsuLib 的兼容入口一致，必须修改同一个盒装副本再拆箱，不能写入临时盒装值。
        object boxed = tip;
        IdField.SetValue(boxed, id);
        IsInstancedField.SetValue(boxed, isInstanced);
        return (HoverTip)boxed;
#else
        tip.Id = id;
        tip.IsInstanced = isInstanced;
        return tip;
#endif
    }
}
