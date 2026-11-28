// 用途：在原生结束回合按钮内部换肤，所有输入和玩法状态仍由原生控件处理。
// 约束：只修改并恢复本实例的显示属性，不订阅点击、不转发执行，也不改动原生启用状态。
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.addons.mega_text;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

internal sealed partial class PersonaEndTurnSkin : Control
{
    private const string NodePath = "Visuals/AstralEndTurnSkin";
    internal const float DisplayScale = 0.85f;
    internal static readonly Vector2 DisplayOffset = new(-62.05f, -58);
    private readonly TextureRect _circle;
    private readonly Label _title;
    private readonly Label _subTitle;
    private readonly Texture2D _normalTexture;
    private readonly Texture2D _hoverTexture;
    private readonly List<(CanvasItem Node, bool Visible)> _originalVisibility = [];
    private NEndTurnButton? _button;
    private MegaLabel? _nativeLabel;
    private Vector2 _originalSize;
    private Vector2 _originalScale;
    private Vector2 _originalPivot;
    private bool _applied;

    internal string NativeText => _nativeLabel?.Text ?? string.Empty;

    public PersonaEndTurnSkin()
    {
        Name = "AstralEndTurnSkin";
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(210, 210);
        PivotOffset = Size / 2;
        _normalTexture = ResourceLoader.Load<Texture2D>(PersonaCombatHudView.CirclePath)
            ?? throw new InvalidOperationException("结束回合的原版圆形贴图缺失。");
        _hoverTexture = ResourceLoader.Load<Texture2D>(PersonaCombatHudView.CircleHoverPath)
            ?? throw new InvalidOperationException("结束回合的原版悬停贴图缺失。");
        var font = ResourceLoader.Load<Font>(PersonaCombatHudView.PartyFontPath)
            ?? throw new InvalidOperationException("结束回合的原版字体缺失。");
        _circle = new TextureRect { Name = "Circle", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = _normalTexture, Position = new Vector2(-14, -12), Size = new Vector2(240, 240),
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_circle);
        _title = PersonaCombatHudView.CreateLabel("EndTitle", font, 54, Colors.Black, Colors.White, 6);
        _title.Position = new Vector2(21, 57.5f);
        _title.Size = new Vector2(170, 93);
        _title.PivotOffset = _title.Size / 2;
        _title.RotationDegrees = -15;
        AddChild(_title);
        _subTitle = PersonaCombatHudView.CreateLabel("EndSubTitle", font, 24, Colors.Black, Colors.Transparent, 0);
        _subTitle.Text = "GO GO GO";
        _subTitle.Size = new Vector2(170, 93);
        _subTitle.PivotOffset = _subTitle.Size / 2;
        _subTitle.RotationDegrees = -15;
        AddChild(_subTitle);
    }

    /// <summary>只为当前原生实例安装一次皮肤；先检查节点与布局补丁，再更改显示属性。</summary>
    internal static PersonaEndTurnSkin Attach(NEndTurnButton button)
    {
        var existing = button.GetNodeOrNull<PersonaEndTurnSkin>(NodePath);
        if (existing is { _applied: true }) return existing;
        if (!LayoutPatchInstalled("ShowPos", typeof(PersonaEndTurnShownPositionPatch))
            || !LayoutPatchInstalled("HidePos", typeof(PersonaEndTurnHiddenPositionPatch)))
            throw new InvalidOperationException("原生结束回合的局部布局适配未安装，保留原生外观。");
        var visuals = button.GetNode<Control>("Visuals");
        var label = visuals.GetNode<MegaLabel>("Label");
        CanvasItem[] replaced = [visuals.GetNode<TextureRect>("Image"), label,
            visuals.GetNode<Control>("Glow"), visuals.GetNode<Control>("GlowVfx")];
        var skin = new PersonaEndTurnSkin
        {
            _button = button, _nativeLabel = label, _originalSize = button.Size,
            _originalScale = button.Scale, _originalPivot = button.PivotOffset
        };
        foreach (var node in replaced) skin._originalVisibility.Add((node, node.Visible));
        if (existing != null)
        {
            visuals.RemoveChild(existing);
            existing.QueueFree();
        }
        visuals.AddChild(skin);
        skin._applied = true;
        try
        {
            foreach (var node in replaced) node.Hide();
            // 接入时停止已按旧布局启动的位移动画，后续动画只读取本实例适配后的显示位置。
            StopPositionTween(button);
            button.PivotOffset = Vector2.Zero;
            button.Scale = Vector2.One * DisplayScale;
            button.Size = new Vector2(210, 210);
            button.Position = button.Get(NEndTurnButton.PropertyName.ShowPos).AsVector2();
            return skin;
        }
        catch
        {
            skin.Restore();
            throw;
        }
    }

