// 用途：在独立 Godot 进程使用当前游戏的真实伤害命令，检查受击结算和地图建造时机。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib;
using STS2RitsuLib.Networking.ManagedActions;
using STS2RitsuLib.Networking.Sidecar;
using Environment = System.Environment;
using Logger = MegaCrit.Sts2.Core.Logging.Logger;

public partial class Harness : Node
{
    private int _checks;

    /// <summary>挂载真实游戏与模组资源，仅启用失血和建造入队三个生产补丁。</summary>
    public override async void _Ready()
    {
        try
        {
            TestMode.IsOn = true;
            var game = Environment.GetEnvironmentVariable("HP_GAME_PCK")!;
            var mod = Environment.GetEnvironmentVariable("HP_MOD_PCK")!;
            ModelSetup.LoadResources(game, mod);
            ModelSetup.Initialize(Environment.GetEnvironmentVariable("HP_ROOT")!, game, mod,
                typeof(WaterWrapPower), typeof(TreasureBucketPower), typeof(EffectsStarlightPower),
                typeof(EffectsHealPower), typeof(EffectsEnergyPower), typeof(MouseShieldPower));
            var catalog = RitsuLibFramework.CreatePatcher("ReAstralPartyMod", "hp-catalog", "hp catalog");
            GameplayStaticPatches.AddTo(catalog);
            var patches = RitsuLibFramework.CreatePatcher("ReAstralPartyMod", "hp-checks", "hp checks");
            foreach (var patch in catalog.RegisteredPatches.Where(p => p.Id is
                         "astral_hp_loss_calculation" or "astral_hp_loss_application" or "node_platform_build_queue"))
                patches.RegisterPatch(patch);
            Check(patches.RegisteredPatchCount == 3 && patches.PatchAll(), "失血和建造入队补丁均已安装");
            await VerifyDamage();
            GD.Print($"HP_PASS checks={_checks}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr("HP_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>比较三种试算与最终应用，覆盖免伤、消耗、持续阈值和队友独立结算。</summary>
    private async Task VerifyDamage()
    {
        var player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 101);
        var teammate = Player.CreateForNewRun<Ironclad>(UnlockState.all, 202);
        var run = RunState.CreateForNewRun([player, teammate], ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [], GameMode.Standard, false, 0, "HP_PREVIEW_TEST");
        AccessTools.Property(typeof(RunManager), "State").SetValue(RunManager.Instance, run);
        AccessTools.Property(typeof(RunManager), "AscensionManager").SetValue(RunManager.Instance,
            new MegaCrit.Sts2.Core.Entities.Ascension.AscensionManager(run.GameMode, run.AscensionLevel));
        VerifyBuildQueue(player);
        var state = new CombatState(runState: run);
        state.AddPlayer(player);
        state.AddPlayer(teammate);
        var enemy = state.CreateCreature(ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.Nibbit>().ToMutable(), CombatSide.Enemy, null);
        enemy.SetMaxHpInternal(100);
        enemy.SetCurrentHpInternal(100);
        state.AddCreature(enemy);
        CombatManager.Instance.SetUpCombat(state);
        // 0.115 把战斗阶段放到本场的 CombatTurnState，隔离对局无需启动完整回合循环。
        var turn = AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!;
        AccessTools.Property(turn.GetType(), "IsInProgress").SetValue(turn, true);
        var ctx = new ThrowingPlayerChoiceContext();
        var owner = player.Creature;
        var other = teammate.Creature;
        owner.SetCurrentHpInternal(40);
        other.SetCurrentHpInternal(10);
        void Preview(Creature target, int amount, int expected, CardModel? card = null)
        {
            foreach (var timing in new[] { DamagePreviewTiming.Immediate, DamagePreviewTiming.Poison, DamagePreviewTiming.None })
            {
                var result = CreatureCmd.GetDamageResultsPreview(run, state, target, amount, ValueProp.Move, enemy, card, timing).Single();
                Check(result.UnblockedDamage == expected, $"{timing} 试算失血 {result.UnblockedDamage}，预期 {expected}");
            }
        }
        await PowerCmd.Apply<WaterWrapPower>(ctx, owner, 9, owner, null, true);
        VerifyNestedPreview(run, state, owner, enemy);
        Preview(owner, 4, 0);
        Check(owner.GetPowerAmount<WaterWrapPower>() == 9 && owner.CurrentHp == 40, "试算不消耗水裹或治疗");
        await CreatureCmd.Damage(ctx, owner, 4, ValueProp.Move, enemy);
        Check(owner.GetPowerAmount<WaterWrapPower>() == 5 && owner.CurrentHp == 41, "水裹只扣四层并治疗一次");
        await CreatureCmd.Damage(ctx, owner, 7, ValueProp.Move, enemy);
        Check(!owner.HasPower<WaterWrapPower>() && owner.CurrentHp == 40, "水裹耗尽后只承受剩余伤害");
        await PowerCmd.Apply<MouseShieldPower>(ctx, owner, 1, owner, null, true);
        Preview(owner, 1, 0);
        Check(owner.HasPower<MouseShieldPower>(), "试算不移除鼠盾");
        await CreatureCmd.Damage(ctx, owner, 1, ValueProp.Move, enemy);
        Check(!owner.HasPower<MouseShieldPower>() && owner.CurrentHp == 40, "实际命中后消耗鼠盾");
        var robot = (PersonalityDerivativeGlitchRobot)ModelDb.Relic<PersonalityDerivativeGlitchRobot>().ToMutable();
        player.AddRelicInternal(robot);
        Preview(owner, 70, 0);
        Check(robot.AstralParty_PersonalityDerivativeGlitchRobotDamageThresholdThisCombat == 70, "试算不改变机器人阈值");
        await CreatureCmd.Damage(ctx, owner, 70, ValueProp.Move, enemy);
        Check(robot.AstralParty_PersonalityDerivativeGlitchRobotDamageThresholdThisCombat == 104 && owner.CurrentHp == 40,
            "故障机器人阈值仅增长一次");
        await PowerCmd.Apply<TreasureBucketPower>(ctx, other, 1, other, null, true);
        var bucket = other.GetPower<TreasureBucketPower>()!;
        Preview(other, 12, 9);
        Check(!bucket.AstralParty_TreasureBucketConsumed && !bucket.BlocksDisabled, "试算不触发宝藏桶");
        await CreatureCmd.Damage(ctx, other, 12, ValueProp.Move, enemy);
        Check(bucket.AstralParty_TreasureBucketConsumed && bucket.BlocksDisabled && other.CurrentHp == 6 &&
            other.GetPowerAmount<IntangiblePower>() == 99, "队友首次保命降至一点后治疗五点并获得无实体");
        var nut = (PvzUltimateHyperSpacetimeNut)ModelDb.Relic<PvzUltimateHyperSpacetimeNut>().ToMutable();
        player.AddRelicInternal(nut);
        var card = state.CreateCard<StrikeIronclad>(teammate);
        var negated = 0;
        for (var i = 1; i <= 5; i++)
        {
            var predicted = CreatureCmd.GetDamageResultsPreview(run, state, owner, 1, ValueProp.Move, enemy, card, DamagePreviewTiming.Immediate).Single().UnblockedDamage;
            if (predicted == 0) negated++;
            Preview(owner, 1, predicted, card);
            Check(nut.AstralParty_PvzUltimateHyperSpacetimeNutDamageEventOrdinal == i - 1, "试算不推进坚果命中序号");
            var result = (await CreatureCmd.Damage(ctx, new[] { owner }, 1, ValueProp.Move, enemy, card, null)).Single();
            Check(nut.AstralParty_PvzUltimateHyperSpacetimeNutDamageEventOrdinal == i && predicted == result.UnblockedDamage,
                "坚果命中序号只推进一次且与试算一致");
        }
        Check(negated > 0 && owner.GetPowerAmount<EffectsHealPower>() == negated &&
            owner.GetPowerAmount<EffectsStarlightPower>() == 2 * negated, "每次坚果免疫只发一次奖励");
        var airbag = (TokenPurpleAirBag)ModelDb.Relic<TokenPurpleAirBag>().ToMutable();
        player.AddRelicInternal(airbag);
        owner.SetCurrentHpInternal(8);
        await EnergyChargeHelper.Add(ctx, owner, 6);
        Preview(owner, 10, 0);
        Check(EnergyChargeHelper.Get(owner) == 6, "试算不消耗气囊充能");
        await CreatureCmd.Damage(ctx, owner, 10, ValueProp.Move, enemy);
        Check(owner.CurrentHp == 8 && EnergyChargeHelper.Get(owner) == 0, $"安全气囊免伤后立即消费六层，实际剩余 {EnergyChargeHelper.Get(owner)}");
        await CreatureCmd.Damage(ctx, owner, 1, ValueProp.Move, enemy);
        Check(owner.CurrentHp == 7 && EnergyChargeHelper.Get(owner) == 1, "下一次实际受伤正常充能");

        var watch = (TokenExclusiveTimePocketWatch)ModelDb.Relic<TokenExclusiveTimePocketWatch>().ToMutable();
        player.AddRelicInternal(watch);
        state.CurrentSide = CombatSide.Enemy;
        Preview(owner, 8, 0);
        Check(!watch.AstralParty_TokenExclusiveTimePocketWatchUsedThisRun, "预览不消耗怀表的本局保命机会");
        await CreatureCmd.Damage(ctx, owner, 8, ValueProp.Move, enemy);
        Check(owner.CurrentHp == 7 && watch.AstralParty_TokenExclusiveTimePocketWatchUsedThisRun &&
            watch.AstralParty_TokenExclusiveTimePocketWatchImmuneThisEnemyTurn &&
            watch.AstralParty_TokenExclusiveTimePocketWatchPendingNextOwnerTurnResolution, "实际致命伤触发怀表并登记下回合结算");
    }

    /// <summary>在外层计算中启动嵌套试算，确认内层异常与正常退出都能恢复原作用域。</summary>
    private void VerifyNestedPreview(RunState run, CombatState state, Creature target, Creature dealer)
    {
        var type = typeof(WaterWrapPower).Assembly.GetType(
            "ReAstralPartyMod.ReAstralPartyCardCode.Compat.Core.HpLossEffects", true)!;
        var current = AccessTools.Field(type, "_current");
        var begin = AccessTools.Method(type, "Begin");
        var end = AccessTools.Method(type, "End");
        var outer = begin.Invoke(null, [DamagePreviewTiming.None]);
        var probe = new Harmony("astral_hp_loss_exception_check");
        var method = AccessTools.Method(typeof(WaterWrapPower), nameof(WaterWrapPower.ModifyHpLostBeforeOstyLate));
        void Preview() => CreatureCmd.GetDamageResultsPreview(run, state, target, 1, ValueProp.Move,
            dealer, null, DamagePreviewTiming.Immediate);
        try
        {
            Preview();
            Check(outer != null && ReferenceEquals(outer, current.GetValue(null)), "嵌套预览正常退出后恢复外层计算");
            probe.Patch(method, postfix: new HarmonyMethod(typeof(Harness), nameof(ThrowDuringPreview)));
            var caught = false;
            try { Preview(); }
            catch (InvalidOperationException error) when (error.Message == "预期的试算异常") { caught = true; }
            Check(caught && ReferenceEquals(outer, current.GetValue(null)), "嵌套预览异常退出后恢复外层计算");
        }
        finally
        {
            probe.Unpatch(method, HarmonyPatchType.All, probe.Id);
            end.Invoke(outer, null);
        }
        Check(current.GetValue(null) == null, "试算完成后线程不残留结算数据");
    }

    private static void ThrowDuringPreview() => throw new InvalidOperationException("预期的试算异常");

    /// <summary>使用真实队列和生产入队补丁，检查异步阶段下的顺序、重置以及无关动作。</summary>
    private void VerifyBuildQueue(Player player)
    {
        var enqueue = AccessTools.Method(typeof(ActionQueueSynchronizer), "EnqueueOrHoldUntilCombatEnd");
        var opcode = RitsuLibSidecarOpcodes.For("ReAstralPartyMod", "node_platform_build_v1");
        foreach (var phase in Enum.GetValues<ActionSynchronizerCombatState>())
        {
            var queue = new ActionQueueSet([player]);
            var sync = (ActionQueueSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(ActionQueueSynchronizer));
            var held = new List<GameAction>();
            void Set(string name, object value) => AccessTools.Field(typeof(ActionQueueSynchronizer), name).SetValue(sync, value);
            Set("_actionQueueSet", queue);
            Set("_logger", new Logger("hp_checks", default));
            Set("<CombatState>k__BackingField", phase);
            Set("_outOfCombatActionsWaitingForCombatEnd", held);
            if (phase == ActionSynchronizerCombatState.PreCombatSetup) queue.SetUpForCombat();
            else if (phase != ActionSynchronizerCombatState.NotInCombat) queue.CombatStarted();
            GameAction Send(ulong code)
            {
                var action = new RitsuLibManagedGameAction(player, code, GameActionType.Any, []);
                enqueue.Invoke(sync, [action]);
                return action;
            }
            Check(Send(opcode).Id == 0 && held.Count == 0, $"{phase} 首次建造正常入队");
            var other = Send(opcode + 1);
            var next = Send(opcode);
            if (phase == ActionSynchronizerCombatState.NotInCombat)
                Check(other.Id == 1 && next.Id == 2 && held.Count == 0, "战斗外保持原生顺序");
            else
            {
                Check(held.SequenceEqual([other, next]) && other.Id == null && next.Id == null, $"{phase} 不抢占前序动作编号");
                var resetQueue = new ActionQueueSet([player]);
                resetQueue.Reset();
                Set("_actionQueueSet", resetQueue);
                held.Clear();
                var late = Send(opcode);
                Check(late.Id == null && held.Single() == late, $"{phase} 重置后交由原生流程取消");
            }
        }
    }

    private void Check(bool value, string label)
    {
        if (!value) throw new InvalidOperationException(label);
        GD.Print("HP_OK " + label);
        _checks++;
    }
}
