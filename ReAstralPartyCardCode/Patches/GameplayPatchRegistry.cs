using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Daily;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib;
using STS2RitsuLib.Combat.HandSize;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Builders;
using STS2RitsuLib.Patching.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.Distortion;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class GameplayPatchRegistry
{
    private static ModPatcher? _requiredPatcher;
    private static ModPatcher? _deferredPatcher;
    private static bool _deferredPatchesApplied;

    public static void RegisterAndApply()
    {
        _requiredPatcher ??= CreateRequiredPatcher();
        if (!RitsuLibFramework.ApplyRequiredPatcher(
                _requiredPatcher,
                DisableGameplayPatches,
                $"Failed to apply required gameplay patches for {MainFile.ModId}."))
            throw new InvalidOperationException($"Failed to apply required gameplay patches for {MainFile.ModId}.");

        RitsuLibFramework.SubscribeLifecycleOnce<MainMenuReadyEvent>(_ => ApplyDeferredPatches());
    }

    private static ModPatcher CreateRequiredPatcher()
    {
        var patcher = RitsuLibFramework.CreatePatcher(MainFile.ModId, "gameplay-patches", "gameplay patches");
        patcher.RegisterPatch<SavedPropertyNetworkEncodingGuardPatch>();
        patcher.RegisterPatch<SavedPropertyManualSortCompatibilityPatch>();
        patcher.RegisterPatch<MainMenuLoadedToastPatch>();
        patcher.RegisterPatches<GameplayStaticPatches>();
        patcher.ApplyDynamic(GameplayDynamicPatches.CreateBuilder(), true);
        return patcher;
    }

    private static void ApplyDeferredPatches()
    {
        if (_deferredPatchesApplied)
            return;

        _deferredPatcher ??= CreateDeferredPatcher();
        _deferredPatchesApplied = _deferredPatcher.PatchAll();
        if (_deferredPatchesApplied)
            return;

        _deferredPatcher.Logger.ErrorNoTrace(
            $"Deferred gameplay patches failed for {MainFile.ModId}. Core content remains active, but startup-sensitive patch chains may be degraded.");
    }

    private static ModPatcher CreateDeferredPatcher()
    {
        var patcher = RitsuLibFramework.CreatePatcher(
            MainFile.ModId,
            "gameplay-patches-deferred",
            "deferred gameplay patches");
        GameplayDeferredPatchCatalog.RegisterAll(patcher);
        return patcher;
    }

    private static void DisableGameplayPatches()
    {
    }
}

public sealed class GameplayStaticPatches : IModPatches
{
    public static void AddTo(ModPatcher patcher)
    {
        GameplayStaticPatchCatalog.RegisterAll(patcher);
    }
}

public static class GameplayDynamicPatches
{
    public static DynamicPatchBuilder CreateBuilder()
    {
        return GameplayDynamicPatchCatalog.CreateBuilder();
    }
}

internal static class GameplayStaticPatchCatalog
{
    public static void RegisterAll(ModPatcher patcher)
    {
        RegisterUiPatches(patcher);
        RegisterGameplayPatches(patcher);
        patcher.RegisterPatches(
        [
            new ModPatchInfo(
                "samurai_prawn_music_run_cleanup",
                typeof(RunManager),
                nameof(RunManager.CleanUp),
                typeof(Events.AstralSamuraiPrawnMusicRunCleanupPatch),
                false,
                "Stop event music before run cleanup",
                [typeof(bool)]),
            new ModPatchInfo(
                "samurai_prawn_music_local_disconnect",
                typeof(RunManager),
                nameof(RunManager.LocalPlayerDisconnected),
                typeof(Events.AstralSamuraiPrawnMusicLocalDisconnectPatch),
                false,
                "Stop event music on local disconnect",
                [typeof(NetErrorInfo)])
        ]);
    }

