// 用途：在模型 ID 初始化结束后补齐本 Mod 的持久化缓存，并冻结用于联机编码的最终字段表。
// BaseLib 的后期注册发生在 ModelDb.InitIds Prefix，不能在更早的模型创建事件中完成此检查。
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib;

namespace ReAstralPartyMod;

internal static class SavedPropertyCacheBootstrap
{
    private static readonly object Gate = new();
    private static bool _registered;
    private static SavedPropertyNetIdSnapshot? _frozenTable;
    private static Exception? _failure;

    /// <summary>订阅当前运行时的后期初始化事件；重复注册不会增加订阅或重排已经冻结的编号。</summary>
    public static void Register(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        lock (Gate)
        {
            if (_registered)
                return;
            _registered = true;
            RitsuLibFramework.SubscribeLifecycleOnce<ModelIdsInitializedEvent>(
                _ => CompleteInitialization(assembly));
        }
    }

    /// <summary>补齐缺失类型，并在任何游戏状态网络编码之前冻结最终映射；失败后不再尝试局中重编号。</summary>
    internal static void CompleteInitialization(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        lock (Gate)
        {
            if (_failure != null)
                return;
            if (_frozenTable != null)
            {
                EnsureNetworkEncodingReady();
                return;
            }

            try
            {
                var injected = 0;
                foreach (var type in GetModelTypes(assembly))
                {
                    if (SavedPropertiesTypeCache.GetJsonPropertiesForType(type) != null)
                        continue;
                    SavedPropertiesTypeCache.InjectTypeIntoCache(type);
                    injected++;
                }

                var table = SavedPropertyNetIdTable.FinalizeTable();
                var result = InspectAssemblyCache(assembly);
                if (result.MissingTypeCount != 0 || result.NetIdBitSize != result.ExpectedNetIdBitSize)
                    throw new InvalidOperationException("持久化模型缓存或网络字段位宽未完成初始化。");

                _frozenTable = table;
                MainFile.Logger.Info(
                    $"{MainFile.ModId} saved properties final cache | injected_types={injected} | discovered_types={result.DiscoveredTypeCount} | cached_types={result.CachedTypeCount} | missing_types={result.MissingTypeCount} | discovered_properties={result.DiscoveredPropertyCount} | total_property_names={table.Names.Count} | net_id_bits={table.BitSize} | expected_net_id_bits={result.ExpectedNetIdBitSize} | deterministic_sort={table.DeterministicSort} | schema_fingerprint={result.SchemaFingerprint} | net_table_fingerprint={table.Fingerprint}");
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
            }
        }
    }

    /// <summary>只检查冻结状态，不修复或重排局内编号；异常必须传播给原生编码调用方。</summary>
    internal static void EnsureNetworkEncodingReady()
    {
        lock (Gate)
        {
            if (_failure != null)
                throw new InvalidOperationException("持久化字段网络编码已停止，请检查初始化日志并重新启动游戏。", _failure);
            try
            {
                if (_frozenTable == null)
                    throw new InvalidOperationException("持久化字段网络编码早于 ModelIdsInitializedEvent，最终字段表尚未冻结。");
                SavedPropertyNetIdTable.AssertUnchanged(_frozenTable);
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
                throw;
            }
        }
    }

    /// <summary>只允许局前的显式手动排序；先校验旧表，不能借此接纳此前的非法改表或清除失败状态。</summary>
    internal static bool TryBeginManualSort(out bool refreshFrozenTable)
    {
        lock (Gate)
        {
            refreshFrozenTable = false;
            if (_failure != null || !IsBeforeSession())
                return false;
            try
            {
                if (_frozenTable != null)
                {
                    SavedPropertyNetIdTable.AssertUnchanged(_frozenTable);
                    refreshFrozenTable = true;
                }
                return true;
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
                return false;
            }
        }
    }

    /// <summary>接纳前置已完成的局前排序；只更新冻结快照，不再次重排字段，也不放宽后续编码检查。</summary>
    internal static bool CompleteManualSort()
    {
        lock (Gate)
        {
            if (_failure != null)
                return false;
            try
            {
                if (!IsBeforeSession() || _frozenTable == null)
                    throw new InvalidOperationException("手动字段排序完成时已离开局前状态，不能更新冻结表。");
                var previous = _frozenTable;
                _frozenTable = SavedPropertyNetIdTable.CaptureAfterManualSort(previous);
                MainFile.Logger.Info(
                    $"{MainFile.ModId} saved properties manual sort accepted | previous_net_table_fingerprint={previous.Fingerprint} | net_table_fingerprint={_frozenTable.Fingerprint}");
                return true;
            }
            catch (Exception exception)
            {
                RecordFailure(exception);
                return false;
            }
        }
    }

    private static bool IsBeforeSession()
    {
        var manager = RunManager.Instance;
        return manager == null || (!manager.IsInProgress && manager.RunLobby == null &&
            manager.NetService?.IsConnected != true);
    }

    private static void RecordFailure(Exception exception)
    {
        _failure ??= exception;
        MainFile.Logger.Error($"{MainFile.ModId} saved properties network encoding stopped | {exception}");
    }

    /// <summary>区分模型声明的属性指纹与实际网络编号表的指纹，不将早期类型扫描视为最终注册成功。</summary>
    public static SavedPropertyCacheVerificationResult InspectAssemblyCache(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var modelTypes = GetModelTypes(assembly);
        var cached = modelTypes.Count(type => SavedPropertiesTypeCache.GetJsonPropertiesForType(type) != null);
        var count = SavedPropertyNetIdTable.GetPropertyNameCount();
        return new SavedPropertyCacheVerificationResult(
            modelTypes.Length, cached, modelTypes.Length - cached,
            modelTypes.Sum(type => GetSavedProperties(type).Count), count,
            SavedPropertiesTypeCache.NetIdBitSize, SavedPropertyNetIdTable.ComputeBitSize(count),
            ComputeSchemaFingerprint(modelTypes));
    }

    private static Type[] GetModelTypes(Assembly assembly) => DeterministicTypeCatalog
        .GetAssignableTypes<AbstractModel>(assembly, type => GetSavedProperties(type).Count > 0).ToArray();

    private static IReadOnlyList<PropertyInfo> GetSavedProperties(Type type) => type
        .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        .Where(property => property.GetCustomAttribute<SavedPropertyAttribute>() != null)
        .OrderBy(property => property.Name, StringComparer.Ordinal).ToArray();

    private static string ComputeSchemaFingerprint(IEnumerable<Type> modelTypes)
    {
        var builder = new StringBuilder();
        foreach (var type in modelTypes)
        {
            builder.Append(type.FullName).Append('|');
            foreach (var property in GetSavedProperties(type))
                builder.Append(property.Name).Append(':').Append(property.PropertyType.FullName).Append(';');
            builder.Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}

internal sealed record SavedPropertyCacheVerificationResult(
    int DiscoveredTypeCount, int CachedTypeCount, int MissingTypeCount, int DiscoveredPropertyCount,
    int TotalPropertyNameCount, int NetIdBitSize, int ExpectedNetIdBitSize, string SchemaFingerprint);
