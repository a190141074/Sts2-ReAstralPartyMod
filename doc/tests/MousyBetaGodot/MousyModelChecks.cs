// 用途：隔离验证新遗物身份注册、原版存档往返和三语遗物说明。
// 作者：待填写。
// 修改记录：2026-11-06，覆盖人格改名后的资源与持久化入口。
using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib;
using STS2RitsuLib.Content;

internal static class MousyModelChecks
{
    internal const string Entry = "RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_LIAN_BETA";

    /// <summary>只登记被测模型与前置身份补丁。入参为程序集，无返回值；注册异常向上传播。</summary>
    internal static void Register(Assembly assembly)
    {
        var type = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonMousyLianBeta", true)!;
        var patch = typeof(ModContentRegistry).Assembly.GetType("STS2RitsuLib.Content.Patches.ModelDbModdedEntryPatch", true)!;
        new Harmony("mousy_model_isolated_check").Patch(typeof(ModelDb).GetMethod(nameof(ModelDb.GetEntry))!,
            postfix: new HarmonyMethod(patch.GetMethod("Postfix")!));
        RitsuLibFramework.GetContentRegistry("ReAstralPartyMod").RegisterRelic(typeof(EventRelicPool), type,
            ModelPublicEntryOptions.FromStem("person_mousy_lian_beta"));
        ModelDb.Inject(type);
        SavedPropertiesTypeCache.InjectTypeIntoCache(type);
    }

    /// <summary>使用前置库重建被测身份的网络映射。无入参、无返回值；前置内部诊断异常向上传播。</summary>
    internal static void InitializeCache()
    {
        // 隔离宿主没有前置启动器，显式执行同一确定性缓存流程，不写入前置设置。
        typeof(ModContentRegistry).Assembly.GetType("STS2RitsuLib.Content.Patches.ModelIdSerializationCacheDynamicContentPatch", true)!
            .GetMethod("RebuildDeterministicCacheForSettings", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
    }

    /// <summary>验证真实模型身份与存档状态恢复。入参为程序集和断言，无返回值；失败抛出异常。</summary>
    internal static void Run(Assembly assembly, Action<bool, string> check)
    {
        var type = assembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonMousyLianBeta", true)!;
        var id = ModelDb.GetId(type);
        check(id.Entry == Entry, "模型没有使用纠正后的遗物身份");
        var canonical = ModelDb.GetById<RelicModel>(id);
        check(canonical.GetType() == type, "新身份没有解析到正确模型");
        check(ModelDb.AllAbstractModelSubtypes.Count(t => t == type) <= 1, "获取链存在重复人格模型");
        var mutable = canonical.ToMutable();
        type.GetProperty("AstralParty_MousyBetaPromotions")!.SetValue(mutable, 3);
        type.GetProperty("AstralParty_MousyBetaCompletedCombats")!.SetValue(mutable, 8);
        type.GetProperty("AstralParty_MousyBetaRequestSequence")!.SetValue(mutable, 11);
        var saved = mutable.ToSerializable();
        var options = new JsonSerializerOptions { IncludeFields = true };
        var json = JsonSerializer.Serialize(saved, options);
        check(json.Contains(Entry), "存档没有写入新身份");
        var restored = RelicModel.FromSerializable(JsonSerializer.Deserialize<SerializableRelic>(json, options)!);
        check(restored.GetType() == type && (int)type.GetProperty("AstralParty_MousyBetaPromotions")!.GetValue(restored)! == 3,
            "原版读取未恢复永久成长");
        check((int)type.GetProperty("AstralParty_MousyBetaCompletedCombats")!.GetValue(restored)! == 8
            && (int)type.GetProperty("AstralParty_MousyBetaRequestSequence")!.GetValue(restored)! == 11, "降费或请求序号读取失败");
        check(canonical.Title.GetFormattedText().Contains("β"), "新身份没有加载遗物标题");
        check(canonical.DynamicDescription.GetFormattedText().Length > 0, "新身份没有加载遗物说明");
    }
}