    private static bool LayoutPatchInstalled(string property, Type patchType) =>
        Harmony.GetPatchInfo(AccessTools.DeclaredPropertyGetter(typeof(NEndTurnButton), property))
            ?.Postfixes.Any(patch => patch.PatchMethod.DeclaringType == patchType) == true;

    internal static bool IsApplied(NEndTurnButton button) =>
        button.GetNodeOrNull<PersonaEndTurnSkin>(NodePath)?._applied == true;

    /// <summary>只更新展示文字，原生标签继续接收本体的回合、撤销和本地化更新。</summary>
    internal void Refresh(string endText)
    {
        var text = endText.StartsWith("结束回合", StringComparison.Ordinal) ? "结束\n" + endText[2..] : endText;
        _title.Text = text;
        PersonaCombatHudView.FitText(_title, text, 54, 170, 93);
        var twoLines = text.Contains('\n');
        _subTitle.Position = new Vector2(34, twoLines ? 121.5f : 103.5f);
        _subTitle.AddThemeFontSizeOverride("font_size", twoLines ? 20 : 24);
    }

    /// <summary>读取原生焦点、按压与启用状态绘制皮肤，不创建第二套输入状态。</summary>
    public override void _Process(double delta)
    {
        if (!_applied || !GodotObject.IsInstanceValid(_button)) return;
        var enabled = _button!.IsEnabled;
        _circle.Texture = enabled && _button.Get(NClickableControl.PropertyName.IsFocused).AsBool()
            ? _hoverTexture : _normalTexture;
        Modulate = enabled ? Colors.White : new Color(0.6f, 0.6f, 0.6f);
        Scale = enabled && _button.Get(NClickableControl.PropertyName._isPressed).AsBool()
            ? Vector2.One * 0.75f : Vector2.One;
    }

    /// <summary>离场或异常时恢复原实例的显示属性；不重建按钮、不更改焦点或热键绑定。</summary>
    internal void Restore(bool removeNode = true)
    {
        if (!_applied) return;
        _applied = false;
        Hide();
        foreach (var (node, visible) in _originalVisibility)
            if (GodotObject.IsInstanceValid(node)) node.Visible = visible;
        if (GodotObject.IsInstanceValid(_button))
        {
            StopPositionTween(_button!);
            _button!.Scale = _originalScale;
            _button.PivotOffset = _originalPivot;
            _button.Size = _originalSize;
            // 战斗结束时原生状态已是 Hidden，恢复时不能把已退场的按钮重新放回屏幕。
            var hidden = AccessTools.Field(typeof(NEndTurnButton), "_state").GetValue(_button)?.ToString() == "Hidden";
            _button.Position = _button.Get(hidden ? NEndTurnButton.PropertyName.HidePos : NEndTurnButton.PropertyName.ShowPos).AsVector2();
        }
        if (removeNode)
        {
            GetParent()?.RemoveChild(this);
            QueueFree();
        }
    }

    private static void StopPositionTween(NEndTurnButton button)
    {
        if (button.Get(NEndTurnButton.PropertyName._positionTween).AsGodotObject() is Tween tween
            && GodotObject.IsInstanceValid(tween)) tween.Kill();
    }

    public override void _ExitTree() => Restore(false);
}
