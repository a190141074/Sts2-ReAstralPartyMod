// 用途：核验 v0.111.1 统一序列化缓存中的持久化字段编号表，并检查初始化后的映射不再变化。
// 本体已经生成映射、位宽和缓存哈希；这里只读取最终表，不能在其初始化后重新注入或排序。
using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib.Interop;

namespace ReAstralPartyMod;

internal static class SavedPropertyNetIdTable
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static Type RitsuInjectionPatchType => typeof(ModTypeDiscoveryHub).Assembly.GetType(
        "STS2RitsuLib.Interop.Patches.SavedPropertiesTypeCacheInjectionPatch", true)!;

    /// <summary>仅在统一缓存初始化完成后核验完整表；保留本体及 RitsuLib 的编号顺序和缓存哈希。</summary>
    internal static SavedPropertyNetIdSnapshot FinalizeTable()
    {
        var names = GetNames();
        var reverse = GetReverseMap();
        var sort = UsesDeterministicSort();
        var finalNames = names.ToArray();
        if (finalNames.Distinct(StringComparer.Ordinal).Count() != finalNames.Length ||
            reverse.Count != finalNames.Length || finalNames.Any(name => !reverse.ContainsKey(name)))
            throw new InvalidOperationException("原生持久化字段正反向表的名称集合不一致，不能安全重建编号。");

        var bits = ComputeBitSize(finalNames.Length);
        if (ModelIdSerializationCache.PropertyIdBitSize != bits)
            throw new InvalidOperationException("正式版统一序列化缓存的持久化字段位宽与完整表不一致。");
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
            ModelIdSerializationCache.PropertyIdBitSize != snapshot.BitSize)
            throw new InvalidOperationException(
                $"冻结后的持久化字段表发生变化：names={names.Count}/{snapshot.Names.Count}, reverse={reverse.Count}, bits={ModelIdSerializationCache.PropertyIdBitSize}/{snapshot.BitSize}。");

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

    private static List<string> GetNames() => (List<string>?)typeof(ModelIdSerializationCache)
        .GetField("_netIdToPropertyNameMap", Static)?.GetValue(null)
        ?? throw new InvalidOperationException("当前运行时缺少持久化字段编号到名称表。");

    private static Dictionary<string, int> GetReverseMap() => (Dictionary<string, int>?)typeof(ModelIdSerializationCache)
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
