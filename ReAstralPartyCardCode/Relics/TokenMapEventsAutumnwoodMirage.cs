// 用途：显示秋游书的全队任务进度；玩法状态与结算统一由森秋幻境模块管理。
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Keywords;
using ReAstralPartyMod.ReAstralPartyCardCode.TokenSeries;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_map_events_autumnwood_mirage")]
public sealed class TokenMapEventsAutumnwoodMirage : AstralPartyRelicModel
{
    protected override string IconBasePath => "res://ReAstralPartyMod/images/relic/token_events_autumnwood_mirage";
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
#if STS2_AT_LEAST_0_113_0
    protected override bool IsAllowedInternal(IRunState runState) => false;
#else
    public override bool IsAllowed(IRunState runState) => false;
#endif
    public override bool IsAllowedAtNeow(Player player) => false;
    public override bool ShouldReceiveCombatHooks => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Data?.Progress ?? 0;
    private AutumnwoodMirageRunData? Data => Owner?.RunState is RunState run ? AutumnwoodMirageState.Read(run) : null;

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            yield return AstralKeywords.CreateHoverTip(AstralKeywords.AstralAutumnwoodMirageSeriesId);
            var title = new LocString("static_hover_tips", Data?.Completed == true
                ? "autumnwood_mirage.completed" : "autumnwood_mirage.quest");
            var body = new LocString("static_hover_tips", "autumnwood_mirage.progress");
            body.Add("Progress", DisplayAmount);
            yield return new HoverTip(title, body);
        }
    }

    internal void RefreshProgress() => InvokeDisplayAmountChanged();
}
