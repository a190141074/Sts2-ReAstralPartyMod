// 用途：两个 UI 模组共用既有账号级取景文件，按角色保存玩家偏好，不上传云端。
// 生命周期：进入房间主动 Reload，访问时检测账号路径；失败编辑只留在所属账号的内存中。
#if ASTRAL_UI_STANDALONE
using AstralUI.Scripts;
#else
using STS2RitsuLib.Utils.Persistence;
#endif
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static class LobbyPortraitCropPreferences
{
    private const string FileName = "lobby-portrait-crops.json";
    private const string StorageOwner = "ReAstralPartyMod";
    private static readonly Dictionary<string, LobbyPortraitCrop> Memory = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, LobbyPortraitCrop> Pending = new(StringComparer.Ordinal);
    private static string? _path;
    private static bool _pathResolved;
    private static bool _loaded;
    private static bool _warned;
    private static bool _previewPrepareLayout;
    private static bool? _pendingPreview;

    /// <summary>玩家保存的本机位置优先；未修改角色才读取作者默认值。</summary>
    internal static LobbyPortraitCrop Read(string characterId, string? backgroundId = null)
    {
        EnsureLoaded();
        return Memory.TryGetValue(characterId ?? "", out var crop)
            ? crop : LobbyPortraitCropProfile.Read(characterId ?? "", backgroundId);
    }

    /// <summary>读取本机准备总览预览开关，不影响真实房间准备状态。</summary>
    internal static bool ReadPreviewPrepareLayout()
    {
        EnsureLoaded();
        return _previewPrepareLayout;
    }

    /// <summary>只保存本机预览开关；合并期间保留全部角色点位和未知字段。</summary>
    internal static void SavePreviewPrepareLayout(bool value)
    {
        EnsureLoaded();
        _previewPrepareLayout = value;
        _pendingPreview = value;
        Persist();
    }

    /// <summary>保存一次最终手势；不接收远端玩家的取景，调用方避免逐帧写盘。</summary>
    internal static void Save(string characterId, LobbyPortraitCrop value)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return;
        EnsureLoaded();
        Memory[characterId] = Pending[characterId] = value.Normalize();
        Persist();
    }

    /// <summary>重新进入房间时读取另一模组的新值，同时保留本账号尚未成功保存的编辑。</summary>
    internal static void Reload()
    {
        _loaded = false;
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        // 每次访问重新确认账号；解析失败时禁止沿用上一账号路径写盘。
        _pathResolved = false;
        try
        {
            // 存储标识保持原值，AstralUI 单独安装时也不能改为自己的 ModId。
#if ASTRAL_UI_STANDALONE
            var path = Path.GetFullPath(Godot.ProjectSettings.GlobalizePath(
                AstralUiNativeRuntime.GetCropPreferencesPath()));
#else
            var path = Path.GetFullPath(Godot.ProjectSettings.GlobalizePath(
                ProfileManager.GetFilePath(FileName, SaveScope.Global, -1, StorageOwner)));
#endif
            _pathResolved = true;
            if (!string.Equals(path, _path, StringComparison.Ordinal))
            {
                _path = path;
                _loaded = false;
                _warned = false;
                Memory.Clear();
                Pending.Clear();
                _previewPrepareLayout = false;
                _pendingPreview = null;
            }
            if (_loaded) return;
            _loaded = true;
            ApplyDocument(ReadDocument(path));
            ApplyPending();
            _warned = false;
        }
        catch (Exception exception) { Warn(exception); }
    }

    /// <summary>每次写入重新合并磁盘内容；原子替换失败或 JSON 损坏时保留原文件。</summary>
    private static void Persist()
    {
        string? temporary = null;
        try
        {
            if (!_pathResolved || _path == null) throw new IOException("尚未确定取景偏好的账号目录。");
            var document = ReadDocument(_path);
            if (Pending.Count > 0)
            {
                var characters = document["Characters"] as JsonObject;
                if (characters == null) document["Characters"] = characters = new JsonObject();
                foreach (var (id, crop) in Pending)
                {
                    var entry = characters[id] as JsonObject;
                    if (entry == null) characters[id] = entry = new JsonObject();
                    entry["X"] = crop.X;
                    entry["Y"] = crop.Y;
                    entry["Zoom"] = crop.Zoom;
                }
            }
            if (_pendingPreview.HasValue) document["PreviewPrepareLayout"] = _pendingPreview.Value;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(document, new JsonSerializerOptions { WriteIndented = true });
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            // 临时文件位于同一目录；替换前不删除原件，写盘或替换失败都能保住旧数据。
            if (File.Exists(_path)) File.Replace(temporary, _path, destinationBackupFileName: null);
            else File.Move(temporary, _path);
            temporary = null;
            ApplyDocument(document);
            Pending.Clear();
            _pendingPreview = null;
            _warned = false;
        }
        catch (Exception exception) { Warn(exception); }
        finally
        {
            if (temporary != null)
            {
                try { File.Delete(temporary); }
                catch (Exception exception) { Warn(exception); }
            }
        }
    }

    /// <summary>读取并验证旧格式；缺失时仅返回空对象，不为只读操作创建文件。</summary>
    private static JsonObject ReadDocument(string path)
    {
        if (!File.Exists(path)) return new JsonObject();
        var document = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException("取景偏好不是 JSON 对象。");
        if (document.ContainsKey("Characters") && document["Characters"] is not JsonObject)
            throw new InvalidDataException("取景偏好的 Characters 不是角色对象。");
        if (document["Characters"] is JsonObject characters)
            foreach (var (id, entry) in characters)
            {
                if (string.IsNullOrWhiteSpace(id) || entry is not JsonObject)
                    throw new InvalidDataException("取景偏好包含无效角色条目。");
                _ = entry.Deserialize<LobbyPortraitCrop>();
            }
        if (document.ContainsKey("PreviewPrepareLayout"))
            _ = document["PreviewPrepareLayout"]?.GetValue<bool>()
                ?? throw new InvalidDataException("取景预览开关不是布尔值。");
        return document;
    }

    private static void ApplyDocument(JsonObject document)
    {
        Memory.Clear();
        if (document["Characters"] is JsonObject characters)
            foreach (var (id, entry) in characters) Memory[id] = entry!.Deserialize<LobbyPortraitCrop>().Normalize();
        _previewPrepareLayout = document["PreviewPrepareLayout"]?.GetValue<bool>() ?? false;
    }

    private static void ApplyPending()
    {
        foreach (var (id, crop) in Pending) Memory[id] = crop;
        if (_pendingPreview.HasValue) _previewPrepareLayout = _pendingPreview.Value;
    }

    private static void Warn(Exception exception)
    {
        if (_warned) return;
        _warned = true;
        MainFile.Logger.Warn($"[LobbyPortraitCrop] 本地取景偏好读写失败，暂用内存：{exception.Message}");
    }
}

/// <summary>既有本机设置文件的角色取景字典，保留原格式，不使用 SavedProperty。</summary>
internal sealed class LobbyPortraitCropPreferenceData
{
    public LobbyPortraitCropPreferenceData() { }
    public Dictionary<string, LobbyPortraitCrop> Characters { get; set; } = new(StringComparer.Ordinal);
    public bool PreviewPrepareLayout { get; set; }
}
