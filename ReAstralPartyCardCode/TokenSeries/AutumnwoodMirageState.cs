// 用途：保存全队秋游书任务和奖励去重记录；显示层只读，不另存个人任务进度。
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.RunData;

namespace ReAstralPartyMod.ReAstralPartyCardCode.TokenSeries;

internal static class AutumnwoodMirageState
{
    private static RunSavedData<AutumnwoodMirageRunData> _store = null!;
    private static bool _registered;

    internal static void Register()
    {
        if (_registered) return;
        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
            _store = RitsuLibFramework.GetRunSavedDataStore(MainFile.ModId).Register(
                "autumnwood_mirage", static () => new AutumnwoodMirageRunData());
        _registered = true;
    }

    internal static AutumnwoodMirageRunData? Read(RunState run) =>
        _registered && _store.TryGet(run, out var data) ? data : null;

    internal static void Modify(RunState run, Action<AutumnwoodMirageRunData> update) => _store.Modify(run, update);
}

internal sealed class AutumnwoodMirageRunData
{
    public HashSet<ulong> GrantedPlayers { get; set; } = [];
    public int Progress { get; set; }
    public bool Completed { get; set; }
    public string CombatKey { get; set; } = "";
    public HashSet<uint> InitialEnemyIds { get; set; } = [];
    public HashSet<uint> CountedEnemyIds { get; set; } = [];
    public string CompletionCombatKey { get; set; } = "";
    public Dictionary<ulong, string> RewardIds { get; set; } = [];
    public HashSet<ulong> QueuedRewards { get; set; } = [];
}
