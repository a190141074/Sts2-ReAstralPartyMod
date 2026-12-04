namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

/// <summary>阻止活体书页在同一事件楼层重复领取奖励。</summary>
internal static class LivingFolioEventRoomEntryGuard
{
    /// <summary>仅首次经过有效楼层时领取事件房奖励，并返回需要保存的新楼层标记。</summary>
    internal static bool TryClaimEventRoomFloor(
        int lastGrantedTotalFloor,
        int currentTotalFloor,
        out int updatedLastGrantedTotalFloor)
    {
        if (currentTotalFloor < 0 || currentTotalFloor == lastGrantedTotalFloor)
        {
            updatedLastGrantedTotalFloor = lastGrantedTotalFloor;
            return false;
        }

        updatedLastGrantedTotalFloor = currentTotalFloor;
        return true;
    }
}
