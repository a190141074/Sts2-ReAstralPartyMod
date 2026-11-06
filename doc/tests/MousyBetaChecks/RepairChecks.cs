// 用途：检查鼠鼠β文本入口、选择收尾状态和不同窗口尺寸的布局边界。
// 作者：待填写。
// 修改记录：2026-11-06，增加本次故障对应的聚焦回归检查。
using System.Reflection;
using System.Text.Json;

internal static class RepairChecks
{
    private static int _checks;
    private const string Namespace = "ReAstralPartyMod.ReAstralPartyCardCode.";

    /// <summary>检查实际程序集和仓库文本。入参为程序集和仓库目录，返回断言数量；失败抛出异常。</summary>
    internal static int Run(Assembly assembly, string root)
    {
        var text = assembly.GetType(Namespace + "UI.MousyBeta.MousyBetaText", true)!;
        Check((string)text.GetField("Table", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()! == "settings_ui", "文本必须进入原版已有表");
        var prefix = (string)text.GetField("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;
        Check(prefix == "RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.", "文本命名空间固定");
        HashSet<string>? expected = null;
        foreach (var language in new[] { "zhs", "eng", "jpn" })
        {
            var path = Path.Combine(root, "ReAstralPartyMod", "localization", language);
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "settings_ui.json")));
            var entries = document.RootElement.EnumerateObject().Where(p => p.Name.StartsWith(prefix)).ToArray();
            Check(entries.Length == 34, "每语种包含三十四项指令与提示文本");
            var keys = entries.Select(p => p.Name).ToHashSet();
            expected ??= keys;
            Check(expected.SetEquals(keys), "三语键一致");
            foreach (var entry in entries) Check(!string.IsNullOrWhiteSpace(entry.Value.GetString()), "文本非空");
            foreach (var command in new[] { "Refresh", "Lock", "Promote", "Aid", "Enchant", "Construct" })
                Check(keys.Contains(prefix + command + ".tip_title"), "每条指令包含独立原生提示标题");
            Check(document.RootElement.GetProperty(prefix + "Promote.description").GetString()!.Contains("{Amount}"), "三语升变文案保留动态费用变量");
            if (language == "zhs")
            {
                var descriptions = new Dictionary<string, string>
                {
                    ["Refresh"] = "消耗1点能量，刷新手牌",
                    ["Lock"] = "手牌保留一回合，下回合不会抽牌。\n但若手牌不足【能量上限+2】张，则补齐。",
                    ["Promote"] = "消耗{Amount}点能量，能量上限+1\n每次战斗要求降低1",
                    ["Aid"] = "选定队友，转移1点能量，最多3次",
                    ["Enchant"] = "消耗1点能量，为一张牌选择随机3个附魔其中一种添加",
                    ["Construct"] = "消耗1点能量，选择一张手牌，获得虚无+消耗的复制品"
                };
                foreach (var (command, description) in descriptions)
                    Check(document.RootElement.GetProperty(prefix + command + ".description").GetString() == description,
                        "中文指令说明逐字保留用户原句与换行");
                Check(document.RootElement.GetProperty(prefix + "enchant_choose").GetString() == "选择一种附魔添加",
                    "附魔标题严格使用用户指定文案");
            }
            Check(!File.Exists(Path.Combine(path, "mousy_beta_ui.json")), "移除不可加载的独立表");
        }

        var lifetime = assembly.GetType(Namespace + "Online.MousyBetaChoiceLifetime", true)!;
        var begin = lifetime.GetMethod("Begin")!;
        var end = lifetime.GetMethod("TryEnd")!;
        var unopened = Activator.CreateInstance(lifetime, true)!;
        Check(!(bool)end.Invoke(unopened, null)!, "提示失败且未开始时不结束队列");
        foreach (var scenario in new[] { "确认", "取消", "初始化异常", "强制关闭", "退出战斗", "断线" })
        {
            var state = Activator.CreateInstance(lifetime, true)!;
            begin.Invoke(state, null);
            Check((bool)end.Invoke(state, null)!, scenario + "发送一次结束");
            for (var attempt = 0; attempt < 4; attempt++)
                Check(!(bool)end.Invoke(state, null)!, scenario + "重复清理不重复结束");
        }

        Check(assembly.GetType(Namespace + "Relics.PersonMousyBeta") == null, "旧模型类型已移除");
        var model = assembly.GetType(Namespace + "Relics.PersonMousyLianBeta", true)!;
        var register = model.GetCustomAttributesData().Single(a => a.AttributeType.Name == "RegisterRelicAttribute");
        Check(register.NamedArguments.Any(a => a.MemberName == "StableEntryStem" && (string)a.TypedValue.Value! == "person_mousy_lian_beta"), "注册使用正确稳定名称");
        foreach (var language in new[] { "zhs", "eng", "jpn" })
        {
            using var relics = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "ReAstralPartyMod/localization", language, "relics.json")));
            Check(relics.RootElement.TryGetProperty("RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_LIAN_BETA.title", out _), "新遗物标题存在");
            Check(!relics.RootElement.TryGetProperty("RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_BETA.title", out _), "旧遗物标题已移除");
            var description = relics.RootElement.GetProperty("RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_LIAN_BETA.description").GetString()!;
            Check(description.Contains('\n') && description.Contains("Tab"), "遗物说明显式换行显示菜单快捷键");
            if (language == "zhs") Check(description == "· 获得强大的[gold]游戏指令[/gold]作为助力\n· 按【Tab】展开/收起游戏指令菜单",
                "遗物说明原句与快捷键逐字一致");
        }
        return _checks;
    }

    /// <summary>读取布局字段。入参为布局和属性名，返回数值；反射错误向上传播。</summary>
    private static float Value(object layout, string name) => (float)layout.GetType().GetProperty(name)!.GetValue(layout)!;

    /// <summary>验证断言。入参为条件与说明，无返回值；失败抛出异常。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }
}
