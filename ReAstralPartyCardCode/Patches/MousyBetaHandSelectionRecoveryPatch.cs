// 用途：仅在鼠鼠β拥有当前手牌选择时收尾原版退场取消。
// 作者：待填写。
// 修改记录：2026-11-06，防止放弃游戏时重复取消已完成的手牌任务。
using MegaCrit.Sts2.Core.Nodes.Combat;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Patching.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class MousyBetaHandSelectionRecoveryPatch : IPatchMethod
{
    public static string PatchId => "mousy_beta_hand_selection_recovery";
    public static bool IsCritical => true;
    public static string Description => "收尾鼠鼠β专属手牌选择，避免退场重复取消任务。";

    /// <summary>声明当前运行时的窄挂点。无入参，返回补丁目标，不主动抛出异常。</summary>
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(NPlayerHand), "CancelHandSelectionIfNecessary", Type.EmptyTypes)];

    /// <summary>只接管鼠鼠β当前拥有的选择。入参为手牌，返回是否继续原版取消；恢复异常向上传播。</summary>
    public static bool Prefix(NPlayerHand __instance) => !MousyBetaHandSelection.CancelOwned(__instance);
}
