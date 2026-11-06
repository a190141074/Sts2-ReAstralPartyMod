// 用途：在独立无窗口 Godot 项目中验证原版本地化加载链和鼠鼠β三层附魔预览。
// 作者：待填写。
// 修改记录：2026-11-06，增加引擎环境检查，不启动游戏场景或连接联机。
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.TestSupport;
using Environment = System.Environment;

public partial class Harness : Node
{
    private int _checks;

    /// <summary>执行隔离检查并退出测试引擎。无入参、无返回值；所有异常记录为失败退出码。</summary>
    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            var root = Environment.GetEnvironmentVariable("MOUSY_BETA_TEST_ROOT")!;
            Check(ProjectSettings.LoadResourcePack(Environment.GetEnvironmentVariable("MOUSY_BETA_GAME_PCK")!), "挂载原版资源失败");
            Check(ProjectSettings.LoadResourcePack(System.IO.Path.Combine(root, "_build_out/ReAstralPartyMod/lib/0.107.1/ReAstralPartyMod.pck")), "挂载产物失败");
            var manifest = JsonSerializer.Deserialize<ModManifest>(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ReAstralPartyMod.json")), new JsonSerializerOptions { IncludeFields = true })!;
            ((List<Mod>)typeof(ModManager).GetField("_mods", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!)
                .Add(new Mod { path = root, state = ModLoadState.Loaded, manifest = manifest });
            typeof(ModManager).GetProperty("State")!.SetValue(null, ModManagerState.Initialized);
            var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
            typeof(LocManager).GetProperty("Instance")!.SetValue(null, loc);
            typeof(LocManager).GetField("_localeChangeCallbacks", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(loc, new List<LocManager.LocaleChangeCallback>());
            typeof(LocManager).GetMethod("LoadLocFormatters", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(loc, null);
            var modAssembly = Assembly.Load("ReAstralPartyMod");
            // 独立测试进程没有游戏启动器，必须显式登记原版与模组的场景脚本。
            STS2RitsuLib.RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(MegaCrit.Sts2.Core.Nodes.NGame).Assembly);
            STS2RitsuLib.RitsuLibFramework.EnsureGodotScriptsRegistered(modAssembly);
            var text = modAssembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaText", true)!;
            var get = text.GetMethod("Get")!;
            var preview = modAssembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Utils.MousyBetaCardCommands", true)!.GetMethod("CreatePreview")!;
            MousyModelChecks.Register(modAssembly);
            ModelDb.Init();
            ModelIdSerializationCache.Init();
            MousyModelChecks.InitializeCache();
            ModelDb.InitIds();
            foreach (var language in new[] { "eng", "zhs", "jpn" })
            {
                // 使用原版目录枚举和模组合并流程，不直接注入最终文本表。
                loc.SetLanguage(language);
                using var source = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ReAstralPartyMod/localization", language, "settings_ui.json")));
                foreach (var entry in source.RootElement.EnumerateObject().Where(p => p.Name.StartsWith("RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.")))
                {
                    Check(loc.GetTable("settings_ui").GetLocString(entry.Name).GetRawText() == entry.Value.GetString(), "实际加载文案与三语文件不一致");
                    var shortKey = entry.Name["RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.".Length..];
                    var formatted = (string)get.Invoke(null, [shortKey, shortKey is "energy" or "Promote.description" ? 3 : null])!;
                    Check(!string.IsNullOrWhiteSpace(formatted) && !formatted.Contains("{Amount}"), "指令文本格式化失败");
                }
                try { loc.GetTable("mousy_beta_ui"); throw new InvalidOperationException("废弃的独立表仍存在。"); }
                catch (LocException) { _checks++; }
                VerifyPreview(preview, ModelDb.Card<StrikeIronclad>().ToMutable(), ModelDb.Enchantment<Sharp>());
                VerifyPreview(preview, ModelDb.Card<DefendIronclad>().ToMutable(), ModelDb.Enchantment<Adroit>());
                VerifyCommandTips(modAssembly, text);
                MousyModelChecks.Run(modAssembly, Check);
            }
            VerifyScreen(modAssembly);
            await UiChecks.Run(this, modAssembly, Check);
            GD.Print($"MOUSY_BETA_GODOT_PASS checks={_checks}；覆盖本地化真实加载、三层模型预览、三选一收尾、实际原生提示、动画布局和节点层级，未覆盖真实战斗或联机。");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("MOUSY_BETA_GODOT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>对比新增和叠加附魔的预览与实际效果。入参为预览入口、可变牌和附魔，无返回值；断言失败抛出异常。</summary>
    private void VerifyPreview(MethodInfo preview, CardModel source, EnchantmentModel enchantment)
    {
        var original = source.Enchantment;
        var instance = (EnchantmentModel)preview.Invoke(null, [enchantment, source])!;
        var description = instance.DynamicDescription.GetFormattedText();
        Check(source.Enchantment == original, "预览改变了原牌附魔");
        Check(instance.Amount == 3, "提示预览并非三层");
        Check(instance.HoverTips.Any(), "预览没有原生提示");
        var applied = CardCmd.Enchant(enchantment.ToMutable(), source, 3)!;
        Check(applied.Amount == 3, "实际新增附魔并非三层");
        Check(description == applied.DynamicDescription.GetFormattedText(), "三层预览与实际不同");
        if (!enchantment.IsStackable)
        {
            Check(!enchantment.CanEnchant(source), "不可叠加附魔没有拒绝再次添加");
            Check(!ModelDb.Enchantment<Sharp>().CanEnchant(ModelDb.Card<DefendIronclad>().ToMutable()), "伤害附魔没有限制牌型");
            return;
        }
        var stackedPreview = ((EnchantmentModel)preview.Invoke(null, [enchantment, source])!).DynamicDescription.GetFormattedText();
        Check(source.Enchantment!.Amount == 3, "叠加预览改变了原牌层数");
        CardCmd.Enchant(enchantment.ToMutable(), source, 3);
        Check(source.Enchantment.Amount == 6, "叠加结果错误");
        Check(stackedPreview == source.Enchantment.DynamicDescription.GetFormattedText(), "叠加预览与实际不同");
    }

    /// <summary>验证真实候选控件在确认、取消和退出回调后的幂等完成。入参为模组程序集，无返回值；断言或界面构造失败抛出异常。</summary>
    private void VerifyScreen(Assembly assembly)
    {
        var type = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.MousyBetaEnchantmentScreen", true)!;
        var card = ModelDb.Card<StrikeIronclad>().ToMutable();
        var options = ModelDb.DebugEnchantments.Where(model => model.GetType().Namespace == typeof(Sharp).Namespace
            && model is not DeprecatedEnchantment && model.CanEnchant(card)).OrderBy(model => model.Id.Entry).Take(3).ToArray();
        Check(options.Length == 3, "实际合法池不能提供三个候选");
        foreach (var scenario in new[] { "first", "second", "third", "cancel", "forced", "exit" })
        {
            var screen = (Control)Activator.CreateInstance(type, BindingFlags.NonPublic | BindingFlags.Instance,
                null, [card, options], null)!;
            var result = (TaskCompletionSource<int>)type.GetField("_result", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(screen)!;
            var complete = type.GetMethod("Complete", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var expected = scenario == "first" ? 0 : scenario == "second" ? 1 : scenario == "third" ? 2 : -1;
            if (scenario is "first" or "second" or "third" or "cancel") complete.Invoke(screen, [expected, false]);
            else if (scenario == "forced") type.GetMethod("AfterOverlayClosed")!.Invoke(screen, null);
            else type.GetMethod("_ExitTree")!.Invoke(screen, null);
            Check(result.Task.IsCompletedSuccessfully, "界面收尾未完成选择任务");
            Check(result.Task.Result == expected, "确认或取消结果错误");
            complete.Invoke(screen, [-1, false]);
            type.GetMethod("AfterOverlayClosed")!.Invoke(screen, null);
            Check(result.Task.Result == expected, "重复收尾改变了原结果");
        }
    }

    /// <summary>核对原生指令提示的动态费用和无持有者安全性。入参为程序集和文本类型，无返回值；断言失败抛出异常。</summary>
    private void VerifyCommandTips(Assembly assembly, Type text)
    {
        var command = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta.MousyBetaCommand", true)!;
        var factory = text.GetMethod("CommandTip")!;
        var promote = Enum.Parse(command, "Promote");
        var tip = (MegaCrit.Sts2.Core.HoverTips.HoverTip)factory.Invoke(null, [promote, null, ""])!;
        Check(tip.Description.Contains("5") && !tip.Description.Contains("{Amount}"), "图鉴首档费用未安全格式化");
        var relic = ModelDb.GetById<RelicModel>(ModelDb.GetId(assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonMousyLianBeta", true)!)).ToMutable();
        foreach (var (promotions, combats, expected) in new[] { (0, 0, 5), (1, 0, 6), (2, 0, 8), (3, 0, 11), (4, 0, 15), (4, 20, 0) })
        {
            relic.GetType().GetProperty("AstralParty_MousyBetaPromotions")!.SetValue(relic, promotions);
            relic.GetType().GetProperty("AstralParty_MousyBetaCompletedCombats")!.SetValue(relic, combats);
            tip = (MegaCrit.Sts2.Core.HoverTips.HoverTip)factory.Invoke(null, [promote, relic, ""])!;
            Check(tip.Description.Contains(expected.ToString()) && !tip.Description.Contains("{Amount}"), "升变提示费用与结算边界不一致");
        }
        relic.GetType().GetProperty("AstralParty_MousyBetaPromotions")!.SetValue(relic, 5);
        tip = (MegaCrit.Sts2.Core.HoverTips.HoverTip)factory.Invoke(null, [promote, relic, ""])!;
        Check(tip.Description.Contains(MegaCrit.Sts2.Core.Localization.LocManager.Instance.GetTable("settings_ui")
            .GetLocString("RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.promotion_limit").GetFormattedText()), "升变上限提示缺失");
    }

    /// <summary>验证断言并累计数量。入参为条件与说明，无返回值；失败抛出异常。</summary>
    private void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }
}
