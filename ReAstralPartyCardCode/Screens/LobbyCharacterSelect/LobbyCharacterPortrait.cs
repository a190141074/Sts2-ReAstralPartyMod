// 用途：在独立画布中复用原生选角背景，只对外层画布取景，不改写角色背景自己的动画与缩放。
using System;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterPortrait : Control
{
    private readonly Control _canvas = new() { MouseFilter = MouseFilterEnum.Ignore };
    private Control? _background;
    private CharacterModel? _character;
    private string? _backgroundPath;
    private float _framing = 1;
    private LobbyPortraitCrop _crop = LobbyPortraitCrop.Default;
    private bool _explicitFrame;

    internal LobbyPortraitFrame CanvasFrame => new(_canvas.Scale.X, _canvas.Position.X, _canvas.Position.Y);

    internal LobbyPortraitCrop Crop
    {
        get => _crop;
        set { _crop = value.Normalize(); LayoutPortrait(); }
    }

    internal float Framing
    {
        get => _framing;
        set { _explicitFrame = false; _framing = value; LayoutPortrait(); }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        AddChild(_canvas);
        Resized += LayoutPortrait;
    }

    /// <summary>按原生容器的构图加载角色场景；该实例仅展示，不参与房间或玩法状态。</summary>
    internal void Present(CharacterModel character, Control template, Vector2 referenceSize)
    {
        _canvas.Size = referenceSize;
        var backgroundPath = character.CharacterSelectBg;
        if (!ReferenceEquals(_character, character) || !string.Equals(_backgroundPath, backgroundPath, StringComparison.Ordinal))
        {
            Clear();
            _character = character;
            _backgroundPath = backgroundPath;
            try
            {
                var scene = PreloadManager.Cache.GetScene(backgroundPath)
                    .Instantiate<Control>(PackedScene.GenEditState.Disabled);
                _background = new Control { MouseFilter = MouseFilterEnum.Ignore };
                _canvas.AddChild(_background);
                _background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                _background.OffsetLeft = template.OffsetLeft;
                _background.OffsetTop = template.OffsetTop;
                _background.OffsetRight = template.OffsetRight;
                _background.OffsetBottom = template.OffsetBottom;
                _background.PivotOffset = template.PivotOffset;
                _background.Scale = template.Scale;
                _background.AddChild(scene);
                IgnoreDisplayInput(scene);
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"[LobbyCharacterSelect] Cannot display {character.Id}: {exception.Message}");
            }
        }
        LayoutPortrait();
    }

    internal void Clear()
    {
        if (GodotObject.IsInstanceValid(_background))
        {
            _background!.GetParent()?.RemoveChild(_background);
            _background.QueueFree();
        }
        _background = null;
        _character = null;
        _backgroundPath = null;
    }

    /// <summary>交接同一展示背景，保留角色场景自身的动画相位；原生背景节点不参与移动。</summary>
    internal void TransferTo(LobbyCharacterPortrait target)
    {
        if (_background == null || ReferenceEquals(this, target)) return;
        target.Clear();
        target._canvas.Size = _canvas.Size;
        target._character = _character;
        target._backgroundPath = _backgroundPath;
        target._background = _background;
        _canvas.RemoveChild(_background);
        target._canvas.AddChild(_background);
        _background = null;
        _character = null;
        _backgroundPath = null;
        target.LayoutPortrait();
    }

    /// <summary>一次应用动画外框和画布变换，避免尺寸回调重新计算途中的裁剪终点。</summary>
    internal void ApplyFrame(Rect2 bounds, LobbyPortraitFrame frame)
    {
        _explicitFrame = true;
        Position = bounds.Position;
        Size = bounds.Size;
        _canvas.Scale = Vector2.One * frame.Scale;
        _canvas.Position = new Vector2(frame.X, frame.Y);
    }

    private void LayoutPortrait()
    {
        if (_explicitFrame) return;
        if (Size.X <= 0 || Size.Y <= 0 || _canvas.Size.X <= 0 || _canvas.Size.Y <= 0) return;
        var frame = LobbyCharacterGeometry.Portrait(Size.X, Size.Y, _crop, _canvas.Size.X, _canvas.Size.Y);
        _canvas.Scale = Vector2.One * Mathf.Lerp(1, frame.Scale, _framing);
        _canvas.Position = Vector2.Zero.Lerp(new Vector2(frame.X, frame.Y), _framing);
    }

    private static void IgnoreDisplayInput(Node node)
    {
        if (node is Control control) control.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren()) IgnoreDisplayInput(child);
    }
}
