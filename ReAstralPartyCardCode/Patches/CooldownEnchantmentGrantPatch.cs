using System;
using System.Reflection;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public static class CooldownEnchantmentGrantPatch
{
    /// <summary>匹配当前生成牌命令的创建者参数，并保留旧版布尔参数入口。</summary>
    public static MethodBase? TargetMethod()
    {
        return AccessTools.DeclaredMethod(
                   typeof(CardPileCmd),
                   nameof(CardPileCmd.AddGeneratedCardToCombat),
                   [typeof(CardModel), typeof(PileType), typeof(Player), typeof(CardPilePosition)]
               )
               ?? AccessTools.DeclaredMethod(
                   typeof(CardPileCmd),
                   nameof(CardPileCmd.AddGeneratedCardToCombat),
                   [typeof(CardModel), typeof(PileType), typeof(bool), typeof(CardPilePosition)]
               )
               ?? AccessTools.DeclaredMethod(
                   typeof(CardPileCmd),
                   nameof(CardPileCmd.AddGeneratedCardToCombat),
                   [typeof(CardModel), typeof(PileType), typeof(bool)]
               );
    }

    public static void Prefix(CardModel card)
    {
        if (!AstralPartyCardModel.ShouldAutoApplyCooldown(card))
            return;

        if (card is not AstralPartyCardModel astralCard)
            return;

        astralCard.EnsureCooldownEnchantment().GetAwaiter().GetResult();
    }
}
