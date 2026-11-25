// 用途：集中处理战斗操作区的展示文案与数字格式，不保存或修改玩法状态。
namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

internal static class PersonaCombatHudText
{
    /// <summary>格式化持有者自身回合；多人准备后的撤销文字沿用原生按钮。</summary>
    internal static string EndTurnLabel(string language, int turn, bool undo, string original) => undo
        ? original
        : language switch
        {
            "zhs" or "zht" => $"结束回合{turn}",
            "jpn" => $"ターン終了{turn}",
            _ => $"End Turn {turn}"
        };

    /// <summary>显示真实出牌数量；只有存在明确上限时附加分母，不截断已超出的数量。</summary>
    internal static string CardCount(int played, int? limit) => limit is { } maximum
        ? $"{played}/{maximum}"
        : played.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal static string Activate(string language) => language switch
    {
        "zhs" or "zht" => "发动技能",
        "jpn" => "スキル発動",
        _ => "Activate"
    };

    internal static string Cards(string language) => language switch
    {
        "zhs" or "zht" => "出牌",
        "jpn" => "使用枚数",
        _ => "Cards"
    };
}
