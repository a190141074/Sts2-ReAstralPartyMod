// 用途：只验证两模组共用取景文件的读写、合并、账号隔离与失败保护。
using System.Reflection;
using System.Text.Json.Nodes;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using STS2RitsuLib.Utils.Persistence;

var checks = 0;
void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
    checks++;
    Console.WriteLine("PASS " + name);
}
void Reload() => (typeof(LobbyPortraitCropPreferences).GetMethod("Reload", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("缺少重新进入房间的 Reload 入口。")).Invoke(null, null);
string CropPath() => ProfileManager.GetFilePath("lobby-portrait-crops.json", SaveScope.Global, -1, "ReAstralPartyMod");
JsonObject Document() => JsonNode.Parse(File.ReadAllText(CropPath()))!.AsObject();
void Write(JsonObject document) => File.WriteAllText(CropPath(), document.ToJsonString());

var root = Path.Combine(Directory.GetCurrentDirectory(), "_build_out", "test-artifacts", "astral-ui",
    "crop-persistence", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
ProfileManager.AccountRoot = Path.Combine(root, "account-one");
Directory.CreateDirectory(Path.GetDirectoryName(CropPath())!);
File.WriteAllText(CropPath(), """
{"Characters":{"LEGACY":{"X":1200,"Y":2400,"Zoom":13000,"Extension":"keep"},"OTHER":{"X":2200,"Y":3300,"Zoom":11000}},"PreviewPrepareLayout":true,"Extension":{"keep":7}}
""");

Check(LobbyPortraitCropPreferences.Read("LEGACY") == new LobbyPortraitCrop(1200, 2400, 13000),
    "AstralUI 身份直接读取原模组的既有文件");
Check(LobbyPortraitCropPreferences.ReadPreviewPrepareLayout(), "保留旧预览开关");
Check(LobbyPortraitCropPreferences.Read("AUTHOR") == LobbyPortraitCropProfile.Author, "未修改角色使用作者默认值");
Check(LobbyPortraitCropPreferences.Read("UNKNOWN") == LobbyPortraitCrop.Default, "未配置角色使用内置默认值");
LobbyPortraitCropPreferences.Save("LEGACY", new(1400, 2500, 15000));
Check(!File.Exists(ProfileManager.GetFilePath("lobby-portrait-crops.json", SaveScope.Global, -1, "AstralUI")),
    "不会生成 AstralUI 独立偏好副本");
var document = Document();
Check(document["Extension"]!["keep"]!.GetValue<int>() == 7 &&
      document["Characters"]!["LEGACY"]!["Extension"]!.GetValue<string>() == "keep",
    "更新角色保留根级和条目未知字段");
document["Characters"]!["OTHER"]!["X"] = 4444;
document["Characters"]!["EXTERNAL"] = new JsonObject { ["X"] = 11, ["Y"] = 22, ["Zoom"] = 12000 };
Write(document);
LobbyPortraitCropPreferences.Save("LEGACY", new(1500, 2600, 16000));
document = Document();
Check(document["Characters"]!["OTHER"]!["X"]!.GetValue<int>() == 4444 &&
      document["Characters"]!["EXTERNAL"] != null, "写入前合并最新文件且只改本机当前条目");
LobbyPortraitCropPreferences.SavePreviewPrepareLayout(false);
Check(!Document()["PreviewPrepareLayout"]!.GetValue<bool>() && Document()["Characters"]!["EXTERNAL"] != null,
    "更新预览开关不会清空角色点位");
document = Document();
document["Characters"]!["LEGACY"]!["X"] = 6000;
Write(document);
Reload();
Check(LobbyPortraitCropPreferences.Read("LEGACY").X == 6000, "重新进入房间读取另一模组保存的新位置");

var beforeFailure = File.ReadAllText(CropPath());
using (File.Open(CropPath(), FileMode.Open, FileAccess.Read, FileShare.Read))
    LobbyPortraitCropPreferences.Save("FAILED", new(3000, 4000, 17000));
Check(File.ReadAllText(CropPath()) == beforeFailure, "原子替换失败时原文件保持不变");
Check(LobbyPortraitCropPreferences.Read("FAILED") == new LobbyPortraitCrop(3000, 4000, 17000),
    "写入失败仍保留本机最终预览");
Check(!Directory.EnumerateFiles(Path.GetDirectoryName(CropPath())!, "*.tmp").Any(), "失败后清理临时文件");
LobbyPortraitCropPreferences.Save("AFTER_FAILURE", new(5000, 5500, 18000));
Check(Document()["Characters"]!["FAILED"]!["X"]!.GetValue<int>() == 3000, "后续成功写入补存待保存编辑");

var validJson = File.ReadAllText(CropPath());
const string brokenJson = "{broken-json";
File.WriteAllText(CropPath(), brokenJson);
Reload();
LobbyPortraitCropPreferences.Save("BROKEN", new(5100, 5600, 19000));
Check(File.ReadAllText(CropPath()) == brokenJson, "损坏文件不会被默认值覆盖");
Check(LobbyPortraitCropPreferences.Read("BROKEN").X == 5100, "损坏文件期间保留内存编辑");
File.WriteAllText(CropPath(), validJson);
LobbyPortraitCropPreferences.SavePreviewPrepareLayout(true);
Check(Document()["Characters"]!["BROKEN"]!["X"]!.GetValue<int>() == 5100, "修复文件后可继续保存最终编辑");

ProfileManager.AccountRoot = Path.Combine(root, "account-two");
Check(LobbyPortraitCropPreferences.Read("LEGACY") == LobbyPortraitCrop.Default, "切换账号不沿用上一账号缓存");
Check(!File.Exists(CropPath()), "读取缺失偏好不创建文件");
LobbyPortraitCropPreferences.Save("SECOND", new(100, 200, 10000));
Check(Document()["Characters"]!["SECOND"] != null && Document()["Characters"]!["LEGACY"] == null,
    "新账号只保存本账号点位");
var secondAccountPath = CropPath();
var secondAccountJson = File.ReadAllText(secondAccountPath);
ProfileManager.AccountRoot = "\0";
LobbyPortraitCropPreferences.Save("UNRESOLVED_ACCOUNT", new(700, 800, 11000));
LobbyPortraitCropPreferences.SavePreviewPrepareLayout(true);
Check(File.ReadAllText(secondAccountPath) == secondAccountJson, "账号路径解析失败时不会写入上一账号");
ProfileManager.AccountRoot = Path.Combine(root, "account-one");
Check(LobbyPortraitCropPreferences.Read("LEGACY").X == 6000, "切回账号重新读取原有点位");
Console.WriteLine($"PASS {checks} focused persistence checks. Evidence: {root}");
