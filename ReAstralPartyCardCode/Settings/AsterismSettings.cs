// 用途：读取交响·星辉的本局权威设置；联机快照缺失时不使用本机配置生成地块。
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Settings;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings;

public static partial class ReAstralPartyModSettingsManager
{
    public static bool EnableAsterism => ReadRuntime(settings => settings.EnableAsterism);
    public static AsterismMode ConfiguredAsterismMode => ReadRuntime(settings => settings.AsterismMode);

    public static AsterismMode NormalizeAsterismMode(AsterismMode mode) =>
        Enum.IsDefined(mode) ? mode : AsterismMode.Standard;

    /// <summary>优先使用本局或房主快照；缺少联机权威设置时不读取客机的档位。</summary>
    public static AsterismMode GetAsterismMode(IRunState? run)
    {
        if (TryGetRunSnapshot(run, out var snapshot)) return NormalizeAsterismMode(snapshot.AsterismMode);
        if (TryGetLobbyGameplaySnapshot(out var lobby)) return NormalizeAsterismMode(lobby.AsterismMode);
        return ShouldUseSafeGameplayFallback(run) ? AsterismMode.Standard : NormalizeAsterismMode(ConfiguredAsterismMode);
    }

    public static string GetAsterismModeTitle(AsterismMode mode) => CreateAsterismModeTitleText(mode).Resolve();
    public static string GetAsterismModeDescription(AsterismMode mode) => AsterismText(mode, "description");

    /// <summary>设置注册早于 LocManager 初始化，只创建延迟文案，显示时再按当前语言解析。</summary>
    private static ModSettingsText CreateAsterismModeTitleText(AsterismMode mode)
    {
        mode = NormalizeAsterismMode(mode);
        return T($"RE_ASTRAL_PARTY_MOD_SETTINGS.asterism_mode.{mode.ToString().ToLowerInvariant()}.label",
            mode switch { AsterismMode.Plus => "ASTERISM！plus", AsterismMode.Max => "ASTERISM！max", _ => "ASTERISM！" });
    }

    private static string AsterismText(AsterismMode mode, string suffix) =>
        new LocString("settings_ui", $"RE_ASTRAL_PARTY_MOD_SETTINGS.asterism_mode.{NormalizeAsterismMode(mode).ToString().ToLowerInvariant()}.{suffix}").GetRawText();

    private static IModSettingsValueBinding<AsterismMode> CreateAsterismModeBinding() =>
        ModSettingsBindings.Global<ReAstralPartyModSettings, AsterismMode>(MainFile.ModId, SettingsKey,
            settings => NormalizeAsterismMode(GetScopedSettingsForCurrentMode(settings).AsterismMode),
            (settings, value) =>
            {
                UpdateCurrentModeScopedGameplaySettings(settings, scoped => scoped.AsterismMode = NormalizeAsterismMode(value));
                ApplyRuntimeSettings(settings, "asterism_mode");
            });

    public static bool GetEnableAsterism(IRunState? run)
    {
        if (TryGetRunSnapshot(run, out var snapshot)) return snapshot.EnableAsterism;
        if (TryGetLobbyGameplaySnapshot(out var lobby)) return lobby.EnableAsterism;
        return !ShouldUseSafeGameplayFallback(run) && EnableAsterism;
    }
}
