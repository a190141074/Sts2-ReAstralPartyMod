// 用途：按已冻结的星辉路线点亮原生节点和连线；仅修改显示颜色，不生成路线或推进随机流。
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;

public partial class NodePlatformRouteVisual : Node
{
    private static readonly FieldInfo PathsField = AccessTools.Field(typeof(NMapScreen), "_paths");
    private static readonly Color RouteColor = new(1.7f, 1.35f, 0.55f);
    private readonly Dictionary<CanvasItem, (Color Color, bool Children)> _originalColors = [];
    private NMapScreen? _screen;
    private ActMap? _map;
    private Node? _firstPoint;
    private bool _dirty = true;

    public void Bind(NMapScreen screen) => _screen = screen;

    public override void _EnterTree() => NodePlatformState.MapChanged += StateChanged;

    private void StateChanged(RunState run, MapCoord? coord) => _dirty = true;

    public override void _Process(double delta)
    {
        if (_screen is not { IsOpen: true } || RunManager.Instance.DebugOnlyGetState() is not { } run) return;
        var points = _screen.GetNodeOrNull<Control>("TheMap/Points");
        if (points == null || points.GetChildCount() == 0) return;
        var first = points.GetChild(0);
        if (!_dirty && ReferenceEquals(_map, run.Map) && ReferenceEquals(_firstPoint, first)) return;
        _dirty = false;
        _map = run.Map;
        _firstPoint = first;
        RestoreColors();
        if (!NodePlatformCompatibility.IsSupportedMap(run)) return;
        if (ReAstralPartyModSettingsManager.GetAsterismMode(run) == AsterismMode.Max) return;
        var scope = NodePlatformState.Scope(run);
        var data = NodePlatformState.Get(run);
        var routes = data.Routes.Where(item => item.Scope == scope && item.Act == run.CurrentActIndex)
            .Select(route => route.Nodes.Select(address => new MapCoord(address.Col, address.Row)).ToArray()).ToArray();
        var included = routes.SelectMany(coords => coords).ToHashSet();
        foreach (var point in points.GetChildren().OfType<NMapPoint>())
        {
            if (!included.Contains(point.Point.coord)) continue;
            // 只染色原生图标容器，避免把旁侧的基础地块和建筑图片一起过曝。
            var path = point is NNormalMapPoint ? "%IconContainer" : point is NBossMapPoint ? "%SpriteContainer" : "Icon";
            if (point.GetNodeOrNull<CanvasItem>(path) is { } nativeVisual) Illuminate(nativeVisual, true);
        }
        // 当前原生路径表按起终点保存每段纹理；直接点亮这些连线，保留弯曲路径、缩放与滚动。
        if (PathsField.GetValue(_screen) is Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>> paths)
            foreach (var coords in routes)
                for (var i = 1; i < coords.Length; i++)
                    if (paths.TryGetValue((coords[i - 1], coords[i]), out var ticks))
                        foreach (var tick in ticks) Illuminate(tick);
    }

    private void Illuminate(CanvasItem item, bool children = false)
    {
        // 地图点是容器，必须让颜色传递到子图标；连线纹理只改变自身颜色。
        _originalColors.TryAdd(item, (children ? item.Modulate : item.SelfModulate, children));
        if (children) item.Modulate = RouteColor;
        else item.SelfModulate = RouteColor;
    }

    private void RestoreColors()
    {
        foreach (var (item, original) in _originalColors)
            if (GodotObject.IsInstanceValid(item) && !item.IsQueuedForDeletion())
            {
                if (original.Children) item.Modulate = original.Color;
                else item.SelfModulate = original.Color;
            }
        _originalColors.Clear();
    }

    /// <summary>地图销毁或重新挂载时释放显示引用并还原颜色，不向本局数据写回。</summary>
    public override void _ExitTree()
    {
        NodePlatformState.MapChanged -= StateChanged;
        RestoreColors();
        _map = null;
        _firstPoint = null;
        _dirty = true;
    }
}
