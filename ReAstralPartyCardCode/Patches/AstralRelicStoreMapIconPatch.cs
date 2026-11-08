using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class AstralRelicStoreMapIconPatch
{
    private const string IconPath = "res://ReAstralPartyMod/images/room_icon/room_astral_relic_store.png";
    private static readonly Vector2 IconSize = new(48f, 48f);
    private static readonly Vector2 OutlineSize = new(54f, 54f);
    private static bool _loadLogged;
    private static bool _textureLoadAttempted;
    private static Texture2D? _texture;

    /// <summary>同步或顺延后重走原图标更新，不重建地图、不清空投票，也不推进随机流。</summary>
    internal static void RefreshMapIcons()
    {
        var screen = MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance;
        if (screen == null)
            return;
        var update = AccessTools.Method(typeof(NNormalMapPoint), "UpdateIcon");
        foreach (var node in screen.FindChildren("*", "", true, false).OfType<NNormalMapPoint>())
            update.Invoke(node, null);
    }

    public static void Postfix(NNormalMapPoint __instance)
    {
        if (RunManager.Instance.DebugOnlyGetState() is not RunState runState
            || !AstralRelicStoreMapHelper.IsStoreNodeForMapIcon(runState, __instance.Point))
            return;

        var icon = __instance.GetNodeOrNull<TextureRect>("%Icon");
        if (!_textureLoadAttempted)
        {
            _textureLoadAttempted = true;
            _texture = GD.Load<Texture2D>(IconPath);
        }

        var texture = _texture;
        if (icon == null || texture == null)
        {
            MainFile.Logger.Warn(
                $"AstralRelicStore map icon skipped | iconFound={icon != null} | textureLoaded={texture != null} | path={IconPath}");
            return;
        }

        icon.Texture = texture;
        var center = icon.GetParent() is Control iconContainer && iconContainer.Size != Vector2.Zero
            ? iconContainer.Size * 0.5f
            : icon.Position + icon.Size * 0.5f;
        ResizeAroundCenter(icon, IconSize, center);

        var outline = icon.GetNodeOrNull<TextureRect>("%Outline");
        if (outline != null)
            ResizeAroundCenter(outline, OutlineSize, icon.Size * 0.5f);

        if (!_loadLogged)
        {
            _loadLogged = true;
            MainFile.Logger.Info($"AstralRelicStore map icon applied | path={IconPath}");
        }
    }

    private static void ResizeAroundCenter(TextureRect rect, Vector2 targetSize, Vector2 center)
    {
        rect.CustomMinimumSize = targetSize;
        rect.Size = targetSize;
        rect.Position = center - targetSize * 0.5f;
        rect.PivotOffset = targetSize * 0.5f;
        rect.Scale = Vector2.One;
    }
}
