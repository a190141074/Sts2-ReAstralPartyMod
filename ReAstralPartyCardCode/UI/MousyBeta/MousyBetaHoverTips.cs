// 用途：为鼠鼠β控件绑定原生提示，并统一处理刷新和释放。
// 作者：待填写。
// 修改记录：2026-11-06，替换普通文本提示，避免重复创建原生提示集合。
using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed class MousyBetaHoverTips : IDisposable
{
    private readonly Control _owner;
    private readonly Func<IEnumerable<IHoverTip>> _getTips;
    private bool _hovered;
    private bool _focused;
    private bool _shown;
    private bool _enabled = true;
    private bool _disposed;
    private bool _failed;
    private string _revision = "";

    /// <summary>绑定鼠标、焦点和释放事件。入参为控件和提示生成器，返回绑定对象；事件绑定异常向上传播。</summary>
    public MousyBetaHoverTips(Control owner, Func<IEnumerable<IHoverTip>> getTips)
    {
        _owner = owner;
        _getTips = getTips;
        owner.MouseEntered += MouseEnter;
        owner.MouseExited += MouseExit;
        owner.FocusEntered += FocusEnter;
        owner.FocusExited += FocusExit;
        owner.TreeExiting += Dispose;
        owner.VisibilityChanged += VisibilityChanged;
    }

    /// <summary>更新提示许可和内容版本。入参为显示许可和版本字符串，无返回值；提示异常仅记录一次。</summary>
    public void Refresh(bool enabled, string revision)
    {
        if (_disposed) return;
        var changed = _enabled != enabled || _revision != revision;
        _enabled = enabled;
        _revision = revision;
        if (!_enabled) Clear();
        else if (changed && (_hovered || _focused)) Show();
    }

    /// <summary>显示最新原生提示。无入参、无返回值；资源和模型异常仅记录一次。</summary>
    private void Show()
    {
        if (_disposed || !_enabled || _failed || !_owner.IsVisibleInTree()) return;
        Clear();
        try
        {
            var tips = _getTips().ToArray();
            if (tips.Length != 0)
                _shown = NHoverTipSet.CreateAndShow(_owner, tips, HoverTip.GetHoverTipAlignment(_owner)) != null;
        }
        catch (Exception error)
        {
            NHoverTipSet.Remove(_owner);
            _failed = true;
            MainFile.Logger.Error($"[鼠鼠β] 原生提示创建失败：{error}");
        }
    }

    /// <summary>清除当前控件的原生提示。无入参、无返回值，不主动抛出异常。</summary>
    public void Clear()
    {
        if (!_shown) return;
        NHoverTipSet.Remove(_owner);
        _shown = false;
    }

    /// <summary>鼠标进入时显示提示。无入参、无返回值，不主动抛出异常。</summary>
    private void MouseEnter() { _hovered = true; Show(); }
    /// <summary>鼠标离开后按焦点状态清理。无入参、无返回值，不主动抛出异常。</summary>
    private void MouseExit() { _hovered = false; if (!_focused) Clear(); }
    /// <summary>焦点进入时显示提示。无入参、无返回值，不主动抛出异常。</summary>
    private void FocusEnter() { _focused = true; Show(); }
    /// <summary>焦点离开后按鼠标状态清理。无入参、无返回值，不主动抛出异常。</summary>
    private void FocusExit() { _focused = false; if (!_hovered) Clear(); }

    /// <summary>控件隐藏时清除交互和提示。无入参、无返回值，不主动抛出异常。</summary>
    private void VisibilityChanged()
    {
        if (_owner.IsVisibleInTree()) return;
        _hovered = _focused = false;
        Clear();
    }

    /// <summary>释放绑定和提示。无入参、无返回值；重复释放不会重复处理。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Clear();
        _owner.MouseEntered -= MouseEnter;
        _owner.MouseExited -= MouseExit;
        _owner.FocusEntered -= FocusEnter;
        _owner.FocusExited -= FocusExit;
        _owner.TreeExiting -= Dispose;
        _owner.VisibilityChanged -= VisibilityChanged;
    }
}
