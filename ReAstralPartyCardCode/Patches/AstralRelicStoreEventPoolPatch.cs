using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class AstralRelicStoreEventPoolPatch
{
    // Run after IntegratedStrategyEvents' prefixes. Its forced-node prefixes
    // keep their short-circuit behavior; this postfix only handles our own
    // saved ordinary node and leaves EnsureNextEventIsValid's normal flow intact.
    public static void Postfix(RoomSet __instance, RunState runState)
    {
        AstralRelicStoreMapHelper.TryHandleStoreEventPoolPostfix(__instance, runState);
    }
}
