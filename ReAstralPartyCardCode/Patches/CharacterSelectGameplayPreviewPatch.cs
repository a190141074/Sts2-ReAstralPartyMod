// 用途：仅保留准备房间入口挂载、退出清理及读档收包前注册。
using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;
using STS2RitsuLib.Patching.Builders;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

internal static class CharacterSelectGameplayPreviewPatchRegistrar
{
    public static void TryRegister(DynamicPatchBuilder builder)
    {
        var targetType =
            AccessTools.TypeByName("MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen");
        if (targetType == null)
            return;

        var readyMethod = AccessTools.DeclaredMethod(targetType, "_Ready", Type.EmptyTypes);
        if (readyMethod != null)
            builder.Add(
                readyMethod,
                postfix: DynamicPatchBuilder.FromMethod(
                    typeof(CharacterSelectGameplayPreviewReadyPatch),
                    nameof(CharacterSelectGameplayPreviewReadyPatch.Postfix)),
                isCritical: false,
                description: "UI patch: inject a draggable lobby gameplay-settings window into character select",
                patchId: "character_select_gameplay_preview");

        var initializedMethod = AccessTools.DeclaredMethod(targetType, "AfterInitialized", Type.EmptyTypes);
        if (initializedMethod != null)
            builder.Add(
                initializedMethod,
                postfix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewInitializedPatch),
                    nameof(CharacterSelectGameplayPreviewInitializedPatch.Postfix)),
                isCritical: false,
                description: "UI patch: bind gameplay settings after the actual lobby is initialized",
                patchId: "character_select_gameplay_preview_initialized");

        var cleanupMethod = AccessTools.DeclaredMethod(targetType, "CleanUpLobby");
        if (cleanupMethod != null)
            builder.Add(
                cleanupMethod,
                prefix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewExitPatch),
                    nameof(CharacterSelectGameplayPreviewExitPatch.Prefix)),
                postfix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewExitPatch),
                    nameof(CharacterSelectGameplayPreviewExitPatch.Postfix)),
                isCritical: false,
                description: "UI patch: clear lobby gameplay-settings state when character select closes",
                patchId: "character_select_gameplay_preview_exit");

        var loadGameScreenType =
            AccessTools.TypeByName("MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NMultiplayerLoadGameScreen");
        if (loadGameScreenType != null)
        {
            var processMethod = AccessTools.DeclaredMethod(loadGameScreenType, "_Process", [typeof(double)]);
            if (processMethod != null)
                builder.Add(
                    processMethod,
                    DynamicPatchBuilder.FromMethod(
                        typeof(CharacterSelectGameplayPreviewLoadGameRegistrationPatch),
                        nameof(CharacterSelectGameplayPreviewLoadGameRegistrationPatch.Prefix)),
                    isCritical: false,
                    description:
                    "UI patch: register lobby gameplay-settings handlers before load-game screen inbound lobby packets are processed",
                    patchId: "character_select_gameplay_preview_load_game_register");
        }
    }
}

internal static class CharacterSelectGameplayPreviewReadyPatch
{
    internal const string PreviewNodeName = "ReAstralPartyMod_CharacterSelectGameplayPreview";

    public static void Postfix(Control __instance)
    {
        if (__instance.GetNodeOrNull<Control>(PreviewNodeName) != null)
            return;

        var preview = new CharacterSelectGameplayPreviewPanel
        {
            Name = PreviewNodeName
        };
        __instance.AddChildSafely(preview);

        MainFile.Logger.Info(
            "Character select gameplay settings panel attached to MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen.");
    }
}

internal static class CharacterSelectGameplayPreviewInitializedPatch
{
    public static void Postfix(NCharacterSelectScreen __instance)
    {
        var lobby = __instance.Lobby;
        if (lobby == null) return;
        LobbyGameplaySettingsSync.BeginLobby(lobby);
        __instance.GetNodeOrNull<CharacterSelectGameplayPreviewPanel>(CharacterSelectGameplayPreviewReadyPatch.PreviewNodeName)
            ?.BeginLobby(lobby);
    }
}

internal static class CharacterSelectGameplayPreviewExitPatch
{
    public static void Prefix(NCharacterSelectScreen __instance, out StartRunLobby? __state)
    {
        // 原生清理会将 Lobby 置空，先捕获身份，收尾时只能清理同一房间。
        __state = __instance.Lobby;
    }

    public static void Postfix(NCharacterSelectScreen __instance, StartRunLobby? __state)
    {
        try
        {
            // 开局任务完成时角色页可能已经释放，失效托管壳不能再进入节点查找或第三方重写链。
            if (!GodotObject.IsInstanceValid(__instance)) return;
            var preview = __instance.GetNodeOrNull<CharacterSelectGameplayPreviewPanel>(
                CharacterSelectGameplayPreviewReadyPatch.PreviewNodeName);
            if (GodotObject.IsInstanceValid(preview)) preview.EndLobby(__state);
        }
        finally
        {
            // 页面存活与房间订阅是独立生命周期，始终按捕获身份清理，且不能影响新房间。
            LobbyGameplaySettingsSync.EndLobby(__state);
        }
    }
}

internal static class CharacterSelectGameplayPreviewLoadGameRegistrationPatch
{
    public static void Prefix()
    {
        // 读档加入可能在准备页观察到网络就绪前收到房主快照，因此尽早在界面帧回调注册收包。
        var netService = RunManager.Instance?.NetService;
        if (netService != null)
            LobbyGameplaySettingsSync.Register(netService);
    }
}
