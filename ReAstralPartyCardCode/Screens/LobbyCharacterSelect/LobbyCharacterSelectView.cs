// 用途：在原生选角页展示准备前的大图和准备后的队伍竖框。只观察房间，不发送准备或选角命令。
// 生命周期：原生房间可复用，动画必须可中断；退出时恢复原生可见性并释放展示用背景。
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed partial class LobbyCharacterSelectView : Control
{
    internal const string NodeName = "ReAstralPartyMod_LobbyCharacterSelect";
    private NCharacterSelectScreen? _screen;
    private StartRunLobby? _lobby;
    private Control _nativeBackground = null!;
    private Control _nativeInfo = null!;
    private Control _waiting = null!;
    private readonly Control _overview = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly Polygon2D _bottomArc = new()
    {
        Name = "ReAstralPartyMod_BottomArc",
        Color = new Color(8f / 255, 13f / 255, 31f / 255)
    };
    private readonly LobbyCharacterPortrait _localPortrait = new() { Visible = false, Framing = 0 };
    private readonly List<LobbyCharacterSlot> _slots = [];
    private readonly Dictionary<Control, bool> _hiddenNativePlayers = [];
    private LobbyCharacterRoster? _roster;
    private Tween? _transition;
    private Tween? _layoutTween;
    private LobbyCharacterInfo? _infoPopup;
    private LobbyPortraitCropSync? _cropSync;
    private readonly LobbyCharacterCropEditor _cropEditor = new();
    private Vector2 _lastLayoutSize;
    private int _lastSlotCount;
    private bool _showOverview;
    private bool _backgroundWasVisible = true;
    private bool _infoWasVisible = true;
    private Color _infoModulate = Colors.White;
    private Color _backgroundModulate = Colors.White;
    private float _overviewProgress;
    private Rect2 _waitingRect;
    private Control? _nativePlayers;
    private Rect2 _nativePlayersRect;
    private MouseFilterEnum _nativePlayersMouseFilter;
    private bool _nativePlayersMoved;
    private bool _attached;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += LayoutView;
    }

    /// <summary>挂到普通选角页，保持原生背景、信息、难度和按钮的节点路径与行为。</summary>
    internal void Attach(NCharacterSelectScreen screen)
    {
        if (_attached || !LobbyCharacterRuntime.ShouldAttach) return;
        _screen = screen;
        _nativeBackground = screen.GetNode<Control>("AnimatedBg");
        _backgroundWasVisible = _nativeBackground.Visible;
        _backgroundModulate = _nativeBackground.Modulate;
        _nativeInfo = screen.GetNode<Control>("InfoPanel");
        _infoWasVisible = _nativeInfo.Visible;
        _waiting = screen.GetNode<Control>("ReadyAndWaitingPanel");
        _infoModulate = _nativeInfo.Modulate;
        _waitingRect = new Rect2(new Vector2(_waiting.OffsetLeft, _waiting.OffsetTop),
            new Vector2(_waiting.OffsetRight - _waiting.OffsetLeft, _waiting.OffsetBottom - _waiting.OffsetTop));
        // 展示层只插到背景之后，原生信息、难度、邀请和返回／准备按钮继续位于前景。
        screen.MoveChild(this, _nativeBackground.GetIndex() + 1);
        AddChild(_overview);
        var backdrop = LobbyCharacterTheme.Image("AstralRoomBackground", "background");
        _overview.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // 原版 RoomHero 的 n20 是深色椭圆；放在展示背景上方、角色和原生按钮下方。
        AddChild(_bottomArc);
        EnsureSlots([]);
        AddChild(_localPortrait);
        AddChild(_cropEditor);
        _cropEditor.CropChanged = ChangeLocalCrop;
        _cropEditor.EditCommitted = SaveLocalCrop;
        _cropEditor.PreviewModeChanged = preview =>
        {
            LobbyPortraitCropPreferences.SavePreviewPrepareLayout(preview);
            Refresh();
        };
        _roster = new LobbyCharacterRoster { Name = "ReAstralPartyMod_CharacterRoster" };
        screen.AddChild(_roster);
        _roster.Attach(screen);
        LobbyCharacterReadySkin.Attach(screen);
        _attached = true;
        LayoutView();
        Refresh();
    }

    /// <summary>在原生回调完成后读取一次最新房间快照，槽位始终按 slotId 绑定玩家。</summary>
    internal void Refresh()
    {
        if (!_attached || !LobbyCharacterRuntime.ShouldAttach || !GodotObject.IsInstanceValid(_screen)) return;
        var lobby = _screen!.Lobby;
        if (!ReferenceEquals(lobby, _lobby))
        {
            EndLobby();
            _lobby = lobby;
            if (lobby != null)
            {
                LobbyPortraitCropPreferences.Reload();
                var session = new LobbyPortraitCropSync(lobby);
                _cropSync = session;
                session.Changed += () => Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(this) && IsInsideTree() && ReferenceEquals(_cropSync, session)) Refresh();
                }).CallDeferred();
            }
        }
        _roster?.RefreshLayout();
        if (lobby == null) return;
        LobbyCharacterDifficultySkin.Attach(_screen);
        var players = lobby.Players.ToArray();
        var slotsChanged = EnsureSlots(players);
        var redirectTransition = slotsChanged && _transition != null;
        ArrangeSlots(_showOverview && !redirectTransition, slotsChanged);
        var local = players.FirstOrDefault(player => player.id == lobby.NetService.NetId);
        // 预览只切换本机展示，不修改准备状态；客机和房主使用相同入口。
        var previewAllowed = lobby.NetService.Type is NetGameType.Singleplayer or NetGameType.Host or NetGameType.Client;
        var previewMode = previewAllowed && LobbyPortraitCropPreferences.ReadPreviewPrepareLayout();
        var isReady = players.Any(player => player.id == lobby.NetService.NetId && player.isReady);
        var show = LobbyCharacterGeometry.ShouldShowOverview(isReady, previewMode, previewAllowed);
        // Present 会清理取消准备后的槽位；先接回正在展示的同一背景，避免展开时重建角色动画。
        if (!show && _showOverview && !_localPortrait.Visible)
        {
            var source = _slots.FirstOrDefault(item => item.PlayerId == local.id);
            if (source != null)
            {
                source.Portrait.TransferTo(_localPortrait);
                _localPortrait.ApplyFrame(source.PortraitRect, source.Portrait.CanvasFrame);
                _localPortrait.Visible = true;
            }
        }
        var hostId = lobby.NetService.Type == NetGameType.Host ? lobby.NetService.NetId
            : (lobby.NetService as INetClientGameService)?.NetClient?.HostNetId ?? 0;
        for (var index = 0; index < _slots.Count; index++)
        {
            StartRunLobbyPlayer? player = null;
            foreach (var candidate in players)
                if (candidate.slotId == _slots[index].SlotId) { player = candidate; break; }
            _slots[index].Present(player, lobby, player?.id == local.id, player?.id == hostId,
                show, previewMode, _nativeBackground, Size);
            if (player?.character != null)
                _slots[index].SetCrop(_cropSync?.Read(player.Value.id, player.Value.character.Id.ToString()) ?? LobbyPortraitCrop.Default);
        }
        if (local.character != null)
            _localPortrait.Crop = _cropSync?.Read(local.id, local.character.Id.ToString()) ?? LobbyPortraitCrop.Default;
        HideNativePlayerEntries(show);
        PositionWaiting(show);
        if (show != _showOverview || redirectTransition) Transition(show, local);
        else if (_localPortrait.Visible && local.character != null)
            _localPortrait.Present(local.character, _nativeBackground, Size);
        if (_transition != null)
        {
            var animatedSlot = _slots.FirstOrDefault(slot => slot.PlayerId == local.id);
            if (animatedSlot != null) animatedSlot.Portrait.Visible = false;
        }
        if (local.character != null)
            _cropEditor.Present(_screen, _nativeBackground, local.character, _slots.FirstOrDefault(slot => slot.PlayerId == local.id),
                show, _cropSync?.Read(local.id, local.character.Id.ToString()) ?? LobbyPortraitCrop.Default,
                previewMode, previewAllowed);
        _cropEditor.Visible = true;
    }

    private void ChangeLocalCrop(LobbyPortraitCrop crop)
    {
        var local = _lobby?.Players.FirstOrDefault(player => player.id == _lobby.NetService.NetId);
        if (local?.character == null) return;
        _cropSync?.UpdateLocal(local.Value.character.Id.ToString(), crop);
        _slots.FirstOrDefault(slot => slot.PlayerId == local.Value.id)?.SetCrop(crop);
        _localPortrait.Crop = crop;
        if (_transition != null) Transition(_showOverview, local.Value);
    }

    private void SaveLocalCrop(string key, LobbyPortraitCrop crop)
    {
        // 换角时编辑器仍可能收尾上一个角色的手势，必须按捕获的角色键保存。
        LobbyPortraitCropPreferences.Save(key, crop);
        _cropSync?.Flush();
    }

    public override void _Process(double delta)
    {
        _cropSync?.Tick(delta);
        _cropEditor.Visible = _lobby != null;
    }

    /// <summary>槽位身份只来自原生 slotId；稀疏编号不制造中间空栏，不在展示层限制人数。</summary>
    private bool EnsureSlots(StartRunLobbyPlayer[] players)
    {
        var ids = players.Select(player => player.slotId).Distinct().ToList();
        for (var empty = 0; ids.Count < 4; empty++)
            if (!ids.Contains(empty)) ids.Add(empty);
        ids.Sort();
        if (_slots.Select(slot => slot.SlotId).SequenceEqual(ids)) return false;
        foreach (var slot in _slots.Where(slot => !ids.Contains(slot.SlotId)).ToArray())
        {
            slot.Clear();
            _overview.RemoveChild(slot);
            slot.QueueFree();
            _slots.Remove(slot);
        }
        foreach (var id in ids.Where(id => _slots.All(slot => slot.SlotId != id)))
        {
            var slot = new LobbyCharacterSlot(id) { InfoRequested = OpenInfo };
            _slots.Add(slot);
            _overview.AddChild(slot);
        }
        _slots.Sort((left, right) => left.SlotId.CompareTo(right.SlotId));
        return true;
    }

    private void OpenInfo(CharacterModel character, LobbyCharacterSlot anchor)
    {
        if (!_showOverview || NModalContainer.Instance == null || NModalContainer.Instance.OpenModal != null) return;
        _infoPopup = new LobbyCharacterInfo(character, _nativeInfo, anchor);
        // 资料层自行控制透明度；原生容器仍负责输入阻断，避免再叠加85%的全屏黑幕。
        NModalContainer.Instance.Add(_infoPopup, showBackstop: false);
    }

    private void Transition(bool show, StartRunLobbyPlayer local)
    {
        var wasTransitioning = _transition != null;
        _transition?.Kill();
        _transition = null;
        // 飞向角色框时固定网格终点，避免与上一轮槽位重排 Tween 叠加。
        if (_layoutTween != null) ArrangeSlots(false, true);
        if (!show && !_localPortrait.Visible)
        {
            var source = _slots.FirstOrDefault(item => item.PlayerId == local.id);
            _localPortrait.Position = source?.PortraitRect.Position ?? Vector2.Zero;
            _localPortrait.Size = source?.PortraitRect.Size ?? Size;
            _localPortrait.Framing = 1;
        }
        if (show && !_localPortrait.Visible)
        {
            _backgroundWasVisible = _nativeBackground.Visible;
            _backgroundModulate = _nativeBackground.Modulate;
            _localPortrait.Position = Vector2.Zero;
            _localPortrait.Size = Size;
            _localPortrait.Framing = 0;
        }
        if (show && !wasTransitioning && !_showOverview) _infoWasVisible = _nativeInfo.Visible;
        _nativeInfo.Visible = _infoWasVisible;
        _showOverview = show;
        if (!show && GodotObject.IsInstanceValid(_infoPopup)) _infoPopup!.Close();
        _overview.Visible = true;
        _localPortrait.Visible = true;
        if (local.character != null) _localPortrait.Present(local.character, _nativeBackground, Size);
        _nativeBackground.Visible = _backgroundWasVisible;
        var slot = _slots.FirstOrDefault(item => item.PlayerId == local.id);
        var target = show && slot != null ? slot.PortraitRect : new Rect2(Vector2.Zero, Size);
        var origin = new Rect2(_localPortrait.Position, _localPortrait.Size);
        var originFrame = _localPortrait.CanvasFrame;
        var targetFrame = show
            ? LobbyCharacterGeometry.Portrait(target.Size.X, target.Size.Y, _localPortrait.Crop, Size.X, Size.Y)
            : new LobbyPortraitFrame(1, 0, 0);
        var originProgress = _overviewProgress;
        var targetProgress = show ? 1f : 0f;
        // 外框和画布共享一次插值；终点只按最终框计算，反向从当前显示状态接续。
        var transition = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        _transition = transition;
        transition.TweenMethod(Callable.From<float>(value =>
        {
            if (!ReferenceEquals(_transition, transition)) return;
            _overviewProgress = value >= 1 ? targetProgress : Mathf.Lerp(originProgress, targetProgress, value);
            var bounds = value >= 1 ? target : value <= 0 ? origin
                : new Rect2(origin.Position.Lerp(target.Position, value), origin.Size.Lerp(target.Size, value));
            var frame = value >= 1 ? targetFrame : value <= 0 ? originFrame
                : new LobbyPortraitFrame(Mathf.Lerp(originFrame.Scale, targetFrame.Scale, value),
                    Mathf.Lerp(originFrame.X, targetFrame.X, value), Mathf.Lerp(originFrame.Y, targetFrame.Y, value));
            _localPortrait.ApplyFrame(bounds, frame);
            ApplyTransitionOpacity();
        }), 0f, 1f, Math.Max(0.12, 0.42 * Math.Abs(targetProgress - originProgress)));
        transition.Finished += () =>
        {
            if (ReferenceEquals(_transition, transition)) FinishTransition();
        };
        ApplyTransitionOpacity();
    }

    /// <summary>在原生背景与展示实例之间交叠淡化，避免角色场景动画相位在交接帧突变。</summary>
    private void ApplyTransitionOpacity()
    {
        var overview = _overview.Modulate;
        overview.A = _overviewProgress;
        _overview.Modulate = overview;
        var portrait = _localPortrait.Modulate;
        portrait.A = Mathf.Clamp(_overviewProgress / 0.18f, 0, 1);
        _localPortrait.Modulate = portrait;
        var background = _backgroundModulate;
        background.A *= 1 - _overviewProgress;
        _nativeBackground.Modulate = background;
        var info = _infoModulate;
        info.A *= 1 - _overviewProgress;
        _nativeInfo.Modulate = info;
    }

    private void FinishTransition()
    {
        _transition = null;
        if (_showOverview)
        {
            // 透明节点仍会拦截鼠标；收拢完成后隐藏，保证多排角色框的介绍按钮可点击。
            _nativeInfo.Visible = false;
            _nativeBackground.Visible = false;
            var localId = _lobby?.NetService.NetId;
            var slot = _slots.FirstOrDefault(item => item.PlayerId == localId);
            if (slot != null)
            {
                _localPortrait.TransferTo(slot.Portrait);
                slot.Portrait.Visible = true;
            }
            _localPortrait.Visible = false;
            _localPortrait.Clear();
            return;
        }
        _overview.Visible = false;
        _localPortrait.Visible = false;
        _localPortrait.Clear();
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Modulate = _infoModulate;
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Visible = _infoWasVisible;
        if (GodotObject.IsInstanceValid(_nativeBackground)) _nativeBackground.Visible = _backgroundWasVisible;
        if (GodotObject.IsInstanceValid(_nativeBackground)) _nativeBackground.Modulate = _backgroundModulate;
    }

    private void LayoutView()
    {
        if (!_attached || Size.X <= 0 || Size.Y <= 0) return;
        _overview.Size = Size;
        LayoutBottomArc();
        ArrangeSlots(false, true);
        // 窗口变化只更新展示终点，保留当前画面继续过渡，不重发准备或选角命令。
        if (_transition != null && _lobby != null)
        {
            var local = _lobby.Players.FirstOrDefault(player => player.id == _lobby.NetService.NetId);
            Transition(_showOverview, local);
            PositionWaiting(_showOverview);
            Refresh();
            return;
        }
        if (_showOverview)
        {
            var localId = _lobby?.NetService.NetId;
            var slot = _slots.FirstOrDefault(item => item.PlayerId == localId);
            if (slot != null)
            {
                _localPortrait.Position = slot.PortraitRect.Position;
                _localPortrait.Size = slot.PortraitRect.Size;
                _localPortrait.Framing = 1;
            }
            _localPortrait.Visible = false;
            _localPortrait.Clear();
        }
        else
            FinishTransition();
        var settledInfo = _infoModulate;
        if (_showOverview) settledInfo.A = 0;
        _nativeInfo.Modulate = settledInfo;
        _nativeInfo.Visible = !_showOverview && _infoWasVisible;
        PositionWaiting(_showOverview);
        if (_lobby != null) Refresh();
    }

    private void LayoutBottomArc()
    {
        var bounds = LobbyCharacterGeometry.BottomArcBounds(Size.X, Size.Y);
        const int segments = 128;
        var points = new Vector2[segments];
        for (var index = 0; index < segments; index++)
        {
            var angle = MathF.Tau * index / segments;
            points[index] = new Vector2(
                bounds.Width * (0.5f + MathF.Cos(angle) * 0.5f),
                bounds.Height * (0.5f + MathF.Sin(angle) * 0.5f));
        }
        _bottomArc.Position = new Vector2(bounds.X, bounds.Y);
        _bottomArc.Polygon = points;
    }

    private void ArrangeSlots(bool animate, bool force)
    {
        if (!force && _lastLayoutSize == Size && _lastSlotCount == _slots.Count) return;
        _lastLayoutSize = Size;
        _lastSlotCount = _slots.Count;
        _layoutTween?.Kill();
        _layoutTween = null;
        if (Size.X <= 0 || Size.Y <= 0) return;
        var side = Math.Clamp(Size.X * 0.05f, 24, 100);
        const float gap = 18;
        var height = Math.Max(180, Size.Y - 425);
        var grid = LobbyCharacterGeometry.SlotGrid(_slots.Count, Size.X - side * 2, height, gap);
        var cell = new Vector2((Size.X - side * 2 - gap * (grid.Columns - 1)) / grid.Columns,
            (height - gap * (grid.Rows - 1)) / grid.Rows);
        if (animate) _layoutTween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        for (var index = 0; index < _slots.Count; index++)
        {
            var target = new Vector2(side + index % grid.Columns * (cell.X + gap), 60 + index / grid.Columns * (cell.Y + gap));
            if (_layoutTween != null && _slots[index].Size.X > 0)
            {
                _layoutTween.TweenProperty(_slots[index], "position", target, 0.22);
                _layoutTween.TweenProperty(_slots[index], "size", cell, 0.22);
            }
            else { _slots[index].Position = target; _slots[index].Size = cell; }
        }
    }

    private void PositionWaiting(bool show)
    {
        if (!GodotObject.IsInstanceValid(_waiting)) return;
        _waiting.OffsetLeft = show ? -368 : _waitingRect.Position.X;
        _waiting.OffsetRight = show ? 368 : _waitingRect.End.X;
        _waiting.OffsetTop = show ? -Size.Y + 4 : _waitingRect.Position.Y;
        _waiting.OffsetBottom = show ? -Size.Y + 56 : _waitingRect.End.Y;
    }

    private void HideNativePlayerEntries(bool hide)
    {
        if (!GodotObject.IsInstanceValid(_screen)) return;
        var container = _screen!.GetNodeOrNull<Control>("RemotePlayerContainer");
        if (container == null) return;
        if (hide)
        {
            if (!_nativePlayersMoved)
            {
                _nativePlayers = container;
                _nativePlayersRect = new Rect2(container.Position, container.Size);
                _nativePlayersMouseFilter = container.MouseFilter;
                _nativePlayersMoved = true;
            }
            // 原邀请按钮仍在原容器中；移到上方安全条，避免透明容器与邀请按钮覆盖 P1 介绍。
            container.Position = new Vector2(18, 4);
            container.Size = new Vector2(Math.Min(320, Size.X * 0.25f), 50);
            container.MouseFilter = MouseFilterEnum.Ignore;
            var solo = container.GetNodeOrNull<Control>("Container/SoloLabel");
            if (solo != null)
            {
                _hiddenNativePlayers.TryAdd(solo, solo.Visible);
                solo.Visible = false;
            }
        }
        // 只隐藏重复玩家条，原生邀请按钮仍可使用；不移动条目，避免破坏原生断开清理。
        void Visit(Node parent)
        {
            foreach (var child in parent.GetChildren())
            {
                if (child is NRemoteLobbyPlayer entry)
                {
                    if (hide)
                    {
                        _hiddenNativePlayers.TryAdd(entry, entry.Visible);
                        entry.Visible = false;
                    }
                }
                else Visit(child);
            }
        }
        if (hide) Visit(container);
        else RestoreNativePlayers();
    }

    private void RestoreNativePlayers()
    {
        foreach (var (entry, visible) in _hiddenNativePlayers)
            if (GodotObject.IsInstanceValid(entry)) entry.Visible = visible;
        _hiddenNativePlayers.Clear();
        if (_nativePlayersMoved && GodotObject.IsInstanceValid(_nativePlayers))
        {
            _nativePlayers!.Position = _nativePlayersRect.Position;
            _nativePlayers.Size = _nativePlayersRect.Size;
            _nativePlayers.MouseFilter = _nativePlayersMouseFilter;
        }
        _nativePlayersMoved = false;
        _nativePlayers = null;
    }

    /// <summary>房间关闭时同步结束显示任务；节点已经释放时不再进入原生节点查询。</summary>
    internal void EndLobby()
    {
        if (GodotObject.IsInstanceValid(_screen)) LobbyCharacterDifficultySkin.Restore(_screen!);
        _cropEditor.EndLobby();
        _cropSync?.Dispose();
        _cropSync = null;
        _transition?.Kill();
        _transition = null;
        _layoutTween?.Kill();
        _layoutTween = null;
        if (GodotObject.IsInstanceValid(_infoPopup)) _infoPopup!.Close();
        _infoPopup = null;
        _showOverview = false;
        _overviewProgress = 0;
        _lobby = null;
        _overview.Visible = false;
        _localPortrait.Visible = false;
        _localPortrait.Modulate = Colors.White;
        _localPortrait.Clear();
        foreach (var slot in _slots) slot.Clear();
        RestoreNativePlayers();
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Modulate = _infoModulate;
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Visible = _infoWasVisible;
        if (GodotObject.IsInstanceValid(_nativeBackground)) _nativeBackground.Visible = _backgroundWasVisible;
        if (GodotObject.IsInstanceValid(_nativeBackground)) _nativeBackground.Modulate = _backgroundModulate;
        PositionWaiting(false);
    }

    public override void _ExitTree() => EndLobby();
}
