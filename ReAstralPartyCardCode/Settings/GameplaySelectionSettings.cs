// 用途：指定项的本地默认值、局内读取和开局提交；界面位置不进入联机快照。
using Godot;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;
using STS2RitsuLib;
using STS2RitsuLib.RunData;
using STS2RitsuLib.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

public sealed class LobbyCardEntryState
{
    public bool HasPosition { get; set; }
    public float X { get; set; } = 0.93f;
    public float Y { get; set; } = 0.22f;
    public int DockSide { get; set; }
}

public static partial class ReAstralPartyModSettingsManager
{
    public static IReadOnlyList<string> PinnedTokenSeriesIds =>
        ReadRuntime(settings => (IReadOnlyList<string>)settings.PinnedTokenSeriesIds.ToArray());

    public static string PinnedDistortionComponentId => ReadRuntime(settings => settings.PinnedDistortionComponentId);

    /// <summary>优先读取本局及房主快照；联机缺少快照时返回空值，不回退到本机指定项。</summary>
    public static IReadOnlyList<string> GetPinnedTokenSeriesIds(IRunState? run)
    {
        if (TryGetRunSnapshot(run, out var snapshot)) return GameplaySelectionRules.NormalizeSeries(snapshot.PinnedTokenSeriesIds);
        if (TryGetLobbyGameplaySnapshot(out var lobby)) return GameplaySelectionRules.NormalizeSeries(lobby.PinnedTokenSeriesIds);
        // 联机运行态缺少权威快照时，不使用本机默认指定项猜测其他玩家的配置。
        if (ShouldUseSafeGameplayFallback(run)) return [];
        return PinnedTokenSeriesIds;
    }

    /// <summary>只返回当前规则下可生效的指定组件，条件失效时保留存储值但不参与生成。</summary>
    public static string GetPinnedDistortionComponentId(IRunState? run)
    {
        if (!GameplaySelectionRules.CanPinComponent(GetTokenSeriesMode(run), GetEnableMechTideMode(run), GetPinnedTokenSeriesIds(run)))
            return string.Empty;
        if (TryGetRunSnapshot(run, out var snapshot)) return GameplaySelectionRules.NormalizeComponent(snapshot.PinnedDistortionComponentId);
        if (TryGetLobbyGameplaySnapshot(out var lobby)) return GameplaySelectionRules.NormalizeComponent(lobby.PinnedDistortionComponentId);
        if (ShouldUseSafeGameplayFallback(run)) return string.Empty;
        return PinnedDistortionComponentId;
    }

    /// <summary>只持久化本机入口布局；使用可移动区域的归一化坐标适应窗口尺寸。</summary>
    internal static void SaveLobbyCardEntry(Vector2 normalizedPosition, int dockSide) =>
        UpdatePersistentSettings(settings => settings.LobbyCardEntry = new LobbyCardEntryState
        {
            HasPosition = true, X = normalizedPosition.X, Y = normalizedPosition.Y, DockSide = dockSide
        }, "lobby_card_entry");

    private static void OpenDefaultSelection(bool distortion, IModSettingsUiActionHost host)
    {
        LobbySettingsPopup.OpenDefaults(distortion, () => host.RequestRefresh());
    }

    internal static void SaveDefaultSelection(LobbyGameplaySettingsSnapshot snapshot)
    {
        UpdatePersistentSettings(settings => UpdateCurrentModeScopedGameplaySettings(settings, scoped =>
        {
            scoped.PinnedTokenSeriesIds = GameplaySelectionRules.NormalizeSeries(snapshot.PinnedTokenSeriesIds);
            scoped.PinnedDistortionComponentId = GameplaySelectionRules.NormalizeComponent(snapshot.PinnedDistortionComponentId);
        }), "pinned_gameplay_selection");
    }

    /// <summary>在前置构建开局 payload 之前提交房主快照，初始遗物池及客户端不得依赖稍后的 UI 定时器。</summary>
    private static void RegisterGameplaySelectionStaging()
    {
        RitsuLibFramework.SubscribeLifecycle<RunSavedDataLobbyStagingEvent>(evt =>
        {
            if (evt.Reason != RunSavedDataLobbyStagingReason.Committing || (evt.IsMultiplayer && !evt.IsHost)) return;
            var snapshot = LobbyGameplaySettingsSync.TryGetLobbySnapshot(evt.Lobby, out var current)
                ? current : LobbyGameplaySettingsSnapshot.FromPersistent(ReadLocalSettings());
            _runSettingsSnapshots.Lobby.Set(evt.Lobby, ReAstralPartyRunSettingsSync.CreateFromLobbySnapshot(snapshot));
            LobbyGameplaySettingsSync.MarkRunStarting(evt.Lobby);
        }, false);
    }
}
