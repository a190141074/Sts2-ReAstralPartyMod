// 用途：组装鼠鼠β附魔选择的原版横幅、图标选项和取消按钮。
// 作者：待填写。
// 修改记录：2026-11-06，入口移至能量球旁、移除冗余提示，附魔三选一使用统一局部布局。
// 历史记录：2026-11-06，新增二选一原生风格布局和窗口缩放。
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaEnchantmentView : Control
{
    private readonly Control _content = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer _options = new() { Alignment = BoxContainer.AlignmentMode.Center,
        MouseFilter = MouseFilterEnum.Ignore };
    private readonly MousyBetaEnchantmentBanner _banner;
    private readonly NChoiceSelectionSkipButton _cancel;
    private readonly string _heading;
    public Control? DefaultFocusedControl => _options.GetChildren().OfType<MousyBetaEnchantmentOption>().FirstOrDefault();

    /// <summary>组装原生风格候选控件。入参为目标牌、候选和完成回调，返回界面；资源与模型异常向上传播。</summary>
    public MousyBetaEnchantmentView(CardModel card, IReadOnlyList<EnchantmentModel> options, Action<int> complete)
    {
        Name = nameof(MousyBetaEnchantmentView);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        if (options.Count is < 1 or > MousyBetaCardCommands.EnchantmentCandidateCount)
            throw new ArgumentOutOfRangeException(nameof(options), "鼠鼠β附魔候选必须为一至三个。");
        _heading = MousyBetaText.Get("enchant_choose");
        AddChild(_content);
        try
        {
            // 模型预览先完成，资源或说明失败时不能留下已经暂停的选择。
            var previews = options.Select(option => MousyBetaCardCommands.CreatePreview(option, card)).ToArray();
            _banner = new MousyBetaEnchantmentBanner(_heading);
            _content.AddChild(_banner);
            _options.AddThemeConstantOverride("separation", 48);
            _content.AddChild(_options);
            for (var index = 0; index < previews.Length; index++)
            {
                var selectedIndex = index;
                var option = new MousyBetaEnchantmentOption(previews[index]);
                option.Pressed += () => complete(selectedIndex);
                _options.AddChild(option);
            }
            _cancel = ResourceLoader.Load<PackedScene>("res://scenes/ui/choice_selection_skip_button.tscn")
                .Instantiate<NChoiceSelectionSkipButton>();
            _cancel.Connect(NChoiceSelectionSkipButton.SignalName.Released,
                Callable.From<NChoiceSelectionSkipButton>(_ => complete(-1)));
            _content.AddChild(_cancel);
        }
        catch
        {
            Free();
            throw;
        }
    }

    /// <summary>在原生子节点记录动画位置前布置界面。无入参、无返回值，不主动抛出异常。</summary>
    public override void _EnterTree() => UpdateLayout();

    /// <summary>设置原版标题、取消文本和动画。无入参、无返回值；原生控件异常向上传播。</summary>
    public override void _Ready()
    {
        _cancel.GetNode<MegaLabel>("Label").SetTextAutoSize(MousyBetaText.Get("cancel"));
        Resized += UpdateLayout;
        // 同一布局统一负责原生控件位置，不叠加窗口坐标和父容器坐标。
        GetTree().Root.SizeChanged += UpdateLayout;
        UpdateLayout();
        _banner.AnimateIn();
        _cancel.AnimateIn();
    }

    /// <summary>按窗口尺寸缩放居中布局。无入参、无返回值，不主动抛出异常。</summary>
    private void UpdateLayout()
    {
        var size = Size.X > 0 && Size.Y > 0 ? Size : GetViewportRect().Size;
        if (size.X <= 0 || size.Y <= 0) return;
        var scale = Math.Min(1f, Math.Min(size.X / 1000f, size.Y / 720f));
        _content.Scale = Vector2.One * scale;
        _content.Size = new Vector2(1000, 720);
        _content.Position = (size - _content.Size * scale) / 2;
        _banner.Place(new Vector2((1000 - _banner.Size.X) / 2, 65));
        var width = _options.GetChildCount() * 250 + Math.Max(0, _options.GetChildCount() - 1) * 48;
        _options.Position = new Vector2((1000 - width) / 2f, 240);
        _options.Size = new Vector2(width, 270);
        _cancel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _cancel.Position = new Vector2((1000 - _cancel.Size.X) / 2, 610);
    }

    /// <summary>收尾时禁用交互并清理提示。无入参、无返回值，不主动抛出异常。</summary>
    public void Close()
    {
        foreach (var option in _options.GetChildren().OfType<MousyBetaEnchantmentOption>()) option.Close();
        if (_cancel.IsNodeReady()) _cancel.Disable();
        Hide();
    }

    /// <summary>释放窗口监听并清理选项提示。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree()
    {
        Resized -= UpdateLayout;
        GetTree().Root.SizeChanged -= UpdateLayout;
        Close();
    }
}
