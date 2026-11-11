// 用途：登记地块专属生成牌及图鉴，不加入角色的普通奖励池或人格技能池。
using Godot;
using STS2RitsuLib.Scaffolding.Content;

namespace ReAstralPartyMod.ReAstralPartyCardCode.CardPools;

[RegisterSharedCardPool]
public sealed class PlatformRewardCardPool : TypeListCardPoolModel
{
    public override string Title => "platform_reward_pool";
    public override string EnergyColorName => "colorless";
    public override Color DeckEntryCardColor => Colors.White;
    public override bool IsColorless => true;
}
