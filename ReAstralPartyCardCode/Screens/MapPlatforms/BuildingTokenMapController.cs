// 用途：管理建筑筹码长按、拖拽、确认与结果显示；网络请求完成前不修改任何玩法状态。
// 所有 UI 操作留在 Godot 主线程；退出地图时清理控件，退出场景树时解除订阅。
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;

public partial class BuildingTokenMapController : Control
{
    private static BuildingTokenMapController? _instance;
    private static readonly System.Reflection.MethodInfo UpdateIcon = AccessTools.Method(typeof(NNormalMapPoint), "UpdateIcon");
    private static readonly System.Reflection.MethodInfo RefreshTravel = AccessTools.Method(typeof(NMapScreen), "RecalculateTravelability");
    private NMapScreen? _screen;
    private Control _overlay = null!;
    private TextureRect _ghost = null!;
    private Label _hint = null!;
    private readonly List<(NNormalMapPoint Point, Color Original)> _highlights = [];
    private NRelicInventoryHolder? _holder;
    private BuildingTokenRelicBase? _token;
    private readonly List<NNormalMapPoint> _dragPoints = [];
    private NMapScreen? _dragPointsScreen;
    private ActMap? _dragMap;
    private Control? _dragPointsContainer;
    private Node? _dragFirstPoint;
    private int _dragPointsChildCount = -1;
    private double _holdTime;
    private bool _dragging;
    private bool _refreshViews;
    private readonly HashSet<MapCoord> _changedPoints = [];
    private ulong _pendingSince;
    private ulong _suppressThroughFrame;
    private ulong _hintUntil;
    private BuildingTokenConfirmation? _dialog;
    private NodePlatformBuildRequest? _request;
    private string? _pendingId;

    public static bool CapturesMapInput => _instance != null && GodotObject.IsInstanceValid(_instance)
        && (_instance._holder != null || _instance._dialog != null || _instance._pendingId != null
            || Engine.GetProcessFrames() <= _instance._suppressThroughFrame);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var layer = new CanvasLayer { Name = "BuildingTokenOverlay", Layer = 100 };
        AddChild(layer);
        _overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _ghost = new TextureRect { MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(70, 70),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Visible = false };
        _overlay.AddChild(_ghost);
        _hint = new Label { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _hint.AddThemeFontSizeOverride("font_size", 22);
        _hint.AddThemeColorOverride("font_shadow_color", Colors.Black);
        _hint.AddThemeConstantOverride("shadow_offset_x", 2);
        _hint.AddThemeConstantOverride("shadow_offset_y", 2);
        _overlay.AddChild(_hint);
        NodePlatformState.MapChanged += StateChanged;
        NodePlatformBuildAction.Completed += BuildCompleted;
    }

    public void Bind(NMapScreen screen) { _screen = screen; _instance = this; _refreshViews = true; }

    public override void _Process(double delta)
    {
        if (!CanInteract(out var run))
        {
            CancelInteraction();
            _overlay.Visible = false;
            return;
        }
        _overlay.Visible = true;
        if (_refreshViews)
        {
            _refreshViews = false;
            foreach (var point in Points().Where(point => _changedPoints.Contains(point.Point.coord)))
                UpdateIcon.Invoke(point, null);
            _changedPoints.Clear();
            RefreshTravel.Invoke(_screen, null);
        }
        if (_pendingId != null && Time.GetTicksMsec() - _pendingSince >= 15000)
        {
            // 超时仅解除本地输入等待，不能推断队列中的请求失败，也不自动重发。
            _pendingId = null;
            ShowStatus("pending_timeout", 5000);
        }
        if (_holder != null)
        {
            if (!GodotObject.IsInstanceValid(_holder) || _token?.Owner?.Relics.Contains(_token) != true
                || !Input.IsMouseButtonPressed(MouseButton.Left)) { CancelInteraction(); return; }
            _holdTime += delta;
            if (!_dragging && _holdTime >= 0.35) StartDrag(run);
            if (_dragging)
            {
                _ghost.Position = GetViewport().GetMousePosition() - _ghost.Size * 0.5f;
                var target = TargetAtMouse(run);
                _ghost.Modulate = target != null && NodePlatformCompatibility.CanBuild(run, _token, target.Point.coord)
                    ? Colors.White : new Color(1, 0.45f, 0.45f, 0.8f);
                _hint.Position = GetViewport().GetMousePosition() + new Vector2(44, 30);
            }
        }
        else if (_hintUntil != 0 && Time.GetTicksMsec() >= _hintUntil) { _hint.Visible = false; _hintUntil = 0; }
        if (_dialog != null && (_request == null || _request.Origin != (run.CurrentMapCoord?.ToString() ?? "")
            || _request.Address.Scope != NodePlatformState.Scope(run))) CancelInteraction();
    }

