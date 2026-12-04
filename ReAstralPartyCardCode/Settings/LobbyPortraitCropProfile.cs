// 用途：读取各 Mod 根目录提供的 astral_character.json，并导出可直接随角色 Mod 分发的取景配置。
using System.Text.Json;
using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Modding;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

internal static class LobbyPortraitCropProfile
{
    internal const string FileName = "astral_character.json";
    private const int SourceWidth = 1920;
    private const int SourceHeight = 1080;
    private static readonly Dictionary<string, JsonElement> Profiles = new(StringComparer.OrdinalIgnoreCase);
    private static bool _loaded;

    internal static LobbyPortraitCrop DefaultFor(string characterId, string? backgroundId = null) => Read(characterId, backgroundId);

    /// <summary>返回角色作者提供的默认位置和缩放；缺少条目或文件时沿用内置构图。</summary>
    internal static LobbyPortraitCrop Read(string characterId, string? backgroundId = null, string? presetId = null)
    {
        EnsureLoaded();
        return Profiles.TryGetValue(characterId ?? "", out var profile)
            ? Resolve(profile, LobbyPortraitCrop.Default, backgroundId, presetId) : LobbyPortraitCrop.Default;
    }

    /// <summary>解析单个角色条目；x/y 为 1920×1080 原图偏移，zoom 为相对内置取景的倍率。</summary>
    internal static LobbyPortraitCrop Parse(string json, string characterId, LobbyPortraitCrop fallback,
        string? backgroundId = null, string? presetId = null)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(document.RootElement, "characters", out var characters) ||
            characters.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(characters, characterId, out var character) ||
            character.ValueKind != JsonValueKind.Object)
            return fallback.Normalize();

        return Resolve(character, fallback, backgroundId, presetId);
    }

    /// <summary>按角色通用值、通用预设、当前背景及其预设的顺序继承；这里只解析，不维护选择状态。</summary>
    private static LobbyPortraitCrop Resolve(JsonElement character, LobbyPortraitCrop fallback,
        string? backgroundId, string? presetId)
    {
        var crop = ReadPreset(character, presetId, ReadCrop(character, fallback));
        if (!string.IsNullOrWhiteSpace(backgroundId) &&
            TryGetPropertyIgnoreCase(character, "backgrounds", out var backgrounds) &&
            backgrounds.ValueKind == JsonValueKind.Object &&
            backgrounds.TryGetProperty(backgroundId, out var background) && background.ValueKind == JsonValueKind.Object)
            crop = ReadPreset(background, presetId, ReadCrop(background, crop));
        return crop;
    }

    private static LobbyPortraitCrop ReadPreset(JsonElement source, string? presetId, LobbyPortraitCrop fallback)
    {
        var selected = presetId ?? ReadString(source, "default_preset") ?? "default";
        return TryGetPropertyIgnoreCase(source, "presets", out var presets) && presets.ValueKind == JsonValueKind.Object &&
               presets.TryGetProperty(selected, out var preset) && preset.ValueKind == JsonValueKind.Object
            ? ReadCrop(preset, fallback) : fallback;
    }

    private static LobbyPortraitCrop ReadCrop(JsonElement source, LobbyPortraitCrop fallback)
    {
        fallback = fallback.Normalize();
        var hasOffset = TryGetPropertyIgnoreCase(source, "offset", out var offset) &&
                        offset.ValueKind == JsonValueKind.Object;
        var fallbackX = (fallback.X - LobbyPortraitCrop.Default.X) * SourceWidth / (decimal)LobbyPortraitCrop.Units;
        var fallbackY = (fallback.Y - LobbyPortraitCrop.Default.Y) * SourceHeight / (decimal)LobbyPortraitCrop.Units;
        var x = hasOffset ? ReadNumber(offset, "x", fallbackX) : fallbackX;
        var y = hasOffset ? ReadNumber(offset, "y", fallbackY) : fallbackY;
        var zoom = ReadNumber(source, "zoom", fallback.Zoom / (decimal)LobbyPortraitCrop.Units);
        return new LobbyPortraitCrop(
            LobbyPortraitCrop.Default.X + (int)decimal.Round(Math.Clamp(x, -SourceWidth, SourceWidth) * LobbyPortraitCrop.Units / SourceWidth),
            LobbyPortraitCrop.Default.Y + (int)decimal.Round(Math.Clamp(y, -SourceHeight, SourceHeight) * LobbyPortraitCrop.Units / SourceHeight),
            (int)decimal.Round(Math.Clamp(zoom, 0.3333m, 3m) * LobbyPortraitCrop.Units)).Normalize();
    }

    /// <summary>更新当前背景的默认项或指定预设，保留其他背景、预设及已导出的角色；不维护未来的切换状态。</summary>
    internal static string Export(string characterId, LobbyPortraitCrop crop, string? backgroundId = null,
        string? presetId = null, string? existingJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(characterId);
        EnsureLoaded();
        var options = new JsonNodeOptions { PropertyNameCaseInsensitive = true };
        var root = existingJson == null ? new JsonObject { ["schema"] = 1 }
            : JsonNode.Parse(existingJson, options) as JsonObject
              ?? throw new InvalidDataException("已有取景导出文件不是 JSON 对象。");
        if (root["characters"] != null && root["characters"] is not JsonObject)
            throw new InvalidDataException("已有取景导出文件的 characters 不是对象。");
        var characters = GetObject(root, "characters");
        if (characters[characterId] is not JsonObject)
            characters[characterId] = Profiles.TryGetValue(characterId, out var original)
                ? JsonNode.Parse(original.GetRawText(), options) : new JsonObject();
        var target = (JsonObject)characters[characterId]!;
        if (!string.IsNullOrWhiteSpace(backgroundId))
            target = GetObject(GetObject(target, "backgrounds"), backgroundId);
        var selected = presetId ?? (target["default_preset"] is JsonValue selectedValue &&
            selectedValue.TryGetValue<string>(out var selectedName) ? selectedName : "default");
        if (presetId != null || target["presets"] is JsonObject presets && presets[selected] is JsonObject)
            target = GetObject(GetObject(target, "presets"), selected);
        crop = crop.Normalize();
        var offset = GetObject(target, "offset");
        // 原图像素保留小数，使导出再读取后仍是相同的整型中心，不累积舍入误差。
        offset["x"] = (crop.X - LobbyPortraitCrop.Default.X) * SourceWidth / (decimal)LobbyPortraitCrop.Units;
        offset["y"] = (crop.Y - LobbyPortraitCrop.Default.Y) * SourceHeight / (decimal)LobbyPortraitCrop.Units;
        target["zoom"] = crop.Zoom / (decimal)LobbyPortraitCrop.Units;
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonObject GetObject(JsonObject parent, string name)
    {
        if (parent[name] is JsonObject value) return value;
        var created = new JsonObject();
        parent[name] = created;
        return created;
    }

    /// <summary>在指定导出目录更新配置；先合并再原子替换，解析或写入失败时保留原文件。</summary>
    internal static string SaveExport(string directory, string characterId, LobbyPortraitCrop crop,
        string? backgroundId = null, string? presetId = null)
    {
        var path = Path.Combine(directory, FileName);
        var json = Export(characterId, crop, backgroundId, presetId, File.Exists(path) ? File.ReadAllText(path) : null);
        Directory.CreateDirectory(directory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        return path;
    }

    private static string? ReadString(JsonElement element, string name) =>
        TryGetPropertyIgnoreCase(element, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static decimal ReadNumber(JsonElement element, string name, decimal fallback) =>
        TryGetPropertyIgnoreCase(element, name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDecimal(out var result) ? result : fallback;

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        value = default;
        return false;
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        foreach (var mod in ModManager.Mods)
        {
            // 本体保留被禁用、重复及加载失败的条目；只有实际加载的 Mod 能提供当前默认值。
            if (mod.state != ModLoadState.Loaded) continue;
            var root = mod.path;
            if (string.IsNullOrWhiteSpace(root)) continue;
            var path = Path.Combine(root, FileName);
            if (!File.Exists(path)) continue;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.ValueKind != JsonValueKind.Object ||
                    !TryGetPropertyIgnoreCase(document.RootElement, "characters", out var characters) ||
                    characters.ValueKind != JsonValueKind.Object) continue;
                foreach (var character in characters.EnumerateObject())
                {
                    if (character.Value.ValueKind == JsonValueKind.Object)
                        Profiles.TryAdd(character.Name, character.Value.Clone());
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"[LobbyPortraitCrop] 无法读取角色取景配置 {path}: {exception.Message}");
            }
        }
    }
}
