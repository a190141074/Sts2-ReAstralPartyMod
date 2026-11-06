// 用途：针对实际构建程序集核验鼠鼠β的降费、存档类型和同步载荷。
// 作者：待填写。
// 修改记录：2026-11-06，新增聚焦检查，不模拟完整游戏环境。
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;

internal static class Program
{
    private static int _checks;
    private static readonly string Prefix = "ReAstralPartyMod.ReAstralPartyCardCode.";

    /// <summary>执行聚焦检查。入参为模组构建目录，返回退出码；断言失败抛出异常。</summary>
    private static int Main(string[] args)
    {
        var directory = Path.GetFullPath(args[0]);
        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            var path = Path.Combine(directory, name.Name + ".dll");
            return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
        };
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(directory, "ReAstralPartyMod.dll"));
        var commands = assembly.GetType(Prefix + "Commands.MousyBetaCommands", true)!;
        var cost = commands.GetMethod("PromotionCost", BindingFlags.NonPublic | BindingFlags.Static)!;
        var baseline = new[] { 5, 6, 8, 11, 15 };
        for (var level = 0; level < 5; level++)
            for (var combats = 0; combats <= 17; combats++)
                Check((int)cost.Invoke(null, [level, combats])! == Math.Max(0, baseline[level] - combats), "升变费用边界");
        Check((int)cost.Invoke(null, [5, 0])! == 0, "第五次之后费用查询安全");

        var relicType = assembly.GetType(Prefix + "Relics.PersonMousyLianBeta", true)!;
        foreach (var property in relicType.GetProperties().Where(p => p.Name.StartsWith("AstralParty_MousyBeta")))
            Check(property.PropertyType == typeof(int) || property.PropertyType == typeof(bool), "存档属性使用合法整数或布尔类型");
        var requestType = assembly.GetType(Prefix + "Online.MousyBetaCommandRequest", true)!;
        var json = "{\"Command\":4,\"Combat\":2,\"Turn\":3,\"Sequence\":9,\"TargetNetId\":1234,\"LockEnabled\":true,\"RunScope\":567}";
        var request = JsonSerializer.Deserialize(json, requestType)!;
        var roundtrip = JsonDocument.Parse(JsonSerializer.Serialize(request, requestType));
        Check(roundtrip.RootElement.GetProperty("Sequence").GetInt32() == 9, "请求序号往返序列化");
        Check(roundtrip.RootElement.GetProperty("TargetNetId").GetUInt64() == 1234, "队友标识往返序列化");
        Check(roundtrip.RootElement.GetProperty("LockEnabled").GetBoolean(), "锁定目标值往返序列化");
        var cards = assembly.GetType(Prefix + "Utils.MousyBetaCardCommands", true)!;
        Check((int)cards.GetField("EnchantmentAmount")!.GetRawConstantValue()! == 3, "实际程序集附魔参数为三层");
        Check((int)cards.GetField("EnchantmentCandidateCount")!.GetRawConstantValue()! == 3, "实际程序集附魔候选上限为三个");
        _checks += RepairChecks.Run(assembly, Path.GetFullPath(args[1]));
        Console.WriteLine($"鼠鼠β聚焦检查通过：{_checks} 项。覆盖费用、存档、载荷、文本、布局和选择收尾状态；未替代实机联机检查。");
        return 0;
    }

    /// <summary>执行断言。入参为条件与说明，无返回值；失败抛出异常。</summary>
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }

}
