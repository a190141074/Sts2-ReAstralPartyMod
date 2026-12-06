// 用途：验证拼点数字拆位和真实生产时序，不替代 Godot 场景或双人实机检查。
using System.Reflection;

var checks = 0;
void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
    checks++;
}

try
{
    var type = Assembly.GetExecutingAssembly().GetType("ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash.RandomNumberClashSequence");
    Check(type != null, "缺少生产拼点展示时序，功能尚未实现。");
    object Sequence(int value, int minimumDigits = 2) => Activator.CreateInstance(type!, value, minimumDigits)!;
    int[] Digits(int value, int minimumDigits = 2) => (int[])type!.GetProperty("Digits")!.GetValue(Sequence(value, minimumDigits))!;
    object Frame(double time) => type!.GetMethod("Sample")!.Invoke(Sequence(33), [time])!;
    string Stage(double time) => Frame(time).GetType().GetProperty("Stage")!.GetValue(Frame(time))!.ToString()!;
    double Progress(double time) => (double)Frame(time).GetType().GetProperty("Progress")!.GetValue(Frame(time))!;
    int MovieFrame(double time) => (int)Frame(time).GetType().GetProperty("MovieFrame")!.GetValue(Frame(time))!;

    Check(Digits(0).SequenceEqual(new[] { 0, 0 }), "零值显示双零");
    Check(Digits(8).SequenceEqual(new[] { 0, 8 }), "个位数补十位零");
    Check(Digits(20).SequenceEqual(new[] { 2, 0 }), "整十保留个位零");
    Check(Digits(33).SequenceEqual(new[] { 3, 3 }), "双位数按顺序显示");
    Check(Digits(1234, 2).SequenceEqual(new[] { 1, 2, 3, 4 }), "通用入口不得截断较大数值");
    Check(Digits(int.MaxValue).SequenceEqual(new[] { 2, 1, 4, 7, 4, 8, 3, 6, 4, 7 }), "最大整数拆位不溢出");
    Check(Digits(8, 1).SequenceEqual(new[] { 8 }), "通用单拼点不补无关零");
    foreach (var value in new[] { -1, int.MinValue })
    {
        try { Sequence(value); throw new InvalidOperationException("负伤害应拒绝展示。"); }
        catch (TargetInvocationException e) when (e.InnerException is ArgumentOutOfRangeException) { checks++; }
    }
    Check(Stage(-1) == "Rolling", "负时间钳制到初始滚动");
    Check(Stage(0.419) == "Rolling", "滚动结束前不泄露确定数字");
    Check(Stage(0.42) == "Revealing", "滚动后进入原版揭示效果");
    Check(Stage(1.029) == "Revealing", "正常拼点保留上次揭示时长");
    Check(Stage(1.03) == "Transferring", "正常拼点在上次时机开始转移");
    Check(Math.Abs(Progress(1.03)) < 0.0001, "转移开始位置不跳跃");
    Check(Math.Abs(Progress(1.19) - 0.5) < 0.0001, "数字飞行动画具有实际中间帧");
    Check(Stage(1.35) == "Settled", "转移后在卡面短暂停留");
    Check(Stage(1.51) == "Fading", "卡面停留后淡出");
    Check(Stage(1.65) == "Complete", "正常拼点按上次节奏结束");
    Check(Stage(1000) == "Complete", "严重卡顿后仍能结束等待");
    Check(MovieFrame(0) == 0, "原生骰子首帧");
    Check(MovieFrame(0.17) == 5, "原生六帧前进到末帧");
    Check(MovieFrame(0.21) == 4, "原生六帧在末帧往返");
    Check(MovieFrame(0.34) == 0, "原生六帧循环回起点");
    Check(MovieFrame(0.37) == 0, "原生 repeatDelay 在循环首帧多停留 33 毫秒");
    Check(MovieFrame(0.40) == 1, "首帧停留后继续原生往返媒体");
    object SpecialFrame(double time) => type!.GetMethod("Sample")!.Invoke(Activator.CreateInstance(type, 33, 2, true), [time])!;
    string SpecialStage(double time) => SpecialFrame(time).GetType().GetProperty("Stage")!.GetValue(SpecialFrame(time))!.ToString()!;
    Check(SpecialStage(1.419) == "Revealing", "备用特殊拼点保留完整原动作段");
    Check(SpecialStage(2.04) == "Complete", "备用特殊拼点仍可独立结束");
    Console.WriteLine($"RANDOM_NUMBER_CLASH_CHECKS_OK checks={checks}");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"RANDOM_NUMBER_CLASH_CHECKS_FAILED after={checks}: {exception.Message}");
    return 1;
}
