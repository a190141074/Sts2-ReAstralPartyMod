// 用途：通过前置库保存鼠鼠指令图标的本地位置，不参与局内或联机状态。
// 作者：待填写。
// 修改记录：2026-11-06，新增独立图标配置，避免修改公共玩法设置。
using Godot;
using STS2RitsuLib;
using STS2RitsuLib.Utils.Persistence;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed class MousyBetaUiPosition
{
    public bool HasPosition { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
}

internal static class MousyBetaUiPreferences
{
    private const string Key = "mousy_lian_beta_ui_position";
    private static bool _registered;
    private static bool _failed;

    /// <summary>注册仅本机使用的位置配置。无入参、无返回值；前置库注册异常向上传播。</summary>
    internal static void Register()
    {
        if (_registered) return;
        using (RitsuLibFramework.BeginModDataRegistration(MainFile.ModId))
            RitsuLibFramework.GetDataStore(MainFile.ModId).Register(Key, "mousy_lian_beta_ui.json",
                SaveScope.Global, syncToCloud: false, static () => new MousyBetaUiPosition(),
                autoCreateIfMissing: true);
        _registered = true;
    }

    /// <summary>读取已保存的位置。无入参，返回坐标或首次使用的空值；读取异常仅记录一次。</summary>
    internal static Vector2? Load()
    {
        try
        {
            var data = RitsuLibFramework.GetDataStore(MainFile.ModId).Get<MousyBetaUiPosition>(Key);
            return data.HasPosition ? new Vector2(data.X, data.Y) : null;
        }
        catch (Exception error) { Report(error); return null; }
    }

    /// <summary>拖动结束后保存整数位置。入参为界面坐标，无返回值；保存异常仅记录一次。</summary>
    internal static void Save(Vector2 position)
    {
        try
        {
            var store = RitsuLibFramework.GetDataStore(MainFile.ModId);
            var data = store.Get<MousyBetaUiPosition>(Key);
            var x = (int)MathF.Round(position.X);
            var y = (int)MathF.Round(position.Y);
            if (data.HasPosition && data.X == x && data.Y == y) return;
            data.HasPosition = true;
            data.X = x;
            data.Y = y;
            store.Save(Key);
        }
        catch (Exception error) { Report(error); }
    }

    /// <summary>限制配置错误日志为一次。入参为异常，无返回值，不主动抛出异常。</summary>
    private static void Report(Exception error)
    {
        if (_failed) return;
        _failed = true;
        MainFile.Logger.Warn($"[鼠鼠β] 图标位置保存不可用：{error.Message}");
    }
}
