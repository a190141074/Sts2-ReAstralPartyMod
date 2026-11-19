using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;

namespace ReAstralPartyMod.ReAstralPartyCardCode.cards;

[RegisterCard(typeof(PersonSkillCardPool))]
public class SkillMudTruckCrash : AstralPartyCardModel
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    public SkillMudTruckCrash() : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        ArgumentNullException.ThrowIfNull(Owner?.Creature);

        var attackCmd = new AttackCommand(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target);
        await attackCmd.Execute(choiceContext);
        var primaryHits = attackCmd.Results.SelectMany(static hit => hit).ToList();

        var primaryHit = primaryHits.FirstOrDefault();
        if (primaryHit == null)
            return;

        var splashTargets = CombatState!
            .GetTeammatesOf(primaryHit.Receiver)
            .Except([cardPlay.Target])
            .Where(enemy => enemy.IsHittable)
            .ToList();

        if (splashTargets.Count == 0)
            return;

        var splashDamage = primaryHit.TotalDamage + primaryHit.OverkillDamage;
        await CreatureCmd.Damage(
            choiceContext,
            splashTargets,
            splashDamage,
            ValueProp.Unpowered | ValueProp.Move,
            Owner.Creature,
            this);
    }
}
