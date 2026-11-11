// 用途：复用已验证的隔离模型初始化流程，为地块检查准备真实原版及 RitsuLib 类型。
using Godot;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Events;
using ReAstralPartyMod.ReAstralPartyCardCode.Enchantments;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.RunData;
using Environment = System.Environment;
public partial class Harness : Node
{
    private static readonly Assembly ModAssembly = typeof(TokenBuildFortuneTree).Assembly;
    private RunSavedData<ReAstralPartyRunSettingsSnapshot> _settings = null!;
    private LocManager InitializeModels(string root)
    {
        var manifest = JsonSerializer.Deserialize<ModManifest>(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ReAstralPartyMod.json")), new JsonSerializerOptions { IncludeFields = true })!;
        ((List<Mod>)typeof(ModManager).GetField("_mods", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!)
            .Add(new Mod { path = root, state = ModLoadState.Loaded, manifest = manifest });
        typeof(ModManager).GetProperty("State")!.SetValue(null, ModManagerState.Initialized);
        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        typeof(LocManager).GetProperty("Instance")!.SetValue(null, loc);
        typeof(LocManager).GetField("_localeChangeCallbacks", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(loc, new List<LocManager.LocaleChangeCallback>());
        typeof(LocManager).GetMethod("LoadLocFormatters", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(loc, null);
        RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(MegaCrit.Sts2.Core.Nodes.NGame).Assembly);
        RitsuLibFramework.EnsureGodotScriptsRegistered(ModAssembly);
        var patchType = typeof(ModContentRegistry).Assembly.GetType("STS2RitsuLib.Content.Patches.ModelDbModdedEntryPatch", true)!;
        var harmony = new Harmony("ancient_token_isolated_checks");
        harmony.Patch(typeof(ModelDb).GetMethod(nameof(ModelDb.GetEntry))!,
            postfix: new HarmonyMethod(patchType.GetMethod("Postfix")!));
        var iconPatch = typeof(ModContentRegistry).Assembly.GetType("STS2RitsuLib.Scaffolding.Content.Patches.PowerIconPathPatch", true)!;
        foreach (var property in new[] { "IconPath", "PackedIconPath" })
            harmony.Patch(AccessTools.PropertyGetter(typeof(PowerModel), property),
                prefix: new HarmonyMethod(iconPatch.GetMethod("Prefix")!));
        // 仅登记局内设置存储，不运行会加载全局配置和界面的设置入口。
        using (RitsuLibFramework.BeginModDataRegistration("ReAstralPartyMod"))
            _settings = RitsuLibFramework.GetRunSavedDataStore("ReAstralPartyMod")
                .Register("gameplay_run_settings_snapshot", static () => new ReAstralPartyRunSettingsSnapshot(),
                    new RunSavedDataOptions { WritePolicy = RunSavedDataWritePolicy.WhenNonDefault });
        typeof(ReAstralPartyModSettingsManager).GetField("_runSettingsSnapshots", BindingFlags.Static | BindingFlags.NonPublic)!
            .SetValue(null, _settings);
        var registry = RitsuLibFramework.GetContentRegistry("ReAstralPartyMod");
        registry.RegisterSharedCardPool<ReAstralPartyMod.ReAstralPartyCardCode.CardPools.PlatformRewardCardPool>();
        registry.RegisterCard(typeof(ReAstralPartyMod.ReAstralPartyCardCode.CardPools.PlatformRewardCardPool),
            typeof(ReAstralPartyMod.ReAstralPartyCardCode.cards.SkillMiracleOverflowingFortune),
            ModelPublicEntryOptions.FromStem("skill_miracle_overflowing_fortune"));
        foreach (var cardType in new[] { typeof(ReAstralPartyMod.ReAstralPartyCardCode.CardPools.PlatformRewardCardPool),
                     typeof(ReAstralPartyMod.ReAstralPartyCardCode.cards.SkillMiracleOverflowingFortune) })
        {
            ModelDb.Inject(cardType);
            SavedPropertiesTypeCache.InjectTypeIntoCache(cardType);
        }
        foreach (var type in ModAssembly.GetTypes().Where(type => !type.IsAbstract).OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            var registrations = type.GetCustomAttributes<RegisterRelicAttribute>().ToArray();
            if (registrations.Length > 0)
            {
                foreach (var attribute in registrations)
                    if (attribute.StableEntryStem is { } stem)
                        registry.RegisterRelic(attribute.PoolType, type, ModelPublicEntryOptions.FromStem(stem));
                    else
                        registry.RegisterRelic(attribute.PoolType, type);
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
        typeof(ModContentRegistry).Assembly.GetType("STS2RitsuLib.Content.Patches.ModelIdSerializationCacheDynamicContentPatch", true)!
            .GetMethod("RebuildDeterministicCacheForSettings", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
        ModelDb.InitIds();
        ReAstralPartyMod.ReAstralPartyCardCode.Keywords.AstralKeywords.RegisterAll();
        return loc;
    }

}
