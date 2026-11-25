// 本文件登记可转换为独立按钮的普通周期人格技能，特殊回手及永恒技能继续使用原卡牌流程。
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.cards;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;

internal static class PersonSkillCatalog
{
    /// <summary>返回已核对的普通周期技能原型；未登记人格保持原有自动发牌或周期被动。</summary>
    internal static AstralPartyCardModel? GetCanonicalSkill(CooldownPersonRelicBase relic) => relic switch
    {
        PersonBionicJasmineDoppelganger _ => ModelDb.Card<SkillEnergyOverload>(),
        PersonBlueWhale _ => ModelDb.Card<SkillFateWeakMprint>(),
        PersonCyberKitty _ => ModelDb.Card<SkillRemoteIntrusion>(),
        PersonDorothyHaze _ => ModelDb.Card<SkillTrueMe>(),
        PersonFeng _ => ModelDb.Card<SkillChannelEnergy>(),
        PersonHannaTono _ => ModelDb.Card<SkillMagicLevitation>(),
        PersonInkShadowHunter _ => ModelDb.Card<SkillShadowFusion>(),
        PersonJillSteinle _ => ModelDb.Card<SkillMixedCocktails>(),
        PersonJunkBot _ => ModelDb.Card<SkillComeHereYou>(),
        PersonKatanaMaster _ => ModelDb.Card<SkillSakuraSetsudan>(),
        PersonKatanaMasterDoppelganger _ => ModelDb.Card<SkillFamousBladeDoppelganger>(),
        PersonKawaiiAngel _ => ModelDb.Card<SkillCyberAngel>(),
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
}
