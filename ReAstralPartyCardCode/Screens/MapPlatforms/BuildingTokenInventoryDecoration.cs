// 用途：为建筑筹码添加炫彩底图，并登记可拖拽的遗物栏控件；不另存筹码数量。
using Godot;
using MegaCrit.Sts2.Core.Nodes.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.MapPlatforms;

public partial class BuildingTokenInventoryDecoration : Control
{
    internal static readonly HashSet<NRelicInventoryHolder> Holders = [];
    private NRelicInventoryHolder? _holder;
    private TextureRect _background = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _background = new TextureRect { Name = "BuildingColorfulBase", MouseFilter = MouseFilterEnum.Ignore,
            Texture = GD.Load<Texture2D>("res://ReAstralPartyMod/images/ui/relic_real_colorful.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        AddChild(_background);
    }

    public void Bind(NRelicInventoryHolder holder) { _holder = holder; Holders.Add(holder); }

    public override void _Process(double delta)
    {
        if (_holder?.Relic?.Model is not BuildingTokenRelicBase) { _background.Visible = false; return; }
        _background.Visible = true;
        var icon = _holder.Relic.Icon;
        var transform = _holder.GetGlobalTransform().AffineInverse() * icon.GetGlobalTransform();
        var center = transform * (icon.Size * 0.5f);
        _background.Size = new Vector2(icon.Size.X * transform.X.Length(), icon.Size.Y * transform.Y.Length()) * 1.2f;
        _background.Position = center - _background.Size * 0.5f;
    }

    public override void _ExitTree() { if (_holder != null) Holders.Remove(_holder); }
}
