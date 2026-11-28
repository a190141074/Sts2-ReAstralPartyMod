// 用途：仅替换局内顶部信息的图标、数字字体和底纹，不修改遗物栏、输入或游戏状态。
// 约束：在原生顶栏初始化完成后应用；保留原控件、共享材质与数值更新，离场恢复局部显示属性。
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.addons.mega_text;

namespace ReAstralPartyMod.ReAstralPartyCardCode.TopBar;

internal sealed partial class AstralTopBarSkin : Control
{
    private const string SkinName = "AstralTopBarSkin";
    private const string AssetRoot = "res://ReAstralPartyMod/images/ui/top_bar/";
    private readonly List<Action> _restore = [];
    private bool _applied;

    public AstralTopBarSkin()
    {
        Name = SkinName;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>为当前顶栏安装一次局部皮肤；节点或资源缺失时保留原生样式与其他顶栏扩展。</summary>
    internal static void Apply(NTopBar bar)
    {
        var existing = bar.GetNodeOrNull<AstralTopBarSkin>(SkinName);
        if (existing is { _applied: true }) return;
        AstralTopBarSkin? skin = null;
        try
        {
            TextureRect[] icons = [Need<TextureRect>(bar.Hp, "HpIcon"), Need<TextureRect>(bar.Gold, "GoldIcon"),
                Need<TextureRect>(bar.Deck, "Control/Icon"), Need<TextureRect>(bar.FloorIcon, "FloorIconPositioner/FloorInfoIcon"),
                Need<TextureRect>(bar, "RightAlignedStuff/TimerContainer/TimerIcon")];
            MegaLabel[] labels = [Need<MegaLabel>(bar.Hp, "%HpLabel"), Need<MegaLabel>(bar.Gold, "%GoldLabel"),
                Need<MegaLabel>(bar.Deck, "DeckCardCount"), Need<MegaLabel>(bar.FloorIcon, "FloorNumLabel"),
                Need<MegaLabel>(bar, "%GoldPopup")];
            var background = Need<TextureRect>(bar, "%BgImage");
            var height = Need<Control>(bar, "LeftAlignedStuff").Size.Y;
            var textures = new[] { "health.png", "gold.png", "cards.png", "floor.png", "timer.png" }
                .Select(name => Load<Texture2D>(AssetRoot + name)).ToArray();
            var stripes = Load<Texture2D>(AssetRoot + "stripes.png");
            var font = Load<Font>("res://ReAstralPartyMod/fonts/ShowcardGothic.ttf");
            if (existing != null) { bar.RemoveChild(existing); existing.QueueFree(); }
            skin = new AstralTopBarSkin();
            bar.AddChild(skin);
            skin._applied = true;
            for (var i = 0; i < icons.Length; i++) skin.ReplaceIcon(icons[i], textures[i]);
            Color[] colors = [new("ff007a"), new("ffe400"), Colors.White, new("9dff00"), new("ffe400")];
            for (var i = 0; i < labels.Length; i++) skin.StyleNumber(labels[i], font, colors[i]);
            skin.ReplaceBackground(background, stripes, height);
        }
        catch (Exception error)
        {
            skin?.Restore();
            skin?.QueueFree();
            MainFile.Logger.Warn($"[AstralTopBarSkin] 顶部信息栏换肤未完成，已恢复原生样式：{error}");
        }
    }

    private static T Need<T>(Node parent, string path) where T : Node => parent.GetNodeOrNull<T>(path)
        ?? throw new InvalidOperationException($"顶部信息栏节点缺失：{path}");

    private static T Load<T>(string path) where T : Resource => ResourceLoader.Load<T>(path)
        ?? throw new InvalidOperationException($"顶部信息栏资源缺失：{path}");

    private void ReplaceIcon(TextureRect icon, Texture2D texture)
    {
        var original = icon.Texture;
        var expand = icon.ExpandMode;
        _restore.Add(() =>
        {
            if (!GodotObject.IsInstanceValid(icon)) return;
            icon.Texture = original;
            icon.ExpandMode = expand;
        });
        // 贴图的原始透明边距保留，先解除原图尺寸约束，不挤动原生容器与按钮命中区域。
        icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        icon.Texture = texture;
    }

    private void StyleNumber(MegaLabel label, Font font, Color color)
    {
        var hadFont = label.HasThemeFontOverride("font");
        var originalFont = label.GetThemeFont("font");
        var colorNames = new[] { "font_color", "font_outline_color", "font_shadow_color" };
        var originalColors = colorNames.Select(name => (Name: name, Had: label.HasThemeColorOverride(name), Value: label.GetThemeColor(name))).ToArray();
        var constantNames = new[] { "outline_size", "shadow_offset_x", "shadow_offset_y" };
        var originalConstants = constantNames.Select(name => (Name: name, Had: label.HasThemeConstantOverride(name), Value: label.GetThemeConstant(name))).ToArray();
        _restore.Add(() =>
        {
            if (!GodotObject.IsInstanceValid(label)) return;
            if (hadFont) label.AddThemeFontOverride("font", originalFont); else label.RemoveThemeFontOverride("font");
            foreach (var item in originalColors)
                if (item.Had) label.AddThemeColorOverride(item.Name, item.Value); else label.RemoveThemeColorOverride(item.Name);
            foreach (var item in originalConstants)
                if (item.Had) label.AddThemeConstantOverride(item.Name, item.Value); else label.RemoveThemeConstantOverride(item.Name);
        });
        label.AddThemeFontOverride("font", font);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        label.AddThemeConstantOverride("outline_size", 6);
        label.AddThemeConstantOverride("shadow_offset_x", 0);
        label.AddThemeConstantOverride("shadow_offset_y", 0);
    }

    private void ReplaceBackground(TextureRect native, Texture2D stripes, float height)
    {
        var original = native.SelfModulate;
        var background = new ColorRect
        {
            Name = "AstralTopBarBackground", Color = new Color("868b90"), ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore, UseParentMaterial = true
        };
        _restore.Add(() =>
        {
            if (GodotObject.IsInstanceValid(native)) native.SelfModulate = original;
            if (!GodotObject.IsInstanceValid(background)) return;
            background.Hide();
            background.QueueFree();
        });
        // 原背景材质与头像、药水栏共用，只隐藏自身绘制；被动底纹继承其明暗，不改共享 shader。
        native.SelfModulate = Colors.Transparent;
        native.AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        background.OffsetBottom = height;
        // 使用原图中央的完整横向周期，避开素材边缘；比例与灰度按参考顶栏调整。
        // AtlasTexture 在 Tile 模式下不会按区域重复，因此初始化时提取一次独立纹理。
        using var source = stripes.GetImage();
        using var region = source.GetRegion(new Rect2I(8, 0, 112, 344));
        var tile = ImageTexture.CreateFromImage(region);
        var pattern = new TextureRect
        {
            Name = "Stripes", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = tile,
            StretchMode = TextureRect.StretchModeEnum.Tile, Modulate = new Color(1, 1, 1, 0.24f),
            MouseFilter = MouseFilterEnum.Ignore, UseParentMaterial = true
        };
        background.AddChild(pattern);
        pattern.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        pattern.Scale = new Vector2(0.5f, 0.3125f);
        pattern.AnchorRight = 1f / pattern.Scale.X;
        pattern.AnchorBottom = 1f / pattern.Scale.Y;
        var border = new ColorRect { Name = "BottomBorder", Color = Colors.Black,
            MouseFilter = MouseFilterEnum.Ignore, UseParentMaterial = true };
        background.AddChild(border);
        border.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        border.OffsetTop = -2;
    }

    /// <summary>只还原本次记录的显示属性，不触碰原生数值、订阅、输入与联机状态。</summary>
    private void Restore()
    {
        if (!_applied) return;
        _applied = false;
        for (var i = _restore.Count - 1; i >= 0; i--) _restore[i]();
        _restore.Clear();
    }

    public override void _ExitTree() => Restore();
}