    private static void RegisterUiPatches(ModPatcher patcher)
    {
        patcher.RegisterPatches(
        [
            new ModPatchInfo(
                "astral_content_mode_main_menu_button_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu),
                nameof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu._Ready),
                typeof(AstralContentModeMainMenuButtonPatch),
                false,
                "UI patch: add the Astral content mode shortcut under the main menu patch notes button"),
            new ModPatchInfo(
                "astral_content_mode_main_menu_button_state_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu),
                "OnSubmenuStackChanged",
                typeof(AstralContentModeMainMenuButtonPatch),
                false,
                "UI patch: refresh the Astral content mode main menu shortcut visibility"),
            new ModPatchInfo(
                "persona_end_turn_shown_position",
                typeof(MegaCrit.Sts2.Core.Nodes.Combat.NEndTurnButton),
                "ShowPos",
                typeof(PersonaEndTurnShownPositionPatch),
                false,
                "调整已换肤原生结束按钮的显示锚点",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "persona_end_turn_hidden_position",
                typeof(MegaCrit.Sts2.Core.Nodes.Combat.NEndTurnButton),
                "HidePos",
                typeof(PersonaEndTurnHiddenPositionPatch),
                false,
                "保持已换肤原生结束按钮在敌方回合的位置",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "choose_relic_header_patch",
                typeof(NChooseARelicSelection),
                "_Ready",
                typeof(ChooseRelicHeaderPatch),
                false,
                "UI patch: replace the shared relic-selection header text"),
            new ModPatchInfo(
                "persona_relic_collection_patch",
                typeof(NRelicCollectionCategory),
                "LoadRelics",
                typeof(PersonRelicCollectionPatch),
                false,
                "UI patch: inject persona relic subsection into the compendium"),
            new ModPatchInfo(
                "skill_famous_blade_title_patch",
                typeof(CardModel),
                nameof(CardModel.Title),
                typeof(SkillFamousBladeTitlePatch),
                false,
                "UI patch: override Famous Blade title getter",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "skill_famous_blade_description_patch",
                typeof(CardModel),
                nameof(CardModel.Description),
                typeof(SkillFamousBladeDescriptionPatch),
                false,
                "UI patch: override Famous Blade description getter",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "top_bar_open_token_series_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar),
                nameof(MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar.Initialize),
                typeof(NTopBarOpenTokenSeriesPatch),
                false,
                "UI patch: append current open token series icon to the normal-mode top bar",
                [typeof(IRunState)]),
            new ModPatchInfo(
                "token_relic_quality_outline",
                typeof(MegaCrit.Sts2.Core.Nodes.Relics.NRelic),
                "Reload",
                typeof(TokenRelicOutlinePatch),
                false,
                "按筹码实际品质设置原生小图轮廓颜色"),
            new ModPatchInfo(
                "event_option_locked_hover_focus_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Events.NEventOptionButton),
                "OnFocus",
                typeof(EventOptionLockedHoverFocusPatch),
                false,
                "UI patch: allow locked event options with hover data to still show hover tips"),
            new ModPatchInfo(
                "event_option_locked_hover_unfocus_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Events.NEventOptionButton),
                "OnUnfocus",
                typeof(EventOptionLockedHoverUnfocusPatch),
                false,
                "UI patch: clean up hover tips for locked event options"),
            new ModPatchInfo(
                "multiplayer_relic_animation_safety_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Relics.NRelicInventoryHolder),
                nameof(MegaCrit.Sts2.Core.Nodes.Relics.NRelicInventoryHolder.PlayNewlyAcquiredAnimation),
                typeof(MultiplayerRelicAnimationSafetyPatch),
                false,
                "UI patch: skip newly acquired relic animations when the inventory holder is no longer usable",
                [typeof(Godot.Vector2?), typeof(Godot.Vector2?)]),
            new ModPatchInfo(
                "abyssal_tentacle_visual_entry_patch",
                typeof(NCombatRoom),
                nameof(NCombatRoom.AddCreature),
                typeof(AbyssalTentacleVisualEntryPatch),
                false,
                "UI patch: position and hide interaction for Abyssal Tentacle pets after standard pet entry",
                [typeof(Creature)]),
            new ModPatchInfo(
                "abyssal_tentacle_damage_additive_patch",
                typeof(AbstractModel),
                nameof(AbstractModel.ModifyDamageAdditive),
                typeof(AbyssalTentacleDamageAdditivePatch),
                false,
                "Gameplay patch: isolate Abyssal Tentacle damage from additive modifiers"),
            new ModPatchInfo(
                "abyssal_tentacle_damage_multiplicative_patch",
                typeof(AbstractModel),
                nameof(AbstractModel.ModifyDamageMultiplicative),
                typeof(AbyssalTentacleDamageMultiplicativePatch),
                false,
                "Gameplay patch: isolate Abyssal Tentacle damage from multiplicative modifiers"),
            new ModPatchInfo(
                "terraprisma_direct_load_patch",
                typeof(CardModel),
                nameof(CardModel.OnPlayWrapper),
                typeof(TerraprismaDirectLoadPatch),
                false,
                "Gameplay patch: load the first manual attack directly instead of executing it",
                [typeof(PlayerChoiceContext), typeof(Creature), typeof(bool), typeof(ResourceInfo), typeof(bool)]),
            new ModPatchInfo(
                "attack_potion_warforge_compat_patch",
                typeof(MegaCrit.Sts2.Core.Models.Potions.AttackPotion),
                "OnUse",
                typeof(AttackPotionWarforgeCompatPatch),
                false,
                "Gameplay patch: let Attack Potion include Warforge-enhanced Skill cards",
                [typeof(PlayerChoiceContext), typeof(Creature)]),
            new ModPatchInfo(
                "skill_potion_warforge_compat_patch",
                typeof(MegaCrit.Sts2.Core.Models.Potions.SkillPotion),
                "OnUse",
                typeof(SkillPotionWarforgeCompatPatch),
                false,
                "Gameplay patch: let Skill Potion include Warforge-enhanced Attack cards",
                [typeof(PlayerChoiceContext), typeof(Creature)]),
            new ModPatchInfo(
                "free_attack_power_warforge_before_played_compat_patch",
                typeof(MegaCrit.Sts2.Core.Models.Powers.FreeAttackPower),
                nameof(MegaCrit.Sts2.Core.Models.Powers.FreeAttackPower.BeforeCardPlayed),
                typeof(FreeAttackPowerWarforgeBeforePlayedCompatPatch),
                false,
                "Gameplay patch: let Free Attack Power consume on Warforge-enhanced Skill cards",
                [typeof(CardPlay)]),
            new ModPatchInfo(
                "free_skill_power_warforge_before_played_compat_patch",
                typeof(MegaCrit.Sts2.Core.Models.Powers.FreeSkillPower),
                nameof(MegaCrit.Sts2.Core.Models.Powers.FreeSkillPower.BeforeCardPlayed),
                typeof(FreeSkillPowerWarforgeBeforePlayedCompatPatch),
                false,
                "Gameplay patch: let Free Skill Power consume on Warforge-enhanced Attack cards",
                [typeof(CardPlay)])
        ]);
    }

    private static void RegisterGameplayPatches(ModPatcher patcher)
    {
        patcher.RegisterPatches(
        [
            new ModPatchInfo(
                "efficient_adrenaline_thorns_patch",
                typeof(MegaCrit.Sts2.Core.Models.Powers.ThornsPower),
                nameof(MegaCrit.Sts2.Core.Models.Powers.ThornsPower.BeforeDamageReceived),
                typeof(EfficientAdrenalineThornsPatch),
                false,
                "Gameplay patch: prevent active Efficient Adrenaline from triggering Thorns",
                [
                    typeof(PlayerChoiceContext), typeof(Creature), typeof(decimal),
                    typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp), typeof(Creature), typeof(CardModel)
                ]),
            new ModPatchInfo(
                "card_model_paranoid_should_receive_hooks_patch",
                typeof(CardModel),
                nameof(CardModel.ShouldReceiveCombatHooks),
                typeof(CardModelParanoidShouldReceiveCombatHooksPatch),
                false,
                "Gameplay patch: force all cards with the paranoid essence enchantment to receive combat hooks",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "astral_levitation_debuff_suppression_patch",
#if STS2_AT_LEAST_0_113_0
                // 抽象基类没有可补丁的方法体；减益状态沿用 PowerModel 的实际属性入口。
                typeof(PowerModel),
                nameof(PowerModel.ShouldReceiveCombatHooks),
#else
                typeof(AbstractModel),
                nameof(AbstractModel.ShouldReceiveCombatHooks),
#endif
                typeof(AstralLevitationDebuffSuppressionPatch),
                false,
                "Gameplay patch: temporarily suppress combat hooks from debuffs while Astral Levitation is active",
                ignoreIfTargetMissing: true,
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "personality_derivative_doll_description_patch",
                typeof(RelicModel),
                "DynamicDescription",
                typeof(PersonalityDerivativeDollDescriptionPatch),
                false,
                "Gameplay patch: switch Doll Making relic description after permanent completion",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "card_model_paranoid_is_playable_patch",
                typeof(CardModel),
                "IsPlayable",
                typeof(CardModelParanoidIsPlayablePatch),
                false,
                "Gameplay patch: prevent manual play for all cards with the paranoid essence enchantment",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "tyrant_form_manual_play_patch",
                typeof(CardModel),
                "IsPlayable",
                typeof(TyrantFormManualPlayPatch),
                false,
                "Gameplay patch: prevent manual play of Sovereign Blade while Tyrant Form is active",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "twelve_flowers_cup_manual_play_patch",
                typeof(CardModel),
                "IsPlayable",
                typeof(TwelveFlowersCupManualPlayPatch),
                false,
                "Gameplay patch: prevent manual play of high-cost Attack cards while Variant Person Twelve Flowers Cup is active",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "final_arena_overload_is_playable_patch",
                typeof(CardModel),
                "IsPlayable",
                typeof(FinalArenaOverloadIsPlayablePatch),
                false,
                "Gameplay patch: prevent manual play after the ninth card each turn while Grand Final Arena Overload is active",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "card_model_paranoid_after_current_hp_changed_patch",
                typeof(AbstractModel),
                nameof(CardModel.AfterCurrentHpChanged),
                typeof(CardModelParanoidAfterCurrentHpChangedPatch),
                false,
                "Gameplay patch: auto-play all cards with the paranoid essence enchantment when their owner loses HP",
                [typeof(Creature), typeof(decimal)]),
            new ModPatchInfo(
                "card_model_essence_enchantment_should_receive_hooks_patch",
                typeof(CardModel),
                nameof(CardModel.ShouldReceiveCombatHooks),
                typeof(CardModelEssenceEnchantmentShouldReceiveCombatHooksPatch),
                false,
                "Gameplay patch: force all cards with eye of sun or sacred faith to receive combat hooks",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "card_model_essence_enchantment_after_card_played_patch",
                typeof(AbstractModel),
                nameof(CardModel.AfterCardPlayed),
                typeof(CardModelEssenceEnchantmentAfterCardPlayedPatch),
                false,
                "Gameplay patch: advance eye of sun per-instance play counts and trigger burn on multiples of ten"),
            new ModPatchInfo(
                "card_model_essence_enchantment_modify_damage_patch",
                typeof(AbstractModel),
                nameof(CardModel.ModifyDamageAdditive),
                typeof(CardModelEssenceEnchantmentModifyDamagePatch),
                false,
                "Gameplay patch: apply sacred faith permanent instance damage scaling"),
            new ModPatchInfo(
                "card_model_essence_enchantment_after_damage_given_patch",
                typeof(AbstractModel),
                nameof(CardModel.AfterDamageGiven),
                typeof(CardModelEssenceEnchantmentAfterDamageGivenPatch),
                false,
                "Gameplay patch: record sacred faith permanent instance growth after kills"),
            new ModPatchInfo(
                "mini_lulu_enchantment_should_receive_hooks_patch",
                typeof(CardModel),
                nameof(CardModel.ShouldReceiveCombatHooks),
                typeof(MiniLuluEnchantmentShouldReceiveCombatHooksPatch),
                false,
                "Gameplay patch: force cards with Mini Lulu to receive combat hooks",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "mini_lulu_enchantment_after_card_played_patch",
                typeof(AbstractModel),
                nameof(CardModel.AfterCardPlayed),
                typeof(MiniLuluEnchantmentAfterCardPlayedPatch),
                false,
                "Gameplay patch: resolve Mini Lulu post-play healing"),
            new ModPatchInfo(
                "tetra_warforge_enchantment_should_receive_hooks_patch",
                typeof(CardModel),
                nameof(CardModel.ShouldReceiveCombatHooks),
                typeof(TetraWarforgeEnchantmentShouldReceiveCombatHooksPatch),
                false,
                "Gameplay patch: force cards with Warforge to receive combat hooks",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "tetra_warforge_enchantment_after_card_played_patch",
                typeof(AbstractModel),
                nameof(CardModel.AfterCardPlayed),
                typeof(TetraWarforgeEnchantmentAfterCardPlayedPatch),
                false,
                "Gameplay patch: resolve Warforge post-play bonus effects"),
            new ModPatchInfo(
                "tetra_warforge_enchantment_modify_damage_patch",
                typeof(AbstractModel),
                nameof(CardModel.ModifyDamageAdditive),
                typeof(TetraWarforgeEnchantmentModifyDamagePatch),
                false,
                "Gameplay patch: apply Warforge attack damage penalty"),
            new ModPatchInfo(
                "tetra_warforge_enchantment_modify_block_patch",
                typeof(AbstractModel),
                nameof(CardModel.ModifyBlockAdditive),
                typeof(TetraWarforgeEnchantmentModifyBlockPatch),
                false,
                "Gameplay patch: apply Warforge skill block penalty"),
            new ModPatchInfo(
                "tetra_warforge_enchantment_extra_card_text_patch",
                typeof(EnchantmentModel),
                nameof(EnchantmentModel.DynamicExtraCardText),
                typeof(TetraWarforgeEnchantmentExtraCardTextPatch),
                false,
                "UI patch: resolve Warforge extra card text by live card type",
                harmonyMethodType: MethodType.Getter),
            new ModPatchInfo(
                "persona_max_hand_size_guard_patch",
                typeof(MaxHandSizeCalculator),
                nameof(MaxHandSizeCalculator.ApplyHookListenerModifiers),
                typeof(PersonMaxHandSizeGuardPatch),
                false,
                "Gameplay patch: guard persona relic max-hand-size modifiers when hook-listener enumeration misses them",
                [typeof(Player), typeof(int)]),
            new ModPatchInfo(
                "astral_relic_store_event_pool_patch",
                typeof(RoomSet),
                nameof(RoomSet.EnsureNextEventIsValid),
                typeof(AstralRelicStoreEventPoolPatch),
                false,
                "Gameplay patch: replace only the selected map node event-pool slot while preserving vanilla event pulls",
                [typeof(RunState)]),
            new ModPatchInfo(
                "relic_grab_bag_populate_series_filter_patch",
                typeof(RelicGrabBag),
                nameof(RelicGrabBag.Populate),
                typeof(RelicGrabBagPopulateSeriesFilterPatch),
                false,
                "Gameplay patch: remove unopened special token series relics from random relic grab bags at run setup",
                [typeof(Player), typeof(MegaCrit.Sts2.Core.Random.Rng)]),
            new ModPatchInfo(
                "relic_grab_bag_populate_shared_series_filter_patch",
                typeof(RelicGrabBag),
                nameof(RelicGrabBag.Populate),
                typeof(RelicGrabBagPopulateSharedSeriesFilterPatch),
                false,
                "Gameplay patch: remove locked series from the shared grab bag and its refresh list after shuffling",
                [typeof(System.Collections.Generic.IEnumerable<MegaCrit.Sts2.Core.Models.RelicModel>),
                    typeof(MegaCrit.Sts2.Core.Random.Rng)]),
            new ModPatchInfo(
                "run_history_modifier_visibility_filter_patch",
                typeof(RunHistoryUtilities),
                nameof(RunHistoryUtilities.CreateRunHistoryEntry),
                typeof(RunHistoryModifierVisibilityFilterPatch),
                false,
                "Gameplay patch: keep hidden runtime modifiers out of run-history modifier displays",
                [
                    typeof(SerializableRun), typeof(bool), typeof(bool),
#if STS2_AT_LEAST_0_115_0
                    typeof(int),
#endif
                    typeof(MegaCrit.Sts2.Core.Platform.PlatformType)
                ]),
            new ModPatchInfo(
                "custom_run_modifiers_list_visibility_filter_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NCustomRunModifiersList),
                "GetAllModifiers",
                typeof(CustomRunModifiersListVisibilityFilterPatch),
                false,
                "Gameplay patch: hide hidden runtime modifiers from the custom run modifier list")
        ]);

        patcher.RegisterPatch<PersonSkillNaturalObtainFilterPatch>();
        patcher.RegisterPatch<CollectorsCardRewardFilterPatch>();
