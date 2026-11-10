using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Powers;

/// <summary>无可阻挡的本回合抽牌判定与进入结算，保留既有能力 ID 以兼容内容引用。</summary>
public class ReadyToStrikePower : AstralPartyPowerModel
{
    private const int DrawAmount = 12;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.None;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<SkillMudTruckCrash>()
    ];

    /// <summary>每次进入时按当前初始点星级获得临时力量，弃置攻击牌并抽十二张，最后检查总力量奖励。</summary>
    internal async Task ResolveEntry(PlayerChoiceContext choiceContext, CardModel source)
    {
        var player = Owner?.Player;
        if (player?.Creature?.CombatState == null)
            return;

        var stars = player.GetRelic<TokenGoldInitialPoint>()?.AstralParty_TokenGoldInitialPointAscensionCount ?? 0;
        if (stars > 0)
            await AstralTemporaryStrengthPower.Apply(choiceContext, player.Creature, stars, this,
                player.Creature, source);

        // 弃牌命令会触发其他模型，先快照手牌，避免边遍历边修改牌堆。
        var attacks = PileType.Hand.GetPile(player).Cards.Where(WarforgeEnchantmentHelper.CountsAsAttack).ToList();
        if (attacks.Count > 0)
            await CardCmd.Discard(choiceContext, attacks);

        // 逐张走原生抽牌回调，不手动重复判定；蓄势待发的早期回调可先完成减冷却与弃置。
        await CardGainAttribution.RunWithSource(source, async () =>
        {
            for (var i = 0; i < DrawAmount; i++)
            {
                var drawn = await CardPileCmd.Draw(choiceContext, 1m, player);
                if (!drawn.Any())
                    break;
            }
        });

        if (!ShouldGrantBonusMudTruck(player.Creature.GetPowerAmount<StrengthPower>()))
            return;

        var mudTruck = MidnightFlashHelper.CreateMudTruckCard(player);
        if (mudTruck != null)
            await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(
                mudTruck, true, CardPilePosition.Top, source);
    }

    internal static bool ShouldGrantBonusMudTruck(decimal strength)
    {
        return strength > 0m && strength % 9m == 0m;
    }

    /// <summary>本回合每次抽牌只处理仍在持有者手中的牌；已自动弃置的状态牌不再回到抽牌堆。</summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (Owner?.Player == null || card.Owner != Owner.Player || card.Pile?.Type != PileType.Hand)
            return;

        Flash();
        if (WarforgeEnchantmentHelper.CountsAsAttack(card))
        {
            await AstralTemporaryStrengthPower.Apply(choiceContext, Owner, 1m, this, Owner, card);
            await CardCmd.Discard(choiceContext, card);
            return;
        }

        await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Bottom, this);
    }

    /// <summary>持有者所在回合结束时移除能力；临时力量由既有临时属性模板独立清理。</summary>
    public override async Task AfterTurnEnd(PlayerChoiceContext choiceContext, CombatSide side)
    {
        if (Owner != null && side == Owner.Side)
            await PowerCmd.Remove(this);
    }
}
