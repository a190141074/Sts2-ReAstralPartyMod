// 用途：显示图标旁六指令菜单、费用、余次与锁定状态。
// 作者：待填写。
// 修改记录：2026-11-06，入口移至能量球旁、移除冗余提示，附魔三选一使用统一局部布局。
// 历史记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；新增横排指令栏。
using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using ReAstralPartyMod.ReAstralPartyCardCode.Commands;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaCommandBar : PanelContainer
{
    internal static readonly string[] Keys = ["R", "C", "F", "S", "V", "G"];
    private static readonly Color[] ColorsByCommand = [new(0.46f, 0.78f, 0.9f), new(0.88f, 0.7f, 0.37f),
        new(0.95f, 0.55f, 0.34f), new(0.41f, 0.82f, 0.64f), new(0.74f, 0.55f, 0.95f), new(0.6f, 0.71f, 0.98f)];
    private readonly Dictionary<MousyBetaCommand, Button> _buttons = [];
    private readonly Dictionary<MousyBetaCommand, MousyBetaHoverTips> _tips = [];
    private readonly Dictionary<MousyBetaCommand, string> _reasons = [];
    private readonly GridContainer _row;
    private PersonMousyLianBeta? _relic;

    /// <summary>创建底部指令栏。入参为指令回调，返回新控件，不主动抛出异常。</summary>
    public MousyBetaCommandBar(Action<MousyBetaCommand> pressed)
    {
        Name = nameof(MousyBetaCommandBar);
        ZIndex = 0;
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = new StyleBoxFlat { BgColor = new Color(0.045f, 0.035f, 0.065f, 0.94f),
            BorderColor = new Color(0.48f, 0.39f, 0.6f), ContentMarginLeft = 12, ContentMarginRight = 12,
            ContentMarginTop = 8, ContentMarginBottom = 8 };
        panel.SetCornerRadiusAll(12);
        panel.SetBorderWidthAll(1);
        AddThemeStyleboxOverride("panel", panel);
        var root = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        root.AddThemeConstantOverride("separation", 5);
        AddChild(root);
        _row = new GridContainer { Columns = 6, MouseFilter = MouseFilterEnum.Ignore };
        _row.AddThemeConstantOverride("h_separation", 8);
        _row.AddThemeConstantOverride("v_separation", 8);
        root.AddChild(_row);
        foreach (var command in Enum.GetValues<MousyBetaCommand>())
        {
            var button = new Button { SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(100, 55), MouseFilter = MouseFilterEnum.Stop };
            StyleButton(button, ColorsByCommand[(int)command]);
            button.Pressed += () => pressed(command);
            _row.AddChild(button);
            _buttons[command] = button;
            _reasons[command] = "";
            _tips[command] = new MousyBetaHoverTips(button,
                () => [MousyBetaText.CommandTip(command, _relic, _reasons[command])]);
        }
    }

    /// <summary>配置统一按钮皮肤。入参为按钮与强调色，无返回值，不主动抛出异常。</summary>
    internal static void StyleButton(Button button, Color accent)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
        {
            var box = new StyleBoxFlat { BgColor = state == "hover" ? new Color(0.18f, 0.13f, 0.23f, 1)
                    : new Color(0.09f, 0.065f, 0.13f, 1),
                BorderColor = state == "disabled" ? accent.Darkened(0.65f) : accent,
                ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 5, ContentMarginBottom = 5 };
            box.SetCornerRadiusAll(8);
            box.SetBorderWidthAll(state == "focus" ? 2 : 1);
            button.AddThemeStyleboxOverride(state, box);
        }
        button.AddThemeFontSizeOverride("font_size", 18);
        button.AddThemeColorOverride("font_color", accent.Lightened(0.3f));
        button.AddThemeColorOverride("font_disabled_color", accent.Darkened(0.35f));
    }

    /// <summary>刷新只读显示和可用性。入参为人格与是否可输入，无返回值；本地化异常由游戏报告。</summary>
    public void Refresh(PersonMousyLianBeta relic, bool inputAllowed)
    {
        _relic = relic;
        var pending = MousyBetaCommandAction.Pending(relic);
        var tipsAllowed = IsVisibleInTree() && !pending && !MousyBetaChoiceScope.IsSelecting(relic)
            && NOverlayStack.Instance?.Peek() == null;
        var maxEnergy = relic.Owner.PlayerCombatState?.MaxEnergy ?? 0;
        foreach (var (command, button) in _buttons)
        {
            var reason = MousyBetaCommands.UnavailableReason(relic, command);
            button.Disabled = !inputAllowed || pending || reason != "";
            var detail = command switch
            {
                MousyBetaCommand.Lock => MousyBetaText.Get(relic.AstralParty_MousyBetaLockEnabled ? "on" : "off"),
                MousyBetaCommand.Promote => $"{MousyBetaText.Get("energy", MousyBetaCommands.Cost(relic, command))} · {relic.AstralParty_MousyBetaPromotions}/5",
                MousyBetaCommand.Aid => $"{MousyBetaText.Get("energy", 1)} · {Math.Max(0, 3 - relic.AstralParty_MousyBetaAidUsed)}/3",
                MousyBetaCommand.Enchant => $"{MousyBetaText.Get("energy", 1)} · {Math.Max(0, maxEnergy - relic.AstralParty_MousyBetaEnchantUsed)}/{maxEnergy}",
                MousyBetaCommand.Construct => $"{MousyBetaText.Get("energy", 1)} · {Math.Max(0, maxEnergy - relic.AstralParty_MousyBetaConstructUsed)}/{maxEnergy}",
                _ => MousyBetaText.Get("energy", 1) + " · ∞"
            };
            button.Text = $"{MousyBetaText.Get($"{command}.title")}  [{Keys[(int)command]}]\n{detail}";
            if (reason == "" && (!inputAllowed || pending)) reason = "waiting";
            _reasons[command] = reason;
            _tips[command].Refresh(tipsAllowed, $"{reason}|{detail}|{MegaCrit.Sts2.Core.Localization.LocManager.Instance.Language}");
            button.Modulate = command == MousyBetaCommand.Lock && relic.AstralParty_MousyBetaLockEnabled
                ? new Color(1.2f, 1.15f, 0.8f) : Colors.White;
        }
    }

    /// <summary>节点释放时清除全部提示绑定。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree()
    {
        foreach (var tip in _tips.Values) tip.Dispose();
    }

    /// <summary>请求开始时立即清除提示。无入参、无返回值，不主动抛出异常。</summary>
    internal void SuspendTips()
    {
        foreach (var tip in _tips.Values) tip.Refresh(false, "");
    }

    /// <summary>应用图标旁菜单布局。入参为位置、尺寸、缩放与列数，无返回值，不主动抛出异常。</summary>
    internal void ApplyLayout(MousyBetaMenuLayout layout)
    {
        foreach (var button in _buttons.Values) button.AddThemeFontSizeOverride("font_size", 15);
        _row.Columns = layout.Columns;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        Position = layout.Position;
        var size = layout.Size.Max(GetCombinedMinimumSize());
        // 不同语言的按钮最小宽度不同，缩放实际内容以保持计算出的可用边界。
        var fit = Math.Min(layout.Size.X / size.X, layout.Size.Y / size.Y);
        Size = size;
        Scale = Vector2.One * (layout.Scale * fit);
    }
}
