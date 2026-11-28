// 用途：通过 RitsuLib 提供三档筹码的白色扩张轮廓，颜色仍由原生 NRelic 轮廓层承担。
// 约束：首次显示时按图标生成并缓存派生纹理；不读取玩家状态、不修改模型或推进随机流。
using Godot;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal static class TokenRelicOutlineHelper
{
    private static readonly Dictionary<ulong, Texture2D?> Masks = [];

    /// <summary>注册延迟求值的轮廓提供器；注册阶段不查询 ModelDb 或初始化筹码清单。</summary>
    internal static void Register() => ExternalAssetOverrideRegistry.RegisterRelicIconOutlineTextureProvider(
        "ReAstralPartyMod.token-quality-outline", GetOutline);

    /// <summary>仅为登记筹码的普通、罕见、稀有品质取色，专属及充能筹码也按实际品质处理。</summary>
    internal static bool TryGetColor(RelicModel relic, out Color color)
    {
        // 颜色取自既有 relic_base_blue/purple/gold 的不透明主色，与品质选择界面一致。
        color = relic.Rarity switch
        {
            RelicRarity.Common => new Color("00ccfd"),
            RelicRarity.Uncommon => new Color("b805f9"),
            RelicRarity.Rare => new Color("f7a405"),
            _ => Colors.Transparent
        };
        color.A = color == Colors.Transparent ? 0f : 0.66f;
        return color.A > 0f && TokenRelicRegistry.IsTokenRelic(relic);
    }

    /// <summary>返回按实际图标缓存的白色轮廓；未适用品质或生成失败时让 RitsuLib 沿用原资源。</summary>
    internal static Texture2D? GetOutline(RelicModel relic)
    {
        if (!TryGetColor(relic, out _)) return null;
        var icon = relic.Icon;
        if (icon == null) return null;
        var key = icon.GetInstanceId();
        if (Masks.TryGetValue(key, out var cached)) return cached;
        try
        {
            var mask = CreateMask(icon);
            Masks[key] = mask;
            return mask;
        }
        catch (Exception error)
        {
            Masks[key] = null;
            MainFile.Logger.Warn($"[TokenRelicOutline] 筹码轮廓生成失败，保留原资源：{icon.ResourcePath} | {error}");
            return null;
        }
    }

    private static ImageTexture CreateMask(Texture2D texture)
    {
        using var image = texture.GetImage();
        if (image.IsCompressed() && image.Decompress() != Error.Ok)
            throw new InvalidOperationException("筹码图标无法解压。");
        image.Convert(Image.Format.Rgba8);
        var ratio = 128f / Math.Max(image.GetWidth(), image.GetHeight());
        image.Resize(Math.Max(1, Mathf.RoundToInt(image.GetWidth() * ratio)),
            Math.Max(1, Mathf.RoundToInt(image.GetHeight() * ratio)), Image.Interpolation.Lanczos);
        var width = image.GetWidth();
        var height = image.GetHeight();
        var original = image.GetData();
        var horizontal = new byte[width * height];
        var pixels = new byte[width * height * 4];
        // 先统一工作分辨率，再分两轴扩张 alpha；原图不变，64px 小图约显示 2px 品质边。
        const int radius = 4;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            byte alpha = 0;
            for (var dx = Math.Max(0, x - radius); dx <= Math.Min(width - 1, x + radius); dx++)
                alpha = Math.Max(alpha, original[(y * width + dx) * 4 + 3]);
            horizontal[y * width + x] = alpha;
        }
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            byte alpha = 0;
            for (var dy = Math.Max(0, y - radius); dy <= Math.Min(height - 1, y + radius); dy++)
                alpha = Math.Max(alpha, horizontal[dy * width + x]);
            var offset = (y * width + x) * 4;
            pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = 255;
            pixels[offset + 3] = alpha;
        }
        using var mask = Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels);
        return ImageTexture.CreateFromImage(mask);
    }
}
