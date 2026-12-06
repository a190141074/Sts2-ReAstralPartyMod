// 用途：直接运行生产共存门和挂载补丁，计数替身只标记越过门后发生的节点、偏好及会话副作用。
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using ReAstralPartyMod.ReAstralPartyCardCode.Patches;
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;
using STS2RitsuLib.Compat;

var checks = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
    checks++;
    Console.WriteLine("PASS " + label);
}
void Select(string owner, string hostState)
{
    ReAstralPartyMod.MainFile.ModId = owner;
    RitsuModManager.HostState = hostState;
    Effects.Reset();
}

Select("AstralUI", "Loaded");
var coexist = new NCharacterSelectScreen();
LobbyCharacterSelectAttachPatch.Postfix(coexist);
LobbyCharacterSelectRefreshPatch.Postfix(coexist);
LobbyCharacterSelectCleanupPatch.Prefix(coexist);
Check(Effects.Constructed == 0 && coexist.ChildCount == 0, "共存时独立模组不构造或挂载 UI");
Check(Effects.PreferenceIo == 0 && Effects.Sessions == 0 && Effects.Refreshes == 0, "共存让位不访问偏好或建立同步会话");
Check(RitsuModManager.LastRequestedId == "ReAstralPartyMod", "共存检查使用实际宿主 Mod ID");

foreach (var state in new[] { "Missing", "Disabled", "Failed", "DisabledDuplicate" })
{
    Select("AstralUI", state);
    var screen = new NCharacterSelectScreen();
    LobbyCharacterSelectAttachPatch.Postfix(screen);
    Check(Effects.Constructed == 1 && screen.ChildCount == 1 && Effects.Sessions == 1, $"宿主 {state} 时独立模组可接管");
    LobbyCharacterSelectRefreshPatch.Postfix(screen);
    Check(Effects.Constructed == 1 && Effects.Refreshes == 1, $"宿主 {state} 时重复刷新不重复挂载");
    LobbyCharacterSelectCleanupPatch.Prefix(screen);
    Check(Effects.Sessions == 0 && Effects.Cleanups == 1, $"宿主 {state} 时退出释放当前会话");
}

Select("AstralUI", "Loaded");
Check(!LobbyCharacterRuntime.ShouldAttach, "宿主先加载时独立模组让位");
RitsuModManager.HostState = "Failed";
Check(LobbyCharacterRuntime.ShouldAttach, "后续重新判断失败状态，不缓存初始化结果");
RitsuModManager.HostState = "Loaded";
Check(!LobbyCharacterRuntime.ShouldAttach, "后续重新判断成功状态，不缓存先前失败");

Select("AstralUI", "Missing");
Check(LobbyCharacterRuntime.ShouldAttach, "独立模组先检查时允许接管");
RitsuModManager.HostState = "Loaded";
var lateHost = new NCharacterSelectScreen();
LobbyCharacterSelectRefreshPatch.Postfix(lateHost);
Check(lateHost.ChildCount == 0 && Effects.PreferenceIo == 0 && Effects.Sessions == 0, "宿主后加载时下一次页面检查立即让位");

foreach (var state in new[] { "Missing", "Loaded", "Failed" })
{
    Select("ReAstralPartyMod", state);
    var screen = new NCharacterSelectScreen();
    LobbyCharacterSelectRefreshPatch.Postfix(screen);
    Check(screen.ChildCount == 1 && Effects.Constructed == 1 && Effects.Sessions == 1, $"原模组 {state} 状态始终保留自己 UI");
}

Select("AstralUI", "Missing");
var invalid = new NCharacterSelectScreen { Valid = false };
LobbyCharacterSelectAttachPatch.Postfix(invalid);
LobbyCharacterSelectRefreshPatch.Postfix(invalid);
LobbyCharacterSelectCleanupPatch.Prefix(invalid);
Check(Effects.Constructed == 0 && invalid.QueryCount == 0, "已释放页面不查询节点或建立副作用");
Console.WriteLine($"ASTRAL_UI_COEXIST_CHECKS_OK checks={checks}");

internal static class Effects
{
    internal static int Constructed, PreferenceIo, Sessions, Refreshes, Cleanups;
    internal static void Reset() => Constructed = PreferenceIo = Sessions = Refreshes = Cleanups = 0;
}

namespace ReAstralPartyMod
{
    internal static class MainFile { internal static string ModId = "AstralUI"; }
}
namespace STS2RitsuLib.Compat
{
    internal static class RitsuModManager
    {
        internal static string HostState = "Missing";
        internal static string? LastRequestedId;
        public static bool IsModLoaded(string id) { LastRequestedId = id; return HostState == "Loaded"; }
    }
}
namespace Godot
{
    public class GodotObject
    {
        public bool Valid = true;
        public static bool IsInstanceValid(GodotObject? value) => value?.Valid == true;
    }
    public class Control : GodotObject
    {
        private readonly Dictionary<string, Control> _children = [];
        public string Name = "";
        public int ChildCount => _children.Count;
        public int QueryCount;
        public void AddChild(Control control) => _children.Add(control.Name, control);
        public T? GetNodeOrNull<T>(string name) where T : Control { QueryCount++; return _children.GetValueOrDefault(name) as T; }
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect
{
    public class NCharacterSelectScreen : Godot.Control { }
}
namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect
{
    internal sealed class LobbyCharacterSelectView : Godot.Control
    {
        internal const string NodeName = "Test_LobbyView";
        internal LobbyCharacterSelectView() => Effects.Constructed++;
        internal void Attach(NCharacterSelectScreen screen) { Effects.PreferenceIo++; Effects.Sessions++; }
        internal void Refresh() => Effects.Refreshes++;
        internal void EndLobby() { Effects.Cleanups++; Effects.Sessions--; }
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo? DeclaredMethod(Type type, string name, Type[]? parameters = null) => null;
    }
}
namespace STS2RitsuLib.Patching.Builders
{
    public class DynamicPatchBuilder
    {
        public static System.Reflection.MethodInfo? FromMethod(Type type, string name) => null;
        public void Add(System.Reflection.MethodInfo? method, System.Reflection.MethodInfo? prefix = null,
            System.Reflection.MethodInfo? postfix = null, bool isCritical = false, string? description = null, string? patchId = null) { }
    }
}
