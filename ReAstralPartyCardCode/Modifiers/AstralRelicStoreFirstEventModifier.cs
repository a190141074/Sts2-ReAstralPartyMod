using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib.Interop.AutoRegistration;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Modifiers;

[RegisterGoodModifier]
public sealed class AstralRelicStoreFirstEventModifier : ModifierModel
{
    public override bool ShouldReceiveCombatHooks => false;

    public override IReadOnlySet<RoomType> ModifyUnknownMapPointRoomTypes(IReadOnlySet<RoomType> roomTypes)
    {
        var runState = RunState;
        var currentPoint = runState.CurrentMapPoint;
        if (AstralRelicStoreMapHelper.IsStoreNode(runState, currentPoint))
            return new HashSet<RoomType> { RoomType.Event };

        return roomTypes;
    }

    public override ActMap ModifyGeneratedMapLate(IRunState runState, ActMap map, int actIndex)
    {
        return AstralRelicStoreMapHelper.ModifyGeneratedMap(runState, map, actIndex);
    }
}
