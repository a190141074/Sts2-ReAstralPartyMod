// 用途：在原生地图图标后显示地块，使用独立补间和联合悬停区；只读玩法状态。
using Godot;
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
    private string? _platformId;
    private float _offset = 0.5f;
    private bool _hovered;
    private Control? _tipOwner;
    private NHoverTipSet? _tip;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _image = new TextureRect { Name = "PlatformImage", MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        AddChild(_image);
    }

    public void Bind(NNormalMapPoint point) => _point = point;

    public override void _Process(double delta)
    {
        if (_point == null || !_point.IsVisibleInTree() || NMapScreen.Instance is not { IsOpen: true, IsTraveling: false }
            || RunManager.Instance.DebugOnlyGetState() is not { } run
            || !NodePlatformCompatibility.IsSupportedMap(run)) { HideContent(); return; }
        var placement = NodePlatformState.At(run, _point.Point.coord);
        var definition = placement == null ? null : NodePlatformRegistry.Find(placement.PlatformId);
        var icon = _point.GetNodeOrNull<TextureRect>("%Icon");
        if (definition == null || icon == null) { HideContent(); return; }
        if (_platformId != definition.Id)
        {
            _platformId = definition.Id;
            _image.Texture = GD.Load<Texture2D>(definition.TexturePath);
        }
        _image.Visible = true;
        Size = _point.Size;
        var transform = _point.GetGlobalTransform().AffineInverse() * icon.GetGlobalTransform();
        var center = transform * (icon.Size * 0.5f);
        var size = new Vector2(icon.Size.X * transform.X.Length(), icon.Size.Y * transform.Y.Length());
        _image.Size = size;
        _image.Position = center - size * 0.5f - new Vector2(size.X * _offset, 0);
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
            // 原生地图历史提示保留在节点所属的一侧，地块提示放在另一侧，避免互相覆盖。
            // 每次创建独立 owner，随提示一起释放原生 TreeExiting 订阅。
            _tipOwner = new Control { MouseFilter = MouseFilterEnum.Ignore, Size = _point.Size };
            AddChild(_tipOwner);
            var alignment = HoverTip.GetHoverTipAlignment(_point) == HoverTipAlignment.Left
                ? HoverTipAlignment.Right : HoverTipAlignment.Left;
            _tip = NHoverTipSet.CreateAndShow(_tipOwner, definition.HoverTips, alignment);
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

    public override void _ExitTree() { _tween?.Kill(); ClearTip(); }
}
