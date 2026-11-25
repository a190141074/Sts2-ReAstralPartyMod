// 用途：绘制原版粉色圆按钮、技能胶囊与计数，只接受控制器传入的展示状态。
// 约束：原 PNG 的透明边距与偏移保留；字体复用已有荆南波波黑，冷却数字使用 Showcard Gothic。
using Godot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

internal sealed partial class PersonaCombatHudView : Control
{
    internal const string PartyFontPath = "res://ReAstralPartyMod/fonts/荆南波波黑-Bold.ttf";
    internal const string CountdownFontPath = "res://ReAstralPartyMod/fonts/ShowcardGothic.ttf";
    internal const string CirclePath = "res://ReAstralPartyMod/images/ui/persona_combat/circle.png";
    internal const string CircleHoverPath = "res://ReAstralPartyMod/images/ui/persona_combat/circle-hover.png";
    internal Button EndTurn { get; }
    internal Button Skill { get; }
    internal OptionButton Selector { get; }
    private readonly Label _endLabel;
    private readonly Label _endSubTitle;
    private readonly Label _skillLabel;
    private readonly Label _countLabel;
    private readonly Label _cooldownLabel;
    private readonly Panel _cooldownMask;
    private readonly TextureRect _circle;
    private readonly Font _partyFont;
    private readonly Texture2D _normalTexture;
    private readonly Texture2D _hoverTexture;

    /// <summary>创建展示节点；资源缺失时抛出明确异常，由挂载控制器恢复原生视觉。</summary>
    public PersonaCombatHudView()
    {
        Name = "PersonaCombatHudView";
        Size = new Vector2(397, 210);
        MouseFilter = MouseFilterEnum.Ignore;
        _partyFont = ResourceLoader.Load<Font>(PartyFontPath)
            ?? throw new InvalidOperationException("人格操作区的荆南波波黑字体缺失。");
        var countdownFont = ResourceLoader.Load<Font>(CountdownFontPath)
            ?? throw new InvalidOperationException("人格操作区的冷却字体缺失。");
        _normalTexture = ResourceLoader.Load<Texture2D>(CirclePath)
            ?? throw new InvalidOperationException("人格操作区的圆按钮贴图缺失。");
        _hoverTexture = ResourceLoader.Load<Texture2D>(CircleHoverPath)
            ?? throw new InvalidOperationException("人格操作区的圆按钮悬停贴图缺失。");

        EndTurn = new Button { Name = "EndTurn", Position = new Vector2(187, 0), Size = new Vector2(210, 210) };
        EmptyButtonSkin(EndTurn);
        AddChild(EndTurn);
        _circle = new TextureRect { Name = "Circle", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = _normalTexture, Position = new Vector2(-14, -12), Size = new Vector2(240, 240),
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        EndTurn.AddChild(_circle);
        _endLabel = CreateLabel("EndTitle", _partyFont, 54, Colors.Black, Colors.White, 6);
        _endLabel.Position = new Vector2(21, 57.5f);
        _endLabel.Size = new Vector2(170, 93);
        _endLabel.PivotOffset = _endLabel.Size / 2;
        _endLabel.RotationDegrees = -15;
        EndTurn.AddChild(_endLabel);
        _endSubTitle = CreateLabel("EndSubTitle", _partyFont, 24, Colors.Black, Colors.Transparent, 0);
        _endSubTitle.Text = "GO GO GO";
        _endSubTitle.Position = new Vector2(34, 103.5f);
        _endSubTitle.Size = new Vector2(170, 93);
        _endSubTitle.PivotOffset = _endSubTitle.Size / 2;
        _endSubTitle.RotationDegrees = -15;
        EndTurn.AddChild(_endSubTitle);
        EndTurn.MouseEntered += HoverEnd;
        EndTurn.MouseExited += ResetEnd;
        EndTurn.FocusEntered += HoverEnd;
        EndTurn.FocusExited += ResetEnd;
        EndTurn.ButtonDown += PressEnd;
        EndTurn.ButtonUp += ReleaseEnd;

        Skill = new Button { Name = "ActivateSkill", Position = new Vector2(26, 27), Size = new Vector2(150, 62) };
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
        {
            var skin = new StyleBoxFlat { BgColor = state is "hover" or "pressed" or "focus"
                    ? new Color("66ff00") : new Color("ff2489"), BorderColor = Colors.Black };
            skin.SetBorderWidthAll(6);
            skin.SetCornerRadiusAll(30);
            Skill.AddThemeStyleboxOverride(state, skin);
        }
        Skill.PivotOffset = Skill.Size / 2;
        AddChild(Skill);
        _skillLabel = CreateLabel("SkillTitle", _partyFont, 31, Colors.White, Colors.Black, 3);
        _skillLabel.Position = new Vector2(9, 7);
        _skillLabel.Size = new Vector2(131, 45);
        Skill.AddChild(_skillLabel);
        Skill.ButtonDown += PressSkill;
        Skill.ButtonUp += ReleaseSkill;
        _cooldownMask = new Panel { Name = "CooldownMask", Size = Skill.Size, MouseFilter = MouseFilterEnum.Ignore };
        var mask = new StyleBoxFlat { BgColor = new Color(0.2f, 0.2f, 0.2f, 0.9f), BorderColor = Colors.Black };
        mask.SetCornerRadiusAll(30);
        mask.SetBorderWidthAll(6);
        _cooldownMask.AddThemeStyleboxOverride("panel", mask);
        Skill.AddChild(_cooldownMask);
        _cooldownLabel = CreateLabel("Cooldown", countdownFont, 56, Colors.White, Colors.Black, 4);
        _cooldownLabel.Position = new Vector2(0, -6);
        _cooldownLabel.Size = new Vector2(150, 74);
        Skill.AddChild(_cooldownLabel);
        _countLabel = CreateLabel("CardsPlayed", _partyFont, 30, Colors.White, Colors.Black, 4);
        _countLabel.Position = new Vector2(0, 93);
        _countLabel.Size = new Vector2(171, 44);
        _countLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _countLabel.VerticalAlignment = VerticalAlignment.Top;
        _countLabel.AddThemeFontOverride("font", new FontVariation { BaseFont = _partyFont, SpacingGlyph = 2 });
        AddChild(_countLabel);

        Selector = new OptionButton { Name = "PersonaSelector", Position = new Vector2(0, -18),
            Size = new Vector2(176, 34), Visible = false };
        Selector.AddThemeFontOverride("font", _partyFont);
        Selector.AddThemeFontSizeOverride("font_size", 18);
        AddChild(Selector);
        _cooldownMask.Hide();
        _cooldownLabel.Hide();
    }

    /// <summary>更新只读文字、可用性和冷却遮罩；未登记人格不显示技能胶囊。</summary>
    internal void Refresh(string language, string endText, bool endEnabled, string count,
        bool hasSkill, bool skillEnabled, int cooldown, bool pending)
    {
        var displayedEndText = endText.StartsWith("结束回合", StringComparison.Ordinal)
            ? "结束\n" + endText[2..] : endText;
        _endLabel.Text = displayedEndText;
        FitText(_endLabel, displayedEndText, 54, 170, 93);
        // 中文结束回合比原来的移动多一行，副标题下移，避免两组文字重叠。
        var twoLines = displayedEndText.Contains('\n');
        _endSubTitle.Position = new Vector2(34, twoLines ? 121.5f : 103.5f);
        _endSubTitle.AddThemeFontSizeOverride("font_size", twoLines ? 20 : 24);
        EndTurn.Disabled = !endEnabled;
        EndTurn.Modulate = endEnabled ? Colors.White : new Color(0.6f, 0.6f, 0.6f);
        Skill.Visible = hasSkill;
        Skill.Disabled = !skillEnabled;
        _skillLabel.Text = PersonaCombatHudText.Activate(language);
        FitText(_skillLabel, _skillLabel.Text, 31, 131);
        _countLabel.Text = $"{PersonaCombatHudText.Cards(language)} {count}";
        FitText(_countLabel, _countLabel.Text, 30, 171, 44);
        _cooldownMask.Visible = hasSkill && (cooldown > 0 || pending);
        _cooldownLabel.Visible = hasSkill && cooldown > 0;
        _cooldownLabel.Text = cooldown.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!endEnabled) ResetEnd();
        if (!skillEnabled) ReleaseSkill();
    }

