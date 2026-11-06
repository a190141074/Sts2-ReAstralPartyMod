// 用途：在隔离引擎核验浮动菜单、拖动坐标、窗口边界与按键判定。
// 作者：待填写。
// 修改记录：2026-11-06，增加可复现的入口交互检查，不运行真实战斗。
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

internal static class FloatingChecks
{
    private const string Prefix = "ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.";
    private const BindingFlags Methods = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;

    /// <summary>执行浮动入口检查。入参为宿主、程序集和断言回调，无返回值；失败抛出异常。</summary>
    internal static void Run(Node root, Assembly assembly, Action<bool, string> check)
    {
        VerifyLayout(assembly, check);
        VerifyKeys(assembly, check);
        VerifyInteraction(root, assembly, check);
        VerifyEnergyMeasurement(root, assembly, check);
        var data = assembly.GetType(Prefix + "MousyBetaUiPosition", true)!;
        var position = Activator.CreateInstance(data)!;
        data.GetProperty("HasPosition")!.SetValue(position, true);
        data.GetProperty("X")!.SetValue(position, 540);
        data.GetProperty("Y")!.SetValue(position, 42);
        var restored = JsonSerializer.Deserialize(JsonSerializer.Serialize(position, data), data)!;
        check((int)data.GetProperty("X")!.GetValue(restored)! == 540 && (bool)data.GetProperty("HasPosition")!.GetValue(restored)!,
            "独立本地位置数据往返失败");
    }

    /// <summary>检查零尺寸能量容器内可见子控件的测量。入参为宿主、程序集与断言，无返回值；失败抛出异常。</summary>
    private static void VerifyEnergyMeasurement(Node root, Assembly assembly, Action<bool, string> check)
    {
        var ui = new Control { Size = new Vector2(1280, 720), Scale = new Vector2(0.5f, 0.5f) };
        var container = new Control { Size = Vector2.Zero, Position = new Vector2(20, 500) };
        var orb = new Control { Position = new Vector2(10, 20), Size = new Vector2(110, 100) };
        ui.AddChild(container);
        container.AddChild(orb);
        root.AddChild(ui);
        var controller = assembly.GetType(Prefix + "MousyBetaUiController", true)!;
        var measure = controller.GetMethod("VisibleBounds", BindingFlags.NonPublic | BindingFlags.Static)!;
        var bounds = (IReadOnlyList<Rect2>)measure.Invoke(null, [ui, new[] { container, orb }])!;
        check(bounds.Count == 1 && bounds[0] == new Rect2(30, 520, 110, 100),
            "零尺寸父容器或缩放导致能量球区域错误");
        orb.Hide();
        bounds = (IReadOnlyList<Rect2>)measure.Invoke(null, [ui, new[] { container, orb }])!;
        check(bounds.Count == 0, "隐藏能量球仍触发入口默认定位");
        ui.Free();
    }

