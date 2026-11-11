// 用途：读取交响·星辉的本局权威设置；联机快照缺失时不使用本机配置生成地块。
using MegaCrit.Sts2.Core.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

public static partial class ReAstralPartyModSettingsManager
{
    public static bool EnableAsterism => ReadRuntime(settings => settings.EnableAsterism);

    public static bool GetEnableAsterism(IRunState? run)
    {
        if (TryGetRunSnapshot(run, out var snapshot)) return snapshot.EnableAsterism;
        if (TryGetLobbyGameplaySnapshot(out var lobby)) return lobby.EnableAsterism;
        return !ShouldUseSafeGameplayFallback(run) && EnableAsterism;
    }
}
