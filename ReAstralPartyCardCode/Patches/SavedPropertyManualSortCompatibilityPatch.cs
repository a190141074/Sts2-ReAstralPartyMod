// 用途：协调 RitsuLib 主菜单显式排序与本 Mod 的字段表冻结，禁止会话开始后重编号。
// 前置排序方法同步执行；只在入口许可且原方法成功返回后更新冻结快照。
using STS2RitsuLib.Patching.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class SavedPropertyManualSortCompatibilityPatch : IPatchMethod
{
    public static string PatchId => "saved_property_manual_sort_compatibility";
    public static bool IsCritical => true;
    public static string Description => "Coordinate pre-session manual saved-property sorting with frozen network IDs";
    public static ModPatchTarget[] GetTargets() =>
    [
        new(SavedPropertyNetIdTable.RitsuInjectionPatchType, "RebuildDeterministicNetIdTableForSettings")
    ];

    /// <summary>局、大厅、连接或已有字段表异常都会阻止原方法重编号，初始化前无需更新快照。</summary>
    public static bool Prefix(ref bool __result, out bool __state)
    {
        __result = false;
        return SavedPropertyCacheBootstrap.TryBeginManualSort(out __state);
    }

    /// <summary>原方法成功后验证排序结果；失败时保留编码拦截，并向前置返回未完成。</summary>
    public static void Postfix(bool __state, ref bool __result)
    {
        if (__state && __result)
            __result = SavedPropertyCacheBootstrap.CompleteManualSort();
    }
}