    public override void _Input(InputEvent input)
    {
        if (!CanInteract(out var run)) return;
        if (input is InputEventKey { Pressed: true, Keycode: Key.Escape } && CapturesMapInput)
        {
            CancelInteraction();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_dialog != null || _pendingId != null) return;
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse) return;
        if (mouse.Pressed)
        {
            var position = GetGlobalMousePosition();
            var localId = RunManager.Instance.NetService.NetId;
            _holder = BuildingTokenInventoryDecoration.Holders.FirstOrDefault(holder => GodotObject.IsInstanceValid(holder)
                && holder.IsVisibleInTree() && holder.GetGlobalRect().HasPoint(position)
                && holder.Relic.Model is BuildingTokenRelicBase { Quantity: > 0 } token && token.Owner.NetId == localId);
            if (_holder == null) return;
            _token = (BuildingTokenRelicBase)_holder.Relic.Model;
            _holdTime = 0;
            GetViewport().SetInputAsHandled();
        }
        else if (_holder != null)
        {
            GetViewport().SetInputAsHandled();
            _suppressThroughFrame = Engine.GetProcessFrames() + 1;
            var target = _dragging ? TargetAtMouse(run) : null;
            var token = _token;
            ResetDrag();
            if (target == null || !NodePlatformCompatibility.CanBuild(run, token, target.Point.coord)) return;
            _request = NodePlatformBuildAction.Create(run, token!, target.Point.coord);
            _dialog = new BuildingTokenConfirmation();
            _overlay.AddChild(_dialog);
            _dialog.Configure(token!, target.Point, Confirm, CancelInteraction);
        }
    }

    private bool CanInteract(out RunState run)
    {
        var manager = RunManager.Instance;
        run = manager?.DebugOnlyGetState()!;
        return manager != null && !manager.IsCleaningUp && !manager.IsGameOver
            && _screen != null && _screen.IsOpen && _screen.IsVisibleInTree() && run != null && !_screen.IsTraveling
            && !NodePlatformTravelState.IsTransitioning(run) && NodePlatformCompatibility.IsSupportedMap(run)
            && manager.NetService.Type is MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Singleplayer
                or MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Host or MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Client;
    }

    private IEnumerable<NNormalMapPoint> Points() =>
        _screen?.FindChildren("*", "", true, false).OfType<NNormalMapPoint>() ?? [];

    private NNormalMapPoint? TargetAtMouse(RunState run)
    {
        var pointsContainer = _screen?.GetNodeOrNull<Control>("TheMap/Points");
        var pointCount = pointsContainer?.GetChildCount() ?? -1;
        var firstPoint = pointCount > 0 ? pointsContainer!.GetChild(0) : null;
        var rebuild = !ReferenceEquals(_dragPointsScreen, _screen)
            || !ReferenceEquals(_dragMap, run.Map)
            || !ReferenceEquals(_dragPointsContainer, pointsContainer)
            || !ReferenceEquals(_dragFirstPoint, firstPoint)
            || _dragPointsChildCount != pointCount;
        if (!rebuild)
            foreach (var point in _dragPoints)
                if (!IsDragCandidateValid(point)) { rebuild = true; break; }
        if (rebuild) RebuildDragCandidates(run);

        var mouse = GetGlobalMousePosition();
        NNormalMapPoint? closestPoint = null;
        var closestDistance = float.PositiveInfinity;
        foreach (var point in _dragPoints)
        {
            if (!point.IsVisibleInTree())
                continue;

            var rect = point.GetGlobalRect();
            if (!rect.HasPoint(mouse))
                continue;

            var distance = rect.GetCenter().DistanceSquaredTo(mouse);
            if (distance.CompareTo(closestDistance) >= 0)
                continue;

            closestPoint = point;
            closestDistance = distance;
        }

        return closestPoint;
    }

    private void StartDrag(RunState run)
    {
        _dragging = true;
        RebuildDragCandidates(run);
        _ghost.Texture = _token!.Icon;
        _ghost.Visible = true;
        _hint.Text = NodePlatformText.Get("drag_hint");
        _hint.Visible = true;
    }

    /// <summary>按当前地图结构重建本次拖动候选，并更新可建造地块的临时高亮。</summary>
    private void RebuildDragCandidates(RunState run)
    {
        foreach (var (point, color) in _highlights)
            if (GodotObject.IsInstanceValid(point)) point.Modulate = color;
        _highlights.Clear();
        _dragPoints.Clear();
        foreach (var point in Points())
            if (IsDragCandidateValid(point)) _dragPoints.Add(point);

        _dragPointsScreen = _screen;
        _dragMap = run.Map;
        _dragPointsContainer = _screen?.GetNodeOrNull<Control>("TheMap/Points");
        _dragPointsChildCount = _dragPointsContainer?.GetChildCount() ?? -1;
        _dragFirstPoint = _dragPointsChildCount > 0 ? _dragPointsContainer!.GetChild(0) : null;

        foreach (var point in _dragPoints)
        {
            if (!NodePlatformCompatibility.CanBuild(run, _token, point.Point.coord)) continue;
            _highlights.Add((point, point.Modulate));
            point.Modulate = new Color(1, 0.92f, 0.48f);
        }
    }

    private static bool IsDragCandidateValid(NNormalMapPoint point) => GodotObject.IsInstanceValid(point)
        && !point.IsQueuedForDeletion() && point.IsInsideTree();

    private void Confirm()
    {
        if (_request == null) return;
        var request = _request;
        _pendingId = request.RequestId;
        _pendingSince = Time.GetTicksMsec();
        CloseDialog();
        ShowStatus("pending", 0);
        if (!NodePlatformBuildAction.Request(request)) { _pendingId = null; ShowStatus("rejected", 3000); }
    }

    private void BuildCompleted(string id, bool success)
    {
        if (_pendingId != id) return;
        _pendingId = null;
        ShowStatus(success ? "success" : "rejected", 3000);
    }

    private void ShowStatus(string key, ulong duration)
    {
        _hint.Text = NodePlatformText.Get(key);
        _hint.Position = new Vector2(40, 110);
        _hint.Visible = true;
        _hintUntil = duration == 0 ? 0 : Time.GetTicksMsec() + duration;
    }

    private void StateChanged(RunState run, MapCoord? coord)
    {
        if (coord is { } changed) _changedPoints.Add(changed);
        else
            foreach (var placement in NodePlatformState.Get(run).Platforms.Where(item =>
                         item.Address.Act == run.CurrentActIndex && item.Address.Scope == NodePlatformState.Scope(run)))
                _changedPoints.Add(new MapCoord(placement.Address.Col, placement.Address.Row));
        _refreshViews = true;
    }

    private void ResetDrag()
    {
        foreach (var (point, color) in _highlights)
            if (GodotObject.IsInstanceValid(point)) point.Modulate = color;
        _highlights.Clear();
        _holder = null;
        _token = null;
        _holdTime = 0;
        _dragging = false;
        _dragPoints.Clear();
        _dragPointsScreen = null;
        _dragMap = null;
        _dragPointsContainer = null;
        _dragFirstPoint = null;
        _dragPointsChildCount = -1;
        _ghost.Visible = false;
        _hint.Visible = false;
    }

    private void CloseDialog()
    {
        _dialog?.QueueFree();
        _dialog = null;
        _request = null;
    }

    private void CancelInteraction() { ResetDrag(); CloseDialog(); _pendingId = null; }

    public override void _ExitTree()
    {
        CancelInteraction();
        NodePlatformState.MapChanged -= StateChanged;
        NodePlatformBuildAction.Completed -= BuildCompleted;
        if (_instance == this) _instance = null;
    }
}
