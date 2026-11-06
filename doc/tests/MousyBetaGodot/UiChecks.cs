// 用途：在隔离引擎中核验原生提示的创建清理和指令栏节点层级。
// 作者：待填写。
// 修改记录：2026-11-06，增加真实原生提示控件检查，不执行游戏入口。
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;

internal static class UiChecks
{
    /// <summary>执行节点和原生提示检查。入参为测试宿主、模组程序集与断言回调，无返回值；断言失败抛出异常。</summary>
    public static async Task Run(Node host, Assembly assembly, Action<bool, string> check)
    {
        var root = new IsolatedUiRoot();
        var container = new Control();
        root.AddChild(container);
        host.AddChild(root);
        typeof(NGame).GetProperty("Instance")!.SetValue(null, root);
        typeof(NGame).GetProperty("HoverTipsContainer")!.SetValue(root, container);
        var input = new NInputManager();
        var hotkeys = new NHotkeyManager();
        typeof(NGame).GetProperty("InputManager")!.SetValue(root, input);
        typeof(NGame).GetProperty("HotkeyManager")!.SetValue(root, hotkeys);
        try
        {
            VerifyTips(root, assembly, check);
            VerifyLayer(root, assembly, check);
            await VerifyEnchantmentView(root, assembly, check);
            FloatingChecks.Run(root, assembly, check);
        }
        finally
        {
            NHoverTipSet.Clear();
            root.Free();
            input.Free();
            hotkeys.Free();
            typeof(NGame).GetProperty("Instance")!.SetValue(null, null);
        }
    }

