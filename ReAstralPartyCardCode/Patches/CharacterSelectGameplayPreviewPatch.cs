// 用途：仅保留准备房间入口挂载、退出清理及读档收包前注册。
using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;
using STS2RitsuLib.Patching.Builders;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

internal static class CharacterSelectGameplayPreviewPatchRegistrar
{
    public static void TryRegister(DynamicPatchBuilder builder)
    {
        // 普通局和恐惧局使用独立准备页，但共享真实 StartRunLobby 和同一份权威设置。
        // 旧游戏没有恐惧页时跳过该类型，不让旧变体硬引用新版本类型。
        foreach (var (typeName, patchId) in new[]
                 {
                     ("MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen", "character_select_gameplay_preview"),
                     ("MegaCrit.Sts2.Core.Nodes.Screens.Dread.NDreadScreen", "dread_gameplay_preview")
                 })
        {
            var targetType = AccessTools.TypeByName(typeName);
            if (targetType == null) continue;
            var readyMethod = AccessTools.DeclaredMethod(targetType, "_Ready", Type.EmptyTypes);
            if (readyMethod != null)
                builder.Add(
                    readyMethod,
                    postfix: DynamicPatchBuilder.FromMethod(
                        typeof(CharacterSelectGameplayPreviewReadyPatch),
                        nameof(CharacterSelectGameplayPreviewReadyPatch.Postfix)),
                    isCritical: false,
                    description: "UI patch: inject the shared gameplay-settings window into the run lobby",
                    patchId: patchId);

            var initializedMethod = AccessTools.DeclaredMethod(targetType, "AfterInitialized", Type.EmptyTypes);
            if (initializedMethod != null)
                builder.Add(
                    initializedMethod,
                    postfix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewInitializedPatch),
                        nameof(CharacterSelectGameplayPreviewInitializedPatch.Postfix)),
                    isCritical: false,
                    description: "UI patch: bind gameplay settings after the actual lobby is initialized",
                    patchId: patchId + "_initialized");

            var cleanupMethod = AccessTools.DeclaredMethod(targetType, "CleanUpLobby");
            if (cleanupMethod != null)
                builder.Add(
                    cleanupMethod,
                    prefix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewExitPatch),
                        nameof(CharacterSelectGameplayPreviewExitPatch.Prefix)),
                    postfix: DynamicPatchBuilder.FromMethod(typeof(CharacterSelectGameplayPreviewExitPatch),
                        nameof(CharacterSelectGameplayPreviewExitPatch.Postfix)),
                    isCritical: false,
                    description: "UI patch: clear gameplay-settings state when the run lobby closes",
                    patchId: patchId + "_exit");
        }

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
            $"Lobby gameplay settings panel attached to {__instance.GetType().FullName}.");
    }
}

internal static class CharacterSelectGameplayPreviewInitializedPatch
{
    public static void Postfix(Control __instance)
    {
        var lobby = GetLobby(__instance);
        if (lobby == null) return;
        StartingPersonHostLaunchSync.Register(lobby.NetService, lobby);
        LobbyGameplaySettingsSync.BeginLobby(lobby);
        __instance.GetNodeOrNull<CharacterSelectGameplayPreviewPanel>(CharacterSelectGameplayPreviewReadyPatch.PreviewNodeName)
            ?.BeginLobby(lobby);
    }

    /// <summary>读取已确认准备页的托管 Lobby 属性，兼容不同模式及页面释放后的原房间清理。</summary>
    internal static StartRunLobby? GetLobby(Control screen) =>
        AccessTools.Property(screen.GetType(), "Lobby")?.GetValue(screen) as StartRunLobby;
}

internal static class CharacterSelectGameplayPreviewExitPatch
{
    public static void Prefix(Control __instance, out StartRunLobby? __state)
    {
        // 原生清理会将 Lobby 置空，先捕获身份，收尾时只能清理同一房间。
        __state = CharacterSelectGameplayPreviewInitializedPatch.GetLobby(__instance);
    }

    public static void Postfix(Control __instance, StartRunLobby? __state, bool disconnectSession)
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
            StartingPersonHostLaunchSync.EndLobby(__state, disconnectSession);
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
        {
            StartingPersonHostLaunchSync.Register(netService);
            LobbyGameplaySettingsSync.Register(netService);
        }
    }
}
