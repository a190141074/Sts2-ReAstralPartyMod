// 用途：只替代原生游戏及 Godot 接口，不定义或引用任何 RitsuLib 类型。
using System.Reflection;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

namespace ReAstralPartyMod
{
    internal static class MainFile
    {
        public static string ModId => "AstralUI";
        private static bool _initialized;
        public static bool Initialized { get => _initialized; set => _initialized = value; }
        public static TestLogger Logger { get; } = new();
    }
    internal sealed class TestLogger { public void Warn(string value) => Console.WriteLine(value); }
}
namespace ReAstralPartyMod.ReAstralPartyCardCode.Settings
{
    internal static class LobbyPortraitCropProfile
    {
        public static LobbyPortraitCrop Read(string id, string? background = null) => LobbyPortraitCrop.Default;
    }
}
namespace Godot
{
    public static class ProjectSettings { public static string GlobalizePath(string path) => path; }
}
namespace MegaCrit.Sts2.Core.Saves
{
    public interface ISaveStore { string GetFullPath(string filename); }
    public sealed class TestSaveStore(string root) : ISaveStore
    {
        public string GetFullPath(string filename) => Path.Combine(root, filename);
    }
    public sealed class BrokenSaveStore : ISaveStore
    {
        public string GetFullPath(string filename) => throw new IOException("测试保存后端不可用。");
    }
    public sealed class SaveManager(ISaveStore store)
    {
        private static SaveManager? _mockInstance;
        private static SaveManager? _instance;
        private readonly ISaveStore _saveStore = store;
        public static void Configure(SaveManager? active, SaveManager? mock = null)
        { _instance = active; _mockInstance = mock; }
        public static SaveManager? Active => _instance;
        public static SaveManager? Mock => _mockInstance;
        public ISaveStore Store => _saveStore;
    }
    public static class UserDataPathProvider
    {
        public static string AccountRoot { get; set; } = "";
        public static string GetAccountScopedBasePath(string? dataType) => AccountRoot;
    }
}
namespace MegaCrit.Sts2.Core.Modding
{
    public enum ModLoadState { None, Loaded, Failed, Disabled, DisabledDuplicate }
    public sealed class ModManifest { public string? id; }
    public sealed class Mod
    {
        public ModLoadState state;
        public ModManifest? manifest;
        public List<Assembly> assemblies = [];
    }
    public static class ModManager { public static List<Mod> Mods { get; } = []; }
}
