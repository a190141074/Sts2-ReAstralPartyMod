// 用途：显示附魔图标选项，并提供三层效果的原生提示。
// 作者：待填写。
// 修改记录：2026-11-06，采用原版面板和字体，替换四选一说明卡片。
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaEnchantmentOption : Button
{
    private readonly MousyBetaHoverTips _tips;

    /// <summary>创建图标选项。入参为独立附魔预览，返回选项控件；资源或模型异常向上传播。</summary>
    public MousyBetaEnchantmentOption(EnchantmentModel preview)
    {
        Name = "EnchantmentOption";
        CustomMinimumSize = new Vector2(250, 270);
        MouseFilter = MouseFilterEnum.Stop;
        var panel = ResourceLoader.Load<Texture2D>("res://images/packed/common_ui/submenu_panel.png")
            ?? throw new InvalidOperationException("鼠鼠β原版选项面板资源缺失。");
        var font = ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_one.tres")
            ?? throw new InvalidOperationException("鼠鼠β原版选项字体资源缺失。");
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
        {
            var skin = new StyleBoxTexture { Texture = panel,
                ModulateColor = state is "hover" or "focus" ? new Color(1.18f, 1.13f, 0.96f)
                    : state == "pressed" ? new Color(0.83f, 0.82f, 0.76f) : Colors.White };
            skin.SetTextureMarginAll(32);
            AddThemeStyleboxOverride(state, skin);
        }
        var icon = new TextureRect { Name = "Icon", Texture = preview.Icon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
        icon.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        icon.OffsetLeft = -48; icon.OffsetRight = 48; icon.OffsetTop = 44; icon.OffsetBottom = 140;
        AddChild(icon);
        var title = new MegaLabel { Name = "Title", Text = preview.Title.GetFormattedText(),
            MinFontSize = 19, MaxFontSize = 27, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        title.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        title.OffsetLeft = 20; title.OffsetRight = -20; title.OffsetTop = 162; title.OffsetBottom = -38;
        title.AddThemeFontOverride("font", font);
        title.AddThemeFontSizeOverride("font_size", 27);
        title.AddThemeColorOverride("font_color", new Color(0.992f, 0.957f, 0.89f));
        title.AddThemeConstantOverride("outline_size", 3);
        AddChild(title);
        _tips = new MousyBetaHoverTips(this, () => preview.HoverTips);
    }

    /// <summary>布局就绪后按名称长度调整原生字体。无入参、无返回值；文本控件异常向上传播。</summary>
    public override void _Ready()
    {
        var title = GetNode<MegaLabel>("Title");
        title.SetTextAutoSize(title.Text);
    }

    /// <summary>禁用选项并清理提示。无入参、无返回值，不主动抛出异常。</summary>
    public void Close()
    {
        Disabled = true;
        _tips.Dispose();
    }

    /// <summary>外部释放时清除原生提示。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree() => _tips.Dispose();
}
