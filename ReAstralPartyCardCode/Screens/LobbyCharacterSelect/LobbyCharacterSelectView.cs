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
        if (_attached) return;
        _screen = screen;
        _nativeBackground = screen.GetNode<Control>("AnimatedBg");
        _backgroundWasVisible = _nativeBackground.Visible;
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
        EnsureSlots([]);
        AddChild(_localPortrait);
        AddChild(_cropEditor);
        _cropEditor.CropChanged = ChangeLocalCrop;
        _cropEditor.EditCommitted = SaveLocalCrop;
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
        if (!_attached || !GodotObject.IsInstanceValid(_screen)) return;
        var lobby = _screen!.Lobby;
        if (!ReferenceEquals(lobby, _lobby))
        {
            EndLobby();
            _lobby = lobby;
            if (lobby != null)
            {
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
        var players = lobby.Players.ToArray();
        var slotsChanged = EnsureSlots(players);
        if (slotsChanged && _transition != null)
        {
            // 入退房重排不能继续飞向旧框；先收敛临时大图，再让真实角色框执行重排动画。
            _transition.Kill();
            _transition = null;
            FinishTransition();
            var settled = _infoModulate;
            if (_showOverview) settled.A = 0;
            _nativeInfo.Modulate = settled;
        }
        ArrangeSlots(_showOverview, slotsChanged);
        var local = players.FirstOrDefault(player => player.id == lobby.NetService.NetId);
        var show = lobby.NetService.Type != NetGameType.Singleplayer
                   && players.Any(player => player.id == lobby.NetService.NetId && player.isReady);
        var hostId = LobbyGameplayNetRoleHelper.GetHostNetId(lobby);
        for (var index = 0; index < _slots.Count; index++)
        {
            StartRunLobbyPlayer? player = null;
            foreach (var candidate in players)
                if (candidate.slotId == _slots[index].SlotId) { player = candidate; break; }
            _slots[index].Present(player, lobby, player?.id == local.id, player?.id == hostId,
                show, _nativeBackground, Size);
            if (player?.character != null)
                _slots[index].SetCrop(_cropSync?.Read(player.Value.id, player.Value.character.Id.ToString()) ?? LobbyPortraitCrop.Default);
        }
        if (local.character != null)
            _localPortrait.Crop = _cropSync?.Read(local.id, local.character.Id.ToString()) ?? LobbyPortraitCrop.Default;
        HideNativePlayerEntries(show);
        PositionWaiting(show);
        if (show != _showOverview) Transition(show, local);
        else if (show && _localPortrait.Visible && local.character != null)
            _localPortrait.Present(local.character, _nativeBackground, Size);
        if (local.character != null)
            _cropEditor.Present(_screen, _nativeBackground, local.character, _slots.FirstOrDefault(slot => slot.PlayerId == local.id),
                show, _cropSync?.Read(local.id, local.character.Id.ToString()) ?? LobbyPortraitCrop.Default);
        _cropEditor.Visible = _transition == null;
    }

    private void ChangeLocalCrop(LobbyPortraitCrop crop)
    {
        var local = _lobby?.Players.FirstOrDefault(player => player.id == _lobby.NetService.NetId);
        if (local?.character == null) return;
        _cropSync?.UpdateLocal(local.Value.character.Id.ToString(), crop);
        _slots.FirstOrDefault(slot => slot.PlayerId == local.Value.id)?.SetCrop(crop);
        _localPortrait.Crop = crop;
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
        _cropEditor.Visible = _lobby != null && _transition == null;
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

    private void OpenInfo(CharacterModel character)
    {
        if (!_showOverview || NModalContainer.Instance == null || NModalContainer.Instance.OpenModal != null) return;
        _infoPopup = new LobbyCharacterInfo(character, _nativeInfo);
        NModalContainer.Instance.Add(_infoPopup);
    }

    private void Transition(bool show, StartRunLobbyPlayer local)
    {
        _transition?.Kill();
        _transition = null;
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
            _localPortrait.Position = Vector2.Zero;
            _localPortrait.Size = Size;
            _localPortrait.Framing = 0;
        }
        if (show) _infoWasVisible = _nativeInfo.Visible;
        else _nativeInfo.Visible = _infoWasVisible;
        _showOverview = show;
        if (!show && GodotObject.IsInstanceValid(_infoPopup)) _infoPopup!.Close();
        _overview.Visible = true;
        _localPortrait.Visible = true;
        if (local.character != null) _localPortrait.Present(local.character, _nativeBackground, Size);
        _nativeBackground.Visible = false;
        var slot = _slots.FirstOrDefault(item => item.PlayerId == local.id);
        var target = show && slot != null ? slot.PortraitRect : new Rect2(Vector2.Zero, Size);
        _transition = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _transition.TweenProperty(_localPortrait, "position", target.Position, 0.3);
        _transition.TweenProperty(_localPortrait, "size", target.Size, 0.3);
        _transition.TweenMethod(Callable.From<float>(value => _localPortrait.Framing = value),
            _localPortrait.Framing, show ? 1f : 0f, 0.3);
        var infoTarget = _infoModulate;
        infoTarget.A = show ? 0 : _infoModulate.A;
        _transition.TweenProperty(_nativeInfo, "modulate", infoTarget, 0.2);
        _transition.Finished += FinishTransition;
    }

    private void FinishTransition()
    {
        _transition = null;
        if (_showOverview)
        {
            // 透明节点仍会拦截鼠标；收拢完成后隐藏，保证多排角色框的介绍按钮可点击。
            _nativeInfo.Visible = false;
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
    }

    private void LayoutView()
    {
        if (!_attached || Size.X <= 0 || Size.Y <= 0) return;
        _overview.Size = Size;
        ArrangeSlots(false, true);
        // 调整窗口不重发命令，也不重播准备动画，直接收敛到当前展示状态。
        if (_transition != null)
        {
            _transition.Kill();
            _transition = null;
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
        _lobby = null;
        _overview.Visible = false;
        _localPortrait.Visible = false;
        _localPortrait.Clear();
        foreach (var slot in _slots) slot.Clear();
        RestoreNativePlayers();
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Modulate = _infoModulate;
        if (GodotObject.IsInstanceValid(_nativeInfo)) _nativeInfo.Visible = _infoWasVisible;
        if (GodotObject.IsInstanceValid(_nativeBackground)) _nativeBackground.Visible = _backgroundWasVisible;
        PositionWaiting(false);
    }

    public override void _ExitTree() => EndLobby();
}