#if STS2_AT_LEAST_0_115_0
        patcher.RegisterPatch<HpLossCalculationPatch>();
        patcher.RegisterPatch<HpLossApplicationPatch>();
#endif
        patcher.RegisterPatch<CreatureHealBaiZeBlessingPatch>();
        patcher.RegisterPatch<CreatureHealDorothyWarmPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayApplyPowerPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplaySetPowerAmountPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayRemovePowerPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayObtainRelicPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayRemoveRelicPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayHealPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplaySetCurrentHpPatch>();
        patcher.RegisterPatch<UniversalAmplificationDisplayAfterTurnEndPatch>();
        patcher.RegisterPatch<AstralPartyRestSiteOptionSuccessUiCompatPatch>();
        patcher.RegisterPatch<CardRewardAlternativeStokovPaelsWingCompatPatch>();
        patcher.RegisterPatch<DevConsoleCommandNotificationPatch>();
        patcher.RegisterPatch<DevConsoleUltimateChargeCommandPatch>();
        patcher.RegisterPatch<MousyBetaHandSelectionRecoveryPatch>();
        patcher.RegisterPatch<ExtremeModeTurnLimitPatch>();
        patcher.RegisterPatch<AstralRelicStoreTransitionSyncPatch>();
#if STS2_AT_LEAST_0_115_0
        patcher.RegisterPatch<NodePlatformBuildQueuePatch>();
