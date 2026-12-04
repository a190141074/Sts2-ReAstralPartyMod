namespace MegaCrit.Sts2.Core.Modding
{
    internal enum ModLoadState { None, Loaded, DisabledDuplicate }
    internal sealed class Mod { public string path = string.Empty; public ModLoadState state = ModLoadState.None; }
    internal static class ModManager { public static List<Mod> Mods { get; } = []; }
}

namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
    internal enum NetGameType { None, Singleplayer, Host, Client }
}

namespace ReAstralPartyMod
{
    internal static class MainFile
    {
        internal static TestLogger Logger { get; } = new();
    }

    internal sealed class TestLogger
    {
        internal void Warn(string message) { }
    }
}
