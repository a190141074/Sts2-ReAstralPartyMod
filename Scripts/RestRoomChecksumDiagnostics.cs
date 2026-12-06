// 用途：显式启用后，将休息房原生 checksum 的实际快照和编码字节默认保存到游戏目录下。
// 事件同步回调只读取现有状态；禁止重新生成 checksum、编码映射或玩法命令。
using System.Globalization;
using System.IO.Hashing;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using Environment = System.Environment;
using FileAccess = System.IO.FileAccess;

namespace ReAstralPartyMod;

internal static class RestRoomChecksumDiagnostics
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true, WriteIndented = true };
    private static readonly List<IDisposable> Subscriptions = [];
    private static Binding? _binding;
    private static string? _outputDirectory;
    private static bool _registered;
    private static bool _failureLogged;
    private static object? _businessDll;

    /// <summary>读取显式输出配置并注册只读观察。未配置时不订阅、不建目录；重复调用不会重复绑定。</summary>
    internal static void Register()
    {
        if (_registered) return;
        try
        {
            _outputDirectory = ReadOutputDirectory();
            if (_outputDirectory == null) return;
            Directory.CreateDirectory(_outputDirectory);
            Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(evt => Bind(evt.RunState), false));
            Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(evt => Bind(evt.RunState), false));
            Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<RoomEnteredEvent>(evt =>
            {
                if (ReferenceEquals(_binding?.Run, evt.RunState)) _binding?.AttachRunNode();
            }, false));
            Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ =>
            {
#if STS2_AT_LEAST_0_113_0
                if (RunManager.Instance?.HasRunEnded == true) _binding?.Detach();
#else
                // 旧版没有 HasRunEnded，只在当前局原生结束或放弃时解除诊断观察。
                if (RunManager.Instance?.IsGameOver == true || RunManager.Instance?.IsAbandoned == true)
                    _binding?.Detach();
#endif
            }, false));
            Subscriptions.Add(RitsuLibFramework.SubscribeLifecycle<MainMenuReadyEvent>(_ =>
            {
                // 主菜单事件延迟发布，不能用旧菜单回调解除已经开始的新局。
                if (RunManager.Instance?.IsInProgress != true) _binding?.Detach();
            }, false));
            _registered = true;
            if (RunManager.Instance?.DebugOnlyGetState() is { } run) Bind(run);
        }
        catch (Exception error)
        {
            _binding?.Detach();
            foreach (var subscription in Subscriptions) { try { subscription.Dispose(); } catch { } }
            Subscriptions.Clear();
            _outputDirectory = null;
            ReportFailure(error);
        }
    }

    /// <summary>环境变量优先于业务 DLL 旁的 JSON；相对路径以游戏可执行文件目录为基准，绝对路径不限制盘符。</summary>
    private static string? ReadOutputDirectory()
    {
        var output = Environment.GetEnvironmentVariable("ASTRAL_REST_CHECKSUM_CAPTURE_DIR");
        if (string.IsNullOrWhiteSpace(output))
        {
            var directory = Path.GetDirectoryName(typeof(RestRoomChecksumDiagnostics).Assembly.Location);
            if (directory == null) return null;
            var path = Path.Combine(directory, "rest-checksum-diagnostics.json");
            if (!File.Exists(path)) return null;
            using var config = JsonDocument.Parse(File.ReadAllText(path));
            if (config.RootElement.TryGetProperty("outputDirectory", out var property))
            {
                if (property.ValueKind != JsonValueKind.String) throw new InvalidDataException("outputDirectory 必须是字符串。");
                output = property.GetString();
            }
            else output = Path.Combine("logs", "ReAstralPartyMod", "rest-checksum");
        }
        if (string.IsNullOrWhiteSpace(output) || (Path.IsPathRooted(output) && !Path.IsPathFullyQualified(output)))
            throw new InvalidDataException("诊断输出必须是完整绝对目录或相对路径。");
        if (Path.IsPathFullyQualified(output)) return Path.GetFullPath(output);
        // 业务 DLL 可能位于 Workshop 或版本子目录，当前工作目录也不能代表游戏安装位置。
        var gameDirectory = Path.GetDirectoryName(OS.GetExecutablePath());
        if (string.IsNullOrWhiteSpace(gameDirectory) || !Path.IsPathFullyQualified(gameDirectory))
            throw new InvalidDataException("无法确定游戏可执行文件目录。");
        return Path.GetFullPath(output, gameDirectory);
    }

    /// <summary>绑定真实当前局的 tracker；换局先解绑旧实例，旧局事件不能替换当前绑定。</summary>
    private static void Bind(RunState run)
    {
        try
        {
            var manager = RunManager.Instance;
            if (_outputDirectory == null || manager?.ChecksumTracker == null
                || !ReferenceEquals(manager.DebugOnlyGetState(), run)) return;
            if (ReferenceEquals(_binding?.Run, run) && ReferenceEquals(_binding?.Tracker, manager.ChecksumTracker)) return;
            _businessDll ??= CaptureBusinessDll();
            _binding?.Detach();
            _binding = new Binding(run, manager, _outputDirectory);
            _binding.Tracker.ChecksumGenerated += _binding.OnChecksumGenerated;
            _binding.AttachRunNode();
        }
        catch (Exception error) { _binding?.Detach(); ReportFailure(error); }
    }

    /// <summary>只缓存本进程实际加载的业务 DLL 身份，不重新读取或修改其内容。</summary>
    private static object CaptureBusinessDll()
    {
        var assembly = typeof(MainFile).Assembly;
        using var stream = File.OpenRead(assembly.Location);
        return new { path = assembly.Location, sha256 = Convert.ToHexString(SHA256.HashData(stream)), mvid = assembly.ManifestModule.ModuleVersionId };
    }

    /// <summary>显式采集失败时最多告警一次；日志后端失效也不能中断初始化或原生事件链。</summary>
    private static void ReportFailure(Exception error)
    {
        if (_failureLogged) return;
        _failureLogged = true;
        try { MainFile.Logger.Warn($"[RestRoomChecksumDiagnostics] 采集已停止：{error.Message}"); } catch { }
    }

    private sealed class Binding(RunState run, RunManager manager, string outputDirectory)
    {
        private readonly RunManager _manager = manager;
        private readonly string _session = Guid.NewGuid().ToString("N");
        private readonly HashSet<uint> _captured = [];
        private NRun? _node;
        private bool _detached;
        internal RunState Run { get; } = run;
        internal ChecksumTracker Tracker { get; } = manager.ChecksumTracker;
        private bool IsCurrent => !_detached && ReferenceEquals(_binding, this)
            && ReferenceEquals(_manager.DebugOnlyGetState(), Run) && ReferenceEquals(_manager.ChecksumTracker, Tracker);

        /// <summary>只为保存同一 RunState 的真实 NRun 绑定退出观察；房间就绪后允许补绑一次。</summary>
        internal void AttachRunNode()
        {
            try
            {
                if (!IsCurrent || _node != null || NRun.Instance is not { } node
                    || !GodotObject.IsInstanceValid(node)
                    || !ReferenceEquals(typeof(NRun).GetField("_state", Fields)?.GetValue(node), Run)) return;
                _node = node;
                node.TreeExiting += Detach;
            }
            catch (Exception error) { Detach(); ReportFailure(error); }
        }

        /// <summary>解除原实例的事件和节点观察；重复释放或旧局晚到释放不会清除新局绑定。</summary>
        internal void Detach()
        {
            if (_detached) return;
            _detached = true;
            try { Tracker.ChecksumGenerated -= OnChecksumGenerated; } catch { }
            try { if (_node != null && GodotObject.IsInstanceValid(_node)) _node.TreeExiting -= Detach; } catch { }
            _node = null;
            if (ReferenceEquals(_binding, this)) _binding = null;
        }

        /// <summary>保存该次原生事件的快照；字节不匹配仍明确标记，所有文件和日志错误均不向事件链传播。</summary>
        internal void OnChecksumGenerated(NetChecksumData data, string context, NetFullCombatState fullState)
        {
            try
            {
                if (!IsCurrent) { Detach(); return; }
                if (context != "Exiting rest site room" || !_captured.Add(data.id)) return;
                // 前面的公开事件订阅者可能重入并覆盖 writer；先复制，再用原 checksum 核验归属。
                var writer = typeof(ChecksumTracker).GetField("_packetWriter", Fields)?.GetValue(Tracker) as PacketWriter
                    ?? throw new InvalidOperationException("当前 tracker 缺少原生编码缓冲。");
                var bytes = writer.Buffer.AsSpan(0, writer.BytePosition).ToArray();
                var rawHash = XxHash32.HashToUInt32(bytes);
                var tables = new
                {
                    category = CaptureTable("Category", ModelIdSerializationCache.CategoryIdBitSize),
                    entry = CaptureTable("Entry", ModelIdSerializationCache.EntryIdBitSize),
                    epoch = CaptureTable("Epoch", ModelIdSerializationCache.EpochIdBitSize),
                    property = CaptureTable("Property", ModelIdSerializationCache.PropertyIdBitSize)
                };
                var record = new
                {
                    schemaVersion = 1, capturedAtUtc = DateTimeOffset.UtcNow, runCaptureId = _session,
                    pid = Environment.ProcessId, role = _manager.NetService.Type.ToString(), localNetId = _manager.NetService.NetId,
                    runSeed = Run.Rng.StringSeed, actIndex = Run.CurrentActIndex,
                    coordinate = new { col = Run.CurrentMapCoord?.col, row = Run.CurrentMapCoord?.row },
                    checksumId = data.id, checksum = data.checksum, context,
                    rawHash, rawMatchesChecksum = rawHash == data.checksum, rawByteLength = bytes.Length,
                    rawBytesBase64 = Convert.ToBase64String(bytes),
                    modelIdHash = ModelIdSerializationCache.Hash, tables, businessDll = _businessDll,
                    mvid = new
                    {
                        business = typeof(MainFile).Assembly.ManifestModule.ModuleVersionId,
                        game = typeof(ChecksumTracker).Assembly.ManifestModule.ModuleVersionId,
                        ritsulib = typeof(RitsuLibFramework).Assembly.ManifestModule.ModuleVersionId,
                        capture = typeof(RestRoomChecksumDiagnostics).Assembly.ManifestModule.ModuleVersionId
                    },
                    fullState = JsonSerializer.SerializeToElement(fullState, JsonOptions), fullStateText = fullState.ToString()
                };
                var name = $"{Environment.ProcessId}-{_session}-checksum-{data.id}.json";
                var path = Path.Combine(outputDirectory, name);
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                    JsonSerializer.Serialize(stream, record, JsonOptions);
                // 常规日志只指向本地文件，避免重复输出全部状态或因日志失败中断原生后续订阅者。
                try { MainFile.Logger.Info($"[RestRoomChecksumDiagnostics] {path}"); } catch { }
            }
            catch (Exception error) { Detach(); ReportFailure(error); }
        }
    }

    /// <summary>复制原生正反向编码表和位宽，不排序或更新原表；指纹同时包含两个方向的真实编号。</summary>
    private static object CaptureTable(string stem, int bitWidth)
    {
        var type = typeof(ModelIdSerializationCache);
        var names = ((List<string>?)type.GetField("_netIdTo" + stem + "NameMap", Fields)?.GetValue(null)
            ?? throw new InvalidOperationException("当前运行时缺少编号到名称表。")).ToArray();
        var lowerStem = char.ToLowerInvariant(stem[0]) + stem[1..];
        var reverse = ((Dictionary<string, int>?)type.GetField("_" + lowerStem + "NameToNetIdMap", Fields)?.GetValue(null)
            ?? throw new InvalidOperationException("当前运行时缺少名称到编号表。"))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => new { name = pair.Key, netId = pair.Value }).ToArray();
        var text = new StringBuilder().Append(bitWidth.ToString(CultureInfo.InvariantCulture)).Append('\n');
        for (var index = 0; index < names.Length; index++)
            text.Append(index.ToString(CultureInfo.InvariantCulture)).Append(':').Append(names[index]).Append('\n');
        foreach (var pair in reverse)
            text.Append(pair.name).Append(':').Append(pair.netId.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return new { bitWidth, names, reverse, fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))) };
    }
}
