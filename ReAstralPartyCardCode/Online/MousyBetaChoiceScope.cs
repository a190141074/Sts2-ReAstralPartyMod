// 用途：管理鼠鼠β选择的队列暂停、恢复和战斗范围取消。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，补齐异常、断线和退出流程的幂等收尾。
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using STS2RitsuLib;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed class MousyBetaChoiceScope : IAsyncDisposable
{
    private static readonly HashSet<MousyBetaChoiceScope> Active = [];
    private static bool _registered;
    private readonly PlayerChoiceContext _context;
    private readonly PersonMousyLianBeta _relic;
    private readonly RunManager _manager;
    private readonly object _run;
    private readonly object? _combat;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly CancellationTokenSource _terminalCancellation = new();
    private readonly MousyBetaChoiceLifetime _lifetime = new();
    private Action? _closeUi;
    private bool _disposed;

    public CancellationToken Token => _cancellation.Token;
    public bool CanSynchronize => ReferenceEquals(_manager.DebugOnlyGetState(), _run)
        && ReferenceEquals(_relic.Owner.Creature.CombatState, _combat) && !CombatManager.Instance.IsOverOrEnding;
    public bool IsValid => !_cancellation.IsCancellationRequested && ReferenceEquals(_manager.DebugOnlyGetState(), _run)
        && ReferenceEquals(_relic.Owner.Creature.CombatState, _combat) && !_relic.Owner.Creature.IsDead
        && _relic.Owner.Relics.Contains(_relic) && !CombatManager.Instance.IsOverOrEnding;

    /// <summary>建立只属于本次指令的选择作用域。入参为真实上下文与人格，返回作用域，不主动抛出异常。</summary>
    public MousyBetaChoiceScope(PlayerChoiceContext context, PersonMousyLianBeta relic)
    {
        _context = context;
        _relic = relic;
        _manager = RunManager.Instance;
        _run = relic.Owner.RunState;
        _combat = relic.Owner.Creature.CombatState;
        if (context is GameActionPlayerChoiceContext actionContext)
            actionContext.Action.BeforeCancelled += OnActionCanceled;
        Active.Add(this);
    }

    /// <summary>注册选择清理事件。无入参、无返回值；框架订阅异常向上传播。</summary>
    public static void Register()
    {
        if (_registered) return;
        RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ => CancelAll(), false);
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => CancelAll(), false);
        RitsuLibFramework.SubscribeLifecycle<RoomEnteringEvent>(_ => CancelAll(), false);
        RitsuLibFramework.SubscribeLifecycle<CreatureDiedEvent>(e =>
        {
            foreach (var scope in Active.ToArray())
                if (ReferenceEquals(scope._relic.Owner.Creature, e.Creature)) scope.Cancel();
        }, false);
        _registered = true;
    }

    /// <summary>检查读档、人格移除和持有者断线。无入参、无返回值，不主动抛出异常。</summary>
    public static void PollAll()
    {
        foreach (var scope in Active.ToArray())
        {
            var connected = scope._manager.NetService.Type is not (NetGameType.Host or NetGameType.Client)
                || scope._manager.RunLobby?.ConnectedPlayerIds.Contains(scope._relic.Owner.NetId) == true;
            if (!scope.IsValid || !connected) scope.Cancel(!scope.CanSynchronize);
        }
    }

    /// <summary>查询持有者是否正在选择。入参为人格，返回结果，不主动抛出异常。</summary>
    public static bool IsSelecting(PersonMousyLianBeta relic) => Active.Any(scope => ReferenceEquals(scope._relic, relic));

    /// <summary>取消全部鼠鼠β选择。无入参、无返回值，不主动抛出异常。</summary>
    public static void CancelAll()
    {
        foreach (var scope in Active.ToArray()) scope.Cancel(true);
    }

    /// <summary>登记本次选择专属的界面关闭入口。入参为回调，无返回值，不主动抛出异常。</summary>
    public void OwnUi(Action closeUi)
    {
        _closeUi = closeUi;
        if (_cancellation.IsCancellationRequested) CloseUi();
    }

    /// <summary>暂停真实动作队列以收集选择。入参为原版选择选项，返回完成任务；暂停异常向上传播。</summary>
    public async Task Begin(PlayerChoiceOptions options)
    {
        Token.ThrowIfCancellationRequested();
        var task = _context.SignalPlayerChoiceBegun(options);
        _lifetime.Begin();
        await task;
    }

    /// <summary>取消本次界面和等待。无入参、无返回值；界面清理异常记录后继续取消。</summary>
    public void Cancel(bool terminal = false)
    {
        if (terminal) _terminalCancellation.Cancel();
        if (_cancellation.IsCancellationRequested) return;
        _cancellation.Cancel();
        CloseUi();
    }

    /// <summary>原版动作被撤销时立即终止等待。入参为动作，无返回值，不主动抛出异常。</summary>
    private void OnActionCanceled(GameAction action) => Cancel(true);

    /// <summary>关闭已登记的界面一次。无入参、无返回值；界面异常记录后继续收尾。</summary>
    private void CloseUi()
    {
        var close = _closeUi;
        _closeUi = null;
        try { close?.Invoke(); }
        catch (Exception e) { MainFile.Logger.Error($"[鼠鼠β] 选择界面清理失败：{e}"); }
    }

    /// <summary>结束真实队列选择一次。无入参，返回完成任务；恢复异常记录后传播。</summary>
    private async Task End()
    {
        if (!_lifetime.TryEnd() || !CanSynchronize || _terminalCancellation.IsCancellationRequested) return;
        if (_context is GameActionPlayerChoiceContext actionContext)
        {
            var action = actionContext.Action;
            if (action.State is GameActionState.Canceled or GameActionState.Finished) return;
            // 持有者断线后由主机恢复已暂停动作，其他端仍通过原版恢复广播继续。
            if (_manager.NetService.Type == NetGameType.Host && action.State == GameActionState.GatheringPlayerChoice
                && _manager.RunLobby?.ConnectedPlayerIds.Contains(_relic.Owner.NetId) != true)
                _manager.ActionQueueSynchronizer.RequestResumeActionAfterPlayerChoice(action);
        }
        var task = _context.SignalPlayerChoiceEnded();
        try { await task.WaitAsync(_terminalCancellation.Token); }
        catch (OperationCanceledException) when (_terminalCancellation.IsCancellationRequested)
        {
            _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }
    }

    /// <summary>释放本次选择并恢复队列。无入参，返回完成任务；恢复异常向上传播。</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        CloseUi();
        try { await End(); }
        finally
        {
            Active.Remove(this);
            if (_context is GameActionPlayerChoiceContext actionContext)
                actionContext.Action.BeforeCancelled -= OnActionCanceled;
            _cancellation.Dispose();
            _terminalCancellation.Dispose();
        }
    }
}