    /// <summary>核对拖动、菜单跟随与中止状态。入参为宿主、程序集和断言回调，无返回值；失败抛出异常。</summary>
    private static void VerifyInteraction(Node root, Assembly assembly, Action<bool, string> check)
    {
        var type = assembly.GetType(Prefix + "MousyBetaFloatingView", true)!;
        var command = assembly.GetType(Prefix + "MousyBetaCommand", true)!;
        var callbackType = typeof(Action<>).MakeGenericType(command);
        var callback = System.Linq.Expressions.Expression.Lambda(callbackType,
            System.Linq.Expressions.Expression.Empty(), System.Linq.Expressions.Expression.Parameter(command)).Compile();
        var allowed = true;
        var saves = new List<Vector2>();
        var relicType = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonMousyLianBeta", true)!;
        var iconPath = ModelDb.GetById<RelicModel>(ModelDb.GetId(relicType)).PackedIconPath;
        var energy = new Rect2(20, 560, 110, 100);
        var view = (Control)Activator.CreateInstance(type, [callback, (Func<bool>)(() => allowed), null!,
            (Action<Vector2>)(p => saves.Add(p)), iconPath, energy])!;
        var ui = new Control { Size = new Vector2(1280, 720) };
        var hand = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(hand);
        root.AddChild(ui);
        var controller = assembly.GetType(Prefix + "MousyBetaUiController", true)!;
        controller.GetMethod("AttachBelowHand", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [ui, hand, view]);
        var button = view.GetNode<Control>("CommandIcon");
        var menu = (Control)type.GetField("_menu", Methods)!.GetValue(view)!;
        check(view.ZIndex == 0 && view.GetIndex() < hand.GetIndex(), "浮动入口层级高于手牌");
        check(view.MouseFilter == Control.MouseFilterEnum.Ignore && menu.MouseFilter == Control.MouseFilterEnum.Ignore, "浮动背景拦截输入");
        check(!menu.Visible && button.Size == new Vector2(80, 80), "默认菜单或图标大小错误");
        check(button.GetNode<TextureRect>("Icon").Texture != null && button.GetNode<TextureRect>("Icon").Size == new Vector2(68, 68), "指定图标没有加载");
        check(button.Position == new Vector2(142, 570), "默认位置未放在能量球右侧并居中");
        check(button.GetNode<TextureRect>("Icon").Texture.ResourcePath == iconPath, "入口没有使用人格遗物图标");
        button.EmitSignal(Control.SignalName.MouseEntered);
        button.EmitSignal(Control.SignalName.FocusEntered);
        button.EmitSignal(Control.SignalName.MouseExited);
        var active = (System.Collections.IDictionary)typeof(NHoverTipSet).GetField("_activeHoverTips",
            BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        check(!active.Contains(button) && string.IsNullOrEmpty(button.TooltipText), "入口图标创建或残留提示");
        check(!menu.GetChildren().SelectMany(child => child.GetChildren()).OfType<Label>().Any(), "菜单残留底部标题行");
        Call(view, "BeginInteraction", new Vector2(500, 200));
        Call(view, "ContinueDrag", new Vector2(509, 200));
        Call(view, "CompleteInteraction");
        check(menu.Visible && saves.Count == 0, "阈值内点击没有展开或错误保存位置");
        Call(view, "ToggleMenu");
        var old = button.Position;
        Call(view, "BeginInteraction", new Vector2(500, 200));
        Call(view, "ContinueDrag", new Vector2(520, 220));
        Call(view, "CompleteInteraction");
        check(!menu.Visible && saves.Count == 1 && button.Position == old + new Vector2(20, 20), "拖动误触开关或没有保存");
        Call(view, "CompleteInteraction");
        check(saves.Count == 1, "重复松开重复保存");
        ui.Scale = new Vector2(0.5f, 0.5f);
        old = button.Position;
        Call(view, "BeginInteraction", new Vector2(500, 200));
        Call(view, "ContinueDrag", new Vector2(520, 200));
        Call(view, "CompleteInteraction");
        check(button.Position == old + new Vector2(40, 0), "缩放坐标未转换到战斗界面");
        Call(view, "BeginInteraction", new Vector2(500, 200));
        Call(view, "ContinueDrag", new Vector2(-2000, -2000));
        Call(view, "CompleteInteraction");
        check(button.Position == Vector2.Zero, "拖动越出左上窗口");
        Call(view, "ToggleMenu");
        Call(view, "BeginInteraction", Vector2.Zero);
        Call(view, "Suspend");
        Call(view, "CompleteInteraction");
        check(!menu.Visible && saves.Count == 3, "选择期间中止残留点击或保存");
        allowed = false;
        check(!(bool)Call(view, "ToggleMenu")! && !menu.Visible, "输入被屏蔽时仍可展开");
        allowed = true;
        Call(view, "ToggleMenu");
        var buttons = (System.Collections.IDictionary)menu.GetType().GetField("_buttons", Methods)!.GetValue(menu)!;
        foreach (Button entry in buttons.Values) entry.Text = "Construct  [G]\n1 Energy · 123/123";
        ui.Size = new Vector2(960, 540);
        view._Process(0);
        check(menu.Position.X >= 0 && menu.Position.Y >= 0
            && menu.Position.X + menu.Size.X * menu.Scale.X <= 960.1f
            && menu.Position.Y + menu.Size.Y * menu.Scale.Y <= 540.1f, "真实菜单节点缩放越界");
        check(menu.Size.X >= menu.GetCombinedMinimumSize().X, "长文本尺寸超过菜单实际宽度");
        var restored = (Control)Activator.CreateInstance(type, [callback, (Func<bool>)(() => allowed), new Vector2(350, 180),
            (Action<Vector2>)(_ => { }), iconPath, energy])!;
        ui.AddChild(restored);
        check(restored.GetNode<Control>("CommandIcon").Position == new Vector2(350, 180), "主动保存的位置被新默认位置覆盖");
        ui.Free();
    }

    /// <summary>核对多尺寸、边角与固定控件避让。入参为程序集和断言回调，无返回值；失败抛出异常。</summary>
    private static void VerifyLayout(Assembly assembly, Action<bool, string> check)
    {
        var type = assembly.GetType(Prefix + "MousyBetaLayout", true)!;
        var calculate = type.GetMethod("Calculate", BindingFlags.Static | BindingFlags.NonPublic)!;
        var clamp = type.GetMethod("ClampIcon", BindingFlags.Static | BindingFlags.NonPublic)!;
        var defaultPosition = type.GetMethod("DefaultPosition", BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var bounds in new[] { new Vector2(960, 540), new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1440) })
        {
            Rect2[] obstacles = [new(new Vector2(20, bounds.Y - 120), new Vector2(110, 100)),
                new(new Vector2(bounds.X - 180, bounds.Y - 110), new Vector2(150, 90))];
            var besideEnergy = (Vector2)defaultPosition.Invoke(null, [obstacles[0]])!;
            check(besideEnergy.X == obstacles[0].End.X + 12
                && besideEnergy.Y + 40 == obstacles[0].Position.Y + obstacles[0].Size.Y / 2,
                "不同窗口默认位置没有按真实能量球计算");
            foreach (var requested in new[] { Vector2.Zero, bounds, bounds / 2, new Vector2(30, bounds.Y - 90), new Vector2(bounds.X - 170, bounds.Y - 90) })
            {
                var icon = (Vector2)clamp.Invoke(null, [requested, bounds, obstacles])!;
                var result = calculate.Invoke(null, [icon, bounds, obstacles])!;
                var position = (Vector2)result.GetType().GetProperty("Position")!.GetValue(result)!;
                var size = (Vector2)result.GetType().GetProperty("Size")!.GetValue(result)!;
                var scale = (float)result.GetType().GetProperty("Scale")!.GetValue(result)!;
                var rect = new Rect2(position, size * scale);
                check(position.X >= 0 && position.Y >= 0 && rect.End.X <= bounds.X + 0.1f && rect.End.Y <= bounds.Y + 0.1f, "菜单计算越界");
                check(!obstacles.Any(o => rect.Intersects(o)), "菜单没有避开两侧控件");
                check(!obstacles.Any(o => new Rect2(icon, new Vector2(80, 80)).Intersects(o)), "图标没有避开两侧控件");
                check(!rect.Intersects(new Rect2(icon, new Vector2(80, 80))), "菜单覆盖入口图标");
                check(scale > 0 && scale <= 1, "菜单缩放无效");
            }
        }
    }

