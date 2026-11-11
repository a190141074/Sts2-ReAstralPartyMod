// 用途：右侧子选项区域；从最新快照重绘选中状态，保留滚动位置及键盘焦点。
using Godot;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using Key = ReAstralPartyMod.ReAstralPartyCardCode.Settings.AstralGameplaySettingKey;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class LobbySettingsOptionsPanel : Panel
{
    private readonly Label _title;
    private readonly Label _counter;
    private readonly ScrollContainer _scroll;
    private readonly GridContainer _grid;
    private readonly Button _clear;
    private readonly Button _toggle;
    private readonly Button _done;
    private readonly RichTextLabel _detail;
    private readonly Dictionary<string, LobbySettingCard> _cards = new();
    private Key? _key;
    private LobbySettingOption[] _options = [];
    private string _locked = "";
    private string? _inspectedId;
    internal event Action<LobbySettingOption>? Selected;
    internal event Action? Cleared;
    internal event Action? ToggleRequested;
    internal event Action? Done;
    internal Control DefaultFocus => _cards.GetValueOrDefault(_options.FirstOrDefault(option => option.Selected)?.Id
        ?? _inspectedId ?? "") ?? _cards.Values.Cast<Control>().FirstOrDefault() ?? _done;

    internal LobbySettingsOptionsPanel()
    {
        Size = new Vector2(488, 940);
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", LobbySettingsTheme.Surface(LobbySettingsTheme.Cyan));
        _title = LobbySettingsTheme.Label("", 29, LobbySettingsTheme.Cyan);
        _title.Position = new Vector2(22, 22); _title.Size = new Vector2(444, 62);
        AddChild(_title);
        _counter = LobbySettingsTheme.Label("", 20, LobbySettingsTheme.Muted);
        _counter.Position = new Vector2(22, 86); _counter.Size = new Vector2(444, 60);
        AddChild(_counter);
        _scroll = new ScrollContainer
        {
            Position = new Vector2(24, 158), Size = new Vector2(440, 558),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        AddChild(_scroll);
        _grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _grid.AddThemeConstantOverride("h_separation", 18);
        _grid.AddThemeConstantOverride("v_separation", 16);
        _scroll.AddChild(_grid);
        _detail = LobbySettingsTheme.Description();
        _detail.Position = new Vector2(24, 732); _detail.Size = new Vector2(440, 130);
        AddChild(_detail);
        _clear = LobbySettingsTheme.Button(LobbySettingCatalog.Text("clear"), () => Cleared?.Invoke());
        _clear.Position = new Vector2(24, 878); _clear.Size = new Vector2(150, 42);
        AddChild(_clear);
        _toggle = LobbySettingsTheme.Button("", () => ToggleRequested?.Invoke());
        _toggle.Position = new Vector2(24, 878); _toggle.Size = new Vector2(150, 42);
        AddChild(_toggle);
        _done = LobbySettingsTheme.Button(LobbySettingCatalog.Text("done"), () => Done?.Invoke());
        _done.Position = new Vector2(300, 878); _done.Size = new Vector2(164, 42);
        AddChild(_done);
    }

    internal void Refresh(LobbySettingDefinition definition, LobbyGameplaySettingsSnapshot snapshot, bool canEdit, bool room)
    {
        _title.Text = definition.Title;
        _locked = LobbySettingCatalog.LockReason(definition.Key, snapshot, room);
        if (!canEdit && string.IsNullOrEmpty(_locked)) _locked = LobbySettingCatalog.Text("readonly");
        var next = LobbySettingCatalog.Options(definition.Key, snapshot).ToArray();
        var changedKey = _key != definition.Key;
        if (changedKey) _inspectedId = null;
        if (_key != definition.Key || !_options.Select(option => option.Id).SequenceEqual(next.Select(option => option.Id)))
        {
            foreach (var card in _cards.Values) { _grid.RemoveChild(card); card.QueueFree(); }
            _cards.Clear();
            _scroll.ScrollVertical = 0;
            foreach (var option in next)
            {
                var id = option.Id;
                var square = definition.Key is Key.PinnedTokenSeries or Key.PinnedDistortionComponent;
                var card = new LobbySettingCard(id, option.Title, new Vector2(200, square ? 200 : 258), square);
                card.Inspected += () => Inspect(id);
                card.Pressed += () =>
                {
                    _inspectedId = id;
                    var current = _options.FirstOrDefault(item => item.Id == id);
                    if (current is { Enabled: true } && _locked.Length == 0) Selected?.Invoke(current);
                };
                _grid.AddChild(card);
                _cards.Add(id, card);
            }
            _key = definition.Key;
        }
        _options = next;
        foreach (var option in _options)
        {
            var reason = option.Unfinished ? LobbySettingCatalog.Text("unfinished") : !option.Enabled
                ? (definition.Key == Key.PinnedTokenSeries ? LobbySettingCatalog.Text("limit_two") : LobbySettingCatalog.Text("always_included")) : _locked;
            _cards[option.Id].Present(option.Unfinished ? LobbySettingCatalog.Text("unfinished") : !option.Enabled && definition.Key == Key.PinnedDistortionComponent
                ? LobbySettingCatalog.Text("always_included") : reason.Length > 0
                    ? (option.Selected ? LobbySettingCatalog.Text("selected") + " · " : "") + LobbySettingCatalog.Text("locked")
                : option.Selected ? LobbySettingCatalog.Text("selected") : LobbySettingCatalog.Text("choose"),
                option.Selected, reason.Length > 0, option.Id, option.Title);
        }
        var multi = definition.Key == Key.PinnedTokenSeries;
        _counter.Text = _locked.Length > 0 ? _locked : multi
            ? $"{snapshot.PinnedTokenSeriesIds.Count} / 2 · {LobbySettingCatalog.Text("fill_random")}"
            : LobbySettingCatalog.Text("choose_one");
        if (_inspectedId == null || !_options.Any(option => option.Id == _inspectedId))
            _inspectedId = _options.FirstOrDefault(option => option.Selected)?.Id
                ?? (definition.Key == Key.Asterism ? snapshot.AsterismMode.ToString() : _options.FirstOrDefault()?.Id);
        if (_inspectedId != null) Inspect(_inspectedId, changedKey);
        else _detail.Text = LobbySettingsTheme.Bbcode(LobbySettingCatalog.Present(definition, snapshot).Description);
        _clear.Visible = multi;
        _clear.Disabled = _locked.Length > 0;
        _toggle.Visible = definition.Key == Key.Asterism;
        _toggle.Text = LobbySettingCatalog.Text(snapshot.EnableAsterism ? "on" : "off");
        _toggle.Disabled = _locked.Length > 0;
        ConnectFocus();
    }

    private void Inspect(string id) => Inspect(id, true);

    private void Inspect(string id, bool resetScroll)
    {
        var option = _options.FirstOrDefault(item => item.Id == id);
        if (option == null) return;
        _inspectedId = id;
        var reason = option.Unfinished ? LobbySettingCatalog.Text("unfinished") : !option.Enabled
            ? LobbySettingCatalog.Text(_key == Key.PinnedTokenSeries ? "limit_two" : "always_included") : _locked;
        _detail.Text = LobbySettingsTheme.Bbcode(option.Title + "\n" + option.Description + (reason.Length > 0 ? "\n" + reason : ""));
        if (resetScroll) _detail.ScrollToLine(0);
    }

    private void ConnectFocus()
    {
        var cards = _cards.Values.Cast<Control>().ToArray();
        for (var i = 0; i < cards.Length; i++)
        {
            cards[i].FocusNeighborLeft = cards[Math.Max(0, i - i % 2)].GetPath();
            cards[i].FocusNeighborRight = cards[Math.Min(cards.Length - 1, i + (1 - i % 2))].GetPath();
            cards[i].FocusNeighborTop = cards[Math.Max(0, i - 2)].GetPath();
            cards[i].FocusNeighborBottom = i + 2 < cards.Length ? cards[i + 2].GetPath() : _done.GetPath();
        }
        if (cards.Length > 0) _done.FocusNeighborTop = cards[^1].GetPath();
        _clear.FocusNeighborRight = _done.GetPath();
        _toggle.FocusNeighborRight = _done.GetPath();
        if (cards.Length > 0) _toggle.FocusNeighborTop = cards[^1].GetPath();
        _done.FocusNeighborLeft = _toggle.Visible ? _toggle.GetPath() : _clear.Visible ? _clear.GetPath() : _done.GetPath();
    }
}
