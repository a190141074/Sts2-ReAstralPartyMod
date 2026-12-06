// 用途：复用星引擎原版房间图集切片与已有字体，集中管理选角展示样式。
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal static class LobbyCharacterTheme
{
    private const string Root = "res://ReAstralPartyMod/images/ui/lobby_character/";
    internal static Font PartyFont => ResourceLoader.Load<Font>("res://ReAstralPartyMod/fonts/荆南波波黑-Bold.ttf");
    internal static Font NumberFont => ResourceLoader.Load<Font>("res://ReAstralPartyMod/fonts/ShowcardGothic.ttf");
    internal static readonly Color[] PlayerColors = [new("be393f"), new("71bd36"), new("3d68b4"), new("bf8c38")];

    internal static Texture2D Texture(string stem) => ResourceLoader.Load<Texture2D>(Root + stem + ".png")
        ?? throw new InvalidOperationException("星引擎房间贴图缺失：" + stem);

    internal static TextureRect Image(string name, string stem) => new()
    {
        Name = name, Texture = Texture(stem), MouseFilter = Control.MouseFilterEnum.Ignore,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale
    };

    internal static Label Text(string name, string text, int size, Color color)
    {
        var label = new Label
        {
            Name = name, Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeFontOverride("font", PartyFont);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }

    internal static string Localize(string key) =>
        new LocString("settings_ui", "RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_character." + key).GetFormattedText();
}
