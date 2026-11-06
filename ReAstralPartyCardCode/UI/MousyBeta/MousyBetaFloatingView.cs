// 用途：显示可拖动指令图标与相邻菜单，区分点击、拖动并清理原生提示。
// 作者：待填写。
// 修改记录：2026-11-06，入口移至能量球旁、移除冗余提示，附魔三选一使用统一局部布局。
// 历史记录：2026-11-06，参考七咒之戒浮动入口，保持原版手牌输入优先。
using Godot;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaFloatingView : Control
{
    private readonly Control _button;
    private readonly MousyBetaCommandBar _menu;
    private readonly Func<bool> _canToggle;
    private readonly Action<Vector2> _savePosition;
    private readonly Vector2? _savedPosition;
    private Rect2 _energyBounds;
    private bool _positionSaved;
    private IReadOnlyList<Rect2> _obstacles = [];
    private Vector2 _pressMouse;
    private Vector2 _pressPosition;
    private bool _pressed;
    private bool _dragged;
    private bool _allowed;
    private Vector2 _bounds;
    internal bool IsExpanded => _menu.Visible;

    /// <summary>构建浮动入口。入参为指令、许可、位置与保存回调，返回节点；资源缺失抛出异常。</summary>
    public MousyBetaFloatingView(Action<MousyBetaCommand> command, Func<bool> canToggle,
        Vector2? savedPosition, Action<Vector2> savePosition, string iconPath, Rect2 energyBounds)
    {
        Name = nameof(MousyBetaFloatingView);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 0;
        _canToggle = canToggle;
        _savePosition = savePosition;
        _savedPosition = savedPosition;
        _energyBounds = energyBounds;
        _positionSaved = savedPosition.HasValue;
        _obstacles = [energyBounds];
        _button = new Control { Name = "CommandIcon", Size = new Vector2(80, 80),
            MouseFilter = MouseFilterEnum.Stop, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
        var texture = ResourceLoader.Load<Texture2D>(iconPath)
            ?? throw new InvalidOperationException($"指令入口图标缺失：{iconPath}");
        // 先解除纹理最小尺寸约束，再赋值纹理，防止大图把预期的图标尺寸撑开。
        _button.AddChild(new TextureRect { Name = "Icon", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Texture = texture,
            Position = new Vector2(6, 6), Size = new Vector2(68, 68), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_button);
        _menu = new MousyBetaCommandBar(command);
        AddChild(_menu);
        _menu.Hide();
        _button.GuiInput += OnIconInput;
    }

    /// <summary>就绪时恢复本地位置。无入参、无返回值，不主动抛出异常。</summary>
    public override void _Ready()
    {
        _bounds = (GetParent() as Control)?.Size ?? GetViewportRect().Size;
        _button.Position = _savedPosition ?? MousyBetaLayout.DefaultPosition(_energyBounds);
        UpdateLayout();
    }

    /// <summary>窗口尺寸改变后立即限制入口。入参为帧间隔，无返回值，不主动抛出异常。</summary>
    public override void _Process(double delta)
    {
        var bounds = (GetParent() as Control)?.Size ?? GetViewportRect().Size;
        if (bounds == _bounds) return;
        _bounds = bounds;
        UpdateLayout();
    }

    /// <summary>更新只读状态及选择期间隐藏。入参为人格、交互许可、援助状态与障碍，无返回值；文本异常向上传播。</summary>
    internal void Refresh(PersonMousyLianBeta relic, bool allowed, bool aidArmed, bool contextAllowed,
        IReadOnlyList<Rect2> obstacles, Rect2 energyBounds)
    {
        _allowed = allowed;
        _obstacles = obstacles;
        _energyBounds = energyBounds;
        if (!_positionSaved && !_pressed) _button.Position = MousyBetaLayout.DefaultPosition(_energyBounds);
        if (!contextAllowed || aidArmed) Suspend();
        _button.MouseFilter = allowed && !aidArmed ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        _menu.Refresh(relic, allowed);
        UpdateLayout();
    }

    /// <summary>切换菜单的唯一入口。无入参，返回是否切换成功；文本异常由调用方处理。</summary>
    internal bool ToggleMenu()
    {
        if (!_canToggle() || _pressed) return false;
        _menu.SuspendTips();
        _menu.Visible = !_menu.Visible;
        UpdateLayout();
        return true;
    }

    /// <summary>选择开始或退出时收起并清除拖动状态。无入参、无返回值，不主动抛出异常。</summary>
    internal void Suspend()
    {
        _menu.Hide();
        _menu.SuspendTips();
        _pressed = _dragged = false;
        if (_button.HasFocus()) _button.ReleaseFocus();
    }

    /// <summary>只清除请求前的提示。无入参、无返回值，不主动抛出异常。</summary>
    internal void SuspendTips() => _menu.SuspendTips();

    /// <summary>图标按下时开始区分点击与拖动。入参为输入，无返回值，不主动抛出异常。</summary>
    private void OnIconInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } || !_canToggle()) return;
        BeginInteraction(GetViewport().GetMousePosition());
        _button.AcceptEvent();
    }

    /// <summary>记录按下位置。入参为窗口鼠标位置，无返回值，不主动抛出异常。</summary>
    internal void BeginInteraction(Vector2 mouse)
    {
        _pressed = true;
        _dragged = false;
        _pressMouse = mouse;
        _pressPosition = _button.Position;
        SuspendTips();
    }

    /// <summary>超过阈值后按战斗界面坐标移动。入参为窗口鼠标位置，无返回值，不主动抛出异常。</summary>
    internal void ContinueDrag(Vector2 mouse)
    {
        if (!_pressed) return;
        var difference = mouse - _pressMouse;
        if (!_dragged && difference.LengthSquared() < MousyBetaLayout.DragThreshold * MousyBetaLayout.DragThreshold) return;
        _dragged = true;
        // 鼠标位置是窗口坐标，必须转换到战斗界面坐标才能适配缩放。
        var inverse = GetGlobalTransformWithCanvas().AffineInverse();
        _button.Position = _pressPosition + inverse * mouse - inverse * _pressMouse;
        UpdateLayout();
    }

    /// <summary>松开时保存拖动结果或切换菜单。无入参、无返回值；保存回调异常由调用方处理。</summary>
    internal void CompleteInteraction()
    {
        if (!_pressed) return;
        var dragged = _dragged;
        _pressed = _dragged = false;
        if (dragged)
        {
            _positionSaved = true;
            _savePosition(_button.Position);
        }
        else ToggleMenu();
    }

    /// <summary>接收图标外的移动和松开，避免拖动残留。入参为输入，无返回值，不主动抛出异常。</summary>
    public override void _Input(InputEvent input)
    {
        if (!_pressed) return;
        if (!_allowed || !_canToggle()) { Suspend(); return; }
        if (input is InputEventMouseMotion motion) ContinueDrag(motion.Position);
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) CompleteInteraction();
        else return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>计算图标和菜单位置，背景仍不拦截输入。无入参、无返回值，不主动抛出异常。</summary>
    internal void UpdateLayout()
    {
        if (_bounds.X <= 0 || _bounds.Y <= 0) return;
        _button.Position = MousyBetaLayout.ClampIcon(_button.Position, _bounds, _obstacles);
        var layout = MousyBetaLayout.Calculate(_button.Position, _bounds, _obstacles);
        _menu.ApplyLayout(layout);
    }

    /// <summary>节点释放时移除提示与事件。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree()
    {
        Suspend();
        _button.GuiInput -= OnIconInput;
    }
}
