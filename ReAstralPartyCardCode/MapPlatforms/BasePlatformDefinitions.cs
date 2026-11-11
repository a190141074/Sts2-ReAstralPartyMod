// 用途：集中基础地块的身份、房间约束和悬浮提示；结算由同步 Hook 调用。
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using ReAstralPartyMod.ReAstralPartyCardCode.Powers;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

namespace ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

public enum BasePlatformKind { WindfallHits, SuddenCalamity, Haste, Assault, Shop, Hospital, CardBounce, Recover, Gift, Event, Cannon, CheckPoint }

public sealed class BasePlatformDefinition(BasePlatformKind kind) : NodePlatformDefinition
{
    public BasePlatformKind Kind => kind;
    public override NodePlatformLayer Layer => NodePlatformLayer.Base;
    public override string Id => "platform_base_" + (kind switch
    {
        BasePlatformKind.WindfallHits => "windfall_hits", BasePlatformKind.SuddenCalamity => "sudden_calamity",
        BasePlatformKind.CardBounce => "card_bounce", BasePlatformKind.CheckPoint => "check_point", _ => kind.ToString().ToLowerInvariant()
    });
    public override bool OpensEntireRow => kind == BasePlatformKind.Haste;

    public bool AllowsPoint(MapPointType type) => kind switch
    {
        BasePlatformKind.Shop => type == MapPointType.Shop,
        BasePlatformKind.CheckPoint => type == MapPointType.RestSite,
        BasePlatformKind.Event => type == MapPointType.Unknown,
        BasePlatformKind.Gift or BasePlatformKind.CardBounce => type is MapPointType.Monster or MapPointType.Elite or MapPointType.Boss,
        _ => NodePlatformCompatibility.IsOrdinaryType(type)
    };

    public override bool AllowsRoom(RoomType room) => kind switch
    {
        BasePlatformKind.Shop => room == RoomType.Shop,
        BasePlatformKind.CheckPoint => room == RoomType.RestSite,
        BasePlatformKind.Event => room == RoomType.Event,
        BasePlatformKind.Gift or BasePlatformKind.CardBounce => room is RoomType.Monster or RoomType.Elite or RoomType.Boss,
        _ => true
    };

    public override Task OnNodeEntered(NodePlatformEffectContext context) => BasePlatformEffects.Enter(kind, context);

    public override IEnumerable<IHoverTip> HoverTips
    {
        get
        {
            foreach (var tip in base.HoverTips) yield return tip;
            if (kind is BasePlatformKind.Haste or BasePlatformKind.Gift) yield return HoverTipFactory.FromPower<DexterityPower>();
            if (kind == BasePlatformKind.Assault) yield return HoverTipFactory.FromPower<PlatformAssaultPower>();
            if (kind == BasePlatformKind.Hospital)
            {
                yield return HoverTipFactory.FromPower<RingingPower>();
                yield return HoverTipFactory.FromPower<IntangiblePower>();
            }
            if (kind == BasePlatformKind.Gift)
            {
                yield return HoverTipFactory.FromPower<EffectsHealPower>();
                yield return HoverTipFactory.FromPower<EffectsStarlightPower>();
                yield return HoverTipFactory.FromPower<StrengthPower>();
                yield return HoverTipFactory.FromCard<SkillMiracleOverflowingFortune>();
            }
        }
    }
}
