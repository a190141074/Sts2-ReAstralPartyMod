// 用途：复用原版横幅视觉，以局部坐标显示附魔选择标题和入场动画。
// 作者：待填写。
// 修改记录：2026-11-06，避免原版横幅的窗口坐标覆盖缩放容器中的位置。
using Godot;
using MegaCrit.Sts2.addons.mega_text;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaEnchantmentBanner : TextureRect
{
    private readonly MegaLabel _label;
    private Vector2 _showPosition;
    private Tween? _animation;
    internal string Heading => _label.Text;

    /// <summary>创建原版视觉横幅。入参为标题，返回控件；资源缺失抛出异常。</summary>
    internal MousyBetaEnchantmentBanner(string heading)
    {
        Name = nameof(MousyBetaEnchantmentBanner);
        MouseFilter = MouseFilterEnum.Ignore;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        Texture = ResourceLoader.Load<Texture2D>("res://images/ui/reward_screen/reward_banner.png")
            ?? throw new InvalidOperationException("鼠鼠β原版标题横幅资源缺失。");
        Size = new Vector2(654, 162);
        _label = new MegaLabel
        {
            Name = "Label", Text = heading, MinFontSize = 20, MaxFontSize = 32,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        _label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _label.OffsetLeft = 100; _label.OffsetTop = 21;
        _label.OffsetRight = -100; _label.OffsetBottom = -56;
        _label.AddThemeFontOverride("font", ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_three.tres")
            ?? throw new InvalidOperationException("鼠鼠β原版横幅字体资源缺失。"));
        _label.AddThemeFontSizeOverride("font_size", 31);
        _label.AddThemeColorOverride("font_color", new Color(1, 0.964706f, 0.886275f));
        _label.AddThemeColorOverride("font_outline_color", new Color(0.290196f, 0.235294f, 0.164706f, 0.752941f));
        _label.AddThemeConstantOverride("outline_size", 16);
        AddChild(_label);
    }

    /// <summary>就绪后调整标题字体。无入参、无返回值；文本异常向上传播。</summary>
    public override void _Ready() => _label.SetTextAutoSize(_label.Text);

    /// <summary>定位横幅并取消旧坐标动画。入参为局部左上角，无返回值，不主动抛出异常。</summary>
    internal void Place(Vector2 position)
    {
        if (_showPosition == position && IsNodeReady()) return;
        _animation?.Kill();
        _showPosition = position;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        Position = position;
    }

    /// <summary>在局部坐标中滑入并淡入。无入参、无返回值，不主动抛出异常。</summary>
    internal void AnimateIn()
    {
        _animation?.Kill();
        _animation = CreateTween().SetParallel();
        _animation.TweenProperty(this, "modulate:a", 1f, 0.4).From(0f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        _animation.TweenProperty(this, "position", _showPosition, 0.4)
            .From(_showPosition + new Vector2(0, 50))
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
    }

    /// <summary>退出时停止动画。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree() => _animation?.Kill();
}