#endif
        patcher.RegisterPatch<NodePlatformMapRestorePatch>();
        patcher.RegisterPatch<NodePlatformTravelBeginPatch>();
        patcher.RegisterPatch<NodePlatformMapReleasePatch>();
        patcher.RegisterPatch<BasePlatformAssaultTravelPatch>();
        patcher.RegisterPatch<RealmOfDeathDurationTickPatch>();
        patcher.RegisterPatch<FallenHeavenlyKingDeckRemovalPatch>();
        patcher.RegisterPatch<ProphecySoulDevourRunDeckRemovalPatch>();
        patcher.RegisterPatch<ProphecySoulDevourSmithRestSitePatch>();
        patcher.RegisterPatch<RelicCollectionAddRelicsFilterPatch>();
        patcher.RegisterPatch<RelicCollectionLoadRelicNodesFilterPatch>();
        patcher.RegisterPatch<CreatureGainBlockTreasureBucketPatch>();
        patcher.RegisterPatch<PlayerLoseGoldUnexpectedWealthPatch>();
        patcher.RegisterPatch<FinalArenaDistortionCombatRoomPatch>();
        patcher.RegisterPatch<ProprietressDoppelgangerShopRelicPurchasePatch>();
        patcher.RegisterPatch<ProprietressDoppelgangerShopCardPurchasePatch>();
        patcher.RegisterPatch<ProprietressDoppelgangerShopPotionPurchasePatch>();
        patcher.RegisterPatch<ProprietressDoppelgangerShopRemovalPurchasePatch>();
        patcher.RegisterPatch<PunitiveJudgmentHandEntryPatch>();
        patcher.RegisterPatch<StokovStarterRelicUpgradePatch>();
        patcher.RegisterPatch<MerchantNaturalRelicCreateInventoryPatch>();
        patcher.RegisterPatch<MerchantNaturalRelicInitializeInventoryPatch>();
    }
}

