using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.Enchantments;
using ReAstralPartyMod.ReAstralPartyCardCode.Keywords;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using STS2RitsuLib.Content;
using STS2RitsuLib.Scaffolding.Content;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

public abstract partial class AstralPartyCardModel : ModCardTemplate
{
    private static readonly Regex CamelCaseRegex = MyRegex();

    protected virtual bool ShouldAutoApplyCooldownEnchantment => false;

    /// <summary>按钮技能只检查技能自身条件，独立于能量、普通出牌上限与普通出牌联动。</summary>
    internal virtual bool IsIndependentPersonSkillPlayable => true;

    internal int? IndependentPersonSkillSequence { get; private set; }

    /// <summary>以临时战斗模型结算独立技能，不进入手牌、生成观察者或原生出牌结算链。</summary>
    internal async Task ExecutePersonSkillEffect(PlayerChoiceContext choiceContext, Creature? target,
        int sequence, Func<CardPlay, Task> afterEffect,
        Func<PlayerChoiceContext, CardPlay, Task>? effectOverride = null)
    {
        if (Owner?.Creature?.CombatState == null || !IsIndependentPersonSkillPlayable)
            throw new InvalidOperationException("人格技能当前不能发动。");
        IndependentPersonSkillSequence = sequence;
        try
        {
            // CardModel.CombatState 依赖战斗牌堆，临时 Play 堆让既有技能继续读取同一战斗状态。
            await CardPileCmd.Add(this, PileType.Play, skipVisuals: true);
            if (Pile?.Type != PileType.Play)
                throw new InvalidOperationException("人格技能未能进入临时战斗牌堆。");
            var cardPlay = new CardPlay
            {
                Card = this, Player = Owner, Target = target, ResultPile = PileType.None,
                Resources = new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
                IsAutoPlay = false, PlayIndex = 0, PlayCount = 1
            };
            choiceContext.PushModel(this);
            try
            {
                if (effectOverride == null)
                    await OnPlay(choiceContext, cardPlay);
                else
                    await effectOverride(choiceContext, cardPlay);
                await afterEffect(cardPlay);
                if (!Owner.Creature.IsDead)
                    InvokeExecutionFinished();
            }
            finally
            {
                choiceContext.PopModel(this);
            }
        }
        finally
        {
            IndependentPersonSkillSequence = null;
            if (Pile?.IsCombatPile == true)
                await CardPileCmd.RemoveFromCombat(this, true);
        }
    }
    protected virtual string CardId => CamelCaseRegex.Replace(GetType().Name, "$1_$2").ToLowerInvariant();
    protected virtual string PortraitBasePath => $"res://ReAstralPartyMod/images/card_portraits/{CardId}";
    protected virtual string FrameBasePath => $"res://ReAstralPartyMod/images/card_portraits/{CardId}";
    protected virtual string DefaultPortraitPath => $"{PortraitBasePath}.png";
    protected new virtual IEnumerable<IHoverTip> ExtraHoverTips => [];

    protected override IEnumerable<IHoverTip> AdditionalHoverTips => ExtraHoverTips;

    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = ResolveActivePortraitPath(),
        BetaPortraitPath = ResolveBetaPortraitPath()
    };

    public override string PortraitPath => ResolveActivePortraitPath();

    public override string? CustomPortraitPath => ResolveActivePortraitPath();

    public override string? CustomBetaPortraitPath =>
        ResolveBetaPortraitPath();

    public override bool HasTurnEndInHandEffect =>
        base.HasTurnEndInHandEffect || Keywords.Contains(AstralKeywords.AstralTemporary);

    protected AstralPartyCardModel(int baseCost, CardType type, CardRarity rarity, TargetType target,
        bool showInCardLibrary = true, bool autoAdd = true)
        : base(baseCost, type, rarity, target, showInCardLibrary)
    {
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (card == this && Pile?.Type == PileType.Discard && Keywords.Contains(AstralKeywords.AstralTemporary))
            RemoveKeyword(AstralKeywords.AstralTemporary);

        await base.AfterCardChangedPiles(card, oldPileType, source);

        if (card == this && Pile?.Type == PileType.Hand && oldPileType != PileType.Hand)
            await EnsureCooldownEnchantment();

        if (card == this && Pile?.Type == PileType.Hand && oldPileType != PileType.Hand)
            await ExhaustIfDuplicateUniqueInHand();
    }

    internal Task EnsureCooldownEnchantment()
    {
        if (!ShouldAutoApplyCooldownEnchantment)
            return Task.CompletedTask;
        if (Keywords.Contains(CardKeyword.Retain) || Keywords.Contains(CardKeyword.Exhaust))
            return Task.CompletedTask;

        CardCmd.Enchant<AstralCooldownEnchantment>(this, 1m);
        return Task.CompletedTask;
    }

    private async Task ExhaustIfDuplicateUniqueInHand()
    {
        if (!HasUniqueConstraintKeyword(this) || Owner == null)
            return;

        var handCards = PileType.Hand.GetPile(Owner).Cards;
        var hasEarlierDuplicate = handCards.Any(other =>
            !ReferenceEquals(other, this)
            && HasUniqueConstraintKeyword(other)
            && string.Equals(other.Title, Title, StringComparison.Ordinal));

        if (!hasEarlierDuplicate)
            return;

        await CardCmd.Exhaust(new ThrowingPlayerChoiceContext(), this, false, false);
    }

    private static bool HasUniqueConstraintKeyword(CardModel card)
    {
        return card.Keywords.Contains(AstralKeywords.AstralUnique);
    }

    internal static bool ShouldAutoApplyCooldown(CardModel card)
    {
        return card is AstralPartyCardModel astralCard && astralCard.ShouldAutoApplyCooldownEnchantment;
    }

    protected virtual string? ResolveBetaPortraitPath()
    {
        var portraitPath = DefaultPortraitPath;
        if (string.IsNullOrWhiteSpace(portraitPath))
            return null;

        var extensionIndex = portraitPath.LastIndexOf('.');
        var preferredBetaPath = extensionIndex > 0
            ? $"{portraitPath[..extensionIndex]}_beta{portraitPath[extensionIndex..]}"
            : $"{portraitPath}_beta";

        return ResourceLoader.Exists(preferredBetaPath) ? preferredBetaPath : null;
    }

    protected virtual string ResolvePreferredPortraitPath()
    {
        var betaPortraitPath = ResolveBetaPortraitPath();
        if (!string.IsNullOrWhiteSpace(betaPortraitPath) && ResourceLoader.Exists(betaPortraitPath))
            return betaPortraitPath;

        return DefaultPortraitPath;
    }

    protected virtual string ResolveActivePortraitPath()
    {
        return ShouldForceBetaPortrait()
            ? ResolvePreferredPortraitPath()
            : DefaultPortraitPath;
    }

    protected virtual bool ShouldForceBetaPortrait()
    {
        return ReAstralPartyModSettingsManager.EnableHiddenBetaCardPortraitMode;
    }

    protected void RecordTelemetryOnPlay()
    {
        if (ShouldAutoApplyCooldownEnchantment)
            AstralTelemetry.RecordPersonaSkillUseIfTracked(this);
    }

    [GeneratedRegex(@"([a-z])([A-Z])", RegexOptions.Compiled)]
    private static partial Regex MyRegex();
}
