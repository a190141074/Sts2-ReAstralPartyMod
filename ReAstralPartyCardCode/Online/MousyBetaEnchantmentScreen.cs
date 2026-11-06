// 用途：显示鼠鼠β的三选一附魔图标界面并同步最终选择。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；新增可取消的三层附魔选择界面。
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed partial class MousyBetaEnchantmentScreen : Control, IOverlayScreen, IScreenContext
{
    private readonly TaskCompletionSource<int> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly MousyBetaEnchantmentView _view;
    private NOverlayStack? _stack;
    private bool _closed;
    private int _selectedIndex = -1;
    public NetScreenType ScreenType => NetScreenType.None;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _view.DefaultFocusedControl;

    /// <summary>创建候选界面。入参为目标牌和候选，返回新界面；资源与模型异常向上传播。</summary>
    private MousyBetaEnchantmentScreen(CardModel card, IReadOnlyList<EnchantmentModel> options)
    {
        Name = nameof(MousyBetaEnchantmentScreen);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        try
        {
            _view = new MousyBetaEnchantmentView(card, options, index => Complete(index));
            AddChild(_view);
        }
        catch
        {
            Free();
            throw;
        }
    }

    /// <summary>选择附魔并同步索引。入参为上下文、人格、目标和候选，返回索引或负一；同步异常向上传播。</summary>
    public static async Task<int> Select(PlayerChoiceContext context, PersonMousyLianBeta relic,
        CardModel card, IReadOnlyList<EnchantmentModel> options)
    {
        var manager = RunManager.Instance;
        var multiplayer = manager.NetService.Type is NetGameType.Host or NetGameType.Client;
        var sync = manager.PlayerChoiceSynchronizer;
        if (multiplayer && sync == null) throw new InvalidOperationException("鼠鼠β附魔选择同步器不可用。");
        var choiceId = multiplayer ? sync!.ReserveChoiceId(relic.Owner) : 0;
        var key = $"mousy_beta|{relic.Owner.NetId}|{relic.AstralParty_MousyBetaCombatSequence}|" +
            $"{relic.AstralParty_MousyBetaRequestSequence}|{string.Join(',', options.Select(option => option.Id.Entry))}";
        await using var scope = new MousyBetaChoiceScope(context, relic);
        var local = !multiplayer || manager.NetService.NetId == relic.Owner.NetId;
        MousyBetaEnchantmentScreen? screen = null;
        if (local)
        {
            try { screen = new MousyBetaEnchantmentScreen(card, options); }
            catch (Exception error) { MainFile.Logger.Error($"[鼠鼠β] 附魔候选准备失败并取消：{error}"); }
        }
        if (screen != null) scope.OwnUi(() => screen.Complete(-1));
        await scope.Begin(PlayerChoiceOptions.None);
        if (local)
        {
            var selected = -1;
            try
            {
                var stack = NOverlayStack.Instance ?? throw new InvalidOperationException("鼠鼠β附魔界面尚未就绪。");
                if (screen != null)
                {
                    screen._stack = stack;
                    stack.Push(screen);
                    selected = await screen._result.Task.WaitAsync(scope.Token);
                }
            }
            catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { }
            catch (Exception e) { MainFile.Logger.Error($"[鼠鼠β] 附魔候选界面失败并取消：{e}"); }
            if (!scope.IsValid) selected = -1;
            if (multiplayer && scope.CanSynchronize)
                sync!.SyncLocalChoice(relic.Owner, choiceId, AstralChoiceProtocol.CreateIndexedEnvelope(
                    AstralChoiceKind.MousyBetaEnchantmentSelection, relic.Owner.RunState as RunState,
                    key, relic.AstralParty_MousyBetaRequestSequence, [selected]));
            return selected;
        }
        try
        {
            var remote = await DeterministicMultiplayerChoiceHelper.WaitForRemoteIndexedEnvelope(sync!,
                relic.Owner, choiceId, AstralChoiceKind.MousyBetaEnchantmentSelection,
                relic.Owner.RunState as RunState, key, "鼠鼠β附魔").WaitAsync(scope.Token);
            return scope.IsValid && remote?.Payload.Count == 1
                && remote.Value.Sequence == relic.AstralParty_MousyBetaRequestSequence
                ? remote.Value.Payload[0] : -1;
        }
        catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { return -1; }
    }

    /// <summary>确认或取消并关闭界面。入参为索引，无返回值，不主动抛出异常。</summary>
    private void Complete(int index, bool removeOverlay = true)
    {
        if (_closed) return;
        _closed = true;
        _selectedIndex = index;
        try
        {
            if (GodotObject.IsInstanceValid(_view)) _view.Close();
            // 退出局时全局游戏节点可能已经释放，只访问实际挂载本窗口的原生栈。
            if (GodotObject.IsInstanceValid(this) && removeOverlay && IsInsideTree()
                && GodotObject.IsInstanceValid(_stack)) _stack!.Remove(this);
        }
        finally
        {
            _result.TrySetResult(_selectedIndex);
            if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion()) QueueFree();
        }
    }

    /// <summary>接收取消键。入参为输入事件，无返回值，不主动抛出异常。</summary>
    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            Complete(-1);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>界面打开时显示。无入参、无返回值，不主动抛出异常。</summary>
    public void AfterOverlayOpened() => Show();
    /// <summary>界面恢复时显示。无入参、无返回值，不主动抛出异常。</summary>
    public void AfterOverlayShown() => Show();
    /// <summary>被其他界面覆盖时隐藏。无入参、无返回值，不主动抛出异常。</summary>
    public void AfterOverlayHidden()
    {
        Hide();
    }
    /// <summary>关闭时确保取消选择并释放节点。无入参、无返回值，不主动抛出异常。</summary>
    public void AfterOverlayClosed() => Complete(-1, false);

    /// <summary>节点被外部释放时结束等待。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree() => Complete(-1, false);
}
