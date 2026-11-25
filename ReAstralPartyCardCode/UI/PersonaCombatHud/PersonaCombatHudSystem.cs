// 用途：通过 RitsuLib 原生节点附加入口注册战斗操作区，不接管战斗创建或回合系统。
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

public static class PersonaCombatHudSystem
{
    private static bool _registered;

    /// <summary>为每个就绪的原生战斗界面附加一个操作区；重复调用不会重复注册。</summary>
    public static void Register()
    {
        if (_registered) return;
        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NCombatUi, PersonaCombatHud>("persona_combat_hud", static _ => new(),
                static (parent, child) => child.Bind(parent),
                new NodeAttachmentOptions
                {
                    Name = "AstralPersonaCombatHud",
                    InsertBeforeName = "Hand",
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName
                });
        _registered = true;
    }
}
