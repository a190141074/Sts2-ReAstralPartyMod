// 用途：用原生遗物袋和生产补丁回归未开放系列在新局、读档和多人候补中的隔离。
// 只构造内存对局，使用独立 Godot 进程，不访问玩家存档或网络。
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib;
using STS2RitsuLib.RunData;
using Environment = System.Environment;
using Series = ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenSeriesAvailabilityHelper.TokenSeries;

public partial class Harness : Node
{
    private const string ModId = "ReAstralPartyMod";
    private static readonly Type Selection = typeof(TokenSeriesAvailabilityHelper).Assembly.GetType(
        "ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenSeriesSelectionState", true)!;
    private RunSavedData<ReAstralPartyRunSettingsSnapshot> _settings = null!;
    private int _checks;

    public override void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            var game = Environment.GetEnvironmentVariable("SERIES_GAME_PCK")!;
            var mod = Environment.GetEnvironmentVariable("SERIES_MOD_PCK")!;
            ModelSetup.LoadResources(game, mod);
            ModelSetup.Initialize(Environment.GetEnvironmentVariable("SERIES_ROOT")!, game, mod);
            InitializeSeries();
            var arena = TokenSeriesAvailabilityHelper.GetSeriesRelics(Series.FinalArena);
            Check(arena.Count == 6 && arena.Distinct().Count() == 6, "决赛系列必须有六件不同的筹码。");
            CheckClosed(arena);
            CheckModes(arena);
            CheckNativeBags(arena);
            CheckUnpinnedRuns(arena);
            GD.Print($"TOKEN_SERIES_PASS checks={_checks}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("TOKEN_SERIES_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>沿用生产存储和静态补丁清单，只安装本次要验证的两个填池入口。</summary>
    private void InitializeSeries()
    {
        using (RitsuLibFramework.BeginModDataRegistration(ModId))
            _settings = RitsuLibFramework.GetRunSavedDataStore(ModId).Register(
                "gameplay_run_settings_snapshot", static () => new ReAstralPartyRunSettingsSnapshot());
        AccessTools.Field(typeof(ReAstralPartyModSettingsManager), "_runSettingsSnapshots").SetValue(null, _settings);
        TokenSeriesAvailabilityHelper.Register();
        var catalog = RitsuLibFramework.CreatePatcher(ModId, "series-catalog", "series catalog");
        GameplayStaticPatches.AddTo(catalog);
        var patches = RitsuLibFramework.CreatePatcher(ModId, "series-test", "series test");
        foreach (var patch in catalog.RegisteredPatches.Where(p => p.Id is "relic_grab_bag_populate_series_filter_patch"
                     or "relic_grab_bag_populate_shared_series_filter_patch"))
            patches.RegisterPatch(patch);
        Check(patches.PatchAll(), "填池补丁安装失败。");
    }

    private RunState CreateRun(ReAstralPartyRunSettingsSnapshot settings, int playerCount = 2)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)(101 * i))).ToList();
        var run = RunState.CreateForNewRun(players, ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [], GameMode.Standard, false, 0, "SERIES_TEST");
        AccessTools.Property(typeof(RunManager), "State").SetValue(RunManager.Instance, run);
        _settings.Set(run, settings);
        AccessTools.Method(Selection, "InitializeNewRun").Invoke(null, [run]);
        return run;
    }

    /// <summary>冻结与问题存档相同的开放组合，随后模拟旧档、同步重写和共享袋耗尽。</summary>
    private void CheckClosed(IReadOnlyList<RelicModel> arena)
    {
        var run = CreateRun(new() { PinnedTokenSeriesIds = ["Dreamship", "MagicAcademy"] });
        AccessTools.Method(Selection, "Capture").Invoke(null, [run]);
        _settings.Set(run, new ReAstralPartyRunSettingsSnapshot());
        Check(TokenSeriesAvailabilityHelper.TryGetState(run, out var state)
              && state.OpenSeries.SequenceEqual([Series.Dreamship, Series.MagicAcademy]), "未保留存档冻结的系列。");
        var ordinary = ModelDb.Relic<TokenBlueAtm>();
        var open = ModelDb.Relic<TokenBlueGiantAnchor>();
        var shared = run.SharedRelicGrabBag;
        RelicModel[] candidates = [ordinary, .. arena, open];
        var reference = new RelicGrabBag();
        var referenceRng = new Rng(17);
        var actualRng = new Rng(17);
        reference.Populate(candidates, referenceRng);
        shared.Populate(candidates, actualRng);
        Check(arena.All(reference.Contains), "同名重载误改了其他用途的临时袋。");
        GD.Print($"同种子洗牌计数 原生={referenceRng.ToSerializable().counter}，共享袋={actualRng.ToSerializable().counter}");
        var leaked = arena.Count(shared.Contains);
        GD.Print($"共享袋中未开放的决赛筹码数={leaked}，原生允许抽取数={arena.Count(r => r.IsAllowed(run))}");
        Check(leaked == 0 && shared.Contains(ordinary) && shared.Contains(open), "新局共享袋的系列过滤错误。");
        Check(!arena.Any(r => r.IsAllowed(run)), "原生资格检查放行了未开放筹码。");
        Check(referenceRng.ToSerializable().counter == actualRng.ToSerializable().counter
              && referenceRng.NextInt() == actualRng.NextInt(), "共享袋过滤改变了后续随机流。");
        Check(reference.ToSerializable().RelicIdLists[RelicRarity.Common].Where(id => id == ordinary.Id || id == open.Id)
            .SequenceEqual(shared.ToSerializable().RelicIdLists[RelicRarity.Common]), "过滤改变了合法筹码的原生洗牌顺序。");
        var original = (List<RelicModel>)AccessTools.Field(typeof(RelicGrabBag), "_originalRelics").GetValue(shared)!;
        Check(original.SequenceEqual([ordinary, open]), "共享刷新快照包含锁定系列或改变了相对顺序。");
        shared.Remove(ordinary);
        shared.Remove(open);
        Check(shared.PullFromFront(RelicRarity.Common, run) == ordinary && !arena.Any(shared.Contains), "刷新重新混入决赛系列。");

        var dirty = Snapshot([ordinary, .. arena, open]);
        var bags = AllBags(run);
        foreach (var bag in bags) bag.LoadFromSerializable(dirty);
        var counter = run.Rng.UpFront.ToSerializable().counter;
        CleanLoadedBags(run);
        CleanLoadedBags(run);
        Check(bags.All(bag => !arena.Any(bag.Contains) && bag.ToSerializable().RelicIdLists[RelicRarity.Common]
            .SequenceEqual([ordinary.Id, open.Id])), "旧档清理未覆盖所有袋或打乱了合法筹码。");
        Check(run.Rng.UpFront.ToSerializable().counter == counter, "旧档恢复消耗了开局随机流。");
        var playerBag = run.Players[0].RelicGrabBag;
        foreach (var token in arena)
        {
            var locked = Snapshot([token]);
            var restored = RelicGrabBag.FromSerializable(locked);
            Check(restored.PullFromFront(token.Rarity, run) == null, "旧档队首仍能抽出未开放筹码。");
            playerBag.LoadFromSerializable(dirty);
            Check(playerBag.PullFromBack(token.Rarity, r => r == token, run) == null, "同步回写后商店仍可抽出未开放筹码。");
            var fallback = RelicGrabBag.FromSerializable(locked);
            fallback.MoveToFallback(token);
            Check(!fallback.HasAvailableRelics(run) && fallback.PullFromFront(token.Rarity, run) == null,
                "候补队列错误放行未开放筹码。");
        }
    }

    private void CheckModes(IReadOnlyList<RelicModel> arena)
    {
        foreach (var settings in new ReAstralPartyRunSettingsSnapshot[]
                 {
                     new(), new() { TokenSeriesMode = TokenSeriesMode.All }, new() { TokenSeriesMode = TokenSeriesMode.Disabled },
                     new() { PinnedTokenSeriesIds = ["MagicAcademy"] }, new() { PinnedTokenSeriesIds = ["FinalArena"] },
                     new() { PinnedTokenSeriesIds = ["FinalArena", "Dreamship"] }, new() { EnableMechTideMode = true }
                 })
        {
            var run = CreateRun(settings);
            var enabled = settings.EnableMechTideMode || settings.PinnedTokenSeriesIds.Contains("FinalArena");
            run.SharedRelicGrabBag.Populate(arena, new Rng(19));
            Check(arena.All(r => run.SharedRelicGrabBag.Contains(r) == enabled && r.IsAllowed(run) == enabled),
                $"模式或指定状态与决赛资格不符。mode={settings.TokenSeriesMode}, enabled={enabled}");
            run.SharedRelicGrabBag.LoadFromSerializable(Snapshot(arena));
            CleanLoadedBags(run);
            Check(arena.All(r => run.SharedRelicGrabBag.Contains(r) == enabled), "读档与新局资格不一致。");
            if (enabled)
                foreach (var token in arena)
                    Check(run.SharedRelicGrabBag.PullFromFront(token.Rarity, r => r == token, run) == token,
                        "已开放的决赛筹码无法正常抽取。");
        }
    }

    /// <summary>按原生新局顺序先填共享袋再填个人袋，确保候选确实含有全部决赛筹码。</summary>
    private void PopulateBags(RunState run, IReadOnlyList<RelicModel> arena)
    {
        var candidates = ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(run.UnlockState).ToList();
        Check(arena.All(candidates.Contains), "原生共享池候选未包含全部六件决赛筹码。");
        run.SharedRelicGrabBag.Populate(candidates, run.Rng.UpFront);
        foreach (var player in run.Players)
            player.PopulateRelicGrabBagIfNecessary(run.Rng.UpFront);
    }

    private static RelicGrabBag[] AllBags(RunState run) =>
        run.Players.Select(p => p.RelicGrabBag).Prepend(run.SharedRelicGrabBag).ToArray();

    private void CheckNativeBags(IReadOnlyList<RelicModel> arena)
    {
        foreach (var playerCount in new[] { 1, 2 })
        foreach (var enabled in new[] { false, true })
        {
            var run = CreateRun(new()
            {
                PinnedTokenSeriesIds = [enabled ? "FinalArena" : "MagicAcademy", "Dreamship"]
            }, playerCount);
            PopulateBags(run, arena);
            var bags = AllBags(run);
            GD.Print($"原生填池 人数={playerCount}，指定决赛={enabled}，共享及个人袋决赛数={string.Join(",", bags.Select(b => arena.Count(b.Contains)))}");
            Check(bags.All(b => b.IsPopulated && arena.All(r => b.Contains(r) == enabled)), "共享袋或个人袋未按系列填充。");
            AccessTools.Method(Selection, "Capture").Invoke(null, [run]);
            _settings.Set(run, new ReAstralPartyRunSettingsSnapshot());
            Check(arena.All(r => r.IsAllowed(run) == enabled), "修改设置后丢失了本局冻结的系列资格。");
            if (!enabled && playerCount == 2)
                CheckPlayerSync(run, arena);
        }
    }

    /// <summary>两个独立双人对局均不指定系列，固定种子核对抽选结果、各品质的完整次序与后续随机流。</summary>
    private void CheckUnpinnedRuns(IReadOnlyList<RelicModel> arena)
    {
        var first = CreateRun(new());
        PopulateBags(first, arena);
        var second = CreateRun(new());
        PopulateBags(second, arena);
        Check(TokenSeriesAvailabilityHelper.TryGetState(first, out var a)
              && TokenSeriesAvailabilityHelper.TryGetState(second, out var b)
              && a.OpenSeries.Count == 2 && !a.OpenSeries.Contains(Series.FinalArena)
              && a.OpenSeries.SequenceEqual(b.OpenSeries), "未指定系列时同种子抽选结果异常。");
        foreach (var (left, right) in AllBags(first).Zip(AllBags(second)))
        {
            Check(!arena.Any(left.Contains) && !arena.Any(right.Contains), "未指定系列时混入决赛筹码。");
            var expected = left.ToSerializable().RelicIdLists;
            var actual = right.ToSerializable().RelicIdLists;
            Check(expected.Count == actual.Count && expected.All(pair => actual.TryGetValue(pair.Key, out var ids)
                  && pair.Value.SequenceEqual(ids)), "相同种子的双人局填池顺序不一致。");
        }
        var rng = first.Rng.UpFront;
        var other = second.Rng.UpFront;
        Check(rng.ToSerializable().counter == other.ToSerializable().counter && rng.NextInt() == other.NextInt(),
            "相同种子的双人局开局随机流不一致。");
        GD.Print($"原生填池 双人未指定，开放系列={string.Join(",", a.OpenSeries)}，两局共享及个人袋顺序与随机流一致。");
    }

    /// <summary>模拟同步快照重新写入锁定筹码，确认队首、商店队尾均无法抽取，已持有筹码仍保留。</summary>
    private void CheckPlayerSync(RunState run, IReadOnlyList<RelicModel> arena)
    {
        var player = run.Players[1];
        var snapshot = player.ToSerializable();
        snapshot.Relics.Add(arena[0].ToMutable().ToSerializable());
        var bag = player.RelicGrabBag;
        foreach (var fromFront in new[] { true, false })
        {
            snapshot.RelicGrabBag.RelicIdLists = Snapshot(arena).RelicIdLists;
            player.SyncWithSerializedPlayer(snapshot);
            Check(arena.All(bag.Contains), "同步快照未实际写入个人袋。");
            foreach (var token in arena)
            {
                var draw = fromFront ? bag.PullFromFront(token.Rarity, r => r == token, run)
                    : bag.PullFromBack(token.Rarity, r => r == token, run);
                Check(draw == null, "玩家同步后仍能抽取未开放筹码。");
            }
            CleanLoadedBags(run);
            Check(player.Relics.Count(r => r.Id == arena[0].Id) == 1, "清理误删或重复添加了玩家持有的筹码。");
        }
    }

    private static SerializableRelicGrabBag Snapshot(IEnumerable<RelicModel> relics) => new()
    {
        RelicIdLists = relics.GroupBy(r => r.Rarity).ToDictionary(g => g.Key, g => g.Select(r => r.Id).ToList())
    };

    private static void CleanLoadedBags(RunState run) => AccessTools.Method(typeof(TokenRelicRegistry),
        "RemoveLockedSeriesFromLoadedBags").Invoke(null, [run]);

    private void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        _checks++;
    }
}
