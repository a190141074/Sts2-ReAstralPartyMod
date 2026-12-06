// 用途：验证无 RitsuLib 的账号路径、宿主接管判断及共享生产持久化入口。
using AstralUI.Scripts;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Saves;
using ReAstralPartyMod;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

var checks = 0;
void Check(bool valid, string name)
{
    if (!valid) throw new InvalidOperationException(name);
    checks++;
    Console.WriteLine("PASS " + name);
}
var root = Path.Combine(Directory.GetCurrentDirectory(), "_build_out/test-artifacts/astral-ui/native-runtime",
    Guid.NewGuid().ToString("N"));
string Expected(string account) => Path.Combine(account, "mod_data/ReAstralPartyMod/lobby-portrait-crops.json")
    .Replace('\\', '/');
var fallback = Path.Combine(root, "fallback-account");
var active = Path.Combine(root, "active-account");
var mock = Path.Combine(root, "mock-account");
UserDataPathProvider.AccountRoot = fallback;
SaveManager.Configure(null);
Check(AstralUiNativeRuntime.GetCropPreferencesPath() == Expected(fallback), "无保存后端时使用游戏动态账号路径");
Check(SaveManager.Active == null && SaveManager.Mock == null, "解析路径不创建 SaveManager");
SaveManager.Configure(new(new TestSaveStore(active)));
Check(AstralUiNativeRuntime.GetCropPreferencesPath() == Expected(active), "已有保存后端根目录优先");
SaveManager.Configure(new(new TestSaveStore(active)), new(new TestSaveStore(mock)));
Check(AstralUiNativeRuntime.GetCropPreferencesPath() == Expected(mock), "模拟保存后端优先于实际后端");
SaveManager.Configure(new(new BrokenSaveStore()));
Check(AstralUiNativeRuntime.GetCropPreferencesPath() == Expected(fallback), "保存后端失败回退当前账号解析器");
SaveManager.Configure(new(new TestSaveStore(active)));
Check(LobbyCharacterRuntime.ShouldAttach, "无宿主且无前置时接管 UI");
var host = new Mod { manifest = new() { id = "ReAstralPartyMod" },
    assemblies = [typeof(MainFile).Assembly] };
ModManager.Mods.Add(host);
foreach (var state in new[] { ModLoadState.None, ModLoadState.Failed, ModLoadState.Disabled, ModLoadState.DisabledDuplicate })
{
    host.state = state;
    Check(LobbyCharacterRuntime.ShouldAttach, "宿主未成功加载时独立 UI 接管：" + state);
}
host.state = ModLoadState.Loaded;
Check(LobbyCharacterRuntime.ShouldAttach, "宿主业务初始化未完成时不误判成功");
MainFile.Initialized = true;
Check(!LobbyCharacterRuntime.ShouldAttach, "宿主业务初始化完成后动态让出 UI");
MainFile.Initialized = false;
Check(LobbyCharacterRuntime.ShouldAttach, "再次进入时刷新宿主状态");
host.manifest.id = "OTHER";
Check(!AstralUiNativeRuntime.IsModLoaded("ReAstralPartyMod"), "只匹配准确宿主 ID");
Directory.CreateDirectory(Path.GetDirectoryName(Expected(active))!);
File.WriteAllText(Expected(active), "{\"Characters\":{\"OLD\":{\"X\":100,\"Y\":200,\"Zoom\":11000}},\"PreviewPrepareLayout\":true}");
Check(LobbyPortraitCropPreferences.Read("OLD").X == 100 &&
    LobbyPortraitCropPreferences.ReadPreviewPrepareLayout(), "无前置分支读取旧取景文件与开关");
LobbyPortraitCropPreferences.Save("NEW", new(700, 800, 12000));
Check(File.ReadAllText(Expected(active)).Contains("OLD") &&
    File.ReadAllText(Expected(active)).Contains("NEW"), "无前置分支合并保存同一账号文件");
SaveManager.Configure(new(new TestSaveStore(mock)));
Check(LobbyPortraitCropPreferences.Read("OLD") == LobbyPortraitCrop.Default &&
    !File.Exists(Expected(mock)), "无前置分支切换账号不会沿用旧缓存或建立副本");
Console.WriteLine($"PASS {checks} native runtime checks. Evidence: {root}");
