// 用途：设置卡牌的显示、悬停和焦点反馈；点击是否可写由所属面板按最新快照判定。
using Godot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbySettings;

internal sealed partial class LobbySettingCard : Button
{
    private readonly TextureRect _art;
    private readonly Label _title;
    private readonly Label _state;
    private readonly Control _visual;
    private readonly Panel _frame;
    private readonly Vector2 _titleBounds;
    private readonly Vector2 _stateBounds;
    private Tween? _hoverTween;
    private bool _hovered;
    private Color _border;

    internal event Action? Inspected;
    internal string Identity { get; }

    internal LobbySettingCard(string identity, string title, Vector2 size, bool square = false)
    {
        Identity = identity;
        Name = "Card_" + (string.IsNullOrEmpty(identity) ? "Default" : identity);
        CustomMinimumSize = size;
        Size = size;
        FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        foreach (var state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        _visual = new Control { Size = size, PivotOffset = size / 2, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_visual);
        _frame = new Panel { Size = size, MouseFilter = MouseFilterEnum.Ignore };
        _visual.AddChild(_frame);
        _art = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = LobbySettingsTheme.CardTexture(identity), Position = new Vector2(5, 5), Size = size - new Vector2(10, 10),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _visual.AddChild(_art);
        if (square) { _art.Position = new Vector2((size.X - 102) / 2, 6); _art.Size = new Vector2(102, 102); }
        var band = new ColorRect
        {
            Color = new Color(0.025f, 0.035f, 0.07f, 0.93f), Position = new Vector2(5, size.Y - 116),
            Size = new Vector2(size.X - 10, 111), MouseFilter = MouseFilterEnum.Ignore
        };
        _visual.AddChild(band);
        _title = LobbySettingsTheme.Label(title, 20);
        _title.Position = new Vector2(8, size.Y - 112);
        _titleBounds = new Vector2(size.X - 16, 56);
        FitText(_title, _titleBounds, 20, 12);
        _visual.AddChild(_title);
        _state = LobbySettingsTheme.Label("", 17, LobbySettingsTheme.Cyan);
        _state.Position = new Vector2(8, size.Y - 52);
        _stateBounds = new Vector2(size.X - 16, 47);
        _state.Size = _stateBounds;
        _visual.AddChild(_state);
        if (square)
        {
            band.Position = new Vector2(5, 110); band.Size = new Vector2(size.X - 10, 85);
            _title.Position = new Vector2(8, 110); _titleBounds = new Vector2(size.X - 16, 40);
            _state.Position = new Vector2(8, 151); _stateBounds = new Vector2(size.X - 16, 44);
            FitText(_title, _titleBounds, 18, 11); _state.Size = _stateBounds;
        }
        MouseEntered += () => { _hovered = true; Inspect(); };
        MouseExited += () => { _hovered = false; Animate(HasFocus()); };
        FocusEntered += Inspect;
        FocusExited += () => Animate(_hovered);
    }

    internal void Present(string state, bool active, bool locked, string? optionId = null, string? title = null)
    {
        if (title != null && _title.Text != title)
        {
            _title.Text = title;
            FitText(_title, _titleBounds, 20, 11);
        }
        _state.Text = state;
        FitText(_state, _stateBounds, 17, 12);
        SetProcess(true);
        _state.AddThemeColorOverride("font_color", locked ? LobbySettingsTheme.Muted : LobbySettingsTheme.Cyan);
        // 亮度只表达启用或选中状态，编辑权限由边框和提示表达。
        _art.Modulate = active ? Colors.White : new Color(0.48f, 0.48f, 0.53f, 0.8f);
        _art.Texture = LobbySettingsTheme.CardTexture(Identity, optionId);
        _border = locked ? new Color("414655") : active ? LobbySettingsTheme.Pink : new Color("495468");
        UpdateBorder(_hovered || HasFocus());
    }

    private void Inspect()
    {
        Animate(true);
        Inspected?.Invoke();
    }

    private void Animate(bool hovered)
    {
        if (!IsInsideTree()) return;
        _hoverTween?.Kill();
        _hoverTween = CreateTween();
        _hoverTween.TweenProperty(_visual, "scale", Vector2.One * (hovered ? 1.035f : 1f), 0.12);
        UpdateBorder(hovered);
    }

    private void UpdateBorder(bool focused) => _frame.AddThemeStyleboxOverride("panel",
        LobbySettingsTheme.Surface(focused ? LobbySettingsTheme.Cyan : _border, 9));

    public override void _Process(double delta)
    {
        // 加入场景后字体回退和主题行距才完全确定，必要时继续缩小，稳定后停止逐帧检查。
        var changed = ShrinkOverflow(_title, _titleBounds) | ShrinkOverflow(_state, _stateBounds);
        if (!changed) SetProcess(false);
    }

    private static bool ShrinkOverflow(Label label, Vector2 bounds)
    {
        var fontSize = label.GetThemeFontSize("font_size");
        if (label.Size.Y <= bounds.Y || fontSize <= 11) return false;
        label.AddThemeFontSizeOverride("font_size", fontSize - 1);
        label.Size = bounds;
        return true;
    }

    /// <summary>按实际字体测量缩小长标题，保持三语标题与两个选择槽各自处于固定文字区域。</summary>
    private static void FitText(Label label, Vector2 bounds, int preferred, int minimum)
    {
        var size = preferred;
        label.AddThemeFontSizeOverride("font_size", size);
        label.Size = bounds;
        // 使用 Label 的实际换行和行高，包含语言字体与主题行距；不能把被最小尺寸撑大的 Size 当目标。
        while (size > minimum && label.GetLineCount() * label.GetLineHeight() > bounds.Y)
        {
            label.AddThemeFontSizeOverride("font_size", --size);
            label.Size = bounds;
        }
    }

    public override void _ExitTree() => _hoverTween?.Kill();
}
