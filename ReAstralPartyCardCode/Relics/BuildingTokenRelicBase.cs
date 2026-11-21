// 用途：提供可堆叠、消耗式建筑筹码；不参与任何随机生成或筹码选择。
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

public abstract class BuildingTokenRelicBase : AstralPartyRelicModel
{
    [SavedProperty] public int AstralParty_BuildingQuantity { get; set; } = 1;
    public int Quantity => AstralParty_BuildingQuantity;
    public abstract string PlatformId { get; }
    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool IsStackable => true;
    public override bool IsAllowedInShops => false;
#if STS2_AT_LEAST_0_113_0
    protected override bool IsAllowedInternal(IRunState runState) => false;
#else
    public override bool IsAllowed(IRunState runState) => false;
#endif
    public override bool IsAllowedAtNeow(Player player) => false;
    public override bool ShouldReceiveCombatHooks => false;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Quantity;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        (NodePlatformRegistry.Find(PlatformId)?.HoverTips ?? []).Append(new HoverTip(
            new MegaCrit.Sts2.Core.Localization.LocString("static_hover_tips", "node_platform.help_title"),
            new MegaCrit.Sts2.Core.Localization.LocString("static_hover_tips", "node_platform.help_body")));

    /// <summary>通过原生命令重复获得时合并到已有实例；调用方必须重新读取玩家实际持有的实例。</summary>
    public override async Task AfterObtained()
    {
        var existing = Owner.Relics.OfType<BuildingTokenRelicBase>()
            .FirstOrDefault(relic => relic != this && relic.Id == Id);
        if (existing == null) { InvokeDisplayAmountChanged(); return; }
        existing.AddQuantity(Quantity);
        await RelicCmd.Remove(this);
    }

    internal void AddQuantity(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        AstralParty_BuildingQuantity = checked(Quantity + amount);
        InvokeDisplayAmountChanged();
    }

    /// <summary>仅供同步建造提交调用；只修改整数数量，不调用观察者或异步命令。</summary>
    internal void ConsumeOneForBuild()
    {
        if (Quantity <= 0) throw new InvalidOperationException("Building token has no remaining uses.");
        AstralParty_BuildingQuantity--;
    }

    /// <summary>地块、节点类型和数量一起提交后，移除归零实例或刷新数量显示。</summary>
    internal async Task FinishBuildConsumption()
    {
        if (Quantity == 0) await RelicCmd.Remove(this);
        else InvokeDisplayAmountChanged();
    }
}

public static class BuildingTokenService
{
    /// <summary>供以后指定奖励入口调用；调用方必须位于各端一致执行的命令链中，不可只在主机直接发放。</summary>
    public static async Task<T> GrantAsync<T>(Player player, int amount = 1) where T : BuildingTokenRelicBase
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var existing = player.GetRelic<T>();
        if (existing != null) existing.AddQuantity(amount);
        else
        {
            var relic = (T)ModelDb.Relic<T>().ToMutable();
            relic.AstralParty_BuildingQuantity = amount;
            await RelicCmd.Obtain(relic, player);
        }
        return player.GetRelic<T>() ?? throw new InvalidOperationException("Building token was not obtained.");
    }
}
