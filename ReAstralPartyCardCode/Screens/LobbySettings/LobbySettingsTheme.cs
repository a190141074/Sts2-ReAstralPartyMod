// 用途：准备房间卡牌 UI 的颜色、字体和资源映射；后续补卡图只需在此添加选项资源。
using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal static class LobbySettingsTheme
{
    internal const string CoverPath = "res://ReAstralPartyMod/images/ui/ui_setting.png";
    internal static readonly Color Pink = new("ff489b");
    internal static readonly Color Cyan = new("65e7ed");
    internal static readonly Color Ink = new("141923");
    internal static readonly Color Muted = new("a7b3c8");

    internal static Texture2D CardTexture(string settingId, string? optionId = null) =>
        ResourceLoader.Load<Texture2D>(CoverPath);

    internal static StyleBoxFlat Surface(Color border, int radius = 12) => new()
    {
        BgColor = Ink, BorderColor = border,
        BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ShadowColor = new Color(0, 0, 0, 0.5f), ShadowSize = 12
    };

    internal static Label Label(string text, int size, Color? color = null)
    {
        var label = new Label
        {
            Text = text, MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.BodyBold);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        return label;
    }

    internal static Button Button(string text, Action action)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.All, CustomMinimumSize = new Vector2(100, 42) };
        button.AddThemeStyleboxOverride("normal", Surface(new Color("3d485d"), 7));
        button.AddThemeStyleboxOverride("hover", Surface(Pink, 7));
        button.AddThemeStyleboxOverride("focus", Surface(Cyan, 7));
        button.AddThemeStyleboxOverride("pressed", Surface(Cyan, 7));
        button.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.BodyBold);
        button.AddThemeFontSizeOverride("font_size", 21);
        button.Pressed += action;
        return button;
    }

    internal static RichTextLabel Description()
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollActive = true, MouseFilter = Control.MouseFilterEnum.Stop,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        label.AddThemeFontOverride("normal_font", RitsuShellTheme.Current.Font.Body);
        label.AddThemeFontOverride("bold_font", RitsuShellTheme.Current.Font.BodyBold);
        label.AddThemeFontSizeOverride("normal_font_size", 24);
        label.AddThemeColorOverride("default_color", Colors.White);
        return label;
    }

    internal static string Bbcode(string text) => text
        .Replace("[gold]", "[color=#efc851]").Replace("[/gold]", "[/color]")
        .Replace("[blue]", "[color=#87ceeb]").Replace("[/blue]", "[/color]")
        .Replace("[red]", "[color=#ff7676]").Replace("[/red]", "[/color]")
        .Replace("[green]", "[color=#7fffaa]").Replace("[/green]", "[/color]")
        .Replace("[purple]", "[color=#ce9fff]").Replace("[/purple]", "[/color]");
}