    /// <summary>根据实际字体宽度缩小文字，避免不同语言及长回合数越过原版文本框。</summary>
    private void FitText(Label label, string text, int fontSize, float width, float height = float.MaxValue)
    {
        var lines = text.Split('\n');
        var font = label.GetThemeFont("font");
        var measured = lines.Max(line => font.GetStringSize(line, fontSize: fontSize).X);
        var measuredHeight = font.GetHeight(fontSize) * lines.Length;
        var ratio = Math.Min(1, Math.Min(measured == 0 ? 1 : width / measured,
            measuredHeight == 0 ? 1 : height / measuredHeight));
        label.AddThemeFontSizeOverride("font_size", Math.Max(12, (int)(fontSize * ratio)));
    }

    private static Label CreateLabel(string name, Font font, int size, Color fill, Color outline, int outlineSize)
    {
        var label = new Label { Name = name, MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", fill);
        label.AddThemeColorOverride("font_outline_color", outline);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        return label;
    }

    private static void EmptyButtonSkin(Button button)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        var focus = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color("68d9ff") };
        focus.SetBorderWidthAll(3);
        focus.SetCornerRadiusAll(105);
        button.AddThemeStyleboxOverride("focus", focus);
        button.PivotOffset = button.Size / 2;
    }

    private void HoverEnd() { if (!EndTurn.Disabled) _circle.Texture = _hoverTexture; }
    private void ResetEnd() { _circle.Texture = _normalTexture; EndTurn.Scale = Vector2.One; }
    private void PressEnd() { if (!EndTurn.Disabled) EndTurn.Scale = Vector2.One * 0.75f; }
    private void ReleaseEnd() { EndTurn.Scale = Vector2.One; if (EndTurn.HasFocus()) HoverEnd(); }
    private void PressSkill() { if (!Skill.Disabled) Skill.Scale = Vector2.One * 0.8f; }
    private void ReleaseSkill() => Skill.Scale = Vector2.One;
}
