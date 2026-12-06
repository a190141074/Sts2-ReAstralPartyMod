// 用途：为真实文件持久化检查提供账号路径、作者默认值和最小日志接口。
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod
{
    internal static class MainFile
    {
        public const string ModId = "AstralUI";
        public static readonly TestLogger Logger = new();
    }
    internal sealed class TestLogger
    {
        public void Warn(string value) => Console.WriteLine(value);
    }
}
namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings
{
    internal static class LobbyPortraitCropProfile
    {
        internal static readonly LobbyPortraitCrop Author = new(1100, 2200, 12000);
        internal static LobbyPortraitCrop Read(string id, string? background = null) =>
            id == "AUTHOR" ? Author : LobbyPortraitCrop.Default;
    }
}
namespace Godot
{
    public static class ProjectSettings { public static string GlobalizePath(string path) => path; }
}
namespace STS2RitsuLib.Utils.Persistence
{
    public enum SaveScope { Global }
    public static class ProfileManager
    {
        public static string AccountRoot { get; set; } = "";
        public static string GetFilePath(string file, SaveScope scope, int profile, string modId) =>
            Path.Combine(AccountRoot, "mod_data", modId, file);
    }
}
