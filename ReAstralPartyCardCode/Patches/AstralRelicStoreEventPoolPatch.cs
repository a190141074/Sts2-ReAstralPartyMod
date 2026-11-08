using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class AstralRelicStoreEventPoolPatch
{
    // 集成战略的 Prefix 先处理剧情或秘境；本后缀只处理已确认的普通商店节点。
    public static void Postfix(RoomSet __instance, RunState runState)
    {
        AstralRelicStoreMapHelper.TryHandleStoreEventPoolPostfix(__instance, runState);
    }
}
