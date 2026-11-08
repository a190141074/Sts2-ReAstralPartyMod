// 用途：适配 v0.107.1 的原生持久化字段编号表，更新位宽并检查初始化后的映射不再变化。
// 此版本没有公开的完整表重建 API；私有成员适配限定在本文件，不修改 RitsuLib 的设置或发布包。
using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop;

namespace ReAstralPartyMod;

internal static class SavedPropertyNetIdTable
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static Type RitsuInjectionPatchType => typeof(ModTypeDiscoveryHub).Assembly.GetType(
        "STS2RitsuLib.Interop.Patches.SavedPropertiesTypeCacheInjectionPatch", true)!;

    /// <summary>仅在启动阶段调用；沿用 RitsuLib 已实际启用的排序规则，并按完整表重新计算位宽。</summary>
    internal static SavedPropertyNetIdSnapshot FinalizeTable()
    {
        var names = GetNames();
        var reverse = GetReverseMap();
        var sort = UsesDeterministicSort();
        var finalNames = names.ToArray();
        if (finalNames.Distinct(StringComparer.Ordinal).Count() != finalNames.Length ||
            reverse.Count != finalNames.Length || finalNames.Any(name => !reverse.ContainsKey(name)))
            throw new InvalidOperationException("原生持久化字段正反向表的名称集合不一致，不能安全重建编号。");

        if (sort)
            Array.Sort(finalNames, StringComparer.Ordinal);
        names.Clear();
        names.AddRange(finalNames);
        reverse.Clear();
        for (var index = 0; index < finalNames.Length; index++)
            reverse.Add(finalNames[index], index);

        var bits = ComputeBitSize(finalNames.Length);
        var setter = typeof(SavedPropertiesTypeCache).GetProperty(nameof(SavedPropertiesTypeCache.NetIdBitSize), Static)
            ?.GetSetMethod(true) ?? throw new InvalidOperationException("当前运行时缺少持久化字段位宽设置入口。");
        setter.Invoke(null, [bits]);
        var snapshot = new SavedPropertyNetIdSnapshot(Array.AsReadOnly(finalNames), bits, sort,
            ComputeFingerprint(finalNames, bits));
        AssertUnchanged(snapshot);
        return snapshot;
    }

    /// <summary>逐项检查实际正反向编号及位宽，包含数量不变但编号被重排的情况，不推进随机流。</summary>
    internal static void AssertUnchanged(SavedPropertyNetIdSnapshot snapshot)
    {
        var names = GetNames();
        var reverse = GetReverseMap();
        if (names.Count != snapshot.Names.Count || reverse.Count != snapshot.Names.Count ||
            SavedPropertiesTypeCache.NetIdBitSize != snapshot.BitSize)
            throw new InvalidOperationException(
                $"冻结后的持久化字段表发生变化：names={names.Count}/{snapshot.Names.Count}, reverse={reverse.Count}, bits={SavedPropertiesTypeCache.NetIdBitSize}/{snapshot.BitSize}。");

        for (var index = 0; index < names.Count; index++)
        {
            var expected = snapshot.Names[index];
            if (!string.Equals(names[index], expected, StringComparison.Ordinal) ||
                !reverse.TryGetValue(expected, out var actual) || actual != index)
                throw new InvalidOperationException($"冻结后的持久化字段编号发生变化：id={index}, expected={expected}, actual={names[index]}。");
        }
    }

    /// <summary>仅接受原字段集合的 Ordinal 排序；新增、删除、错误逆表或位宽变化仍视为失败。</summary>
    internal static SavedPropertyNetIdSnapshot CaptureAfterManualSort(SavedPropertyNetIdSnapshot previous)
    {
        if (!UsesDeterministicSort())
            throw new InvalidOperationException("RitsuLib 尚未完成手动字段排序，不能更新冻结表。");
        var expected = previous.Names.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var snapshot = new SavedPropertyNetIdSnapshot(Array.AsReadOnly(expected), previous.BitSize, true,
            ComputeFingerprint(expected, previous.BitSize));
        AssertUnchanged(snapshot);
        return snapshot;
    }

    internal static int GetPropertyNameCount() => GetNames().Count;

    internal static int ComputeBitSize(int count) => count <= 1 ? 0 : BitOperations.Log2((uint)(count - 1)) + 1;

    private static List<string> GetNames() => (List<string>?)typeof(SavedPropertiesTypeCache)
        .GetField("_netIdToPropertyNameMap", Static)?.GetValue(null)
        ?? throw new InvalidOperationException("当前运行时缺少持久化字段编号到名称表。");

    private static Dictionary<string, int> GetReverseMap() => (Dictionary<string, int>?)typeof(SavedPropertiesTypeCache)
        .GetField("_propertyNameToNetIdMap", Static)?.GetValue(null)
        ?? throw new InvalidOperationException("当前运行时缺少持久化字段名称到编号表。");

    private static bool UsesDeterministicSort()
    {
        // 读取本轮初始化实际采用的规则，不能因业务 Mod 修复而覆盖用户关闭排序的选择。
        return RitsuInjectionPatchType.GetProperty("UsesDeterministicNetIdTable", Static)?.GetValue(null) is bool enabled
            ? enabled : throw new InvalidOperationException("当前 RitsuLib 缺少持久化字段排序状态，不能推断编号规则。");
    }

    private static string ComputeFingerprint(IReadOnlyList<string> names, int bits)
    {
        var builder = new StringBuilder("saved-property-net-table-v1\n");
        builder.Append(bits.ToString(CultureInfo.InvariantCulture)).Append('\n');
        for (var index = 0; index < names.Count; index++)
            builder.Append(index.ToString(CultureInfo.InvariantCulture)).Append(':').Append(names[index]).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}

internal sealed record SavedPropertyNetIdSnapshot(
    ReadOnlyCollection<string> Names, int BitSize, bool DeterministicSort, string Fingerprint);
