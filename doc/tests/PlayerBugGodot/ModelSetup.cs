// 用途：在隔离 Godot 进程中按当前游戏与 RitsuLib 注册链初始化被测模型和运行设置。
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Saves.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Enchantments;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Keywords;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.RunData;

/// <summary>提供生产程序集和真实运行时模型所需的隔离测试初始化。</summary>
internal static class ModelSetup
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Assembly ModAssembly = typeof(PersonMascotGirlMimiDoppelganger).Assembly;

    public static RunSavedData<ReAstralPartyRunSettingsSnapshot> Initialize(string root, string gamePck, string modPck)
    {
        Check(ProjectSettings.LoadResourcePack(gamePck), "无法挂载原版资源包。");
        Check(ProjectSettings.LoadResourcePack(modPck), "无法挂载当前兼容目标的 Mod 资源包。");

        var manifest = JsonSerializer.Deserialize<ModManifest>(
            System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ReAstralPartyMod.json")),
            new JsonSerializerOptions { IncludeFields = true })!;
        ((List<Mod>)typeof(ModManager).GetField("_mods", All)!.GetValue(null)!).Add(
            new Mod { path = root, state = ModLoadState.Loaded, manifest = manifest });
        typeof(ModManager).GetProperty("State")!.SetValue(null, ModManagerState.Initialized);

        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        typeof(LocManager).GetProperty("Instance")!.SetValue(null, loc);
        typeof(LocManager).GetField("_localeChangeCallbacks", All)!
            .SetValue(loc, new List<LocManager.LocaleChangeCallback>());
        typeof(LocManager).GetMethod("LoadLocFormatters", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(loc, null);

        RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(MegaCrit.Sts2.Core.Nodes.NGame).Assembly);
        RitsuLibFramework.EnsureGodotScriptsRegistered(ModAssembly);

        var patchType = typeof(ModContentRegistry).Assembly.GetType(
            "STS2RitsuLib.Content.Patches.ModelDbModdedEntryPatch", true)!;
        var harmony = new Harmony("player_bug_audit_modeldb");
        harmony.Patch(typeof(ModelDb).GetMethod(nameof(ModelDb.GetEntry))!,
            postfix: new HarmonyMethod(patchType.GetMethod("Postfix")!));
        var iconPatch = typeof(ModContentRegistry).Assembly.GetType(
            "STS2RitsuLib.Scaffolding.Content.Patches.PowerIconPathPatch", true)!;
        foreach (var property in new[] { "IconPath", "PackedIconPath" })
            harmony.Patch(AccessTools.PropertyGetter(typeof(PowerModel), property),
                prefix: new HarmonyMethod(iconPatch.GetMethod("Prefix")!));

        RunSavedData<ReAstralPartyRunSettingsSnapshot> settings;
        using (RitsuLibFramework.BeginModDataRegistration("ReAstralPartyMod"))
            settings = RitsuLibFramework.GetRunSavedDataStore("ReAstralPartyMod").Register(
                "gameplay_run_settings_snapshot",
                static () => new ReAstralPartyRunSettingsSnapshot(),
                new RunSavedDataOptions { WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });
        typeof(ReAstralPartyModSettingsManager).GetField("_runSettingsSnapshots", All)!
            .SetValue(null, settings);

        var registry = RitsuLibFramework.GetContentRegistry("ReAstralPartyMod");
        foreach (var type in ModAssembly.GetTypes().Where(static type => !type.IsAbstract)
                     .OrderBy(static type => type.FullName, System.StringComparer.Ordinal))
        {
            var registrations = type.GetCustomAttributes<RegisterRelicAttribute>().ToArray();
            if (registrations.Length > 0)
            {
                foreach (var attribute in registrations)
                {
                    if (attribute.StableEntryStem is { } stem)
                        registry.RegisterRelic(attribute.PoolType, type, ModelPublicEntryOptions.FromStem(stem));
                    else
                        registry.RegisterRelic(attribute.PoolType, type);
                }
                ModelDb.Inject(type);
                SavedPropertiesTypeCache.InjectTypeIntoCache(type);
            }
            else if (typeof(AstralPartyPowerModel).IsAssignableFrom(type))
            {
                registry.RegisterPower(type);
                ModelDb.Inject(type);
                SavedPropertiesTypeCache.InjectTypeIntoCache(type);
            }
        }

        registry.RegisterActEvent<Glory, AstralTokenBreakthrough>();
        registry.RegisterEnchantment<TetraWarforgeEnchantment>();
        foreach (var type in new[] { typeof(AstralTokenBreakthrough), typeof(TetraWarforgeEnchantment) })
        {
            ModelDb.Inject(type);
            SavedPropertiesTypeCache.InjectTypeIntoCache(type);
        }

        ModelDb.Init();
        ModelIdSerializationCache.Init();
        typeof(ModContentRegistry).Assembly.GetType(
                "STS2RitsuLib.Content.Patches.ModelIdSerializationCacheDynamicContentPatch", true)!
            .GetMethod("RebuildDeterministicCacheForSettings", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, null);
        ModelDb.InitIds();
        AstralKeywords.RegisterAll();
        return settings;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new System.InvalidOperationException(message);
    }
}