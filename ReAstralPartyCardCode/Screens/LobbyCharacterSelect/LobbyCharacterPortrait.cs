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
    private float _framing = 1;
    private LobbyPortraitCrop _crop = LobbyPortraitCrop.Default;

    internal LobbyPortraitCrop Crop
    {
        get => _crop;
        set { _crop = value.Normalize(); LayoutPortrait(); }
    }

    internal float Framing
    {
        get => _framing;
        set { _framing = value; LayoutPortrait(); }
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
        if (!ReferenceEquals(_character, character))
        {
            Clear();
            _character = character;
            try
            {
                var scene = PreloadManager.Cache.GetScene(character.CharacterSelectBg)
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
    }

    private void LayoutPortrait()
    {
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