    /// <summary>核对原生横幅、取消按钮和图标选项的实际就绪流程。入参为隔离根节点、程序集和断言回调，无返回值；断言失败抛出异常。</summary>
    private static async Task VerifyEnchantmentView(Node root, Assembly assembly, Action<bool, string> check)
    {
        var screenType = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.MousyBetaEnchantmentScreen", true)!;
        var card = ModelDb.Card<StrikeIronclad>().ToMutable();
        var pool = ModelDb.DebugEnchantments.Where(model => model.GetType().Namespace == typeof(Sharp).Namespace
            && model is not DeprecatedEnchantment && model.CanEnchant(card)).OrderBy(model => model.Id.Entry).Take(3).ToArray();
        check(pool.Length == 3, "实际附魔池未提供三个合法候选");
        foreach (var count in new[] { 1, 2, 3 })
        {
            var screen = (Control)Activator.CreateInstance(screenType, BindingFlags.NonPublic | BindingFlags.Instance,
                null, [card, pool.Take(count).ToArray()], null)!;
            screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
            screen.Size = new Vector2(1280, 720);
            root.AddChild(screen);
            var view = (Control)screenType.GetField("_view", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(screen)!;
            var options = (Control)view.GetType().GetField("_options", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;
            var banner = (Control)view.GetType().GetField("_banner", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;
            var cancel = (NChoiceSelectionSkipButton)view.GetType().GetField("_cancel", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;
            check(view.IsNodeReady() && banner.IsNodeReady() && cancel.IsNodeReady(), "横幅或原生取消按钮未完成就绪");
            check(banner.GetNode<MegaCrit.Sts2.addons.mega_text.MegaLabel>("Label").Text
                == MegaCrit.Sts2.Core.Localization.LocManager.Instance.GetTable("settings_ui")
                    .GetLocString("RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.enchant_choose").GetFormattedText(),
                "横幅残留卡名或层数说明");
            check(options.GetChildCount() == count, "图标候选数量错误");
            var option = (Button)options.GetChild(0);
            check(option.GetNode<TextureRect>("Icon").Texture != null, "附魔图标缺失");
            check(cancel.GetNode<MegaCrit.Sts2.addons.mega_text.MegaLabel>("Label").Text
                == MegaCrit.Sts2.Core.Localization.LocManager.Instance.GetTable("settings_ui")
                    .GetLocString("RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.cancel").GetFormattedText(), "原生取消按钮文本错误");
            option.EmitSignal(Control.SignalName.MouseEntered);
            var active = (System.Collections.IDictionary)typeof(NHoverTipSet).GetField("_activeHoverTips", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            check(active.Contains(option), "附魔选项没有创建原生提示");
            await root.ToSignal(root.GetTree().CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
            VerifyCentered(banner, options, cancel, check);
            // 测试直接指定尺寸，先取消铺满父节点的锚点，避免引擎覆盖测试输入尺寸。
            view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
            foreach (var size in new[] { new Vector2(960, 540), new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1440) })
            {
                view.Size = size;
                view.GetType().GetMethod("UpdateLayout", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(view, null);
                var content = (Control)view.GetType().GetField("_content", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;
                check(content.Position.X >= 0 && content.Position.Y >= 0
                    && content.Position.X + content.Size.X * content.Scale.X <= size.X + 1
                    && content.Position.Y + content.Size.Y * content.Scale.Y <= size.Y + 1, "附魔界面缩放越出窗口");
                await root.ToSignal(root.GetTree().CreateTimer(0.05), SceneTreeTimer.SignalName.Timeout);
                VerifyCentered(banner, options, cancel, check);
            }
            cancel.EmitSignal(NChoiceSelectionSkipButton.SignalName.Released, cancel);
            var result = (System.Threading.Tasks.TaskCompletionSource<int>)screenType.GetField("_result", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(screen)!;
            check(result.Task.IsCompletedSuccessfully && result.Task.Result == -1, "原生取消按钮没有结束等待");
            check(!active.Contains(option), "候选关闭残留原生提示");
            screen.Free();
        }
    }

    /// <summary>检查标题、选项和取消按钮共用中心线。入参为三个控件和断言，无返回值；失败抛出异常。</summary>
    private static void VerifyCentered(Control banner, Control options, Control cancel, Action<bool, string> check)
    {
        foreach (var control in new[] { banner, options, cancel })
            check(Math.Abs(control.Position.X + control.Size.X / 2 - 500) < 1, "动画结束或缩放后中心线偏移");
        check(Math.Abs(banner.Position.Y - 65) < 1 && Math.Abs(cancel.Position.Y - 610) < 1,
            "原生动画覆盖标题或取消按钮的局部位置");
        check(banner.Position.Y + banner.Size.Y < options.Position.Y
            && options.Position.Y + options.Size.Y < cancel.Position.Y, "标题、候选和取消按钮相互遮挡");
    }

    /// <summary>核对实际原生提示集合的生命周期。入参为隔离根节点、程序集和断言回调，无返回值；断言失败抛出异常。</summary>
    private static void VerifyTips(Node root, Assembly assembly, Action<bool, string> check)
    {
        var text = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaText", true)!;
        var command = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaCommand", true)!;
        var tip = (HoverTip)text.GetMethod("CommandTip")!.Invoke(null, [Enum.Parse(command, "Refresh"), null, ""])!;
        var owner = new Button { Disabled = true, Size = new Vector2(120, 55), Position = new Vector2(100, 100) };
        root.AddChild(owner);
        var bindingType = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaHoverTips", true)!;
        var binding = Activator.CreateInstance(bindingType, [owner, (Func<IEnumerable<IHoverTip>>)(() => [tip])])!;
        var active = typeof(NHoverTipSet).GetField("_activeHoverTips", BindingFlags.NonPublic | BindingFlags.Static)!;
        var activeTips = (System.Collections.IDictionary)active.GetValue(null)!;
        owner.EmitSignal(Control.SignalName.MouseEntered);
        check(activeTips.Contains(owner), "禁用按钮没有创建真实原生提示");
        var set = (NHoverTipSet)activeTips[owner]!;
        check(set.GetChildren().Any(), "原生提示集合没有内容节点");
        owner.EmitSignal(Control.SignalName.FocusEntered);
        check(activeTips.Count == 1, "鼠标与焦点重复创建提示");
        bindingType.GetMethod("Refresh")!.Invoke(binding, [true, "费用变化"]);
        check(activeTips.Count == 1, "提示刷新留下重复集合");
        bindingType.GetMethod("Refresh")!.Invoke(binding, [false, "选择中"]);
        check(!activeTips.Contains(owner), "进入选择后提示没有清除");
        bindingType.GetMethod("Refresh")!.Invoke(binding, [true, "恢复"]);
        check(activeTips.Contains(owner), "恢复后原生提示不能重新显示");
        owner.Hide();
        check(!activeTips.Contains(owner), "隐藏控件没有清除提示");
        ((IDisposable)binding).Dispose();
        ((IDisposable)binding).Dispose();
        owner.Free();
        check(activeTips.Count == 0, "节点释放残留原生提示");
    }

    /// <summary>核对实际指令栏位于手牌之前及选牌恢复顺序。入参为宿主、程序集和断言回调，无返回值；断言失败抛出异常。</summary>
    private static void VerifyLayer(Node root, Assembly assembly, Action<bool, string> check)
    {
        var ui = new Control();
        var hand = new Control { Name = "Hand", MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(new Control());
        ui.AddChild(hand);
        ui.AddChild(new Control());
        root.AddChild(ui);
        var type = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaCommandBar", true)!;
        var command = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaCommand", true)!;
        var callbackType = typeof(Action<>).MakeGenericType(command);
        var callback = System.Linq.Expressions.Expression.Lambda(callbackType,
            System.Linq.Expressions.Expression.Empty(), System.Linq.Expressions.Expression.Parameter(command)).Compile();
        var bar = (Control)Activator.CreateInstance(type, [callback])!;
        var controller = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaUiController", true)!;
        controller.GetMethod("AttachBelowHand", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [ui, hand, bar]);
        check(bar.ZIndex == 0 && bar.GetIndex() < hand.GetIndex(), "指令栏仍位于手牌上层");
        check(bar.MouseFilter == Control.MouseFilterEnum.Ignore, "指令栏背景拦截鼠标");
        var original = hand.GetIndex();
        ui.MoveChild(hand, ui.GetChildCount() - 1);
        ui.MoveChild(hand, original);
        check(bar.GetIndex() < hand.GetIndex(), "原版选牌恢复后指令栏覆盖手牌");
        ui.Free();
    }
}

internal partial class IsolatedUiRoot : NGame
{
    /// <summary>进入隔离节点树时不执行游戏初始化。无入参、无返回值、不抛异常。</summary>
    public override void _EnterTree() { }
    /// <summary>测试根节点就绪时不执行游戏启动链。无入参、无返回值、不抛异常。</summary>
    public override void _Ready() { }
    /// <summary>隔离帧不执行游戏逻辑。入参为帧间隔，无返回值、不抛异常。</summary>
    public override void _Process(double delta) { }
    /// <summary>退出隔离节点树时不执行游戏关闭链。无入参、无返回值、不抛异常。</summary>
    public override void _ExitTree() { }
}
