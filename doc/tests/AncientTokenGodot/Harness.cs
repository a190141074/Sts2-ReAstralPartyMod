// 用途：在独立 Godot 进程中检查先古筹码的真实模型、抽取、突破和战斗效果。
// 测试仅挂载构建资源并使用内存玩家，不启动游戏场景或访问玩家存档。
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
    private int _checks;
    private static readonly Assembly ModAssembly = typeof(TokenColorfulBoxingGloveReal).Assembly;
    private RunSavedData<ReAstralPartyRunSettingsSnapshot> _settings = null!;

    /// <summary>执行针对当前构建产物的隔离检查，并以进程退出码报告结果。</summary>
    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            var root = Environment.GetEnvironmentVariable("ANCIENT_TOKEN_TEST_ROOT")!;
            Check(ProjectSettings.LoadResourcePack(Environment.GetEnvironmentVariable("ANCIENT_TOKEN_GAME_PCK")!), "原版资源挂载");
            Check(ProjectSettings.LoadResourcePack(System.IO.Path.Combine(root, "_build_out/ReAstralPartyMod/lib/0.107.1/ReAstralPartyMod.pck")), "构建资源挂载");
            var loc = InitializeModels(root);
            CheckLocalizationAndAssets(loc, root);
            var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 101);
            var teammate = Player.CreateForNewRun<Ironclad>(UnlockState.all, 202);
            var run = RunState.CreateForNewRun([player, teammate],
                [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
                [], GameMode.Standard, 0, "ANCIENT_TOKEN_CHECK");
            _settings.Set(run, new ReAstralPartyRunSettingsSnapshot());
            if (Environment.GetEnvironmentVariable("ANCIENT_TOKEN_COMBAT_ONLY") != "1")
            {
                CheckIsolation(player, run);
                CheckRewards(player);
                CheckSelectionEntrypoints(player);
                CheckBreakthrough(player);
                await CheckBreakthroughExecution(player);
            }
            await CheckCombat(player, teammate, run);
            GD.Print($"ANCIENT_TOKEN_GODOT_PASS checks={_checks}; isolated models only, no live multiplayer connection");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("ANCIENT_TOKEN_GODOT_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>按真实注册特性登记被测依赖；在隔离进程补齐前置模型身份与资源加载环境。</summary>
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

    /// <summary>核对 PCK 内三语文本、稳定身份、原生提示和指定彩框。</summary>
    private void CheckLocalizationAndAssets(LocManager loc, string root)
    {
        var relic = ModelDb.Relic<TokenColorfulBoxingGloveReal>();
        Check(relic.Id.Entry == "RE_ASTRAL_PARTY_MOD_RELIC_TOKEN_COLORFUL_BOXING_GLOVE_REAL", "稳定遗物身份");
        Check(relic.Rarity == RelicRarity.Ancient, "先古品质");
        Check(typeof(TokenColorfulBoxingGloveReal).GetCustomAttribute<RegisterRelicAttribute>()!.PoolType == typeof(EventRelicPool), "人格等级的事件池隔离");
        foreach (var language in new[] { "zhs", "eng", "jpn" })
        {
            loc.SetLanguage(language);
            using var expected = JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ReAstralPartyMod/localization", language, "relics.json")));
            Check(relic.Title.GetRawText() == expected.RootElement.GetProperty(relic.Id.Entry + ".title").GetString(), "三语标题从产物加载");
            var description = relic.DynamicDescription.GetFormattedText();
            Check(description == expected.RootElement.GetProperty(relic.Id.Entry + ".description").GetString(), "三语效果从产物加载且逐字一致");
            Check(relic.HoverTips.Count() == 1, "只保留遗物自身提示");
            foreach (var pack in new RelicModel[] { ModelDb.Relic<PackRandomTokenBlue>(), ModelDb.Relic<PackRandomTokenPurple>(), ModelDb.Relic<PackRandomTokenGold>() })
                Check(new LocString("relics", pack.Id.Entry + ".selectionScreenHint").GetFormattedText().Contains("0.06"), "三种卡包概率提示");
        }
        loc.SetLanguage("zhs");
        Check(relic.DynamicDescription.GetFormattedText() == "· 你的攻击牌伤害+[blue]5[/blue]", "中文沿用用户原句与瞄具数字颜色");
        Check(relic.Icon != null, "真拳套图片可加载");
        var screen = ModAssembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Online.RefreshableTokenRelicSelectionScreen", true)!;
        var texture = (Texture2D)screen.GetMethod("GetRelicBaseTexture", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [relic])!;
        Check(texture.ResourcePath.EndsWith("relic_real_colorful.png"), "选择界面使用指定彩框");
    }

    /// <summary>普通遗物池、筹码兜底、专用查询和米米候选使用实际生产代码。</summary>
    private void CheckIsolation(Player player, RunState run)
    {
        var ancient = ModelDb.Relic<TokenColorfulBoxingGloveReal>();
        Check(TokenRelicRegistry.IsAncientTokenRelic(ancient), "先古分类");
        Check(!TokenRelicRegistry.IsTokenRelicPoolCandidate(ancient), "普通筹码候选排除先古");
        Check(TokenRelicRegistry.GetAvailableAncientTokenRelics(run).Contains(ancient), "专用池包含真拳套");
        foreach (var rarity in new[] { RelicRarity.Common, RelicRarity.Uncommon, RelicRarity.Rare, RelicRarity.Ancient })
        {
            Check(!TokenRelicRegistry.GetAvailableTokenRelicsByRarity(run, rarity).Any(TokenRelicRegistry.IsAncientTokenRelic), "普通筹码品质池排除先古");
            Check(!TokenRelicRegistry.IsAncientTokenRelic(TokenRelicRegistry.GetRandomTokenRelicForTreasure(run, rarity, new Rng(17))!), "宝箱兜底排除先古");
        }
        var bag = new RelicGrabBag();
        bag.Populate(player, new Rng(17));
        Check(!bag.Contains(ancient), "原版随机遗物抓取袋排除先古");
        Check(!MascotGirlMimiTokenMemoryHelper.GetBridgeableUnownedTokenRelics(player, null).Any(TokenRelicRegistry.IsAncientTokenRelic), "米米临时候选排除先古");
    }

    /// <summary>检验概率边界、未命中回退、命中去重以及超过三次刷新的完整历史回放。</summary>
    private void CheckRewards(Player player)
    {
        Check(Enumerable.Range(0, AncientTokenRewardHelper.RollScale).Count(AncientTokenRewardHelper.IsWinningRoll) == 6, "整数区间恰好六个命中值");
        Check(!AncientTokenRewardHelper.IsWinningRoll(-1) && !AncientTokenRewardHelper.IsWinningRoll(10000), "概率边界");
        var ancient = ModelDb.Relic<TokenColorfulBoxingGloveReal>();
        var empty = new HashSet<ModelId>();
        var winning = Enumerable.Range(0, 100000).Select(i => new AncientTokenRewardContext("test_pack", i))
            .First(context => AncientTokenRewardHelper.TryPick(player, context, 0, 0, empty) != null);
        Check(AncientTokenRewardHelper.TryPick(player, winning, 0, 0, empty)?.Id == ancient.Id, "实际确定性命中");
        Check(AncientTokenRewardHelper.TryPick(player, winning, 0, 0, new HashSet<ModelId> { ancient.Id }) == null, "刷新历史与同页去重");
        var owned = ancient.ToMutable();
        player.AddRelicInternal(owned);
        Check(AncientTokenRewardHelper.TryPick(player, winning, 0, 0, empty) == null, "已持有时不发重复先古");
        player.RemoveRelicInternal(owned);
        _settings.Set((RunState)player.RunState, new ReAstralPartyRunSettingsSnapshot { BannedRelicIdsSerialized = [ancient.Id.ToString()] });
        Check(!TokenRelicRegistry.GetAvailableAncientTokenRelics(player.RunState).Any(), "禁用后专用池不含真拳套");
        Check(AncientTokenRewardHelper.TryPick(player, winning, 0, 0, empty) == null, "命中时也遵守禁用设置");
        List<RelicModel> Candidates(Player owner, RelicRarity rarity, bool excludeOwned, IReadOnlySet<ModelId> seen) =>
            TokenRelicRegistry.GetAvailableNonDiceTokenRelicsByRarity(owner.RunState, rarity, true)
                .Where(relic => !seen.Contains(relic.Id) && (!excludeOwned || owner.Relics.All(ownedRelic => ownedRelic.Id != relic.Id))).ToList();
        RelicRarity Rarity(Player _, int slot, int ordinal) => ((slot + ordinal) % 3) switch
        { 0 => RelicRarity.Common, 1 => RelicRarity.Uncommon, _ => RelicRarity.Rare };
        var bannedFallback = TokenRewardRerollHelper.BuildInitialOptions(player, 3, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates, winning);
        var bannedBaseline = TokenRewardRerollHelper.BuildInitialOptions(player, 3, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates);
        Check(bannedFallback.Select(relic => relic.Id).SequenceEqual(bannedBaseline.Select(relic => relic.Id)), "先古池为空时沿用普通品质结果");
        _settings.Set((RunState)player.RunState, new ReAstralPartyRunSettingsSnapshot());
        var initial = TokenRewardRerollHelper.BuildInitialOptions(player, 3, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates, winning);
        Check(initial.Count == 3 && initial[0].Id == ancient.Id, "命中替换实际候选位");
        Check(initial.Count(TokenRelicRegistry.IsAncientTokenRelic) == 1, "当前唯一先古不重复出现在同页");
        var seen = initial.Select(relic => relic.Id).ToHashSet();
        var current = initial;
        for (var ordinal = 1; ordinal <= 5; ordinal++)
        {
            current = TokenRewardRerollHelper.RerollOptions(player, current, ordinal, seen, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates, winning);
            seen.UnionWith(current.Select(relic => relic.Id));
            var replay = TokenRewardRerollHelper.RebuildOptionsFromHistory(player, 3, Enumerable.Range(0, ordinal).ToArray(), Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates, winning);
            Check(current.Select(relic => relic.Id).SequenceEqual(replay.Select(relic => relic.Id)), "整页刷新与远端历史回放一致");
        }
        var losing = Enumerable.Range(0, 10000).Select(i => new AncientTokenRewardContext("test_pack", i))
            .First(context => Enumerable.Range(0, 3).All(slot => AncientTokenRewardHelper.TryPick(player, context, slot, 0, empty) == null));
        var baseline = TokenRewardRerollHelper.BuildInitialOptions(player, 3, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates);
        var fallback = TokenRewardRerollHelper.BuildInitialOptions(player, 3, Rarity, TokenRewardSelectionHelper.GetDefaultRaritySelectionOrder, Candidates, losing);
        Check(baseline.Select(relic => relic.Id).SequenceEqual(fallback.Select(relic => relic.Id)), "未命中完全沿用原品质结果");
        var pack = (PackRandomTokenBlue)ModelDb.Relic<PackRandomTokenBlue>().ToMutable();
        pack.AstralParty_TokenPackSelectionOrdinal = 7;
        Check(((PackRandomTokenBlue)RelicModel.FromSerializable(pack.ToSerializable())).AstralParty_TokenPackSelectionOrdinal == 7, "开包序号原生存档往返");
    }

    /// <summary>核对材料、保底先古位置、少选项入口、去重和递增费用。</summary>
    private void CheckBreakthrough(Player player)
    {
        Check(!TokenBreakthroughHelper.CreateCandidates(player, 0, 1).Any(c => TokenRelicRegistry.IsAncientTokenRelic(c.Target)), "没有材料不生成先古升级");
        var gold = ModelDb.Relic<TokenGoldBoxingGlovePremium>().ToMutable();
        player.AddRelicInternal(gold);
        var candidate = TokenBreakthroughHelper.CreateCandidates(player, 0, 1).Single(c => TokenRelicRegistry.IsAncientTokenRelic(c.Target));
        Check(candidate.Source.Id == gold.Id, "金拳套定向突破真拳套");
        for (var count = 0; count < 4; count++)
            Check(TokenBreakthroughHelper.Cost(candidate, count) == 500 + count * 50, "金到先古突破费用");
        var only = TokenBreakthroughHelper.SelectOptions([candidate], []);
        Check(only.Count == 1 && TokenBreakthroughHelper.CanOpenOptions(only), "单个先古升级允许进入");
        var others = new[] {
            new TokenBreakthroughCandidate(ModelDb.Relic<TokenBlueBoxingGloveGeneral>(), ModelDb.Relic<TokenPurpleBoxingGloveIntermediate>(), 1),
            new TokenBreakthroughCandidate(ModelDb.Relic<TokenBlueSpeedRollerGeneral>(), ModelDb.Relic<TokenPurpleSpeedRollerIntermediate>(), 1),
            new TokenBreakthroughCandidate(ModelDb.Relic<TokenBlueBankCardGeneral>(), ModelDb.Relic<TokenPurpleBankCardIntermediate>(), 1)
        };
        var options = TokenBreakthroughHelper.SelectOptions([.. others, candidate, candidate], []);
        Check(options.Count == 3 && options[0].Target.Id == candidate.Target.Id, "先古升级优先保留");
        Check(options.Count(c => TokenRelicRegistry.IsAncientTokenRelic(c.Target)) == 1, "每页至多一个先古升级");
        Check(!TokenBreakthroughHelper.CanOpenOptions([others[0]]), "普通突破保留三个选项条件");
        var owned = candidate.Target.ToMutable();
        player.AddRelicInternal(owned);
        Check(!TokenBreakthroughHelper.CreateCandidates(player, 0, 1).Any(c => TokenRelicRegistry.IsAncientTokenRelic(c.Target)), "持有目标后不重复升级");
        player.RemoveRelicInternal(owned);
        player.RemoveRelicInternal(gold);
    }

    /// <summary>直接调用三种卡包与初始点的生成入口，确认命中分支和刷新回放均传递相同上下文。</summary>
    private void CheckSelectionEntrypoints(Player player)
    {
        var sources = new RelicModel[] { ModelDb.Relic<PackRandomTokenBlue>(), ModelDb.Relic<PackRandomTokenPurple>(),
            ModelDb.Relic<PackRandomTokenGold>(), ModelDb.Relic<TokenGoldInitialPoint>() };
        foreach (var source in sources)
        {
            var relic = source.ToMutable();
            player.AddRelicInternal(relic);
            var isPack = relic is RandomTokenPackRelicBase;
            var type = isPack ? typeof(RandomTokenPackRelicBase) : typeof(TokenGoldInitialPoint);
            var sourceOrdinal = isPack ? player.Relics.ToList().IndexOf(relic) : 0;
            var sequence = Enumerable.Range(0, 100000).First(index => AncientTokenRewardHelper.TryPick(player,
                new AncientTokenRewardContext(relic.Id.Entry, index, sourceOrdinal), 0, 0, new HashSet<ModelId>()) != null);
            if (relic is RandomTokenPackRelicBase pack)
                pack.AstralParty_TokenPackSelectionOrdinal = sequence;
            else
                ((TokenGoldInitialPoint)relic).AstralParty_TokenGoldInitialPointAscensionCount = sequence;
            var build = type.GetMethod(isPack ? "BuildRewardOptions" : "BuildAscensionRewardOptions", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var reroll = type.GetMethod(isPack ? "RerollRewardOptions" : "RerollAscensionRewardOptions", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var rebuild = type.GetMethod(isPack ? "RebuildRewardOptionsFromHistory" : "RebuildAscensionRewardOptionsFromHistory", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var options = (IReadOnlyList<RelicModel>)build.Invoke(relic, [player])!;
            Check(TokenRelicRegistry.IsAncientTokenRelic(options[0]), "实际来源生成先古候选");
            var seen = options.Select(candidate => candidate.Id).ToHashSet();
            var refreshed = (IReadOnlyList<RelicModel>)reroll.Invoke(relic, [options, 0, seen])!;
            var replay = (IReadOnlyList<RelicModel>)rebuild.Invoke(relic, [new[] { 0 }])!;
            Check(refreshed.Select(candidate => candidate.Id).SequenceEqual(replay.Select(candidate => candidate.Id)), "实际来源刷新回放一致");
            player.RemoveRelicInternal(relic);
        }
    }

    /// <summary>通过事件的真实结算函数检查失效选择、扣款、材料移除、目标发放和四次上限。</summary>
    private async Task CheckBreakthroughExecution(Player player)
    {
        var relicIdsBefore = player.Relics.Select(relic => relic.Id).ToHashSet();
        var goldBefore = player.Gold;
        var model = (AstralTokenBreakthrough)ModelDb.Event<AstralTokenBreakthrough>().ToMutable();
        await model.BeginEvent(player, false);
        var resolve = typeof(AstralTokenBreakthrough).GetMethod("Resolve", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Task Apply(TokenBreakthroughCandidate candidate) => (Task)resolve.Invoke(model, [candidate])!;
        var gold = ModelDb.Relic<TokenGoldBoxingGlovePremium>().ToMutable();
        var ancient = ModelDb.Relic<TokenColorfulBoxingGloveReal>();
        var upgrade = new TokenBreakthroughCandidate(gold.CanonicalInstance, ancient, 5);
        await PlayerCmd.SetGold(2000, player);
        await Apply(upgrade);
        Check(player.Gold == 2000 && model.AstralParty_TokenBreakthroughCount == 0, "缺失材料不扣款或推进次数");
        player.AddRelicInternal(gold);
        await PlayerCmd.SetGold(499, player);
        await Apply(upgrade);
        Check(player.Gold == 499 && player.Relics.Contains(gold) && model.AstralParty_TokenBreakthroughCount == 0, "金币不足保留材料与次数");
        await PlayerCmd.SetGold(2000, player);
        var ownedTarget = ancient.ToMutable();
        player.AddRelicInternal(ownedTarget);
        await Apply(upgrade);
        Check(player.Gold == 2000 && player.Relics.Contains(gold) && model.AstralParty_TokenBreakthroughCount == 0, "目标已持有时拒绝旧选择");
        player.RemoveRelicInternal(ownedTarget);
        _settings.Set((RunState)player.RunState, new ReAstralPartyRunSettingsSnapshot { BannedRelicIdsSerialized = [ancient.Id.ToString()] });
        Check(!TokenBreakthroughHelper.CreateCandidates(player, 0, 1).Any(candidate => candidate.Target.Id == ancient.Id), "突破候选遵守禁用设置");
        await Apply(upgrade);
        Check(player.Gold == 2000 && player.Relics.Contains(gold) && model.AstralParty_TokenBreakthroughCount == 0, "执行时再次检查目标禁用");
        _settings.Set((RunState)player.RunState, new ReAstralPartyRunSettingsSnapshot());
        player.AddRelicInternal(ModelDb.Relic<TokenBlueSpeedRollerGeneral>().ToMutable());
        player.AddRelicInternal(ModelDb.Relic<TokenBlueBankCardGeneral>().ToMutable());
        player.AddRelicInternal(ModelDb.Relic<TokenBlueMotorcycleHelmetGeneral>().ToMutable());
        await Apply(upgrade);
        Check(player.Gold == 1500 && !player.Relics.Contains(gold) && player.GetRelic<TokenColorfulBoxingGloveReal>() != null
            && model.AstralParty_TokenBreakthroughCount == 1, "金拳套突破扣五百并替换材料");
        var nextSources = new[] { typeof(TokenBlueSpeedRollerGeneral), typeof(TokenPurpleSpeedRollerIntermediate), typeof(TokenBlueBankCardGeneral) };
        var expectedGold = 1500;
        foreach (var source in nextSources)
        {
            var count = model.AstralParty_TokenBreakthroughCount;
            var next = TokenBreakthroughHelper.CreateCandidates(player, count, 1).First(candidate => source.IsInstanceOfType(candidate.Source));
            expectedGold -= TokenBreakthroughHelper.Cost(next, count);
            await Apply(next);
            Check(player.Gold == expectedGold && model.AstralParty_TokenBreakthroughCount == count + 1
                && player.Relics.Any(relic => relic.Id == next.Target.Id), "连续突破使用最新次数并发放目标");
        }
        var fifth = TokenBreakthroughHelper.CreateCandidates(player, 4, 1).First();
        await Apply(fifth);
        Check(player.Gold == expectedGold && model.AstralParty_TokenBreakthroughCount == 4, "第五次突破被拒绝");
        foreach (var relic in player.Relics.Where(relic => !relicIdsBefore.Contains(relic.Id)).ToArray())
            player.RemoveRelicInternal(relic);
        await PlayerCmd.SetGold(goldBefore, player);
    }

    /// <summary>以真实伤害命令验证瞄具式加伤，并检查旧能力存档不会造成重复加伤。</summary>
    private async Task CheckCombat(Player player, Player teammate, RunState run)
    {
        var state = new CombatState(runState: run);
        state.AddPlayer(player);
        state.AddPlayer(teammate);
        var enemy = state.CreateCreature(ModelDb.Monsters.First().ToMutable(), CombatSide.Enemy, null);
        enemy.SetMaxHpInternal(100);
        enemy.SetCurrentHpInternal(100);
        state.AddCreature(enemy);
        CombatManager.Instance.SetUpCombat(state);
        // 隔离测试没有场景启动器，仅设置命令执行所需的战斗阶段。
        typeof(CombatManager).GetProperty(nameof(CombatManager.IsInProgress))!.SetValue(CombatManager.Instance, true);
        var relic = (TokenColorfulBoxingGloveReal)ModelDb.Relic<TokenColorfulBoxingGloveReal>().ToMutable();
        player.AddRelicInternal(relic);
        await relic.BeforeCombatStart();
        Check(player.Creature.GetPower<TrueBoxingGloveAttackBoostPower>() == null, "开场不再创建独立增伤能力");
        // 隔离进程没有安装展示补丁，直接调用其现有汇总入口检查派生显示。
        var display = ModAssembly.GetType("ReAstralPartyMod.ReAstralPartyCardCode.Utils.UniversalAmplificationDisplayHelper", true)!;
        var refresh = display.GetMethod("RefreshAmplificationDisplayPowers", BindingFlags.Public | BindingFlags.Static)!;
        Task Refresh(Player owner) => (Task)refresh.Invoke(null, [owner, null, new ThrowingPlayerChoiceContext()])!;
        await Refresh(player);
        await Refresh(teammate);
        Check(player.Creature.GetPower<AttackAmplificationDisplayPower>()?.Amount == 5, "持有真拳套时汇总显示五点");
        Check(teammate.Creature.GetPower<AttackAmplificationDisplayPower>() == null, "队友显示不增加");
        await relic.BeforeCombatStart();
        await Refresh(player);
        Check(player.Creature.GetPower<AttackAmplificationDisplayPower>()?.Amount == 5, "重复开场与刷新保持五点");
        var attack = state.CreateCard<StrikeIronclad>(player);
        var skill = state.CreateCard<DefendIronclad>(player);
        var teammateAttack = state.CreateCard<StrikeIronclad>(teammate);
        var scope = ModelDb.Relic<TokenPurpleBasicScope>().ToMutable();
        player.AddRelicInternal(scope);
        foreach (var input in new (Creature? Target, decimal Amount, Creature? Dealer, CardModel? Card)[] {
            (enemy, 1, player.Creature, attack), (enemy, 0, player.Creature, attack),
            (enemy, -1, player.Creature, attack), (enemy, 1, player.Creature, skill),
            (enemy, 1, teammate.Creature, teammateAttack), (teammate.Creature, 1, player.Creature, attack),
            (enemy, 1, player.Creature, teammateAttack), (enemy, 1, player.Creature, null),
            (null, 1, player.Creature, attack), (enemy, 1, null, attack) })
            Check(relic.ModifyDamageAdditive(input.Target, input.Amount, ValueProp.Move, input.Dealer, input.Card) * 2
                == scope.ModifyDamageAdditive(input.Target, input.Amount, ValueProp.Move, input.Dealer, input.Card) * 5,
                "真拳套与普通瞄具的完整伤害边界一致");
        Check(ModelDb.Relic<TokenColorfulBoxingGloveReal>().ModifyDamageAdditive(enemy, 1, ValueProp.Move, player.Creature, attack) == 0,
            "无持有者的标准模型查询安全");
        player.RemoveRelicInternal(scope);
        for (var hit = 0; hit < 3; hit++)
            Check(relic.ModifyDamageAdditive(enemy, 6, ValueProp.Move, player.Creature, attack) == 5, "每段攻击增加五点");
        CardCmd.Enchant(ModelDb.Enchantment<TetraWarforgeEnchantment>().ToMutable(), skill, 1);
        Check(relic.ModifyDamageAdditive(enemy, 6, ValueProp.Move, player.Creature, skill) == 5, "沿用瞄具的战铸技能牌攻击判定");
        var hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().WithHitCount(3)
            .Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 18, $"真实三段攻击共造成十八点伤害，实际为 {hpBefore - enemy.CurrentHp}");
        var plainSkill = state.CreateCard<DefendIronclad>(player);
        hpBefore = enemy.CurrentHp;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), enemy, 1, ValueProp.Move, player.Creature, plainSkill);
        Check(hpBefore - enemy.CurrentHp == 1, "真实非攻击牌伤害保持一点");
        hpBefore = enemy.CurrentHp;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), enemy, 0, ValueProp.Move, player.Creature, attack);
        Check(enemy.CurrentHp == hpBefore, "零伤害攻击不被抬成五点");
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(teammateAttack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 1, "队友真实攻击不享受加伤");
        await relic.AfterTurnEnd(new ThrowingPlayerChoiceContext(), CombatSide.Player);
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 6, "下一回合仍增加五点伤害");
        var legacy = await PowerCmd.Apply<TrueBoxingGloveAttackBoostPower>(new ThrowingPlayerChoiceContext(), player.Creature, 99, player.Creature, null, true);
        await Refresh(player);
        Check(player.Creature.GetPower<AttackAmplificationDisplayPower>()?.Amount == 5, "旧能力数值不再计入显示");
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 6, "旧存档能力与遗物同时存在也只增加五点");
        var writer = new PacketWriter();
        new NetFullCombatState.PowerState { id = legacy!.Id, amount = legacy.Amount }.Serialize(writer);
        var reader = new PacketReader();
        reader.Reset(writer.Buffer[..writer.BytePosition]);
        var restoredPower = new NetFullCombatState.PowerState();
        restoredPower.Deserialize(reader);
        Check(restoredPower.id == legacy.Id && restoredPower.amount == 99, "保留旧能力身份的原生联机数据往返");
        await PowerCmd.Remove(legacy);
        // 战斗中发放和移除走原生命令，让遗物获得、移除及战斗 Hook 生命周期完整执行。
        scope = ModelDb.Relic<TokenPurpleBasicScope>().ToMutable();
        await RelicCmd.Obtain(scope, player);
        await Refresh(player);
        Check(player.Creature.GetPower<AttackAmplificationDisplayPower>()?.Amount == 7, "真拳套与普通瞄具显示相加为七点");
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 8, $"两件遗物的真实攻击加伤合计七点，实际扣血为 {hpBefore - enemy.CurrentHp}");
        await RelicCmd.Remove(scope);
        if (enemy.GetPower<EffectsMarkPower>() is { } mark)
            await PowerCmd.Remove(mark);
        var restoredRelic = RelicModel.FromSerializable(relic.ToSerializable());
        await RelicCmd.Remove(relic);
        await Refresh(player);
        Check(player.Creature.GetPower<AttackAmplificationDisplayPower>() == null, "移除遗物后汇总归零");
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 1, "移除遗物后真实攻击恢复基础伤害");
        await RelicCmd.Obtain(restoredRelic, player);
        await Refresh(player);
        Check(restoredRelic.Id == relic.Id && player.Creature.GetPower<AttackAmplificationDisplayPower>()?.Amount == 5,
            "遗物存档往返后按持有状态恢复五点");
        hpBefore = enemy.CurrentHp;
        await DamageCmd.Attack(1).FromCard(attack).Targeting(enemy).WithNoAttackerAnim().Execute(new ThrowingPlayerChoiceContext());
        Check(hpBefore - enemy.CurrentHp == 6, "恢复后的遗物仍直接加五点");
    }

    /// <summary>失败立即终止，成功累计检查数量。</summary>
    private void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }
}
