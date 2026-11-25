// 本文件登记可由战斗按钮发动的人格技能；保留为实体卡的特殊技能不在此登记。
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;

internal static class PersonSkillCatalog
{
    /// <summary>返回按钮结算所用的技能原型；特殊主动效果由 PersonSkillSpecialEffects 替换，保留实体牌原行为。</summary>
    internal static AstralPartyCardModel? GetCanonicalSkill(CooldownPersonRelicBase relic) => relic switch
    {
        PersonBionicJasmineDoppelganger _ => ModelDb.Card<SkillEnergyOverload>(),
        PersonBlueWhale _ => ModelDb.Card<SkillFateWeakMprint>(),
        PersonCyberKitty _ => ModelDb.Card<SkillRemoteIntrusion>(),
        PersonDeityLin _ => ModelDb.Card<SkillLivingFolio>(),
        PersonDorothyHaze _ => ModelDb.Card<SkillTrueMe>(),
        PersonFeng _ => ModelDb.Card<SkillChannelEnergy>(),
        PersonFengShui _ => ModelDb.Card<SkillFortuneMischance>(),
        PersonHannaTono _ => ModelDb.Card<SkillMagicLevitation>(),
        PersonInkShadowHunter _ => ModelDb.Card<SkillShadowFusion>(),
        PersonJillSteinle _ => ModelDb.Card<SkillMixedCocktails>(),
        PersonJunkBot _ => ModelDb.Card<SkillComeHereYou>(),
        PersonKatanaMaster _ => ModelDb.Card<SkillSakuraSetsudan>(),
        PersonKatanaMasterDoppelganger _ => ModelDb.Card<SkillFamousBladeDoppelganger>(),
        PersonKawaiiAngel _ => ModelDb.Card<SkillCyberAngel>(),
        PersonLingLing _ => ModelDb.Card<SkillReinforcedDenial>(),
        PersonLegendaryThief _ => ModelDb.Card<SkillSleightOfHand>(),
        PersonMascotGirlMimi _ => ModelDb.Card<SkillProductRestocking>(),
        PersonMidnightFlash _ => ModelDb.Card<SkillUnstoppable>(),
        PersonMousyLian _ => ModelDb.Card<SkillSaveMeMousy>(),
        PersonNeedyGirl _ => ModelDb.Card<SkillEmotionalOverdose>(),
        PersonNinja _ => ModelDb.Card<SkillNinjutsuCombo>(),
        PersonOasisQueen _ => ModelDb.Card<SkillRoyalPrerogative>(),
        PersonPandaMeng _ => ModelDb.Card<SkillBigEater>(),
        PersonPoisonedApple _ => ModelDb.Card<SkillConcealingOperation>(),
        PersonProprietress _ => ModelDb.Card<SkillTransfer>(),
        PersonProprietressDoppelganger _ => ModelDb.Card<SkillRemoteStore>(),
        PersonShadowScion _ => ModelDb.Card<SkillPowerfulPity>(),
        PersonSherryTachibana _ => ModelDb.Card<SkillMightyThrow>(),
        PersonSlimeLulu _ => ModelDb.Card<SkillHealingSlime>(),
        PersonSlimeLuluDoppelganger _ => ModelDb.Card<SkillHealingSlimeDoppelganger>(),
        PersonSocialFearNun _ => ModelDb.Card<SkillIronVirgin>(),
        PersonSupermanMegas _ => ModelDb.Card<SkillSolarBombardment>(),
        PersonSykes _ => ModelDb.Card<SkillAbyssalTransformation>(),
        PersonUnclePederman _ => ModelDb.Card<SkillReallyAngry>(),
        PersonVampire _ => ModelDb.Card<SkillVampireBite>(),
        PersonWeirdEgg _ => ModelDb.Card<SkillTroubleMaker>(),
        PersonXiaoLei _ => ModelDb.Card<SkillChainReaction>(),
        PersonXiaoLeiDoppelganger _ => ModelDb.Card<SkillChainReaction>(),
        PersonZhao _ => ModelDb.Card<SkillInvokeSpirits>(),
        VariantPersonLingYulin _ => ModelDb.Card<SkillSummonRain>(),
        VariantPersonNinja _ => ModelDb.Card<SkillNinjutsuCombo>(),
        VariantPersonNoa _ => ModelDb.Card<SkillClearObstacle>(),
        VariantPersonSara _ => ModelDb.Card<SkillShatterStar>(),
        VariantPersonShadowScion _ => ModelDb.Card<SkillPowerfulPityPlus>(),
        VariantPersonShem _ => ModelDb.Card<SkillInnocentWish>(),
        VariantPersonSinkou _ => ModelDb.Card<SkillPunitiveJudgment>(),
        VariantPersonTwelveFlowersCup _ => ModelDb.Card<SkillTwelveFragrantDream>(),
        VariantPersonWeirdEgg _ => ModelDb.Card<SkillAnomalyMaker>(),
        VariantPersonYanxin _ => ModelDb.Card<SkillDivinePunishment>(),
        _ => null
    };

    /// <summary>返回按钮技能采用的目标类型；自定义主动效果不受实体牌目标类型影响。</summary>
    internal static TargetType? GetTargetType(CooldownPersonRelicBase relic) => relic switch
    {
        PersonDeityLin _ => TargetType.Self,
        PersonFengShui _ => TargetType.AnyPlayer,
        _ => GetCanonicalSkill(relic)?.TargetType
    };
}
