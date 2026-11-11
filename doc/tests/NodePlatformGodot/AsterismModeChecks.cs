// 用途：调用生产生成入口验证三档地图、交叉去重和保存恢复；不连接真实联机房间。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using ReAstralPartyMod.ReAstralPartyCardCode.MapPlatforms;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

public partial class Harness
{
    private void CheckAsterismModes()
    {
        foreach (var mode in Enum.GetValues<AsterismMode>())
        foreach (var width in new[] { 1, 2, 5 })
        for (var seed = 0; seed < 6; seed++)
        {
            var service = new NetSingleplayerGameService();
            var run = RunState.CreateForNewRun([Player.CreateForNewRun<Ironclad>(UnlockState.all, service.NetId)],
                [ModelDb.Act<Overgrowth>().ToMutable()], [], GameMode.Standard, 0, "ASTERISM_MODE_" + seed);
            typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(RunManager.Instance, null);
            RunManager.Instance.SetUpTest(run, service);
            run.Map = new AsterismModesCheckMap(width);
            _settings.Set(run, new ReAstralPartyRunSettingsSnapshot { EnableAsterism = true, AsterismMode = mode });
            var counters = JsonSerializer.Serialize(run.Rng);
            var layout = NodePlatformState.Scope(run);
            BaseCall("NodePlatformGeneration", "Prepare", run);
            var data = NodePlatformState.Get(run);
            Check(data.PreparedMaps.Contains(NodePlatformRunData.PreparedKey(layout, 0)), "三档都有完成记录");
            Check(data.Routes.Count == (mode == AsterismMode.Max ? 0 : mode == AsterismMode.Plus && width > 1 ? 2 : 1), "路线数正确且单路地图退回一条");
            if (data.Routes.Count == 2)
                Check(!data.Routes[0].Nodes.SequenceEqual(data.Routes[1].Nodes), "Plus路线不完全相同");
            var covered = mode == AsterismMode.Max
                ? run.Map.GetAllMapPoints().Select(point => point.coord)
                : data.Routes.SelectMany(route => route.Nodes).Select(address => new MapCoord(address.Col, address.Row));
            var expected = covered.Distinct().Where(coord => !NodePlatformCompatibility.IsProtectedPoint(run, run.Map.GetPoint(coord)!)).ToHashSet();
            Check(data.Platforms.Count == expected.Count && data.Platforms.Select(placement => new MapCoord(placement.Address.Col, placement.Address.Row)).ToHashSet().SetEquals(expected), "三档覆盖范围及交叉节点去重");
            foreach (var route in data.Routes)
                for (var index = 1; index < route.Nodes.Count; index++)
                    Check(run.Map.GetPoint(new(route.Nodes[index - 1].Col, route.Nodes[index - 1].Row))!.Children
                        .Any(child => child.coord == new MapCoord(route.Nodes[index].Col, route.Nodes[index].Row)), "两条路线都沿原连线");
            foreach (var placement in data.Platforms)
            {
                var point = run.Map.GetPoint(new(placement.Address.Col, placement.Address.Row))!;
                var definition = (BasePlatformDefinition)NodePlatformRegistry.Find(placement.PlatformId)!;
                Check(definition.AllowsPoint(point.PointType) && !NodePlatformCompatibility.IsProtectedPoint(run, point), "保留房间限制及特殊节点保护");
                if (definition.Kind is BasePlatformKind.Hospital or BasePlatformKind.Gift or BasePlatformKind.CheckPoint)
                    Check(!point.Children.Any(child => data.Platforms.Any(other => other.Address.Col == child.coord.col
                        && other.Address.Row == child.coord.row && other.PlatformId == placement.PlatformId)), "三类硬限制不直接相邻");
            }
            foreach (var kind in new[] { BasePlatformKind.Hospital, BasePlatformKind.Gift, BasePlatformKind.CheckPoint })
                Check(data.Platforms.Count(placement => ((BasePlatformDefinition)NodePlatformRegistry.Find(placement.PlatformId)!).Kind == kind) <= 2,
                    "实际地图三类硬上限各为2个");
            var snapshot = JsonSerializer.Serialize(data);
            BaseCall("NodePlatformGeneration", "Prepare", run);
            run.Map = new SavedActMap(SerializableActMap.FromActMap(run.Map));
            NodePlatformState.RestoreMap(run);
            BaseCall("NodePlatformGeneration", "Prepare", run);
            Check(snapshot == JsonSerializer.Serialize(NodePlatformState.Get(run)) && layout == NodePlatformState.Scope(run), "三档重复准备及读档不重新生成");
            Check(counters == JsonSerializer.Serialize(run.Rng), "三档均不推进玩法随机流");
        }
        var old = new NodePlatformRunData { Routes = [new("old", 0, [new("old", 0, 0, 0)]), new("old", 0, [])] };
        var oldJson = JsonNode.Parse(JsonSerializer.Serialize(old))!.AsObject(); oldJson.Remove("PreparedMaps");
        var migration = Activator.CreateInstance(typeof(NodePlatformState).GetNestedType("PreparedMapsMigration", BindingFlags.NonPublic)!, true)!;
        Check((bool)migration.GetType().GetMethod("Migrate")!.Invoke(migration, [oldJson])!, "旧地块存档迁移成功");
        var migrated = JsonSerializer.Deserialize<NodePlatformRunData>(oldJson.ToJsonString())!;
        Check(migrated.PreparedMaps.SetEquals(["old/0"]) && migrated.Routes.Count == 2, "旧路线去重迁移完成记录且保留原数据");
        Check(JsonSerializer.Deserialize<ReAstralPartyRunSettingsSnapshot>("{}")!.AsterismMode == AsterismMode.Standard,
            "旧局缺少档位时默认Standard");
        Check(ReAstralPartyModSettingsManager.NormalizeAsterismMode((AsterismMode)99) == AsterismMode.Standard, "无效档位使用固定默认值");
    }
}

internal sealed class AsterismModesCheckMap : ActMap
{
    protected override MapPoint?[,] Grid { get; }
    public override MapPoint StartingMapPoint { get; } = new(0, -1) { PointType = MapPointType.Ancient };
    public override MapPoint BossMapPoint { get; } = new(0, 9) { PointType = MapPointType.Boss };
    internal AsterismModesCheckMap(int width)
    {
        Grid = new MapPoint?[width, 9];
        for (var row = 0; row < 9; row++)
            for (var col = 0; col < width; col++)
                Grid[col, row] = new(col, row) { PointType = row switch
                {
                    1 => MapPointType.Shop, 2 or 8 => MapPointType.RestSite, 3 => MapPointType.Unknown,
                    4 when col == width - 1 => MapPointType.Ancient, 6 => MapPointType.Elite, _ => MapPointType.Monster
                }};
        for (var col = 0; col < width; col++)
        {
            StartingMapPoint.AddChildPoint(Grid[col, 0]!);
            Grid[col, 8]!.AddChildPoint(BossMapPoint);
            for (var row = 1; row < 9; row++)
                for (var next = 0; next < width; next++) Grid[col, row - 1]!.AddChildPoint(Grid[next, row]!);
        }
    }
}
