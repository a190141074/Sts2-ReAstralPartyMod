// 用途：为卡牌拼点提供纯展示拆位和有限时序，不访问玩法随机流、网络或存档。
using System;
using System.Globalization;
using System.Linq;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

internal enum ClashStage
{
    Rolling, Revealing, Transferring, Settled, Fading, Complete
}

internal readonly record struct ClashFrame(ClashStage Stage, double Progress, int MovieFrame);

/// <summary>对已经确定的非负整数播放拼点；帧采样不产生或改变结算结果。</summary>
internal sealed class RandomNumberClashSequence
{
    internal const double RollEnd = 0.42;
    internal const double RevealEnd = 1.03;
    internal const double TransferEnd = 1.35;
    internal const double SettleEnd = 1.51;
    internal const double End = 1.65;
    private readonly double _specialDelay;

    public int[] Digits { get; }

    public RandomNumberClashSequence(int value, int minimumDigits = 2) : this(value, minimumDigits, false)
    {
    }

    /// <summary>正常展示沿用已确认节奏；特殊展示显式延长原动作段，不能由伤害数值自动切换。</summary>
    public RandomNumberClashSequence(int value, int minimumDigits, bool specialEffects)
    {
        _specialDelay = specialEffects ? 0.39 : 0;
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        if (minimumDigits is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(minimumDigits));
        Digits = value.ToString("D" + minimumDigits, CultureInfo.InvariantCulture)
            .Select(character => character - '0').ToArray();
    }

    /// <summary>按本机经过时间采样；超时直接结束，负时间返回初态，六帧沿原件往返播放。</summary>
    public ClashFrame Sample(double elapsed)
    {
        if (!double.IsFinite(elapsed))
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        elapsed = Math.Max(0, elapsed);
        // 原 aMovie_Dice 在往返循环的首帧还有 33ms repeatDelay，保留相邻两次零帧。
        var movieStep = (int)(Math.Min(elapsed, RollEnd) / 0.033) % 11;
        var movieFrame = movieStep <= 5 ? movieStep : 10 - movieStep;
        var revealEnd = RevealEnd + _specialDelay;
        var transferEnd = TransferEnd + _specialDelay;
        var settleEnd = SettleEnd + _specialDelay;
        var end = End + _specialDelay;
        if (elapsed < RollEnd)
            return new(ClashStage.Rolling, elapsed / RollEnd, movieFrame);
        if (elapsed < revealEnd)
            return new(ClashStage.Revealing, (elapsed - RollEnd) / (revealEnd - RollEnd), movieFrame);
        if (elapsed < transferEnd)
            return new(ClashStage.Transferring, (elapsed - revealEnd) / (transferEnd - revealEnd), movieFrame);
        if (elapsed < settleEnd)
            return new(ClashStage.Settled, (elapsed - transferEnd) / (settleEnd - transferEnd), movieFrame);
        if (elapsed < end)
            return new(ClashStage.Fading, (elapsed - settleEnd) / (end - settleEnd), movieFrame);
        return new(ClashStage.Complete, 1, movieFrame);
    }
}
