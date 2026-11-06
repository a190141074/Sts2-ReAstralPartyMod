// 用途：处理鼠鼠β的手牌附魔、候选预览和构造复制品。
// 作者：待填写。
// 修改记录：2026-11-06，合法附魔候选增至三个，预览与应用仍添加三层。
// 历史记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；附魔统一添加三层，复制品携带虚无与消耗。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using ReAstralPartyMod.ReAstralPartyCardCode.Commands;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;
using STS2RitsuLib.Combat.HandSize;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal static class MousyBetaCardCommands
{
    public const int EnchantmentAmount = 3;
    public const int EnchantmentCandidateCount = 3;

    /// <summary>获取正式附魔候选池。无入参，返回原版与本模组的附魔；注册查询异常向上传播。</summary>
    private static IEnumerable<EnchantmentModel> Pool() => ModelDb.DebugEnchantments
        .Where(model => (model.GetType().Namespace == typeof(Sharp).Namespace
            || model.GetType().Assembly == typeof(PersonMousyLianBeta).Assembly)
            && model is not DeprecatedEnchantment)
        .DistinctBy(model => model.Id)
        .OrderBy(model => model.Id.Entry, StringComparer.Ordinal);

    /// <summary>判断手牌是否存在合法附魔。入参为卡牌，返回是否可选；附魔模型异常向上传播。</summary>
    public static bool CanEnchant(CardModel card) => Pool().Any(model => model.CanEnchant(card));

    /// <summary>按实际手牌容量判断满手。入参为玩家，返回结果，不主动抛出异常。</summary>
    public static bool HandIsFull(Player player) => player.PlayerCombatState != null
        && player.PlayerCombatState.Hand.Cards.Count >= MaxHandSizeCalculator.Calculate(player);

    /// <summary>生成确定性的最多三个候选。入参为人格与目标牌，返回合法候选列表；模型异常向上传播。</summary>
    public static IReadOnlyList<EnchantmentModel> Candidates(PersonMousyLianBeta relic, CardModel card) =>
        DeterministicMultiplayerChoiceHelper.OrderDeterministically(Pool().Where(model => model.CanEnchant(card)),
            model => model.Id.Entry, relic.Owner.RunState.Rng.StringSeed, relic.Owner.NetId,
            relic.AstralParty_MousyBetaCombatSequence, relic.Owner.PlayerCombatState!.TurnNumber,
            relic.AstralParty_MousyBetaRequestSequence, card.Id.Entry).Take(EnchantmentCandidateCount).ToArray();

    /// <summary>生成三层附魔的独立预览实例。入参为附魔和目标牌，返回附魔实例；模型异常向上传播。</summary>
    public static EnchantmentModel CreatePreview(EnchantmentModel model, CardModel source)
    {
        // CreateClone 会把复制品登记到战斗；预览必须使用不登记的深复制，避免仅本地增加战斗牌。
        var card = (CardModel)source.ClonePreservingMutability();
        return CardCmd.Enchant(model.ToMutable(), card, EnchantmentAmount)
            ?? throw new InvalidOperationException("鼠鼠β附魔预览未生成附魔。");
    }

    /// <summary>选手牌并完成三层附魔。入参为同步上下文和人格，返回完成任务；命令与同步异常向上传播。</summary>
    public static async Task Enchant(PlayerChoiceContext context, PersonMousyLianBeta relic)
    {
        var card = await SelectCard(context, relic, MousyBetaCommand.Enchant, CanEnchant);
        if (card == null) return;
        var options = Candidates(relic, card);
        if (options.Count == 0) return;
        var index = await MousyBetaEnchantmentScreen.Select(context, relic, card, options);
        if (index < 0 || index >= options.Count
            || MousyBetaCommands.UnavailableReason(relic, MousyBetaCommand.Enchant) != ""
            || card.Pile?.Type != PileType.Hand || !options[index].CanEnchant(card)) return;
        if (CardCmd.Enchant(options[index].ToMutable(), card, EnchantmentAmount) == null) return;
        await PlayerCmd.LoseEnergy(1, relic.Owner);
        relic.AstralParty_MousyBetaEnchantUsed++;
    }

    /// <summary>选手牌并生成带虚无、消耗的复制品。入参为同步上下文和人格，返回完成任务；命令异常向上传播。</summary>
    public static async Task Construct(PlayerChoiceContext context, PersonMousyLianBeta relic)
    {
        var card = await SelectCard(context, relic, MousyBetaCommand.Construct, null);
        if (card == null || card.Pile?.Type != PileType.Hand
            || MousyBetaCommands.UnavailableReason(relic, MousyBetaCommand.Construct) != "") return;
        var copy = card.CreateClone();
        if (!copy.Keywords.Contains(CardKeyword.Ethereal)) CardCmd.ApplyKeyword(copy, CardKeyword.Ethereal);
        if (!copy.Keywords.Contains(CardKeyword.Exhaust)) CardCmd.ApplyKeyword(copy, CardKeyword.Exhaust);
        await PersonMultiplayerEffectHelper.AddGeneratedCardToHandAndNotify(copy, source: relic);
        await PlayerCmd.LoseEnergy(1, relic.Owner);
        relic.AstralParty_MousyBetaConstructUsed++;
    }

    /// <summary>复用原版同步手牌选择。入参为上下文、人格、指令与筛选器，返回所选牌或空；选择异常向上传播。</summary>
    private static async Task<CardModel?> SelectCard(PlayerChoiceContext context, PersonMousyLianBeta relic,
        MousyBetaCommand command, Func<CardModel, bool>? predicate)
    {
        return await MousyBetaHandSelection.Select(context, relic, command, predicate);
    }
}
