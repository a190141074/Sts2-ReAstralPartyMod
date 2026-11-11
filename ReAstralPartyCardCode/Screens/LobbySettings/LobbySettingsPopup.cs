// 用途：卡牌总览与右侧选项交互；只持有展示状态，所有玩法读写通过快照接口完成。
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using Key = ReAstralPartyMod.ReAstralPartyCardCode.Settings.AstralGameplaySettingKey;
using Snapshot = ReAstralPartyMod.ReAstralPartyCardCode.Settings.LobbyGameplaySettingsSnapshot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class LobbySettingsPopup : Control, IScreenContext
{
    private readonly Func<Snapshot> _read;
    private readonly Action<Action<Snapshot>> _update;
    private readonly Func<bool> _canEdit;
    private readonly Func<string> _status;
    private readonly bool _defaults;
    private readonly Action _closed;
    private readonly Key? _initialSelection;
    private Control _canvas = null!;
    private Panel _main = null!;
    private Label _statusLabel = null!;
    private GridContainer _grid = null!;
    private RichTextLabel _description = null!;
    private LobbySettingsOptionsPanel _side = null!;
    private Button _close = null!;
    private readonly Dictionary<Key, LobbySettingCard> _cards = new();
    private Key? _selection;
    private Key? _inspected;
    private Vector2 _viewport;
    private Tween? _layoutTween;
    private bool _closing;

    public Control? DefaultFocusedControl => _selection.HasValue ? _side.DefaultFocus : _cards.Values.FirstOrDefault();

    internal LobbySettingsPopup(Func<Snapshot> read, Action<Action<Snapshot>> update, Func<bool> canEdit,
        Func<string> status, Action closed, Key? initialSelection = null, bool defaults = false)
    {
        _read = read; _update = update; _canEdit = canEdit; _status = status; _closed = closed;
        _initialSelection = initialSelection; _defaults = defaults;
    }

    internal static void OpenDefaults(bool distortion, Action changed)
    {
        if (NModalContainer.Instance == null || NModalContainer.Instance.OpenModal != null) return;
        Snapshot Read() => LobbyGameplaySettingsSnapshot.FromPersistent(ReAstralPartyModSettingsManager.ReadLocalSettings());
        var popup = new LobbySettingsPopup(Read, action =>
        {
            var value = Read(); action(value); ReAstralPartyModSettingsManager.SaveDefaultSelection(value); changed();
        }, () => true, () => LobbySettingCatalog.Text("defaults"), changed,
            distortion ? Key.PinnedDistortionComponent : Key.PinnedTokenSeries, true);
        NModalContainer.Instance.Add(popup);
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var backdrop = new ColorRect { Color = new Color(0.02f, 0.025f, 0.04f, 0.88f), MouseFilter = MouseFilterEnum.Stop };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        backdrop.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) { Back(); AcceptEvent(); }
        };
        AddChild(backdrop);
        _canvas = new Control { Size = new Vector2(1920, 1080), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_canvas);
        BuildMain();
        _side = new LobbySettingsOptionsPanel { Visible = false };
        _side.Selected += ApplyOption;
        _side.ToggleRequested += () =>
        {
            if (_selection != Key.Asterism || !CanChange(Key.Asterism)) return;
            _update(snapshot => snapshot.EnableAsterism = !snapshot.EnableAsterism);
            Refresh();
        };
        _side.Done += Back;
        _side.Cleared += () =>
        {
            if (_selection != Key.PinnedTokenSeries || !CanChange(Key.PinnedTokenSeries)) return;
            _update(snapshot => snapshot.PinnedTokenSeriesIds = []); Refresh();
        };
        _canvas.AddChild(_side);
        _selection = _initialSelection;
        Refresh();
        Layout(false);
        Callable.From(() => { if (IsInsideTree()) DefaultFocusedControl?.GrabFocus(); }).CallDeferred();
    }

    private void BuildMain()
    {
        _main = new Panel { Size = new Vector2(1100, 940), MouseFilter = MouseFilterEnum.Stop };
        _main.AddThemeStyleboxOverride("panel", LobbySettingsTheme.Surface(new Color("72516f")));
        _canvas.AddChild(_main);
        var title = LobbySettingsTheme.Label(LobbySettingCatalog.Text("title"), 36, LobbySettingsTheme.Pink);
        title.Position = new Vector2(48, 17); title.Size = new Vector2(870, 48); _main.AddChild(title);
        _close = LobbySettingsTheme.Button(LobbySettingCatalog.Text("close"), Close);
        _close.Position = new Vector2(945, 23); _close.Size = new Vector2(112, 40); _main.AddChild(_close);
        _grid = new GridContainer { Columns = 6, Position = new Vector2(58, 91), Size = new Vector2(984, 684) };
        _grid.AddThemeConstantOverride("h_separation", 16);
        _grid.AddThemeConstantOverride("v_separation", 16);
        _main.AddChild(_grid);
        foreach (var definition in LobbySettingCatalog.All)
        {
            var card = new LobbySettingCard(definition.Key.ToString(), definition.Title, new Vector2(148, 216));
            card.Inspected += () => Inspect(definition);
            card.Pressed += () => Activate(definition);
            _grid.AddChild(card);
            _cards.Add(definition.Key, card);
        }
        var divider = new ColorRect { Color = new Color("4a3b50"), Position = new Vector2(48, 789), Size = new Vector2(1004, 2), MouseFilter = MouseFilterEnum.Ignore };
        _main.AddChild(divider);
        _description = LobbySettingsTheme.Description();
        _description.Position = new Vector2(52, 803); _description.Size = new Vector2(996, 93); _main.AddChild(_description);
        _statusLabel = LobbySettingsTheme.Label("", 20, LobbySettingsTheme.Muted);
        _statusLabel.Position = new Vector2(42, 902); _statusLabel.Size = new Vector2(1016, 28); _main.AddChild(_statusLabel);
        ShowDescription(LobbySettingCatalog.Text("welcome_title"), LobbySettingCatalog.Text("welcome"));
    }

    internal void Refresh()
    {
        if (!IsInsideTree() || _closing || _side == null) return;
        var snapshot = _read();
        _statusLabel.Text = _status();
        foreach (var definition in LobbySettingCatalog.All)
        {
            var card = _cards[definition.Key];
            card.Visible = AstralContentModeRegistry.GetAvailability(snapshot.CurrentContentMode, definition.Key, true) != AstralModeAvailability.Hidden;
            var locked = !_canEdit() || LobbySettingCatalog.LockReason(definition.Key, snapshot, !_defaults).Length > 0;
            var presentation = LobbySettingCatalog.Present(definition, snapshot);
            card.Present(presentation.State, presentation.Active, locked, presentation.ArtId, presentation.Title);
        }
        if (_selection.HasValue)
        {
            var definition = LobbySettingCatalog.All.Single(item => item.Key == _selection);
            if (!_defaults && !_cards[definition.Key].Visible) _selection = null;
            else _side.Refresh(definition, snapshot, _canEdit(), !_defaults);
        }
        if (_inspected.HasValue) Inspect(LobbySettingCatalog.All.Single(item => item.Key == _inspected), snapshot);
        ConnectFocus();
        Layout(true);
    }

    private bool CanChange(Key key) => _canEdit() && LobbySettingCatalog.LockReason(key, _read(), !_defaults).Length == 0;

    private void Inspect(LobbySettingDefinition definition) => Inspect(definition, _read());

    private void Inspect(LobbySettingDefinition definition, Snapshot snapshot)
    {
        _inspected = definition.Key;
        var reason = LobbySettingCatalog.LockReason(definition.Key, snapshot, !_defaults);
        if (!_canEdit()) reason = LobbySettingCatalog.Text("readonly") + (reason.Length > 0 ? "\n" + reason : "");
        var presentation = LobbySettingCatalog.Present(definition, snapshot);
        ShowDescription(presentation.Title, presentation.Description + (reason.Length > 0 ? "\n" + reason : ""));
    }

    private void ShowDescription(string title, string body)
    {
        _description.Text = LobbySettingsTheme.Bbcode($"[color=#65e7ed]{title}[/color]\n{body}");
        _description.ScrollToLine(0);
    }

    private void Activate(LobbySettingDefinition definition)
    {
        _inspected = definition.Key;
        if (definition.WriteToggle != null && definition.Key != Key.Asterism)
        {
            if (!CanChange(definition.Key)) { Inspect(definition); return; }
            _update(snapshot => definition.WriteToggle(snapshot, !definition.ReadToggle!(snapshot)));
            Refresh(); return;
        }
        // 客机及锁定项目仍允许展开阅读子选项，实际写入在 ApplyOption 再次检查。
        _selection = _selection == definition.Key ? null : definition.Key;
        Refresh();
        if (_selection.HasValue) _side.DefaultFocus.GrabFocus();
    }

    private void ApplyOption(LobbySettingOption option)
    {
        if (!_selection.HasValue || !CanChange(_selection.Value)) return;
        var key = _selection.Value;
        var current = LobbySettingCatalog.Options(key, _read()).FirstOrDefault(item => item.Id == option.Id);
        if (current is not { Enabled: true }) return;
        _update(current.Apply);
        _inspected = key;
        Refresh();
    }

    public override void _Input(InputEvent input)
    {
        if (_closing || !IsVisibleInTree()) return;
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Tab })
        { Close(); GetViewport().SetInputAsHandled(); }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!input.IsEcho() && (input.IsActionPressed(MegaInput.cancel) || input.IsActionPressed(MegaInput.back) || input.IsActionPressed(MegaInput.pauseAndBack)
            || input is InputEventKey { Pressed: true, Keycode: Godot.Key.Escape }))
        { Back(); GetViewport().SetInputAsHandled(); }
    }

    private void Back()
    {
        if (_selection.HasValue && !_defaults)
        {
            var key = _selection.Value; _selection = null; Layout(true); _cards[key].GrabFocus();
        }
        else Close();
    }

    internal void Close()
    {
        if (_closing) return;
        _closing = true;
        _layoutTween?.Kill();
        // 原生容器只容纳一个弹窗，必须同时清除 OpenModal 和遮罩，才能恢复原房间输入。
        var container = NModalContainer.Instance;
        if (container != null && ReferenceEquals(container.OpenModal, this)) container.Clear();
        else QueueFree();
    }

    public override void _ExitTree()
    {
        _closing = true;
        _layoutTween?.Kill();
        _closed();
    }

    public override void _Process(double delta)
    {
        if (_viewport != GetViewportRect().Size) Layout(false);
    }

    private void Layout(bool animate)
    {
        _viewport = GetViewportRect().Size;
        var scale = Mathf.Min(_viewport.X / 1920f, _viewport.Y / 1080f);
        _canvas.Scale = Vector2.One * scale;
        _canvas.Position = (_viewport - new Vector2(1920, 1080) * scale) / 2;
        _side.Visible = _selection.HasValue;
        // 默认值编辑只显示子选项和说明，复用同一组可用性规则。
        _main.Visible = !_defaults;
        var mainTarget = new Vector2(_selection.HasValue ? 154 : 410, 70);
        var sideTarget = new Vector2(_defaults ? 716 : 1278, 70);
        _layoutTween?.Kill();
        if (animate)
        {
            _layoutTween = CreateTween().SetParallel();
            _layoutTween.TweenProperty(_main, "position", mainTarget, 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _layoutTween.TweenProperty(_side, "position", sideTarget, 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else { _main.Position = mainTarget; _side.Position = sideTarget; }
    }

    private void ConnectFocus()
    {
        var cards = _cards.Values.Where(card => card.Visible).Cast<Control>().ToArray();
        for (var i = 0; i < cards.Length; i++)
        {
            cards[i].FocusNeighborLeft = cards[Math.Max(0, i - 1)].GetPath();
            cards[i].FocusNeighborRight = i + 1 < cards.Length ? cards[i + 1].GetPath() : _close.GetPath();
            cards[i].FocusNeighborTop = i < 6 ? _close.GetPath() : cards[i - 6].GetPath();
            cards[i].FocusNeighborBottom = i + 6 < cards.Length ? cards[i + 6].GetPath() : _close.GetPath();
        }
        if (cards.Length > 0) _close.FocusNeighborBottom = cards[0].GetPath();
    }
}
