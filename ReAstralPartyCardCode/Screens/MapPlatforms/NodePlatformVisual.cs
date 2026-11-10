// 用途：在原生地图图标后显示地块，使用独立补间和联合悬停区；只读玩法状态。
using Godot;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;

public partial class NodePlatformVisual : Control
{
    private NNormalMapPoint? _point;
    private TextureRect _image = null!;
    private Tween? _tween;
    private NodePlatformDefinition? _definition;
    private TextureRect? _icon;
    private RunState? _run;
    private float _offset = 0.5f;
    private bool _hovered;
    private Control? _tipOwner;
    private NHoverTipSet? _tip;

    /// <summary>仅在场景树内订阅显示变更；重新入树时从当前权威状态恢复。</summary>
    public override void _EnterTree()
    {
        NodePlatformState.MapChanged += StateChanged;
        if (_image != null) RefreshState();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _image = new TextureRect { Name = "PlatformImage", MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        AddChild(_image);
        RefreshState();
    }

    /// <summary>兼容 RitsuLib 在添加子节点前或后绑定，空地块节点不启用逐帧处理。</summary>
    public void Bind(NNormalMapPoint point)
    {
        _point = point;
        if (_image != null && IsInsideTree()) RefreshState();
    }

    private void StateChanged(RunState run, MapCoord? coord)
    {
        if (run == RunManager.Instance.DebugOnlyGetState() && _point != null
            && (coord == null || coord == _point.Point.coord)) RefreshState();
    }

    /// <summary>只缓存由权威状态派生的显示引用；建造和恢复通知负责使其重新读取。</summary>
    private void RefreshState()
    {
        HideContent();
        _definition = null;
        _icon = null;
        _run = RunManager.Instance.DebugOnlyGetState();
        SetProcess(false);
        if (_point == null || _run == null) return;
        var placement = NodePlatformState.At(_run, _point.Point.coord);
        // 无地块时不触发兼容探测、资源加载或鼠标查询。
        if (placement == null || NodePlatformRegistry.Find(placement.PlatformId) is not { } definition
            || !NodePlatformCompatibility.IsSupportedMap(_run)) return;
        _icon = _point.GetNodeOrNull<TextureRect>("%Icon");
        if (_icon == null) return;
        _definition = definition;
        _image.Texture = GD.Load<Texture2D>(definition.TexturePath);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_point == null || !_point.IsVisibleInTree() || NMapScreen.Instance is not { IsOpen: true, IsTraveling: false }
            || RunManager.Instance.DebugOnlyGetState() is not { } run || run != _run
            || !NodePlatformCompatibility.IsSupportedMap(run)) { HideContent(); return; }
        var definition = _definition;
        var icon = _icon;
        if (definition == null || icon == null) { HideContent(); return; }
        _image.Visible = true;
        Size = _point.Size;
        var transform = _point.GetGlobalTransform().AffineInverse() * icon.GetGlobalTransform();
        var center = transform * (icon.Size * 0.5f);
        var iconSize = new Vector2(icon.Size.X * transform.X.Length(), icon.Size.Y * transform.Y.Length());
        var size = iconSize * 0.5f;
        _image.Size = size;
        // 保留原展开距离，并按地块自身宽度向右平移 30%。
        var shift = iconSize.X * 0.5f + size.X * (_offset - 0.5f);
        _image.Position = center - size * 0.5f - new Vector2(shift, 0) + new Vector2(size.X * 0.3f, 0);
        var mouse = GetGlobalMousePosition();
        var hovered = !BuildingTokenMapController.CapturesMapInput
            && (icon.GetGlobalRect().HasPoint(mouse) || _image.GetGlobalRect().HasPoint(mouse));
        if (hovered != _hovered)
        {
            _hovered = hovered;
            _tween?.Kill();
            _tween = CreateTween();
            _tween.TweenMethod(Callable.From<float>(value => _offset = value), _offset, hovered ? 1f : 0.5f, 0.18)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            if (!hovered) ClearTip();
        }
        if (hovered && (_tip == null || !GodotObject.IsInstanceValid(_tip) || _tip.IsQueuedForDeletion()))
        {
            ClearTip();
            // 地块提示默认放在节点右侧，避开左侧展开的地块图片。
            // 每次创建独立 owner，随提示一起释放原生 TreeExiting 订阅。
            _tipOwner = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = _point.Size };
            AddChild(_tipOwner);
            _tip = NHoverTipSet.CreateAndShow(_tipOwner, definition.HoverTips, HoverTipAlignment.Right);
            _tip?.SetFollowOwner();
        }
    }

    private void ClearTip()
    {
        if (_tipOwner != null)
        {
            NHoverTipSet.Remove(_tipOwner);
            _tipOwner.QueueFree();
        }
        _tipOwner = null;
        _tip = null;
    }

    private void HideContent()
    {
        if (_image != null) _image.Visible = false;
        if (_hovered) { _tween?.Kill(); _offset = 0.5f; _hovered = false; }
        ClearTip();
    }

    /// <summary>解除订阅并释放提示与补间，避免旧地图响应后续跑局的通知。</summary>
    public override void _ExitTree()
    {
        NodePlatformState.MapChanged -= StateChanged;
        SetProcess(false);
        HideContent();
        _tween?.Kill();
    }
}