    /// <summary>核对菜单按键重复、修饰键与许可。入参为程序集和断言回调，无返回值；失败抛出异常。</summary>
    private static void VerifyKeys(Assembly assembly, Action<bool, string> check)
    {
        var type = assembly.GetType(Prefix + "MousyBetaUiController", true)!;
        var method = type.GetMethod("ShouldToggleMenu", BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var (key, expected) in new[]
        {
            (new InputEventKey { Keycode = Key.Tab, Pressed = true }, true),
            (new InputEventKey { Keycode = Key.Tab, Pressed = true, Echo = true }, false),
            (new InputEventKey { Keycode = Key.Tab, Pressed = false }, false),
            (new InputEventKey { Keycode = Key.Tab, Pressed = true, CtrlPressed = true }, false),
            (new InputEventKey { Keycode = Key.R, Pressed = true }, false)
        })
        {
            check((bool)method.Invoke(null, [key, true])! == expected, "菜单按键判定错误");
            check(!(bool)method.Invoke(null, [key, false])!, "屏蔽期间消费菜单按键");
            key.Dispose();
        }
    }

    /// <summary>调用被测交互入口。入参为节点、方法名和参数，返回调用结果；反射异常向上传播。</summary>
    private static object? Call(Control view, string name, params object[] args) => view.GetType().GetMethod(name, Methods)!.Invoke(view, args);
}
