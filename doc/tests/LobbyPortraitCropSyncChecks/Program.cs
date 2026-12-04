// 用途：以模拟联机传输验证人像取景的房主权威、重试及页面重建隔离。
using System.Reflection;
using System.Text.Json;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

internal static class Program
{
    private static int _checks;
    private static readonly Dictionary<ulong, FakeNet> Nets = [];
    private static readonly Queue<(ulong Sender, ulong Recipient, LobbyPortraitCropMessage Message)> Queue = [];
    private static readonly List<(ulong Sender, LobbyPortraitCropMessage Message)> Sent = [];
    private static void Check(bool state, string label)
    { if (!state) throw new Exception(label); _checks++; Console.WriteLine("PASS " + label); }
    private static void Pump()
    { while (Queue.TryDequeue(out var item)) if (Nets.TryGetValue(item.Recipient, out var net)) net.Inject(item.Message, item.Sender); }
    private static void Frames(params LobbyPortraitCropSync[] syncs)
    { for (var frame = 0; frame < 35; frame++) { foreach (var sync in syncs) sync.Tick(0.1); Pump(); } }
    private static StartRunLobby Lobby(FakeNet net) => new(net, new()
    { new(1, "A"), new(2, "B"), new(3, "C") });
    public static void Main()
    {
        Check(new LobbyPortraitCrop(-1, 12000, 1).Normalize() == new LobbyPortraitCrop(0, 10000, 3333), "整数范围归一化");
        var profileDirectory = Path.Combine(Directory.GetCurrentDirectory(), "_build_out", "test-artifacts",
            "lobby-character-select", "profiles", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profileDirectory);
        File.WriteAllText(Path.Combine(profileDirectory, "character.json"),
            "{\"characters\":{\"LEGACY\":{\"offset\":{\"x\":96,\"y\":-54}}}}");
        File.WriteAllText(Path.Combine(profileDirectory, "astral_character.json"),
            "{\"characters\":{\"C\":{\"backgrounds\":{\"res://C.tscn\":{\"offset\":{\"x\":96,\"y\":-54},\"zoom\":1.25}}}}}");
        var disabledDirectory = Path.Combine(profileDirectory, "disabled-duplicate");
        Directory.CreateDirectory(disabledDirectory);
        File.WriteAllText(Path.Combine(disabledDirectory, "astral_character.json"), "{\"characters\":{\"C\":{\"zoom\":3}}}");
        MegaCrit.Sts2.Core.Modding.ModManager.Mods.Add(new()
            { path = disabledDirectory, state = MegaCrit.Sts2.Core.Modding.ModLoadState.DisabledDuplicate });
        MegaCrit.Sts2.Core.Modding.ModManager.Mods.Add(new()
            { path = profileDirectory, state = MegaCrit.Sts2.Core.Modding.ModLoadState.Loaded });
        Check(LobbyPortraitCropProfile.Read("C", "res://C.tscn") == new LobbyPortraitCrop(8833, 4500, 12500),
            "从已加载 Mod 根目录的 astral_character.json 读取默认位置与缩放");
        Check(LobbyPortraitCropProfile.Read("LEGACY") == LobbyPortraitCrop.Default,
            "不读取通用 character.json，避免其他 Mod 同名配置冲突");
        LobbyPortraitCropPreferences.Save("B", new(1800, 2900, 14000));
        Check(LobbyPortraitCropPreferences.Read("B") == new LobbyPortraitCrop(1800, 2900, 14000), "本地角色字典读写");
        var json = JsonSerializer.Serialize(new LobbyPortraitCropPreferenceData { Characters = new() { ["B"] = new(1, 2, 30000) } });
        Check(JsonSerializer.Deserialize<LobbyPortraitCropPreferenceData>(json)!.Characters["B"] == new LobbyPortraitCrop(1, 2, 30000), "偏好JSON正反序列化");
        var previewProperty = typeof(LobbyPortraitCropPreferenceData).GetProperty("PreviewPrepareLayout");
        Check(previewProperty != null, "准备总览预览偏好可持久化");
        var previewPreference = new LobbyPortraitCropPreferenceData();
        previewProperty!.SetValue(previewPreference, true);
        var previewJson = JsonSerializer.Serialize(previewPreference);
        Check(previewProperty.GetValue(JsonSerializer.Deserialize<LobbyPortraitCropPreferenceData>(previewJson)!) is true,
            "重开角色选择页后恢复准备总览预览偏好");
        STS2RitsuLib.FakeStore.FailSave = true;
        LobbyPortraitCropPreferences.Save("D", new(9000, 100, 11000));
        Check(LobbyPortraitCropPreferences.Read("D") == new LobbyPortraitCrop(9000, 100, 11000), "写盘失败保留内存最终值");
        STS2RitsuLib.FakeStore.FailSave = false;
        LobbyPortraitCropPreferences.Save("D", new(9000, 100, 11000));
        var warnings = ReAstralPartyMod.MainFile.Logger.Warnings;
        STS2RitsuLib.FakeStore.SilentFailure = true; LobbyPortraitCropPreferences.Save("Z", new(44, 55, 12000));
        Check(ReAstralPartyMod.MainFile.Logger.Warnings == warnings + 1, "底层静默写盘失败也有中文告警");
        Check(LobbyPortraitCropPreferences.Read("Z") == new LobbyPortraitCrop(44, 55, 12000), "静默写盘失败保留内存偏好");
        STS2RitsuLib.FakeStore.SilentFailure = false; LobbyPortraitCropPreferences.Save("Z", new(44, 55, 12000));
        var hn = new FakeNet(1, NetGameType.Host); var cn = new FakeNet(2, NetGameType.Client); var rn = new FakeNet(3, NetGameType.Client);
        var hl = Lobby(hn); var cl = Lobby(cn); var rl = Lobby(rn);
        using var host = new LobbyPortraitCropSync(hl); using var client = new LobbyPortraitCropSync(cl); using var remote = new LobbyPortraitCropSync(rl);
        Frames(host, client, remote);
        Check(host.Read(3, "C") == new LobbyPortraitCrop(8833, 4500, 12500) &&
            client.Read(3, "C") == host.Read(3, "C"), "背景独立作者默认值经所有者及房主链同步到其他端");
        var crop = new LobbyPortraitCrop(2300, 4100, 17000);
        Check(host.Read(2, "B") == new LobbyPortraitCrop(1800, 2900, 14000) && remote.Read(2, "B") == host.Read(2, "B"), "初始握手上送所有者偏好并转发第三端");
        var before = Sent.Count; Frames(host, client, remote);
        Check(Sent.Count == before, "无变化不重复发送");
        client.UpdateLocal("B", crop); Check(client.Read(2, "B") == crop, "本机即时预览");
        client.Flush(); Pump(); host.Tick(0.1); Pump();
        Check(host.Read(2, "B") == crop && remote.Read(2, "B") == crop, "Flush不写偏好且房主转发最终值");
        Check(LobbyPortraitCropPreferences.Read("B") != crop, "同步模块不写本地偏好");
        var proposal = Sent.Last(item => item.Sender == 2 && item.Message.Operation == LobbyPortraitCropOperation.Proposal).Message;
        var writer = new PacketWriter(); proposal.Serialize(writer); var copy = new LobbyPortraitCropMessage(); copy.Deserialize(new(writer.Data));
        Check(copy.Entries!.SequenceEqual(proposal.Entries) && copy.RoomSession == proposal.RoomSession, "消息正反序列化");
        var invalid = proposal; invalid.Entries = [new(2, "B", new(-1, 0, 10000), 9999)]; hn.Inject(invalid, 2);
        Check(host.Read(2, "B") == crop, "非法取景范围拒绝");
        invalid.Entries = [new(2, "B", new(500, 500, 10000), 9999)]; hn.Inject(invalid, 3);
        Check(host.Read(2, "B") == crop, "伪造所有者拒绝");
        invalid = proposal; invalid.Entries = [proposal.Entries[0] with { Crop = new(1, 1, 10000) }]; hn.Inject(invalid, 2);
        Check(host.Read(2, "B") == crop, "重复旧提案不覆盖新值");
        invalid = proposal; invalid.RoomSession = new string('f', 32); invalid.Entries = [new(2, "B", new(1, 1, 10000), 9999)]; hn.Inject(invalid, 2);
        Check(host.Read(2, "B") == crop, "旧房间提案拒绝");
        var snapshot = Sent.Last(item => item.Sender == 1 && item.Message.Operation == LobbyPortraitCropOperation.Snapshot).Message;
        cn.Inject(snapshot, 3); Check(client.Read(2, "B") == crop, "非房主快照拒绝");
        before = Sent.Count(item => item.Sender == 2 && item.Message.Operation == LobbyPortraitCropOperation.Proposal);
        for (var index = 0; index < 1000; index++) { client.UpdateLocal("B", new(index, 3000, 10000)); client.Tick(0.001); }
        Check(Sent.Count(item => item.Sender == 2 && item.Message.Operation == LobbyPortraitCropOperation.Proposal) - before <= 10, "一千次motion每秒不超过十次提案");
        Pump(); Frames(host, client, remote);
        cl.Players[1] = new(2, "D"); client.Tick(1); Pump(); client.Tick(0.1); Pump();
        Check(host.Read(2, "D") == LobbyPortraitCrop.Default, "提案早于本体换角时不冒改角色");
        hl.Players[1] = new(2, "D"); rl.Players[1] = new(2, "D"); Frames(host, client, remote);
        Check(host.Read(2, "D") == LobbyPortraitCropPreferences.Read("D") && remote.Read(2, "D") == host.Read(2, "D"), "换角乱序重试后收敛到新角色偏好");
        cl.Players[1] = new(2, "B"); hl.Players[1] = new(2, "B"); rl.Players[1] = new(2, "B"); Frames(host, client, remote);
        Check(client.Read(2, "B") == LobbyPortraitCropPreferences.Read("B"), "切回角色恢复该角色本地偏好");
        var lateNet = new FakeNet(4, NetGameType.Client); foreach (var lobby in new[] { hl, cl, rl }) lobby.Players.Add(new(4, "E"));
        var lateLobby = new StartRunLobby(lateNet, hl.Players.ToList()); using var late = new LobbyPortraitCropSync(lateLobby); Frames(host, client, remote, late);
        Check(late.Read(2, "B") == host.Read(2, "B") && late.Read(1, "A") == host.Read(1, "A"), "新加入请求完整当前取景");
        var staleRequest = Sent.Last(item => item.Sender == 2 && item.Message.Operation == LobbyPortraitCropOperation.Request).Message;
        client.Dispose(); cn.Inject(snapshot, 1); Check(cn.Handler == null && client.Read(2, "B") == LobbyPortraitCrop.Default, "释放解绑且忽略旧回包");
        using var reopened = new LobbyPortraitCropSync(cl); reopened.Tick(0.1); Pump(); host.Tick(0.1); Pump();
        // 模拟旧实例已排队的请求在新实例完成首轮快照后才到达房主。
        hn.Inject(staleRequest, 2); host.Tick(0.1); Pump();
        var hostCropAfterStaleRequest = new LobbyPortraitCrop(7100, 2200, 18000);
        host.UpdateLocal("A", hostCropAfterStaleRequest); host.Tick(0.1); Pump();
        Check(reopened.Read(1, "A") == hostCropAfterStaleRequest, "旧会话晚请求不应改写新会话快照路由");
        var reopenedCrop = new LobbyPortraitCrop(901, 802, 19000); reopened.UpdateLocal("B", reopenedCrop); reopened.Flush(); Pump(); Frames(host, reopened, remote, late);
        Check(host.Read(2, "B") == reopenedCrop && late.Read(2, "B") == reopenedCrop, "同一玩家重建页面后新会话可以从新序号同步");
        var retiredProposal = proposal; retiredProposal.Entries = [new(2, "B", new(333, 444, 12000), 9999)];
        hn.Inject(retiredProposal, 2); Check(host.Read(2, "B") == reopenedCrop, "同房间旧页面晚回包不能覆盖新页面最终值");
        reopened.UpdateLocal("B", new(11, 22, 10000));
        var oldConfirmation = Sent.Last(item => item.Sender == 1 && item.Message.PeerSession == Sent.Last(sent => sent.Sender == 2).Message.PeerSession).Message;
        cn.Inject(oldConfirmation, 1);
        Check(reopened.Read(2, "B") == new LobbyPortraitCrop(11, 22, 10000), "旧确认不能拉回尚未发送的本机预览");
        foreach (var lobby in new[] { hl, cl, rl, lateLobby }) lobby.Players.RemoveAll(player => player.id == 3);
        Frames(host, reopened, late); Check(host.Read(3, "C") == LobbyPortraitCrop.Default && late.Read(3, "C") == LobbyPortraitCrop.Default, "退出玩家的取景不残留到房间");
        Console.WriteLine("CROP_SYNC_PASS checks=" + _checks);
    }
    internal sealed class FakeNet : INetClientGameService
    {
        public FakeNet(ulong id, NetGameType type) { NetId = id; Type = type; Nets[id] = this; }
        public ulong NetId { get; } public NetGameType Type { get; } public bool IsConnected => true;
        public NetClient? NetClient { get; } = new() { HostNetId = 1 };
        public event Action<NetErrorInfo>? Disconnected { add { } remove { } }
        public Action<LobbyPortraitCropMessage, ulong>? Handler;
        public void Inject(LobbyPortraitCropMessage message, ulong sender) => Handler?.Invoke(message, sender);
        public void RegisterMessageHandler<T>(Action<T, ulong> handler) where T : INetMessage => Handler = (message, sender) => handler((T)(object)message, sender);
        public void UnregisterMessageHandler<T>(Action<T, ulong> handler) where T : INetMessage => Handler = null;
        public void SendMessage<T>(T message) where T : INetMessage => SendMessage(message, 1);
        public void SendMessage<T>(T message, ulong peer) where T : INetMessage { var crop = (LobbyPortraitCropMessage)(object)message; Sent.Add((NetId, crop)); Queue.Enqueue((NetId, peer, crop)); }
    }
}
namespace MegaCrit.Sts2.Core.Entities.Multiplayer { public enum NetGameType { None, Singleplayer, Host, Client, Replay } public class NetErrorInfo { } }
namespace MegaCrit.Sts2.Core.Modding { public enum ModLoadState { None, Loaded, DisabledDuplicate } public sealed class Mod { public string path = string.Empty; public ModLoadState state; } public static class ModManager { public static List<Mod> Mods { get; } = []; } }
namespace MegaCrit.Sts2.Core.Logging { public enum LogLevel { Debug } }
namespace MegaCrit.Sts2.Core.Multiplayer.Transport { public enum NetTransferMode { Reliable } }
namespace MegaCrit.Sts2.Core.Multiplayer.Serialization
{
    public interface INetMessage { } public interface IPacketSerializable { }
    public sealed class PacketWriter { public List<object> Data = []; public void WriteInt(int value) => Data.Add(value); public void WriteString(string value) => Data.Add(value); public void WriteULong(ulong value) => Data.Add(value); }
    public sealed class PacketReader(List<object> data) { private int _offset; public int ReadInt() => (int)data[_offset++]; public string ReadString() => (string)data[_offset++]; public ulong ReadULong() => (ulong)data[_offset++]; }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
    public interface INetGameService { ulong NetId { get; } bool IsConnected { get; } NetGameType Type { get; } event Action<NetErrorInfo>? Disconnected; void RegisterMessageHandler<T>(Action<T, ulong> handler) where T : INetMessage; void UnregisterMessageHandler<T>(Action<T, ulong> handler) where T : INetMessage; void SendMessage<T>(T message) where T : INetMessage; void SendMessage<T>(T message, ulong peer) where T : INetMessage; }
    public interface INetClientGameService : INetGameService { NetClient? NetClient { get; } }
    public sealed class NetClient { public ulong HostNetId { get; set; } }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game.Lobby
{
    public sealed class Character(string key) { public string Id => key; public string CharacterSelectBg => "res://" + key + ".tscn"; }
    public readonly record struct StartRunLobbyPlayer(ulong id, Character character) { public StartRunLobbyPlayer(ulong id, string character) : this(id, new Character(character)) { } }
    public sealed class StartRunLobby(INetGameService net, List<StartRunLobbyPlayer> players) { public INetGameService NetService => net; public List<StartRunLobbyPlayer> Players => players; }
}
namespace ReAstralPartyMod { internal static class MainFile { public const string ModId = "ReAstralPartyMod"; public static readonly TestLogger Logger = new(); } internal sealed class TestLogger { public int Warnings; public void Warn(string message) { Warnings++; Console.WriteLine(message); } } }
namespace Godot { public static class FileAccess { internal static string? Data; public static bool FileExists(string path) => Data != null; public static string GetFileAsString(string path) => Data ?? ""; } }
namespace STS2RitsuLib.Utils.Persistence { public enum SaveScope { Global } public static class ProfileManager { public static string GetFilePath(string file, SaveScope scope, int profile, string modId) => file; } }
namespace STS2RitsuLib
{
    public static class RitsuLibFramework { private static readonly FakeStore Store = new(); public static IDisposable BeginModDataRegistration(string id) => new Registration(); public static FakeStore GetDataStore(string id) => Store; private sealed class Registration : IDisposable { public void Dispose() { } } }
    public sealed class FakeStore { private object? _data; public static bool FailSave; public static bool SilentFailure; public void Register<T>(string key, string fileName, Utils.Persistence.SaveScope scope, bool syncToCloud, Func<T> defaultFactory, bool autoCreateIfMissing) => _data = defaultFactory(); public T Get<T>(string key) => (T)_data!; public void Save(string key) { if (FailSave) throw new IOException("测试写盘失败"); if (!SilentFailure) Godot.FileAccess.Data = JsonSerializer.Serialize(_data); } }
}
