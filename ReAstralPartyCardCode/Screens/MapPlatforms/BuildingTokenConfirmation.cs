// 用途：显示本地建造确认，列出目标和类型变化；只有确认按钮可提交网络请求。
using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;

internal static class NodePlatformText
{
    public static string Get(string key) => new LocString("static_hover_tips", $"node_platform.{key}").GetRawText();
    public static string PointName(MapPointType type) => Get($"node.{type}");
}

public partial class BuildingTokenConfirmation : Control
{
    public void Configure(BuildingTokenRelicBase token, MapPoint target, Action confirm, Action cancel)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.65f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(490, 240) };
        var style = new StyleBoxFlat { BgColor = new Color("252231"), BorderColor = new Color("cfb679"),
            BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
            CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12,
            ContentMarginLeft = 28, ContentMarginRight = 28, ContentMarginTop = 24, ContentMarginBottom = 24 };
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 22);
        panel.AddChild(column);
        var title = new Label { Text = NodePlatformText.Get("confirm_title"), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 26);
        column.AddChild(title);
        var definition = NodePlatformRegistry.Find(token.PlatformId)!;
        var text = NodePlatformText.Get("confirm_body")
            .Replace("{building}", token.Title.GetFormattedText())
            .Replace("{floor}", (target.coord.row + 1).ToString())
            .Replace("{column}", (target.coord.col + 1).ToString())
            .Replace("{before}", NodePlatformText.PointName(target.PointType))
            .Replace("{after}", NodePlatformText.PointName(definition.ReplacementType ?? target.PointType));
        var body = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        body.AddThemeFontSizeOverride("font_size", 20);
        column.AddChild(body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 24);
        column.AddChild(buttons);
        var no = new Button { Text = NodePlatformText.Get("cancel"), CustomMinimumSize = new Vector2(160, 48) };
        var yes = new Button { Text = NodePlatformText.Get("confirm"), CustomMinimumSize = new Vector2(160, 48) };
        buttons.AddChild(no);
        buttons.AddChild(yes);
        no.Pressed += cancel;
        yes.Pressed += confirm;
        no.GrabFocus();
    }
}
