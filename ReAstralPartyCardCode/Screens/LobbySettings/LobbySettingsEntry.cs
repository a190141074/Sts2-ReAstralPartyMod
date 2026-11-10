// 用途：准备房间封面入口，支持拖动防误触、四边吸附、悬停展开及本机布局恢复。
// 吸附交互参考 PengoTarot，Copyright (c) 2026 Pengonut，MIT；许可证见本目录 PengoTarot-LICENSE.txt。
using Godot;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class LobbySettingsEntry : Button
{
    internal static readonly Vector2 EntrySize = new(116, 156);
    private bool _pressed;
    private bool _dragging;
    private bool _hovered;
    private bool _peeked;
    private bool _suspended;
    private Vector2 _pressMouse;
    private Vector2 _pressPosition;
    private Vector2 _freePosition;
    private Vector2 _viewport;
    private int _dockSide;
    private double _idle;
    private Tween? _movement;
    private readonly TextureRect _art;
    internal event Action? Activated;

    internal LobbySettingsEntry()
    {
        Size = EntrySize;
        CustomMinimumSize = EntrySize;
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = LobbySettingCatalog.Text("RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_panel.hover_title");
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        AddThemeStyleboxOverride("focus", LobbySettingsTheme.Surface(LobbySettingsTheme.Cyan));
        _art = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = LobbySettingsTheme.CardTexture("entry"), Size = EntrySize,
            MouseFilter = MouseFilterEnum.Ignore, PivotOffset = EntrySize / 2
        };
        AddChild(_art);
        MouseEntered += () => { _hovered = true; _idle = 0; };
        MouseExited += () => { _hovered = false; _idle = 0; if (!_pressed) TryDock(); };
        FocusEntered += () => { _idle = 0; SetPeek(true); };
        FocusExited += () => { if (!_hovered) SetPeek(false); };
        // 鼠标由下方的拖动阈值处理；原生按钮信号只处理键盘和手柄确认。
        Pressed += () => { if (!_pressed && !_dragging && !_suspended) Activated?.Invoke(); };
    }

    public override void _Ready()
    {
        _viewport = GetViewportRect().Size;
        UpdateScale();
        var saved = ReAstralPartyModSettingsManager.ReadLocalSettings().LobbyCardEntry ?? new LobbyCardEntryState();
        var bounds = AvailableSpace();
        var x = float.IsFinite(saved.X) ? Mathf.Clamp(saved.X, 0, 1) : 0.93f;
        var y = float.IsFinite(saved.Y) ? Mathf.Clamp(saved.Y, 0, 1) : 0.22f;
        _freePosition = new Vector2(bounds.X * x, bounds.Y * y);
        _dockSide = saved.HasPosition && saved.DockSide is >= 0 and <= 4 ? saved.DockSide : 0;
        Position = DockPosition(false);
        Modulate = new Color(1, 1, 1, _dockSide == 0 ? 1 : 0.2f);
    }

    internal void Suspend(bool value)
    {
        _suspended = value;
        Visible = !value;
        _pressed = _dragging = false;
        _idle = 0;
        _movement?.Kill();
        if (!value) { Position = DockPosition(false); _peeked = false; Modulate = new Color(1, 1, 1, _dockSide == 0 ? 1 : 0.2f); }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (_suspended) return;
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse)
        {
            if (mouse.Pressed)
            {
                _movement?.Kill();
                _pressed = true;
                _dragging = false;
                _pressMouse = GetGlobalMousePosition();
                _pressPosition = Position;
                _idle = 0;
                GrabFocus();
            }
            AcceptEvent();
        }
    }

    public override void _Input(InputEvent input)
    {
        if (_suspended || !IsVisibleInTree() || !_pressed) return;
        if (input is InputEventMouseMotion)
        {
            var delta = GetGlobalMousePosition() - _pressMouse;
            if (delta.Length() > 6 * Scale.X) _dragging = true;
            if (_dragging)
            {
                _dockSide = 0;
                _peeked = false;
                Modulate = Colors.White;
                Position = Clamp(_pressPosition + delta);
                _freePosition = Position;
            }
            GetViewport().SetInputAsHandled();
        }
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            var clicked = !_dragging && GetGlobalRect().HasPoint(GetGlobalMousePosition());
            _pressed = false;
            _dragging = false;
            ReleaseFocus();
            Save();
            if (clicked) Activated?.Invoke();
            else if (!_hovered) TryDock();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (_suspended) return;
        var viewport = GetViewportRect().Size;
        if (viewport != _viewport)
        {
            var old = AvailableSpace();
            var fraction = new Vector2(_freePosition.X / Mathf.Max(1, old.X), _freePosition.Y / Mathf.Max(1, old.Y));
            _viewport = viewport;
            UpdateScale();
            _freePosition = Clamp(fraction * AvailableSpace());
            _movement?.Kill();
            Position = DockPosition(_peeked);
        }
        if (_pressed) return;
        if (_dockSide != 0)
        {
            var hit = new Rect2(DockPosition(true), DisplaySize).HasPoint(GetGlobalMousePosition()) || HasFocus();
            if (hit != _peeked) SetPeek(hit);
        }
        else if (!_hovered && !HasFocus() && (_idle += delta) >= 8)
        {
            _idle = 0;
            TryDock();
        }
    }

    private Vector2 DisplaySize => EntrySize * Scale;
    private void UpdateScale() => Scale = Vector2.One * Mathf.Min(_viewport.X / 1920f, _viewport.Y / 1080f);
    private Vector2 AvailableSpace() => new(Mathf.Max(0, _viewport.X - DisplaySize.X), Mathf.Max(0, _viewport.Y - DisplaySize.Y));
    private Vector2 Clamp(Vector2 value) => new(Mathf.Clamp(value.X, 0, AvailableSpace().X), Mathf.Clamp(value.Y, 0, AvailableSpace().Y));

    private void TryDock()
    {
        if (_suspended || _pressed || _dockSide != 0 || HasFocus()) return;
        _freePosition = Clamp(Position);
        var max = AvailableSpace();
        float[] distances = [_freePosition.X, max.X - _freePosition.X, _freePosition.Y, max.Y - _freePosition.Y];
        var nearest = Array.IndexOf(distances, distances.Min());
        if (distances[nearest] >= (nearest < 2 ? DisplaySize.X : DisplaySize.Y) * 0.5f) return;
        _dockSide = nearest + 1;
        _peeked = true;
        SetPeek(false);
        Save();
    }

    private Vector2 DockPosition(bool peek)
    {
        var max = AvailableSpace();
        return _dockSide switch
        {
            1 => new Vector2(peek ? 0 : -DisplaySize.X * 0.7f, _freePosition.Y),
            2 => new Vector2(peek ? max.X : max.X + DisplaySize.X * 0.7f, _freePosition.Y),
            3 => new Vector2(_freePosition.X, peek ? 0 : -DisplaySize.Y * 0.7f),
            4 => new Vector2(_freePosition.X, peek ? max.Y : max.Y + DisplaySize.Y * 0.7f),
            _ => _freePosition
        };
    }

    private void SetPeek(bool peek)
    {
        if (_dockSide == 0 || _suspended) return;
        _peeked = peek;
        _movement?.Kill();
        _movement = CreateTween().SetParallel();
        _movement.TweenProperty(this, "position", DockPosition(peek), 0.3).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _movement.TweenProperty(this, "modulate:a", peek ? 1f : 0.2f, 0.25);
    }

    private void Save()
    {
        var max = AvailableSpace();
        ReAstralPartyModSettingsManager.SaveLobbyCardEntry(new Vector2(_freePosition.X / Mathf.Max(1, max.X),
            _freePosition.Y / Mathf.Max(1, max.Y)), _dockSide);
    }

    public override void _ExitTree() => _movement?.Kill();
}
