// 用途：在普通原生选角页的真实生命周期和玩家回调后刷新展示，不替代选角、准备或开局命令。
using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;
#if !ASTRAL_UI_STANDALONE
using STS2RitsuLib.Patching.Builders;
#endif

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

internal static class LobbyCharacterSelectPatchRegistrar
{
#if ASTRAL_UI_STANDALONE
    /// <summary>独立 UI 直接注册同一组原生页面回调，不要求安装 RitsuLib。</summary>
    internal static void Register(Harmony harmony)
    {
        var screen = typeof(NCharacterSelectScreen);
        Apply(AccessTools.DeclaredMethod(screen, "_Ready", Type.EmptyTypes),
            postfix: new HarmonyMethod(typeof(LobbyCharacterSelectAttachPatch), nameof(LobbyCharacterSelectAttachPatch.Postfix)));
        foreach (var name in RefreshMethods)
            Apply(AccessTools.DeclaredMethod(screen, name),
                postfix: new HarmonyMethod(typeof(LobbyCharacterSelectRefreshPatch), nameof(LobbyCharacterSelectRefreshPatch.Postfix)));
        Apply(AccessTools.DeclaredMethod(screen, "CleanUpLobby"),
            prefix: new HarmonyMethod(typeof(LobbyCharacterSelectCleanupPatch), nameof(LobbyCharacterSelectCleanupPatch.Prefix)));

        void Apply(System.Reflection.MethodInfo? method, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null)
        {
            if (method == null) return;
            harmony.Patch(method, prefix, postfix);
        }
    }
#else
    internal static void Register(DynamicPatchBuilder builder)
    {
        var screen = typeof(NCharacterSelectScreen);
        builder.Add(AccessTools.DeclaredMethod(screen, "_Ready", Type.EmptyTypes),
            postfix: DynamicPatchBuilder.FromMethod(typeof(LobbyCharacterSelectAttachPatch), nameof(LobbyCharacterSelectAttachPatch.Postfix)),
            isCritical: false, description: "选角展示：挂载单排角色栏和准备总览", patchId: "lobby_character_select_attach");
        foreach (var methodName in RefreshMethods)
        {
            var method = AccessTools.DeclaredMethod(screen, methodName);
            if (method == null) continue;
            builder.Add(method,
                postfix: DynamicPatchBuilder.FromMethod(typeof(LobbyCharacterSelectRefreshPatch), nameof(LobbyCharacterSelectRefreshPatch.Postfix)),
                isCritical: false, description: "选角展示：跟随原生房间更新", patchId: "lobby_character_select_" + methodName);
        }
        builder.Add(AccessTools.DeclaredMethod(screen, "CleanUpLobby"),
            prefix: DynamicPatchBuilder.FromMethod(typeof(LobbyCharacterSelectCleanupPatch), nameof(LobbyCharacterSelectCleanupPatch.Prefix)),
            isCritical: false, description: "选角展示：原生清理前停止动画并释放展示背景", patchId: "lobby_character_select_cleanup");
    }
#endif

    private static readonly string[] RefreshMethods = ["AfterInitialized", "OnSubmenuOpened", "SelectCharacter",
        "PlayerConnected", "PlayerChanged", "RemotePlayerDisconnected", "OnUnreadyPressed"];
}

internal static class LobbyCharacterSelectAttachPatch
{
    public static void Postfix(NCharacterSelectScreen __instance)
    {
        if (!LobbyCharacterRuntime.ShouldAttach || !GodotObject.IsInstanceValid(__instance) ||
            __instance.GetNodeOrNull<Control>(LobbyCharacterSelectView.NodeName) != null) return;
        var view = new LobbyCharacterSelectView { Name = LobbyCharacterSelectView.NodeName };
        __instance.AddChild(view);
        view.Attach(__instance);
    }
}

internal static class LobbyCharacterSelectRefreshPatch
{
    public static void Postfix(NCharacterSelectScreen __instance)
    {
        if (!LobbyCharacterRuntime.ShouldAttach || !GodotObject.IsInstanceValid(__instance)) return;
        LobbyCharacterSelectAttachPatch.Postfix(__instance);
        __instance.GetNodeOrNull<LobbyCharacterSelectView>(LobbyCharacterSelectView.NodeName)?.Refresh();
    }
}

internal static class LobbyCharacterSelectCleanupPatch
{
    public static void Prefix(NCharacterSelectScreen __instance)
    {
        // 原生可能在页面释放后才收尾，先验证托管壳，不能再进入已释放节点的查询链。
        if (!GodotObject.IsInstanceValid(__instance)) return;
        __instance.GetNodeOrNull<LobbyCharacterSelectView>(LobbyCharacterSelectView.NodeName)?.EndLobby();
    }
}