internal static class GameplayDeferredPatchCatalog
{
    public static void RegisterAll(ModPatcher patcher)
    {
        patcher.RegisterPatch<ReAstralPartyRunSettingsStartPatch>();
        patcher.RegisterPatch<StartingPersonRelicSelectionPatch>();
        patcher.RegisterPatches(
        [
            new ModPatchInfo(
                "starting_persona_neow_ready_initial_state_patch",
                typeof(AncientEventModel),
                "SetInitialEventState",
                typeof(StartingPersonaNeowReadyInitialStatePatch),
                false,
                "Gameplay patch: replace the finished initial Neow page with a starting-persona ready gate when the feature is enabled",
                [typeof(bool)]),
            new ModPatchInfo(
                "starting_persona_neow_ready_option_release_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Events.NEventOptionButton),
                "OnRelease",
                typeof(StartingPersonaNeowReadyOptionReleasePatch),
                false,
                "Gameplay patch: intercept the starting-persona ready option before it enters the default Neow event flow"),
            new ModPatchInfo(
                "starting_persona_neow_ready_option_ui_patch",
                typeof(MegaCrit.Sts2.Core.Nodes.Events.NEventOptionButton),
                "_Ready",
                typeof(StartingPersonaNeowReadyOptionUiPatch),
                false,
                "Gameplay patch: make the starting-persona ready option locally non-interactable for clients"),
            new ModPatchInfo(
                "starting_persona_neow_ready_event_room_guard_patch",
                typeof(NEventRoom),
                "OptionButtonClicked",
                typeof(StartingPersonaNeowReadyEventRoomGuardPatch),
                false,
                "Gameplay patch: swallow any ready-option clicks that leak into the default Neow event room handler",
                [typeof(EventOption), typeof(int)])
        ]);
        patcher.RegisterPatch<AstralTelemetryDeleteCurrentRunPatch>();
        patcher.RegisterPatch<ReAstralPartyRunSettingsLoadPatch>();
    }
}

