// 用途：替代不可在隔离进程连接的传输接口，消息注册、投递和缓冲全部交给真实 NetMessageBus。
using System;
using System.Collections.Generic;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

/// <summary>只模拟连接属性和底层传输，不实现人格业务或重试规则。</summary>
public class NetworkDouble : DispatchProxy
{
    internal readonly NetMessageBus Bus = new(new PacketReader(), new PacketWriter());
    internal readonly List<Delegate> RegisteredCallbacks = [];
    internal readonly List<INetMessage> SentMessages = [];
    internal NetGameType Role = NetGameType.Client;
    internal bool Connected = true;
    internal NetClient Client = null!;
    internal Action<NetErrorInfo>? Disconnected;

    internal static (INetClientGameService Service, NetworkDouble Transport) Create(NetGameType role = NetGameType.Client)
    {
        var service = Create<INetClientGameService, NetworkDouble>();
        var transport = (NetworkDouble)(object)service;
        transport.Role = role;
        transport.Client = new IsolatedNetClient(Create<INetClientHandler, ClientTransportDouble>());
        return (service, transport);
    }

    /// <summary>按真实接口转发泛型消息处理器；保留旧委托供延迟回包测试。</summary>
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        args ??= [];
        switch (targetMethod!.Name)
        {
            case "get_NetId": return Role == NetGameType.Host ? 7UL : 11UL;
            case "get_IsConnected": return Connected;
            case "get_IsGameLoading": return false;
            case "get_Type": return Role;
            case "get_NetClient": return Client;
            case "add_Disconnected": Disconnected += (Action<NetErrorInfo>)args[0]!; return null;
            case "remove_Disconnected": Disconnected -= (Action<NetErrorInfo>)args[0]!; return null;
            case "RegisterMessageHandler":
            case "UnregisterMessageHandler":
                typeof(NetMessageBus).GetMethod(targetMethod.Name)!.MakeGenericMethod(targetMethod.GetGenericArguments())
                    .Invoke(Bus, args);
                if (targetMethod.Name == "RegisterMessageHandler") RegisteredCallbacks.Add((Delegate)args[0]!);
                return null;
            case "SetBufferMessages": Bus.SetBufferMessages((bool)args[0]!); return null;
            case "SendMessage": SentMessages.Add((INetMessage)args[0]!); return null;
            default:
                return targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null;
        }
    }

    internal void DisconnectNow()
    {
        Connected = false;
        Disconnected?.Invoke(default!);
    }
}

/// <summary>只提供抽象 NetClient 的连接传输实现，生产仍读取真实 NetClient 类型的房主身份。</summary>
internal sealed class IsolatedNetClient(INetClientHandler handler) : NetClient(handler)
{
    public override bool IsConnected => true;
    public override ulong NetId => 11UL;
    public override ulong HostNetId => 7UL;
    public override void Update() { }
    public override void SendMessageToHost(byte[] buffer, int length, NetTransferMode mode, int channel) { }
    public override void DisconnectFromHost(NetError error, bool force) { }
    public override string GetRawLobbyIdentifier() => "persona-entry-isolated";
}

/// <summary>为真实 NetClient 提供固定的传输身份，房主识别仍执行生产 GetHostNetId。</summary>
public class ClientTransportDouble : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Name switch
    {
        "get_IsConnected" => true,
        "get_NetId" => 11UL,
        "get_HostNetId" => 7UL,
        _ => targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null
    };
}
