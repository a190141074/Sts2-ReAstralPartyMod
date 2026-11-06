// 用途：将鼠鼠β指令送入原版联机动作队列并拒绝过期、重复请求。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，新增六指令托管动作。
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Commands;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;
using STS2RitsuLib.Networking.ManagedActions;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed record MousyBetaCommandRequest(MousyBetaCommand Command, int Combat, int Turn,
    int Sequence, ulong TargetNetId, bool LockEnabled, int RunScope);

internal static class MousyBetaCommandAction
{
    private static readonly RitsuLibManagedNetActionDescriptor<MousyBetaCommandRequest> Descriptor = new(
        MainFile.ModId, "mousy_beta_command_v1", Serialize, Deserialize, Execute, GameActionType.CombatPlayPhaseOnly);
    private static bool _registered;
    private static int _pendingSequence;
    private static PersonMousyLianBeta? _pendingRelic;
    private static int _pendingCombat;
    private static int _pendingTurn;
    private static PersonMousyLianBeta? _executingRelic;
    private static int _executingSequence;

    /// <summary>注册托管动作。无入参、无返回值；注册冲突异常向上传播。</summary>
    public static void Register()
    {
        if (_registered) return;
        RitsuLibManagedNetActions.Register(Descriptor);
        _registered = true;
    }

    /// <summary>离开战斗时清除本地输入等待标记。无入参、无返回值，不修改存档或联机状态。</summary>
    public static void ClearLocalState()
    {
        _pendingRelic = null;
        _pendingSequence = 0;
        _executingRelic = null;
    }

    /// <summary>查询本地请求是否尚未结算。入参为人格，返回结果，不主动抛出异常。</summary>
    public static bool Pending(PersonMousyLianBeta relic) => ReferenceEquals(relic, _executingRelic) || (ReferenceEquals(relic, _pendingRelic)
        && relic.AstralParty_MousyBetaCombatSequence == _pendingCombat
        && relic.Owner.PlayerCombatState?.TurnNumber == _pendingTurn
        && relic.AstralParty_MousyBetaRequestSequence < _pendingSequence);

    /// <summary>请求执行本地玩家指令。入参为人格、指令及目标，返回是否发出；序列化异常向上传播。</summary>
    public static bool Request(PersonMousyLianBeta relic, MousyBetaCommand command, ulong targetNetId = 0)
    {
        var manager = RunManager.Instance;
        if (Pending(relic) || MousyBetaCommands.UnavailableReason(relic, command) != ""
            || manager.NetService.NetId != relic.Owner.NetId) return false;
        var request = new MousyBetaCommandRequest(command, relic.AstralParty_MousyBetaCombatSequence,
            relic.Owner.PlayerCombatState!.TurnNumber, relic.AstralParty_MousyBetaRequestSequence + 1,
            targetNetId, !relic.AstralParty_MousyBetaLockEnabled,
            AstralChoiceProtocol.ComputeRunScopeHash(relic.Owner.RunState as RunState));
        if (!RitsuLibManagedNetActions.Request(manager, Descriptor, request)) return false;
        _pendingRelic = relic;
        _pendingSequence = request.Sequence;
        _pendingCombat = request.Combat;
        _pendingTurn = request.Turn;
        return true;
    }

    /// <summary>序列化请求。入参为请求，返回字节数组；序列化异常向上传播。</summary>
    private static byte[] Serialize(MousyBetaCommandRequest request) => JsonSerializer.SerializeToUtf8Bytes(request);

    /// <summary>解析请求。入参为字节，返回请求；无效载荷抛出格式异常。</summary>
    private static MousyBetaCommandRequest Deserialize(ReadOnlySpan<byte> bytes) =>
        JsonSerializer.Deserialize<MousyBetaCommandRequest>(bytes) ?? throw new FormatException("鼠鼠β指令载荷为空。");

    /// <summary>逐端执行主机入队的指令。入参为托管上下文，返回完成任务；业务命令异常向上传播。</summary>
    private static async Task Execute(RitsuLibManagedNetActionContext<MousyBetaCommandRequest> context)
    {
        var request = context.Message;
        var relic = context.Player.Relics.OfType<PersonMousyLianBeta>().FirstOrDefault();
        if (relic == null || !Enum.IsDefined(request.Command)
            || request.RunScope != AstralChoiceProtocol.ComputeRunScopeHash(context.Player.RunState as RunState)
            || request.Sequence <= relic.AstralParty_MousyBetaRequestSequence) return;
        // 即使因目标或回合变化未执行，也推进序号，避免旧请求重放以及随机种子复用。
        relic.AstralParty_MousyBetaRequestSequence = request.Sequence;
        if (request.Combat != relic.AstralParty_MousyBetaCombatSequence
            || request.Turn != context.Player.PlayerCombatState?.TurnNumber) return;
        var local = context.Player.NetId == RunManager.Instance.NetService.NetId;
        if (local)
        {
            _executingRelic = relic;
            _executingSequence = request.Sequence;
        }
        try
        {
            await MousyBetaCommands.Execute(context.PlayerChoiceContext, relic,
                request.Command, request.TargetNetId, request.LockEnabled);
        }
        catch (Exception e)
        {
            MainFile.Logger.Error($"[鼠鼠β] 指令失败：指令={request.Command} 序号={request.Sequence} 原因={e}");
        }
        finally
        {
            if (local && ReferenceEquals(_executingRelic, relic) && _executingSequence == request.Sequence)
                _executingRelic = null;
        }
        MainFile.Logger.Info($"[鼠鼠β] 指令结算：玩家={context.Player.NetId} 指令={request.Command} " +
            $"战斗={request.Combat} 回合={request.Turn} 序号={request.Sequence} " +
            $"升变={relic.AstralParty_MousyBetaPromotions} 援助={relic.AstralParty_MousyBetaAidUsed} " +
            $"附魔={relic.AstralParty_MousyBetaEnchantUsed} 构造={relic.AstralParty_MousyBetaConstructUsed}");
    }
}
