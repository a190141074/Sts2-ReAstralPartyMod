// 用途：注册四种仅允许指定方式获得的先古建筑筹码，保留已有资源文件的稳定拼写。
using MegaCrit.Sts2.Core.Models.RelicPools;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Relics;

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_build_fortune_tree")]
public sealed class TokenBuildFortuneTree : BuildingTokenRelicBase
{
    public override string PlatformId => FortuneTreePlatform.PlatformId;
}

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_build_celestial_starfruit")]
public sealed class TokenBuildCelestialStarfruit : BuildingTokenRelicBase
{
    public override string PlatformId => CelestialStarfruitPlatform.PlatformId;
}

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_build_fragrant_peacht")]
public sealed class TokenBuildFragrantPeacht : BuildingTokenRelicBase
{
    public override string PlatformId => FragrantPeachtPlatform.PlatformId;
}

[RegisterRelic(typeof(EventRelicPool), StableEntryStem = "token_build_swiftshroom")]
public sealed class TokenBuildSwiftshroom : BuildingTokenRelicBase
{
    public override string PlatformId => SwiftshroomPlatform.PlatformId;
}
