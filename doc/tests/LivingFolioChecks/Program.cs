using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

var checks = 0;

var firstClaim = Claim(-1, 7);
Check(firstClaim.Claimed && firstClaim.UpdatedFloor == 7, "首次进入事件楼层领取并记录奖励");

var reloadClaim = Claim(firstClaim.UpdatedFloor, 7);
Check(!reloadClaim.Claimed && reloadClaim.UpdatedFloor == 7, "同一事件楼层重载不重复领取");

var nextEventRoomClaim = Claim(firstClaim.UpdatedFloor, 8);
Check(nextEventRoomClaim.Claimed && nextEventRoomClaim.UpdatedFloor == 8, "后续事件楼层仍可领取");

var invalidFloorClaim = Claim(firstClaim.UpdatedFloor, -1);
Check(!invalidFloorClaim.Claimed && invalidFloorClaim.UpdatedFloor == 7, "缺少有效楼层时不发放奖励");

Console.WriteLine($"LIVING_FOLIO_ENTRY_GUARD_PASS checks={checks}");

void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException(name);
    checks++;
}

static (bool Claimed, int UpdatedFloor) Claim(int previousFloor, int currentFloor)
{
    var claimed = LivingFolioEventRoomEntryGuard.TryClaimEventRoomFloor(
        previousFloor,
        currentFloor,
        out var updatedFloor);
    return (claimed, updatedFloor);
}
