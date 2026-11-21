// 用途：提供鼠鼠β指令类型和本地化读取。
// 作者：待填写。
// 修改记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；新增指令界面文本入口。
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.HoverTips;
using ReAstralPartyMod.ReAstralPartyCardCode.Commands;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal enum MousyBetaCommand { Refresh, Lock, Promote, Aid, Enchant, Construct }

internal static class MousyBetaText
{
    internal const string Table = "settings_ui";
    internal const string Prefix = "RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.";
    internal static readonly string[] Names = ["刷新", "锁定", "升变", "援助", "附魔", "构造"];
    /// <summary>生成统一的指令文本引用。入参为短键，返回原版认识的文本表引用，不主动抛出异常。</summary>
    public static LocString Loc(string key) => new(Table, Prefix + key);

    /// <summary>读取指令文本。入参为键和可选数值，返回本地化字符串；缺失本地化由游戏报告。</summary>
    public static string Get(string key, int? value = null)
    {
        var text = Loc(key);
        if (value.HasValue)
            text.Add("Amount", value.Value);
        return text.GetFormattedText();
    }

    /// <summary>生成遗物和按钮共用的原生指令提示。入参为指令、可选人格和原因键，返回提示；本地化异常向上传播。</summary>
    public static HoverTip CommandTip(MousyBetaCommand command, PersonMousyLianBeta? relic = null, string reason = "")
    {
        var description = Loc($"{command}.description");
        if (command == MousyBetaCommand.Promote)
        {
            var cost = relic == null ? MousyBetaCommands.PromotionCost(0, 0)
                : MousyBetaCommands.Cost(relic, command);
            description.Add("Amount", cost);
            if (reason == "" && relic?.AstralParty_MousyBetaPromotions >= 5) reason = "promotion_limit";
        }
        return Compat.Core.HoverTipCompat.WithIdentity(
            new HoverTip(Loc($"{command}.tip_title"), description.GetFormattedText()
                + (reason == "" ? "" : "\n" + Get(reason))),
            Prefix + command + ".tip");
    }
}
