// 用途：定义设置卡与子选项的展示和可用条件；所有读写委托均操作调用方提供的完整快照。
using MegaCrit.Sts2.Core.Localization;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Distortion;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using Key = ReAstralPartyMod.ReAstralPartyCardCode.Settings.AstralGameplaySettingKey;
using Snapshot = ReAstralPartyMod.ReAstralPartyCardCode.Settings.LobbyGameplaySettingsSnapshot;
using Series = ReAstralPartyMod.ReAstralPartyCardCode.Utils.TokenSeriesAvailabilityHelper.TokenSeries;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed record LobbySettingOption(string Id, string Title, string Description, bool Selected,
    bool Enabled, Action<Snapshot> Apply, bool Unfinished = false);

internal sealed record LobbySettingPresentation(string Title, string State, string Description, string? ArtId, bool Active);

internal sealed record LobbySettingDefinition(Key Key, Func<Snapshot, bool>? ReadToggle = null,
    Action<Snapshot, bool>? WriteToggle = null)
{
    internal AstralGameplaySettingDefinition Metadata => AstralContentModeRegistry.Settings.Single(item => item.Key == Key);
    internal string Title => LobbySettingCatalog.Text(Metadata.LabelLocKey);
    internal string Description => LobbySettingCatalog.Text(Metadata.DescriptionLocKey);
}

internal static class LobbySettingCatalog
{
    internal const string Prefix = "RE_ASTRAL_PARTY_MOD_SETTINGS.";
    internal static string Text(string key) => new LocString("settings_ui", key.StartsWith(Prefix) ? key : Prefix + "card_ui." + key).GetRawText();

    internal static readonly LobbySettingDefinition[] All =
    [
        new(Key.StartingPersonaSelection, s => s.EnableStartingPersonaSelection, (s, v) => s.EnableStartingPersonaSelection = v),
        new(Key.StartingPersonMode),
        new(Key.AllPersonas, s => s.EnableAllPersonas, (s, v) => s.EnableAllPersonas = v),
        new(Key.VariantPersonas, s => s.EnableVariantPersonas, (s, v) => s.EnableVariantPersonas = v),
        new(Key.AllVariantPersonas, s => s.EnableAllVariantPersonas, (s, v) => s.EnableAllVariantPersonas = v),
        new(Key.ExtremeMode, s => s.EnableExtremeMode, (s, v) => s.EnableExtremeMode = v),
        new(Key.TokenSeriesMode),
        new(Key.PinnedTokenSeries),
        new(Key.MechTideMode, s => s.EnableMechTideMode, (s, v) => s.EnableMechTideMode = v),
        new(Key.PinnedDistortionComponent),
        new(Key.Asterism, s => s.EnableAsterism, (s, v) => s.EnableAsterism = v),
        new(Key.StartingInitialPoint, s => s.EnableStartingInitialPoint, (s, v) => s.EnableStartingInitialPoint = v),
        new(Key.StartingAstralRelicStore, s => s.EnableStartingAstralRelicStore, (s, v) => s.EnableStartingAstralRelicStore = v),
        new(Key.JewelryRelics, s => s.EnableJewelryRelics, (s, v) => s.EnableJewelryRelics = v),
        new(Key.CollectorsCards, s => s.EnableCollectorsCards, (s, v) => s.EnableCollectorsCards = v),
        new(Key.NeowExtraOption, s => s.EnableNeowExtraOption, (s, v) => s.EnableNeowExtraOption = v),
        new(Key.NeowExtraOptionSelectionMode)
    ];

    internal static string LockReason(Key key, Snapshot snapshot, bool room = true)
    {
        if (AstralContentModeRegistry.GetAvailability(snapshot.CurrentContentMode, key, room) != AstralModeAvailability.Editable)
            return Text("mode_locked");
        if (key is Key.StartingPersonMode or Key.AllPersonas or Key.AllVariantPersonas && !snapshot.EnableStartingPersonaSelection)
            return Text("persona_locked");
        if (key == Key.AllVariantPersonas && !snapshot.EnableVariantPersonas) return Text("variant_locked");
        if (key == Key.NeowExtraOptionSelectionMode && !snapshot.EnableNeowExtraOption) return Text("neow_locked");
        if (key == Key.PinnedTokenSeries && !GameplaySelectionRules.CanPinSeries(snapshot.TokenSeriesMode, snapshot.EnableMechTideMode))
            return Text("expansion_locked");
        if (key == Key.PinnedDistortionComponent && !GameplaySelectionRules.CanPinComponent(snapshot.TokenSeriesMode,
                snapshot.EnableMechTideMode, snapshot.PinnedTokenSeriesIds)) return Text("distortion_locked");
        return string.Empty;
    }

