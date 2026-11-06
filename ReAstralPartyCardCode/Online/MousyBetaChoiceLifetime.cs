// 用途：保证鼠鼠β选择的开始与结束信号成对且结束只发生一次。
// 作者：待填写。
// 修改记录：2026-11-06，新增可独立验证的选择收尾状态。
namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal sealed class MousyBetaChoiceLifetime
{
    private bool _begun;
    private bool _ended;

    /// <summary>标记队列已经暂停。无入参、无返回值；重复开始抛出状态异常。</summary>
    public void Begin()
    {
        if (_begun) throw new InvalidOperationException("鼠鼠β选择不可重复开始。");
        _begun = true;
    }

    /// <summary>领取唯一的结束资格。无入参，返回是否应发送结束信号，不主动抛出异常。</summary>
    public bool TryEnd()
    {
        if (!_begun || _ended) return false;
        _ended = true;
        return true;
    }
}
