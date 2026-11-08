// 用途：实现首批四种地块；公共范围、结算时机和去重由地块系统统一提供。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public sealed class FortuneTreePlatform : NodePlatformDefinition
{
    public const string PlatformId = "platform_build_fortune_tree";
    public override string Id => PlatformId;
    public override MapPointType? ReplacementType => MapPointType.Shop;
    public override bool AffectsNode(NodePlatformAddress source, NodePlatformAddress destination) =>
        NodePlatformRules.CoversFortuneTree(source, destination);
    public override Task OnNodeEntered(NodePlatformEffectContext context) => PlayerCmd.GainGold(6m, context.Player);
}

public sealed class CelestialStarfruitPlatform : NodePlatformDefinition
{
    public const string PlatformId = "platform_build_celestial_starfruit";
    public override string Id => PlatformId;
    public override MapPointType? ReplacementType => MapPointType.RestSite;
    public override Task OnRested(NodePlatformEffectContext context) => CreatureCmd.GainMaxHp(context.Player.Creature, 6m);
}

public sealed class FragrantPeachtPlatform : NodePlatformDefinition
{
    public const string PlatformId = "platform_build_fragrant_peacht";
    public override string Id => PlatformId;

    public override async Task OnNodeEntered(NodePlatformEffectContext context)
    {
        await CreatureCmd.Heal(context.Player.Creature, 10m);
        // 使用牌组快照及原始位置区分同 ID 的多张牌，不枚举正在被移除的集合。
        var curses = context.Player.Deck.Cards.Select((card, index) => (Card: card, Index: index))
            .Where(item => item.Card.Type == CardType.Curse)
            .OrderBy(item => item.Card.Id.ToString(), StringComparer.Ordinal).ThenBy(item => item.Index).ToArray();
        var candidates = NodePlatformRules.PreferNonEternal(curses,
            item => item.Card.Keywords.Contains(CardKeyword.Eternal));
        if (candidates.Count == 0) return;
        var index = DeterministicMultiplayerChoiceHelper.RollDeterministically(0, candidates.Count,
            MainFile.ModId, Id, context.Run.Rng.StringSeed, context.Player.NetId,
            context.Placement.Address.Key, context.TriggerKey);
        await CardPileCmd.RemoveFromDeck(candidates[index].Card);
    }
}

public sealed class SwiftshroomPlatform : NodePlatformDefinition
{
    public const string PlatformId = "platform_build_swiftshroom";
    public override string Id => PlatformId;
    public override bool OpensEntireRow => true;
    public override IEnumerable<IHoverTip> HoverTips =>
        base.HoverTips.Concat([HoverTipFactory.FromPower<DexterityPower>()]);

    public override Task OnNodeEntered(NodePlatformEffectContext context)
    {
        NodePlatformState.Modify(context.Run, data =>
            data.PendingSwiftshrooms[context.Player.NetId] = checked(data.PendingSwiftshrooms.GetValueOrDefault(context.Player.NetId) + 1));
        return Task.CompletedTask;
    }
}
