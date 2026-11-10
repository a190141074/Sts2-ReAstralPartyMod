// 用途：冻结局内拓展包抽取结果；旧档继续使用旧候选表，UI 查询不写入状态。
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.RunData;
using SeriesKind = ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenSeriesAvailabilityHelper.TokenSeries;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal static class TokenSeriesSelectionState
{
    private static RunSavedData<TokenSeriesSelectionData> _store = null!;

    internal static void Register()
    {
        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
            _store = RitsuLibFramework.GetRunSavedDataStore(MainFile.ModId).Register(
                "token_series_selection", static () => new TokenSeriesSelectionData());
        // 在主机提交大厅数据时确定候选表版本，使各端生成初始遗物池之前就使用同一列表。
        RitsuLibFramework.SubscribeLifecycle<RunSavedDataLobbyStagingEvent>(evt =>
        {
            if (evt.Reason == RunSavedDataLobbyStagingReason.Committing && (!evt.IsMultiplayer || evt.IsHost))
                _store.Lobby.Set(evt.Lobby, new TokenSeriesSelectionData { PoolVersion = 2 });
        }, false);
        // RunStartedEvent 晚于原版遗物池填充；使用前置的准备事件，避免开局按旧表过滤后才换成新表。
        RitsuLibFramework.SubscribeLifecycle<RunSavedDataPreparingEvent>(evt => InitializeNewRun(evt.RunState), false);
    }

    /// <summary>仅新局生命周期设置新版候选表；重复通知不得重置已有选择。</summary>
    internal static void InitializeNewRun(RunState run)
    {
        if (!_store.TryGet(run, out _))
            _store.Set(run, new TokenSeriesSelectionData { PoolVersion = 2 });
    }

    internal static bool UsesCurrentPool(IRunState run) => run is RunState concrete
        && _store.TryGet(concrete, out var data) && data.PoolVersion >= 2;

    internal static bool TryGet(IRunState run, out TokenSeriesAvailabilityHelper.TokenSeriesAvailabilityState state)
    {
        state = default;
        if (run is not RunState concrete || !_store.TryGet(concrete, out var data) || !data.IsSelected)
            return false;
        state = new(data.OpenSeries.Select(Enum.Parse<SeriesKind>).ToArray());
        return true;
    }

    /// <summary>在设置同步后的可等待局内流程冻结结果；缺少槽位的旧档用原六包算法。</summary>
    internal static void Capture(RunState run)
    {
        if (TryGet(run, out _) || !TokenSeriesAvailabilityHelper.TryGetState(run, out var state))
            return;
        _store.Modify(run, data =>
        {
            data.OpenSeries = state.OpenSeries.Select(series => series.ToString()).ToList();
            data.IsSelected = true;
        });
    }
}

internal sealed class TokenSeriesSelectionData
{
    public int PoolVersion { get; set; } = 1;
    public bool IsSelected { get; set; }
    public List<string> OpenSeries { get; set; } = [];
}
