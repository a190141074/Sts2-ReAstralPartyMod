// 用途：恢复酒狐开局补丁失败后失效的 RitsuLib 消息尾部写入器。
// 只在已记录的失败与开放泛型补丁元数据同时匹配时处理，不读取或修改真实开局载荷。
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib;
using STS2RitsuLib.Networking.MessageExtensions;
using STS2RitsuLib.Patching.Core;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Compat.Networking;

internal static class WineFoxBeginRunTailCompatibility
{
    private const string FailedPatchId = "winefox_standee_begin_run_tail";
    private const string RitsuWriterType =
        "STS2RitsuLib.Networking.MessageExtensions.RitsuNetMessageBusTailPatches+SerializePatch`1";
    private const string BridgeOwner = MainFile.ModId + ".winefox-begin-run-tail-compat";
    private const BindingFlags PrivateFields = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Harmony Bridge = new(BridgeOwner);
    private static FieldInfo? _writerField;
    private static (MethodInfo Target, HarmonyMethod Postfix)? _pendingRepair;
    private static bool _registered;
    private static bool _repaired;

    /// <summary>先处理已加载的酒狐，再于所有 Mod 完成必要初始化后补查一次加载顺序。</summary>
    internal static void Register()
    {
        if (_registered) return;
        _registered = true;
        TryRepair();
        RitsuLibFramework.SubscribeLifecycleOnce<EssentialInitializationCompletedEvent>(_ => TryRepair());
    }

    /// <summary>只重建失效的开局写入器；成功版、未就绪状态及未知补丁组合保持原状。</summary>
    private static void TryRepair()
    {
        if (_repaired) return;
        try
        {
            if (_pendingRepair is { } pending)
            {
                // 只重试本处理器已经移除旧补丁且目标仍为空的恢复，不覆盖后来加入的其他补丁。
                if (IsEmpty(pending.Target)) InstallBridge(pending.Target, pending.Postfix);
                return;
            }
            var wineMain = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("STS2_WineFox.Main", false))
                .FirstOrDefault(type => type != null);
            if (wineMain?.GetField("_runtimePatcher", PrivateFields)?.GetValue(null) is not ModPatcher patcher)
                return;
            if (typeof(ModPatcher).GetField("_patchedStatus", PrivateFields)?.GetValue(patcher)
                is not Dictionary<string, bool> statuses
                || !statuses.TryGetValue(FailedPatchId, out var succeeded) || succeeded)
                return;

            var definition = AccessTools.DeclaredMethod(typeof(NetMessageBus), nameof(NetMessageBus.SerializeMessage));
            if (definition is not { IsGenericMethodDefinition: true }) return;
            var original = definition.MakeGenericMethod(typeof(LobbyBeginRunMessage));
            var parameters = original.GetParameters();
            if (original.ReturnType != typeof(byte[]) || parameters.Length != 3
                || parameters[0].ParameterType != typeof(ulong)
                || parameters[1].ParameterType != typeof(LobbyBeginRunMessage)
                || parameters[2].ParameterType != typeof(int).MakeByRefType()) return;

            var info = Harmony.GetPatchInfo(original);
            if (info == null || info.Postfixes.Count != 1 || info.Prefixes.Count != 0
                || info.Transpilers.Count != 0 || info.Finalizers.Count != 0) return;
            var oldWriter = info.Postfixes[0];
            var oldMethod = oldWriter.PatchMethod;
            if (oldMethod.DeclaringType?.FullName != RitsuWriterType
                || !oldMethod.ContainsGenericParameters || oldMethod.Name != "Postfix"
                || oldMethod.Module.Assembly != typeof(RitsuNetMessageTailExtensions).Assembly)
                return;

            _writerField = AccessTools.Field(typeof(NetMessageBus), "_writer");
            var method = AccessTools.DeclaredMethod(typeof(WineFoxBeginRunTailCompatibility), nameof(WriteTail));
            if (_writerField == null || method == null) return;
            var replacement = new HarmonyMethod(method)
            {
                priority = oldWriter.priority,
                before = oldWriter.before.ToArray(),
                after = oldWriter.after.ToArray()
            };

            // Harmony 元数据丢失了声明类型实参，按原闭合 MethodInfo 无法移除；必须使用实际登记的方法。
            Bridge.Unpatch(original, oldMethod);
            _pendingRepair = (original, replacement);
            if (!IsEmpty(original))
                throw new InvalidOperationException("开局写入器移除后出现未知补丁组合。");

            // 非泛型声明类型保留相同尾部协议，后续 Mod 再编译包装器时不再丢失类型实参。
            InstallBridge(original, replacement);
        }
        catch (Exception error)
        {
            MainFile.Logger.Warn($"[WineFoxBeginRunTailCompatibility] 开局写入器恢复失败：{error.Message}");
        }
    }

    private static bool IsEmpty(MethodInfo target)
    {
        var info = Harmony.GetPatchInfo(target);
        return info == null || (info.Postfixes.Count == 0 && info.Prefixes.Count == 0
            && info.Transpilers.Count == 0 && info.Finalizers.Count == 0);
    }

    /// <summary>安装并核验具体写入入口；失败时保留本处理器的恢复记录供必要初始化补查。</summary>
    private static void InstallBridge(MethodInfo target, HarmonyMethod replacement)
    {
        Bridge.Patch(target, postfix: replacement);
        var restored = Harmony.GetPatchInfo(target);
        if (restored == null || restored.Postfixes.Count != 1
            || restored.Postfixes[0].PatchMethod != replacement.method || restored.Postfixes[0].owner != BridgeOwner)
            throw new InvalidOperationException("开局写入器重建后的元数据核验失败。");
        _pendingRepair = null;
        _repaired = true;
        MainFile.Logger.Info("[WineFoxBeginRunTailCompatibility] 已恢复 RitsuLib 开局载荷写入器。");
    }

    /// <summary>沿用当前 RitsuLib 容器和全部已注册扩展，仅将补丁入口改为具体消息类型。</summary>
    private static void WriteTail(NetMessageBus __instance, LobbyBeginRunMessage message,
        ref int length, ref byte[] __result)
    {
        var writer = _writerField?.GetValue(__instance) as PacketWriter
            ?? throw new InvalidOperationException("原生消息总线缺少写入器。");
        RitsuNetMessageTailExtensions.Write(writer, message);
        length = checked((int)(((long)writer.BitPosition + 7) / 8));
        __result = writer.Buffer;
    }
}