internal static class GameplayDynamicPatchCatalog
{
    public static DynamicPatchBuilder CreateBuilder()
    {
        var builder = new DynamicPatchBuilder($"{MainFile.ModId}_dynamic");
        RegisterUiPatches(builder);
        RegisterMultiplayerPatches(builder);
        RegisterCompatibilityBridgePatches(builder);
        return builder;
    }

    private static void RegisterUiPatches(DynamicPatchBuilder builder)
    {
        builder.AddMethod(
            typeof(NMapScreen),
            "RecalculateTravelability",
            Type.EmptyTypes,
            postfix: DynamicPatchBuilder.FromMethod(
                typeof(SpeedRollerFlightTravelabilityPatch),
                nameof(SpeedRollerFlightTravelabilityPatch.Postfix)),
            isCritical: false,
            description: "UI patch: allow single-use Speed Roller flight to open the next row's map points",
            patchId: "speed_roller_flight_travelability");
        builder.AddMethod(
            typeof(NNormalMapPoint),
            "_Ready",
            Type.EmptyTypes,
            postfix: DynamicPatchBuilder.FromMethod(
                typeof(JunkBotQuestIconMapPatch),
                nameof(JunkBotQuestIconMapPatch.Postfix)),
            isCritical: false,
            description: "UI patch: replace Junk Bot quest markers with the custom map icon",
            patchId: "junk_bot_quest_icon_map");
        builder.AddMethod(
            typeof(NNormalMapPoint),
            "RefreshMarkedIconVisibility",
            Type.EmptyTypes,
            postfix: DynamicPatchBuilder.FromMethod(
                typeof(JunkBotQuestIconMarkedVisibilityPatch),
                nameof(JunkBotQuestIconMarkedVisibilityPatch.Postfix)),
            isCritical: false,
            description: "UI patch: keep Junk Bot custom quest icon aligned with native marked-icon refresh",
            patchId: "junk_bot_quest_icon_marked_visibility");
        builder.AddMethod(
            typeof(NNormalMapPoint),
            "UpdateIcon",
            Type.EmptyTypes,
            postfix: DynamicPatchBuilder.FromMethod(
                typeof(AstralRelicStoreMapIconPatch),
                nameof(AstralRelicStoreMapIconPatch.Postfix)),
            isCritical: false,
            description: "UI patch: display the Astral Relic Store icon on its selected ordinary event node",
            patchId: "astral_relic_store_map_icon");
        builder.AddMethod(
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NMapPointHistoryEntry),
            nameof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NMapPointHistoryEntry.SetPlayer),
            [typeof(RunHistoryPlayer)],
            postfix: DynamicPatchBuilder.FromMethod(
                typeof(JunkBotQuestIconHistoryPatch),
                nameof(JunkBotQuestIconHistoryPatch.Postfix)),
            isCritical: false,
            description: "UI patch: replace Junk Bot completed quest markers in run history",
            patchId: "junk_bot_quest_icon_history");
        TryRegisterNeowDiagnosticsPatches(builder);
        CharacterSelectGameplayPreviewPatchRegistrar.TryRegister(builder);
        LobbyCharacterSelectPatchRegistrar.Register(builder);
    }

    private static void TryRegisterNeowDiagnosticsPatches(DynamicPatchBuilder builder)
    {
        TryRegisterOptionalReadyPatch(
            builder,
            "MegaCrit.Sts2.Core.Nodes.Rooms.NEventRoom",
            typeof(EventRoomNeowDiagnosticsPatch),
            nameof(EventRoomNeowDiagnosticsPatch.Postfix),
            "event_room_neow_diagnostics_ready",
            "UI patch: capture targeted NEOW event-room diagnostics");

        TryRegisterOptionalReadyPatch(
            builder,
            "MegaCrit.Sts2.Core.Nodes.Events.NAncientEventLayout",
            typeof(AncientEventLayoutNeowDiagnosticsPatch),
            nameof(AncientEventLayoutNeowDiagnosticsPatch.Postfix),
            "ancient_event_layout_neow_diagnostics_ready",
            "UI patch: capture targeted Ancient layout diagnostics");
    }

    private static void TryRegisterOptionalReadyPatch(
        DynamicPatchBuilder builder,
        string typeName,
        Type patchType,
        string patchMethodName,
        string patchId,
        string description)
    {
        var targetType = AccessTools.TypeByName(typeName);
        if (targetType == null)
            return;

        var readyMethod = AccessTools.DeclaredMethod(targetType, "_Ready", Type.EmptyTypes);
        if (readyMethod == null)
            return;

        builder.Add(
            readyMethod,
            postfix: DynamicPatchBuilder.FromMethod(patchType, patchMethodName),
            isCritical: false,
            description: description,
            patchId: patchId);
    }

    private static void RegisterCompatibilityBridgePatches(DynamicPatchBuilder builder)
    {
        var cooldownPrefix = DynamicPatchBuilder.FromMethod(
            typeof(CooldownEnchantmentGrantPatch),
            nameof(CooldownEnchantmentGrantPatch.Prefix));

        // 0.113 使用创建者玩家取代旧布尔参数；按实际签名注册，保留旧版入口。
        TryRegisterCooldownBridgePatch(
            builder,
            "cooldown_enchantment_grant_creator_4arg",
            [typeof(CardModel), typeof(PileType), typeof(Player), typeof(CardPilePosition)],
            cooldownPrefix);

        TryRegisterCooldownBridgePatch(
            builder,
            "cooldown_enchantment_grant_4arg",
            [typeof(CardModel), typeof(PileType), typeof(bool), typeof(CardPilePosition)],
            cooldownPrefix);

        TryRegisterCooldownBridgePatch(
            builder,
            "cooldown_enchantment_grant_3arg",
            [typeof(CardModel), typeof(PileType), typeof(bool)],
            cooldownPrefix);
    }

    private static void TryRegisterCooldownBridgePatch(
        DynamicPatchBuilder builder,
        string patchId,
        Type[] parameterTypes,
        HarmonyMethod cooldownPrefix)
    {
        var target = AccessTools.DeclaredMethod(
            typeof(CardPileCmd),
            nameof(CardPileCmd.AddGeneratedCardToCombat),
            parameterTypes);
        if (target == null)
            return;

        builder.Add(
            target,
            cooldownPrefix,
            description: "Compatibility patch: auto-apply cooldown enchantment to generated persona skills",
            patchId: patchId);
    }

    private static void RegisterMultiplayerPatches(DynamicPatchBuilder builder)
    {
        var speedRollerConsumeTarget = AccessTools.DeclaredMethod(
            typeof(MegaCrit.Sts2.Core.GameActions.MoveToMapCoordAction),
            "ExecuteAction",
            Type.EmptyTypes);
        if (speedRollerConsumeTarget != null)
            builder.Add(
                speedRollerConsumeTarget,
                DynamicPatchBuilder.FromMethod(
                    typeof(SpeedRollerFlightConsumePatch),
                    nameof(SpeedRollerFlightConsumePatch.Prefix)),
                isCritical: false,
                description:
                "Gameplay patch: consume one Speed Roller flight charge when moving to an otherwise unreachable next-row map point",
                patchId: "speed_roller_flight_consume");
    }
}
