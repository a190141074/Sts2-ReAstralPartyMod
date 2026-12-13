// 用途：为描边、筹码和伤害测试准备真实模型和资源，只使用当前统一模型缓存。
using System;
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
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop.AutoRegistration;

/// <summary>隔离进程只加载测试所需注册，不触发游戏开局、设置写入或联机。</summary>
internal static class ModelSetup
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    internal static void LoadResources(string gamePck, string modPck)
    {
        if (!ProjectSettings.LoadResourcePack(gamePck) || !ProjectSettings.LoadResourcePack(modPck))
            throw new InvalidOperationException("无法挂载当前游戏和生产 Mod 资源包。");
        RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(MegaCrit.Sts2.Core.Nodes.NGame).Assembly);
        RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(TokenBlueDie4).Assembly);
    }

    internal static void Initialize(string root, string gamePck, string modPck, params Type[] additionalPowers)
    {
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
        typeof(LocManager).GetMethod("LoadLocFormatters", All)!.Invoke(loc, null);
        var modAssembly = typeof(TokenBlueDie4).Assembly;
        RitsuLibFramework.EnsureGodotScriptsRegistered(typeof(MegaCrit.Sts2.Core.Nodes.NGame).Assembly);
        RitsuLibFramework.EnsureGodotScriptsRegistered(modAssembly);
        var registry = RitsuLibFramework.GetContentRegistry("ReAstralPartyMod");
        var entryPatch = typeof(ModContentRegistry).Assembly.GetType(
            "STS2RitsuLib.Content.Patches.ModelDbModdedEntryPatch", true)!;
        new Harmony("token_outline_modeldb").Patch(typeof(ModelDb).GetMethod(nameof(ModelDb.GetEntry))!,
            postfix: new HarmonyMethod(entryPatch.GetMethod("Postfix", All)!));
        foreach (var type in modAssembly.GetTypes().Where(static type => !type.IsAbstract)
                     .OrderBy(static type => type.FullName, StringComparer.Ordinal))
        {
            foreach (var attribute in type.GetCustomAttributes<RegisterRelicAttribute>())
            {
                if (attribute.StableEntryStem is { } stem)
                    registry.RegisterRelic(attribute.PoolType, type, ModelPublicEntryOptions.FromStem(stem));
                else registry.RegisterRelic(attribute.PoolType, type);
                ModelDb.Inject(type);
            }
        }
        foreach (var type in additionalPowers)
        {
            registry.RegisterPower(type);
            ModelDb.Inject(type);
        }
        ModelDb.Init();
        // 模型先经现有显式注入链初始化，再建立缓存排序所需归属，避免原生扫描重复构造。
        typeof(ModManager).GetMethod("AssociateAssemblyWithMod", All)!
            .Invoke(null, new object[] { "ReAstralPartyMod", modAssembly });
        typeof(ModManager).Assembly.GetType("MegaCrit.Sts2.Core.Modding.AssemblyInfo", true)!
            .GetMethod("Init", All)!.Invoke(null, null);
        ModelIdSerializationCache.Init();
        ModelDb.InitIds();
        loc.SetLanguage("eng");
    }
}
