// 用途：通过原生产协议轮次验证完整地块快照、重复包、错误发送方和重连重试。
using ReAstralPartyMod.ReAstralPartyCardCode.Online;

internal static class PlatformSyncChecks
{
    internal static int Run(string json)
    {
        var checks = 0;
        void Check(bool value) { if (!value) throw new Exception("地块同步屏障断言失败。"); checks++; }
        var packets = new Queue<(ulong From, ulong To, AstralRelicStoreSyncPacket Packet)>();
        var scope = new AstralRelicStoreSyncScope("seed", 0, 1, 1, AstralRelicStoreSyncPhase.MapReady, -1, -1);
        var state = new AstralRelicStoreSyncState(false, [], [], json);
        var host = new AstralRelicStoreSyncRound(true, 101, scope, 7, [202, 303], state,
            (peer, packet) => packets.Enqueue((101, peer, packet)), _ => throw new Exception("房主不应再次应用自己的快照。"));
        var applied = 0;
        var clients = new Dictionary<ulong, AstralRelicStoreSyncRound>();
        foreach (var id in new ulong[] { 202, 303 })
            clients[id] = new(false, 101, scope, 0, [], null,
                (peer, packet) => packets.Enqueue((id, peer, packet)), snapshot => { Check(snapshot.PlatformsJson == json); applied++; });
        clients[202].Receive(new(AstralRelicStoreSyncKind.Snapshot, scope, 7, state), 999);
        Check(applied == 0);
        host.Retry(); Check(!host.Completion.IsCompleted);
        var first = packets.Dequeue();
        clients[first.To].Receive(first.Packet, first.From);
        clients[first.To].Receive(first.Packet, first.From);
        Check(applied == 1 && !clients[first.To].Completion.IsCompleted);
        void Pump()
        {
            while (packets.TryDequeue(out var next))
                if (next.To == 101) host.Receive(next.Packet, next.From);
                else clients[next.To].Receive(next.Packet, next.From);
        }
        Pump();
        Check(applied == 2 && host.Completion.IsCompletedSuccessfully && clients.Values.All(client => client.Completion.IsCompletedSuccessfully));
        // 模拟客户端漏掉首次发送后重新请求；已完成的主机仍须重发同一冻结结果及放行。
        var lateApplied = 0;
        clients[202] = new(false, 101, scope, 0, [], null, (peer, packet) => packets.Enqueue((202, peer, packet)),
            snapshot => { Check(snapshot.PlatformsJson == json); lateApplied++; });
        clients[202].Retry(); Pump();
        Check(lateApplied == 1 && clients[202].Completion.IsCompletedSuccessfully);
        return checks;
    }
}
