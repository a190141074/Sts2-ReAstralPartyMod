// 用途：在独立 Godot 项目中验证真实 NRelic 生命周期和生产筹码描边补丁。
// 约束：只挂载相关图标覆盖与描边补丁，不启动游戏、不连接联机，也不写游戏存档。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.TestSupport;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using STS2RitsuLib.Content;
using Environment = System.Environment;

/// <summary>按生产程序集执行空模型、品质颜色和节点复用回归。</summary>
public partial class Harness : Node
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Assembly ModAssembly = typeof(TokenBlueDie4).Assembly;
    private static readonly MethodInfo Reload = AccessTools.Method(typeof(NRelic), "Reload");
    private int _checks;

    /// <summary>加载真实资源并验证生产补丁；失败保留完整异常并返回非零退出码。</summary>
    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            ModelSetup.LoadResources(
                Environment.GetEnvironmentVariable("TOKEN_OUTLINE_GAME_PCK")!,
                Environment.GetEnvironmentVariable("TOKEN_OUTLINE_MOD_PCK")!);
            RegisterProductionPatches();
            RegisterUnboundModelPatch();
            await VerifyUnboundModelAsync();
            ModelSetup.Initialize(
                Environment.GetEnvironmentVariable("TOKEN_OUTLINE_ROOT")!,
                Environment.GetEnvironmentVariable("TOKEN_OUTLINE_GAME_PCK")!,
                Environment.GetEnvironmentVariable("TOKEN_OUTLINE_MOD_PCK")!);
            await VerifyColorsAndReuseAsync();
            await VerifyConcealedEntryAsync();
            GD.Print($"TOKEN_OUTLINE_GODOT_PASS checks={_checks}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("TOKEN_OUTLINE_GODOT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>仅注册当前生产描边和 RitsuLib 图标覆盖，避免其他补丁干扰测试。</summary>
    private static void RegisterProductionPatches()
    {
        var harmony = new Harmony("token_outline_regression");
        var helper = ModAssembly.GetType(
            "ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenRelicOutlineHelper", true)!;
        helper.GetMethod("Register", All)!.Invoke(null, null);
        var runtime = typeof(ModContentRegistry).Assembly;
        foreach (var (name, property) in new[]
                 {
                     ("RelicTexturePatch", "Icon"),
                     ("RelicIconOutlineTexturePatch", "IconOutline")
                 })
        {
            var patch = runtime.GetType("STS2RitsuLib.Scaffolding.Content.Patches." + name, true)!;
            harmony.Patch(AccessTools.PropertyGetter(typeof(RelicModel), property),
                prefix: new HarmonyMethod(patch.GetMethod("Prefix", All)!));
        }
    }

    private static void RegisterUnboundModelPatch()
    {
        var outlinePatch = ModAssembly.GetType(
            "ReAstralPartyMod.ReAstralPartyCardCode.Patches.TokenRelicOutlinePatch", true)!;
        new Harmony("token_outline_regression").Patch(Reload,
            postfix: new HarmonyMethod(outlinePatch.GetMethod("Postfix", All)!));
    }

    /// <summary>复现原生先入树后绑定模型的顺序，直接重载使补丁异常不能被 Godot 回调吞掉。</summary>
    private async Task VerifyUnboundModelAsync()
    {
        var node = CreateRelicNode();
        AddChild(node);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(node.IsNodeReady(), "真实遗物节点没有完成 _Ready。");
        Check(AccessTools.Field(typeof(NRelic), "_model").GetValue(node) == null,
            "空模型复现意外提前绑定了模型。");
        Reload.Invoke(node, null);
        Check(true, "空模型重载完成。");
        node.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>检查三档品质及筹码节点改用普通遗物后的原色恢复。</summary>
    private async Task VerifyColorsAndReuseAsync()
    {
        var node = CreateRelicNode();
        AddChild(node);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var original = node.Outline.SelfModulate;
        foreach (var (model, hex) in new (RelicModel, string)[]
                 {
                     (ModelDb.Relic<TokenBlueDie4>(), "00ccfd"),
                     (ModelDb.Relic<TokenPurpleBasicScope>(), "b805f9"),
                     (ModelDb.Relic<TokenGoldVitamin>(), "f7a405")
                 })
        {
            node.Model = model;
            Check(node.Icon.Texture != null, "模型绑定后原生 setter 没有正常重载图标。");
            var expected = new Color(hex) { A = 0.66f };
            Check(node.Outline.SelfModulate.IsEqualApprox(expected), $"{model.Id} 的描边颜色不符合品质。");
            Check(node.Outline.Texture == GetProductionOutline(model), "原生描边未使用注册的生产轮廓。");
            Reload.Invoke(node, null);
            Check(node.Outline.SelfModulate.IsEqualApprox(expected), "重复 Reload 改变了品质颜色。");
        }
        node.Model = ModelDb.Relic<BurningBlood>();
        Check(node.Outline.SelfModulate.IsEqualApprox(original), "普通遗物继承了旧筹码的颜色。");
        Reload.Invoke(node, null);
        Check(node.Outline.SelfModulate.IsEqualApprox(original), "普通遗物重复重载没有保留原色。");
        node.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>使用原生图鉴条目检查未知剪影，并验证已着色节点转入隐藏容器时恢复原色。</summary>
    private async Task VerifyConcealedEntryAsync()
    {
        // 原生图鉴工厂在 TestMode 下会省略遗物视图，这里验证真实界面创建路径。
        TestMode.IsOn = false;
        var model = ModelDb.Relic<TokenPurpleBasicScope>();
        var entry = NRelicCollectionEntry.Create(model, ModelVisibility.NotSeen)
                    ?? throw new InvalidOperationException("原生图鉴工厂没有创建条目。");
        AddChild(entry);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(entry.ModelVisibility == ModelVisibility.NotSeen, "图鉴条目没有保留未知状态。");
        Check(AccessTools.Field(typeof(NRelicCollectionEntry), "_relicNode").GetValue(entry) is NRelic,
            "原生图鉴没有创建真实遗物视图，无法验证隐藏状态。");
        var node = CreateRelicNode();
        AddChild(node);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var original = node.Outline.SelfModulate;
        node.Model = model;
        Check(!node.Outline.SelfModulate.IsEqualApprox(original), "节点未先获得筹码颜色，无法验证恢复。");
        node.Reparent(entry);
        Reload.Invoke(node, null);
        Check(node.Outline.SelfModulate.IsEqualApprox(original), "隐藏图鉴条目保留了品质颜色。");
        node.Model = ModelDb.Relic<TokenGoldVitamin>();
        Check(node.Outline.SelfModulate.IsEqualApprox(original), "隐藏条目重新绑定模型后泄露品质颜色。");
        entry.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static NRelic CreateRelicNode()
    {
        var path = (string)AccessTools.Field(typeof(NRelic), "_scenePath").GetValue(null)!;
        return GD.Load<PackedScene>(path).Instantiate<NRelic>();
    }

    private static Texture2D? GetProductionOutline(RelicModel model)
    {
        var helper = ModAssembly.GetType(
            "ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenRelicOutlineHelper", true)!;
        return helper.GetMethod("GetOutline", All)!.Invoke(null, new object[] { model }) as Texture2D;
    }

    private void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }
}
