// 用途：在原生持久化字段网络读写之前确认最终编号表有效，防止继续传输截断或已变更的编号。
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Patching.Models;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Patches;

public sealed class SavedPropertyNetworkEncodingGuardPatch : IPatchMethod
{
    public static string PatchId => "saved_property_network_encoding_guard";
    public static bool IsCritical => true;
    public static string Description => "Validate frozen saved-property IDs before native network encoding";
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(SavedProperties), nameof(SavedProperties.Serialize), [typeof(PacketWriter)]),
        new(typeof(SavedProperties), nameof(SavedProperties.Deserialize), [typeof(PacketReader)])
    ];

    /// <summary>沿用原生序列化格式；异常在读写任何字段之前传播，不能以错误编号继续当前流程。</summary>
    public static void Prefix() => SavedPropertyCacheBootstrap.EnsureNetworkEncodingReady();
}