    /// <summary>亮度表达启用或实际指定；已有选择不因规则锁定和只读权限变暗。</summary>
    internal static bool IsActive(LobbySettingDefinition definition, Snapshot snapshot) =>
        definition.ReadToggle?.Invoke(snapshot) ?? (definition.Key switch
        {
            Key.PinnedTokenSeries => snapshot.PinnedTokenSeriesIds.Count > 0,
            Key.PinnedDistortionComponent => !string.IsNullOrEmpty(snapshot.PinnedDistortionComponentId),
            _ => true
        });

    /// <summary>卡图只使用稳定标识，翻译后的摘要不能作为资源名称。</summary>
    internal static string? ArtOptionId(Key key, Snapshot snapshot) => key switch
    {
        Key.Asterism => snapshot.AsterismMode.ToString(),
        Key.StartingPersonMode => snapshot.StartingPersonMode.ToString(),
        Key.TokenSeriesMode => snapshot.TokenSeriesMode.ToString(),
        Key.NeowExtraOptionSelectionMode => snapshot.NeowExtraOptionSelectionMode.ToString(),
        Key.PinnedDistortionComponent => snapshot.PinnedDistortionComponentId,
        Key.PinnedTokenSeries => snapshot.PinnedTokenSeriesIds.FirstOrDefault(),
        _ => null
    };

    internal static string Summary(LobbySettingDefinition definition, Snapshot snapshot)
    {
        if (definition.Key == Key.Asterism) return snapshot.EnableAsterism
            ? ReAstralPartyModSettingsManager.GetAsterismModeTitle(snapshot.AsterismMode) : Text("off");
        if (definition.ReadToggle != null) return Text(definition.ReadToggle(snapshot) ? "on" : "off");
        return definition.Key switch
        {
            Key.StartingPersonMode => ReAstralPartyModSettingsManager.GetStartingPersonaModeTitle(snapshot.StartingPersonMode),
            Key.TokenSeriesMode => ReAstralPartyModSettingsManager.GetTokenSeriesModeTitle(snapshot.TokenSeriesMode),
            Key.NeowExtraOptionSelectionMode => ReAstralPartyModSettingsManager.GetNeowExtraOptionSelectionModeTitle(snapshot.NeowExtraOptionSelectionMode),
            Key.PinnedDistortionComponent => Enum.TryParse<FinalArenaDistortionComponent>(snapshot.PinnedDistortionComponentId, out var component)
                ? ComponentTitle(component) : Text("unassigned"),
            Key.PinnedTokenSeries => string.Join("\n", Enumerable.Range(0, 2).Select(index => index < snapshot.PinnedTokenSeriesIds.Count
                ? SeriesTitle(Enum.Parse<Series>(snapshot.PinnedTokenSeriesIds[index])) : Text("random_slot"))),
            _ => string.Empty
        };
    }

    /// <summary>从同一完整快照解析主卡和详情，保留关闭档位并单独表达是否生效。</summary>
    internal static LobbySettingPresentation Present(LobbySettingDefinition definition, Snapshot snapshot)
    {
        var key = definition.Key;
        var id = ArtOptionId(key, snapshot);
        var single = key is Key.Asterism or Key.StartingPersonMode or Key.TokenSeriesMode
            or Key.NeowExtraOptionSelectionMode or Key.PinnedDistortionComponent;
        var option = single ? Options(key, snapshot).FirstOrDefault(item => item.Id == id) : null;
        var title = single && option != null ? option.Title : definition.Title;
        var description = single && option != null ? option.Description : definition.Description;
        var state = key == Key.Asterism ? Text(snapshot.EnableAsterism ? "on" : "off")
            : key == Key.PinnedDistortionComponent ? Text(string.IsNullOrEmpty(id) ? "unassigned" : "selected")
            : Summary(definition, snapshot);
        if (key == Key.PinnedTokenSeries) description = state + "\n" + Text("fill_random") + "\n" + description;
        if (definition.ReadToggle != null) description = state + "\n" + description;
        return new(title, state, description, id, IsActive(definition, snapshot));
    }

