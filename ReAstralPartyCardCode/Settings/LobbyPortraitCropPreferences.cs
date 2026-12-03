// 用途：按角色 ID 保存本机取景偏好；独立全局槽不写入游戏存档，也不上传云端。
using STS2RitsuLib;
using STS2RitsuLib.Utils.Persistence;
using System.Text.Json;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static class LobbyPortraitCropPreferences
{
    private const string Key = "lobby_portrait_crop_preferences";
    private const string FileName = "lobby-portrait-crops.json";
    private static readonly Dictionary<string, LobbyPortraitCrop> Memory = new(StringComparer.Ordinal);
    private static bool _registered;
    private static bool _loaded;
    private static bool _warned;

    /// <summary>惰性读取独立设置槽；读取失败时继续使用本进程已保存的偏好。</summary>
    internal static LobbyPortraitCrop Read(string characterId)
    {
        EnsureLoaded();
        return Memory.GetValueOrDefault(characterId ?? "", LobbyPortraitCrop.Default);
    }

    /// <summary>保存一次最终手势结果；调用方负责避免在鼠标移动事件中逐帧写盘。</summary>
    internal static void Save(string characterId, LobbyPortraitCrop value)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return;
        EnsureLoaded();
        Memory[characterId] = value.Normalize();
        try
        {
            EnsureRegistered();
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            var data = store.Get<LobbyPortraitCropPreferenceData>(Key);
            data.Characters = new Dictionary<string, LobbyPortraitCrop>(Memory, StringComparer.Ordinal);
            store.Save(Key);
            // 当前 ModDataStore.Save 不返回底层写盘结果，读回文件才能发现被封装吞掉的失败。
            var path = ProfileManager.GetFilePath(FileName, SaveScope.Global, -1, MainFile.ModId);
            if (!Godot.FileAccess.FileExists(path)) throw new IOException("取景偏好文件未写出。");
            var saved = JsonSerializer.Deserialize<LobbyPortraitCropPreferenceData>(Godot.FileAccess.GetFileAsString(path));
            if (saved?.Characters == null || saved.Characters.Count != Memory.Count ||
                Memory.Any(pair => !saved.Characters.TryGetValue(pair.Key, out var crop) || crop != pair.Value))
                throw new IOException("取景偏好写盘校验未通过。");
            _warned = false;
        }
        catch (Exception exception) { Warn(exception); }
    }

    private static void EnsureRegistered()
    {
        if (_registered) return;
        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
            RitsuLibFramework.GetDataStore(MainFile.ModId).Register<LobbyPortraitCropPreferenceData>(
                Key, FileName, SaveScope.Global, syncToCloud: false,
                defaultFactory: static () => new LobbyPortraitCropPreferenceData(), autoCreateIfMissing: false);
        _registered = true;
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            EnsureRegistered();
            var data = RitsuLibFramework.GetDataStore(MainFile.ModId).Get<LobbyPortraitCropPreferenceData>(Key);
            if (data.Characters == null) return;
            foreach (var (id, crop) in data.Characters)
                if (!string.IsNullOrWhiteSpace(id)) Memory[id] = crop.Normalize();
        }
        catch (Exception exception) { Warn(exception); }
    }

    private static void Warn(Exception exception)
    {
        if (_warned) return;
        _warned = true;
        MainFile.Logger.Warn($"[LobbyPortraitCrop] 本地取景偏好读写失败，暂用内存：{exception.Message}");
    }
}

/// <summary>独立本机设置文件中的角色取景字典，不使用 SavedProperty。</summary>
internal sealed class LobbyPortraitCropPreferenceData
{
    public LobbyPortraitCropPreferenceData() { }
    public Dictionary<string, LobbyPortraitCrop> Characters { get; set; } = new(StringComparer.Ordinal);
}
