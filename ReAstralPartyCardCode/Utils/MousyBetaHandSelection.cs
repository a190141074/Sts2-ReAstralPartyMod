// 用途：复用原版手牌界面和同步结果，并收尾鼠鼠β直接指令的选择。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，修正提示解析失败、取消和直接指令的手牌恢复。
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Utils;

internal sealed class MousyBetaHandSelection
{
    private static readonly FieldInfo CompletionField = typeof(NPlayerHand).GetField(
        "_selectionCompletionSource", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingFieldException(typeof(NPlayerHand).FullName, "_selectionCompletionSource");
    private static readonly MethodInfo RestoreMethod = typeof(NPlayerHand).GetMethod(
        "AfterCardsSelected", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingMethodException(typeof(NPlayerHand).FullName, "AfterCardsSelected");
    private static MousyBetaHandSelection? _local;
    private readonly NPlayerHand _hand;
    private TaskCompletionSource<IEnumerable<CardModel>>? _completion;
    private object? _previousCompletion;
    private bool _ownsUi;

    /// <summary>登记本次原版手牌控件。入参为手牌，返回恢复器，不主动抛出异常。</summary>
    private MousyBetaHandSelection(NPlayerHand hand) => _hand = hand;

    /// <summary>选择一张手牌并同步原版牌标识。入参为上下文、人格、指令和筛选器，返回牌或空；同步异常向上传播。</summary>
    public static async Task<CardModel?> Select(PlayerChoiceContext context, PersonMousyLianBeta relic,
        MousyBetaCommand command, Func<CardModel, bool>? predicate)
    {
        var prompt = MousyBetaText.Loc($"{command}.select");
        var prefs = new CardSelectorPrefs(prompt, 1, 1) { Cancelable = true, RequireManualConfirmation = true };
        // 原版在改变选择状态后才格式化提示，必须在此提前验证，避免残留遮罩和暂停动作。
        _ = prefs.Prompt.GetFormattedText();
        var targets = relic.Owner.PlayerCombatState?.Hand.Cards.Where(predicate ?? (_ => true)).ToArray() ?? [];
        if (targets.Length == 0) return null;
        var manager = RunManager.Instance;
        var local = manager.NetService.NetId == relic.Owner.NetId;
        var sync = manager.PlayerChoiceSynchronizer
            ?? throw new InvalidOperationException("鼠鼠β手牌选择同步器不可用。");
        var hand = local ? NCombatRoom.Instance?.Ui.Hand : null;
        if (local && (hand == null || !hand.IsNodeReady() || hand.IsInCardSelection)) return null;
        var choiceId = sync.ReserveChoiceId(relic.Owner);
        await using var scope = new MousyBetaChoiceScope(context, relic);
        await scope.Begin(PlayerChoiceOptions.CancelPlayCardActions);
        if (!scope.IsValid) return null;
        IEnumerable<CardModel> selected = [];
        if (local)
        {
            var selection = new MousyBetaHandSelection(hand!);
            _local = selection;
            scope.OwnUi(selection.Restore);
            try
            {
                // 直接指令没有模型执行结束通知，传空来源让原版立即把选中牌恢复到手牌。
                var previous = CompletionField.GetValue(hand);
                selection._previousCompletion = previous;
                selection._ownsUi = true;
                var task = hand!.SelectCards(prefs, card => targets.Contains(card), null);
                var created = CompletionField.GetValue(hand) as TaskCompletionSource<IEnumerable<CardModel>>;
                if (!ReferenceEquals(previous, created)) selection._completion = created;
                selected = await task.WaitAsync(scope.Token);
            }
            catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { }
            catch (Exception e) { MainFile.Logger.Error($"[鼠鼠β] 手牌选择失败并取消：{e}"); }
            finally { selection.Restore(); }
            if (scope.CanSynchronize)
                sync.SyncLocalChoice(relic.Owner, choiceId, PlayerChoiceResult.FromMutableCombatCards(selected));
        }
        else
        {
            try { selected = (await sync.WaitForRemoteChoice(relic.Owner, choiceId).WaitAsync(scope.Token)).AsCombatCards(); }
            catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { }
        }
        return scope.IsValid ? selected.FirstOrDefault(card => targets.Contains(card)) : null;
    }

    /// <summary>只恢复本次指令创建的原版选择。无入参、无返回值；反射或控件异常记录后仍完成本次任务。</summary>
    private void Restore()
    {
        try
        {
            if (!GodotObject.IsInstanceValid(_hand) || !_ownsUi) return;
            var current = CompletionField.GetValue(_hand) as TaskCompletionSource<IEnumerable<CardModel>>;
            if (ReferenceEquals(current, _completion ?? _previousCompletion)
                && (_hand.IsInCardSelection || _completion == null))
                // 先退出选择模式，再结束任务，避免原版 AnimOut 再次 SetCanceled 已完成的任务。
                // 创建任务之前若发生初始化异常，也只清理本次界面，绝不能结束上一次的任务。
                RestoreMethod.Invoke(_hand, [null]);
        }
        catch (Exception e) { MainFile.Logger.Error($"[鼠鼠β] 手牌界面恢复失败：{e}"); }
        finally
        {
            _completion?.TrySetResult([]);
            _ownsUi = false;
            if (ReferenceEquals(_local, this)) _local = null;
        }
    }

    /// <summary>取消鼠鼠β本地选牌或拦截其原版退场。入参为可选手牌，返回是否处理，不主动抛出异常。</summary>
    public static bool CancelOwned(NPlayerHand? hand = null)
    {
        var selection = _local;
        if (selection == null || hand != null && !ReferenceEquals(hand, selection._hand)) return false;
        if (!GodotObject.IsInstanceValid(selection._hand) || !selection._ownsUi
            || !ReferenceEquals(CompletionField.GetValue(selection._hand), selection._completion ?? selection._previousCompletion)) return false;
        selection.Restore();
        return true;
    }
}