    internal static IEnumerable<LobbySettingOption> Options(Key key, Snapshot snapshot)
    {
        switch (key)
        {
            case Key.Asterism:
                return Enum.GetValues<AsterismMode>().Select(mode => new LobbySettingOption(mode.ToString(),
                    ReAstralPartyModSettingsManager.GetAsterismModeTitle(mode),
                    ReAstralPartyModSettingsManager.GetAsterismModeDescription(mode),
                    snapshot.EnableAsterism && snapshot.AsterismMode == mode, true, s =>
                    {
                        s.EnableAsterism = !s.EnableAsterism || s.AsterismMode != mode;
                        s.AsterismMode = mode;
                    }));
            case Key.StartingPersonMode:
                return Enum.GetValues<StartingPersonMode>().Select(mode => new LobbySettingOption(mode.ToString(),
                    ReAstralPartyModSettingsManager.GetStartingPersonaModeTitle(mode),
                    ReAstralPartyModSettingsManager.GetStartingPersonaModeDescription(mode),
                    snapshot.StartingPersonMode == mode, true, s => s.StartingPersonMode = mode));
            case Key.TokenSeriesMode:
                return Enum.GetValues<TokenSeriesMode>().Select(mode => new LobbySettingOption(mode.ToString(),
                    ReAstralPartyModSettingsManager.GetTokenSeriesModeTitle(mode),
                    ReAstralPartyModSettingsManager.GetTokenSeriesModeDescription(mode),
                    snapshot.TokenSeriesMode == mode, true, s => s.TokenSeriesMode = mode));
            case Key.NeowExtraOptionSelectionMode:
                return Enum.GetValues<NeowExtraOptionSelectionMode>()
                    .Where(mode => ReAstralPartyModSettingsManager.NormalizeNeowExtraOptionSelectionMode(mode) == mode)
                    .Select(mode => new LobbySettingOption(mode.ToString(),
                        ReAstralPartyModSettingsManager.GetNeowExtraOptionSelectionModeTitle(mode),
                        ReAstralPartyModSettingsManager.GetNeowExtraOptionSelectionModeDescription(mode),
                        snapshot.NeowExtraOptionSelectionMode == mode, true, s => s.NeowExtraOptionSelectionMode = mode));
            case Key.PinnedTokenSeries:
                return Enum.GetValues<Series>().Select(series => new LobbySettingOption(series.ToString(), SeriesTitle(series),
                    SeriesDescription(series), snapshot.PinnedTokenSeriesIds.Contains(series.ToString()),
                    snapshot.PinnedTokenSeriesIds.Contains(series.ToString()) || snapshot.PinnedTokenSeriesIds.Count < 2,
                    s => ToggleSeries(s, series.ToString())))
                    .Concat(new[] { "GardenCourtyard", "AnomalousLibrary" }.Select(id => new LobbySettingOption(
                        id, Text("series_" + id), Text("unfinished"), false, false, _ => { }, true)));
            case Key.PinnedDistortionComponent:
                return new[] { new LobbySettingOption("", Text("unassigned"), Text("distortion_random"),
                        string.IsNullOrEmpty(snapshot.PinnedDistortionComponentId), true, s => s.PinnedDistortionComponentId = "") }
                    .Concat(Enum.GetValues<FinalArenaDistortionComponent>().Select(component => new LobbySettingOption(component.ToString(),
                        ComponentTitle(component), ComponentDescription(component), snapshot.PinnedDistortionComponentId == component.ToString(),
                        component != FinalArenaDistortionComponent.HumanAiDuel, s => s.PinnedDistortionComponentId =
                            s.PinnedDistortionComponentId == component.ToString() ? "" : component.ToString())));
            default: return [];
        }
    }

    private static void ToggleSeries(Snapshot snapshot, string id)
    {
        var ids = GameplaySelectionRules.NormalizeSeries(snapshot.PinnedTokenSeriesIds);
        if (!ids.Remove(id) && ids.Count < 2) ids.Add(id);
        snapshot.PinnedTokenSeriesIds = GameplaySelectionRules.NormalizeSeries(ids);
    }

    internal static string SeriesTitle(Series series) => TokenSeriesAvailabilityHelper.ResolveSeriesTitle(series)
        .Replace("【", "").Replace("】", "").Replace("系列·", "").Replace("Series: ", "");

    private static string SeriesDescription(Series series) => string.Join("\n", TokenSeriesAvailabilityHelper.GetSeriesRelics(series)
        .Select(relic => relic.Title.GetFormattedText()));

    internal static string ComponentTitle(FinalArenaDistortionComponent component)
    {
        var loc = new LocString("relics", $"RE_ASTRAL_PARTY_MOD_DISTORTION_COMPONENT.{FinalArenaSeriesHelper.GetLocStem(component)}.title");
        loc.Add("Difficulty", FinalArenaSeriesHelper.GetDifficulty(component));
        return loc.GetFormattedText().Replace("【", "").Replace("】", "");
    }

    private static string ComponentDescription(FinalArenaDistortionComponent component) =>
        new LocString("relics", $"RE_ASTRAL_PARTY_MOD_DISTORTION_COMPONENT.{FinalArenaSeriesHelper.GetLocStem(component)}.description").GetFormattedText();
}
