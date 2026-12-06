// 用途：验证选角窗口的纵向布局、人像裁剪和拖动防误选，不替代原生场景和联机实机检查。
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;
using MegaCrit.Sts2.Core.Multiplayer.Game;

var checks = 0;
void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
    checks++;
}
void Near(float value, float expected, string name) => Check(Math.Abs(value - expected) < 0.01f, name);

try
{
    var featureFailures = new List<string>();
    var arcAt1080 = LobbyCharacterGeometry.BottomArcBounds(1920, 1080);
    Near(arcAt1080.X, -140, "原版底部椭圆左侧保留画布外延");
    Near(arcAt1080.Y, 845, "原版底部椭圆从设计坐标 845 开始");
    Near(arcAt1080.Width, 2200, "原版底部椭圆完整宽度");
    Near(arcAt1080.Height, 426, "原版底部椭圆完整高度");
    var arcAt720 = LobbyCharacterGeometry.BottomArcBounds(1280, 720);
    Near(arcAt720.X, -140f * 2 / 3, "720p 画布下椭圆横向位置同步缩放");
    Near(arcAt720.Y, 845f * 2 / 3, "720p 画布下椭圆纵向位置同步缩放");
    Near(arcAt720.Width, 2200f * 2 / 3, "720p 画布下椭圆宽度同步缩放");
    Near(arcAt720.Height, 426f * 2 / 3, "720p 画布下椭圆高度同步缩放");
    void FeatureCheck(bool value, string name)
    {
        if (!value) featureFailures.Add(name);
    }

    FeatureCheck(LobbyCharacterGeometry.IsSingleplayerLobby(NetGameType.Singleplayer), "单人大厅启用原生单人名称显示规则");
    FeatureCheck(!LobbyCharacterGeometry.IsSingleplayerLobby(NetGameType.Host), "房主大厅保留联机名称显示规则");
    FeatureCheck(!LobbyCharacterGeometry.IsSingleplayerLobby(NetGameType.Client), "客户端大厅保留联机名称显示规则");
    var actionPositions = LobbyCharacterGeometry.ActionButtonXPositions(50f, 36f);
    FeatureCheck(actionPositions.CropX == 50f && actionPositions.PreviewX == 92f, "四向裁切图标在前，四角方框预览图标在后");
    FeatureCheck(actionPositions.ExportX == 134f, "导出入口与前两个按钮各保留独立点击间距");
    Check(featureFailures.Count == 0, string.Join("；", featureFailures));

    Check(LobbyCharacterGeometry.ShouldShowOverview(false, true, true), "未准备时可主动预览准备总览");
    Check(!LobbyCharacterGeometry.ShouldShowOverview(false, false, true), "退出预览且未准备时恢复原生选择画面");
    Check(LobbyCharacterGeometry.ShouldShowOverview(true, false, true), "原生准备状态仍自动显示准备总览");
    Check(!LobbyCharacterGeometry.ShouldShowOverview(false, true, false), "未开放预览时忽略本机预览开关");
    Check(LobbyCharacterGeometry.ShouldShowPortrait(true, true, false, true), "预览展示尚未准备的队友取景");
    Check(LobbyCharacterGeometry.ShouldShowPortrait(true, true, true, true), "预览保留已准备队友的取景");
    Check(LobbyCharacterGeometry.ShouldShowPortrait(true, true, true, false), "关闭预览后已准备队友仍展示取景");
    Check(!LobbyCharacterGeometry.ShouldShowPortrait(true, true, false, false), "关闭预览后未准备队友恢复选角占位");
    Check(!LobbyCharacterGeometry.ShouldShowPortrait(true, false, false, true), "空位或未选角色不生成预览画像");
    Check(!LobbyCharacterGeometry.ShouldShowPortrait(false, true, true, true), "退出总览时隐藏全部竖框画像");
    Check(LobbyCharacterGeometry.UseReadyHoverSkin(true, true, false), "鼠标悬停应用确认按钮悬停贴图");
    Check(LobbyCharacterGeometry.UseReadyHoverSkin(true, false, true), "手柄焦点应用确认按钮悬停贴图");
    Check(!LobbyCharacterGeometry.UseReadyHoverSkin(false, true, false), "禁用确认按钮不显示悬停状态");
    Check(!LobbyCharacterGeometry.CanBrowseDown(0, 0), "内容未溢出时隐藏向下浏览入口");
    Check(LobbyCharacterGeometry.CanBrowseDown(0, 328), "列表顶部存在后续行时显示向下浏览入口");
    Near(LobbyCharacterGeometry.NextBrowseOffset(0, 328, 164), 164, "点击向下浏览入口移动一行");
    Check(LobbyCharacterGeometry.CanBrowseDown(164, 328), "还有后续角色时继续显示向下浏览入口");
    Near(LobbyCharacterGeometry.NextBrowseOffset(164, 328, 164), 328, "最后一页滚动到内容底部并夹取偏移");
    Check(!LobbyCharacterGeometry.CanBrowseDown(328, 328), "列表底部隐藏向下浏览入口");
    Near(LobbyCharacterGeometry.NextBrowseOffset(20, 20, 164), 20, "浏览入口不能越过最大滚动范围");

    Check(LobbyPortraitCropProfile.Parse("{}", "TEST", LobbyPortraitCrop.Default) == LobbyPortraitCrop.Default,
        "缺少角色条目时保留默认取景");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"TEST\":{\"offset\":{\"x\":96,\"y\":-54},\"zoom\":1.25}}}",
        "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(8833, 4500, 12500),
        "作者默认位置与缩放倍率一起生效");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"TEST\":{\"zoom\":1.5}}}",
        "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(8333, 5000, 15000),
        "只配置缩放时保留内置中心");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"TEST\":{\"offset\":{\"x\":0.192,\"y\":-0.108},\"zoom\":1.2345}}}",
        "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(8334, 4999, 12345),
        "导出的小数偏移及倍率可精确还原整型取景");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"TEST\":{\"offset\":{\"x\":\"bad\",\"y\":null},\"zoom\":\"bad\"}}}",
        "TEST", LobbyPortraitCrop.Default) == LobbyPortraitCrop.Default,
        "非法字段回退默认值而不阻止读取角色");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"TEST\":{\"offset\":{\"x\":-192,\"y\":108}}}}",
        "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(7333, 6000, LobbyPortraitCrop.Units),
        "按原画像素偏移默认裁切中心");
    Check(LobbyPortraitCropProfile.Parse("{\"characters\":{\"test\":{\"offset\":{\"x\":192000,\"y\":-108000}}}}",
        "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(10000, 0, LobbyPortraitCrop.Units),
        "作者偏移不区分角色ID大小写且安全夹取");
    foreach (var exportedCrop in new[] { LobbyPortraitCrop.Default, new LobbyPortraitCrop(8334, 4999, 12345),
                 new LobbyPortraitCrop(0, 10000, 3333), new LobbyPortraitCrop(10000, 0, 30000) })
    {
        var exported = LobbyPortraitCropProfile.Export("AUTHOR:CHARACTER", exportedCrop);
        Check(LobbyPortraitCropProfile.Parse(exported, "AUTHOR:CHARACTER", LobbyPortraitCrop.Default) == exportedCrop,
            "作者导出文件可精确还原当前位置与缩放");
    }
    const string multipleProfiles = """
        {"characters":{"TEST":{
          "offset":{"x":96,"y":-54},"zoom":1.1,
          "default_preset":"wide",
          "presets":{"wide":{"zoom":1.25},"close":{"zoom":2}},
          "backgrounds":{
            "res://day.tscn":{"default_preset":"face","presets":{
              "face":{"offset":{"x":-192},"zoom":1.5},"wide":{"zoom":1.2}}},
            "res://night.tscn":{"offset":{"y":108},"zoom":1.75}
          }
        },"OTHER":{"zoom":2.5}}}
        """;
    Check(LobbyPortraitCropProfile.Parse(multipleProfiles, "TEST", LobbyPortraitCrop.Default) == new LobbyPortraitCrop(8833,4500,12500),
        "未指定背景时使用角色默认命名预设");
    Check(LobbyPortraitCropProfile.Parse(multipleProfiles, "TEST", LobbyPortraitCrop.Default, "res://day.tscn") == new LobbyPortraitCrop(7333,4500,15000),
        "不同背景选择各自默认预设并继承未指定的坐标");
    Check(LobbyPortraitCropProfile.Parse(multipleProfiles, "TEST", LobbyPortraitCrop.Default, "res://day.tscn", "wide") == new LobbyPortraitCrop(8833,4500,12000),
        "预留显式预设解析入口且背景局部预设优先");
    Check(LobbyPortraitCropProfile.Parse(multipleProfiles, "TEST", LobbyPortraitCrop.Default, "res://night.tscn") == new LobbyPortraitCrop(8833,6000,17500),
        "另一个背景保留独立默认位置和缩放");
    var mergedProfiles = LobbyPortraitCropProfile.Export("TEST", new(8001,4002,12345), "res://day.tscn", existingJson: multipleProfiles);
    Check(LobbyPortraitCropProfile.Parse(mergedProfiles, "TEST", LobbyPortraitCrop.Default, "res://day.tscn") == new LobbyPortraitCrop(8001,4002,12345),
        "导出更新当前背景的默认预设");
    Check(LobbyPortraitCropProfile.Parse(mergedProfiles, "TEST", LobbyPortraitCrop.Default, "res://night.tscn") == new LobbyPortraitCrop(8833,6000,17500) &&
          LobbyPortraitCropProfile.Parse(mergedProfiles, "OTHER", LobbyPortraitCrop.Default).Zoom == 25000 &&
          LobbyPortraitCropProfile.Parse(mergedProfiles, "TEST", LobbyPortraitCrop.Default, "res://day.tscn", "wide").Zoom == 12000,
        "再次导出保留其他角色、背景和命名预设");
    var exportDirectory = Path.Combine(Directory.GetCurrentDirectory(), "_build_out", "test-artifacts",
        "portrait-profile-20261205", "export-checks", Guid.NewGuid().ToString("N"));
    var exportPath = LobbyPortraitCropProfile.SaveExport(exportDirectory, "ONE", new(8001,4002,12345), "res://one.tscn");
    LobbyPortraitCropProfile.SaveExport(exportDirectory, "TWO", new(2000,3000,15000), "res://two.tscn");
    var savedExport = File.ReadAllText(exportPath);
    Check(Path.GetFileName(exportPath) == "astral_character.json" &&
          LobbyPortraitCropProfile.Parse(savedExport, "ONE", LobbyPortraitCrop.Default, "res://one.tscn") == new LobbyPortraitCrop(8001,4002,12345) &&
          LobbyPortraitCropProfile.Parse(savedExport, "TWO", LobbyPortraitCrop.Default, "res://two.tscn") == new LobbyPortraitCrop(2000,3000,15000),
        "实际文件连续导出可直接加载并保留上一次的角色配置");
    File.WriteAllText(exportPath, "{broken");
    try { LobbyPortraitCropProfile.SaveExport(exportDirectory, "ONE", LobbyPortraitCrop.Default); }
    catch (System.Text.Json.JsonException) { }
    Check(File.ReadAllText(exportPath) == "{broken", "已有文件无法解析时不覆盖作者的原始配置");

    Check(LobbyCharacterGeometry.AscensionBadge(null) == 0, "没有角色进度时显示难度零");
    Check(LobbyCharacterGeometry.AscensionBadge(-1) == 0, "异常负数进度不显示负难度");
    Check(LobbyCharacterGeometry.AscensionBadge(6) == 6, "角色角标采用该角色实际最高解锁难度");
    Check(LobbyCharacterGeometry.AscensionBadge(10) == 10, "原版难度十完整显示");
    Check(LobbyCharacterGeometry.AscensionBadge(25) == 10, "额外难度模组的高进度显示封顶十");
    var four = LobbyCharacterGeometry.SlotGrid(4, 1728, 650);
    Check(four.Columns == 4 && four.Rows == 1, "四人保留星引擎四栏");
    foreach (var count in new[] { 5, 8, 12, 16, 32 })
    {
        var grid = LobbyCharacterGeometry.SlotGrid(count, 1728, 650);
        Check(grid.Columns * grid.Rows >= count, "自适应网格容纳全部玩家");
        Check(grid.Columns > 0 && grid.Rows > 0, "自适应分栏和行数始终为正");
    }
    Check(LobbyCharacterGeometry.SlotGrid(12, 1728, 650).Rows > 1, "多人扩容不把全部玩家挤进一排");
    Check(LobbyCharacterGeometry.Columns(1680, 120, 12) == 12, "一排容纳十二个头像，不能扩展为横向列表");
    Check(LobbyCharacterGeometry.Columns(251, 120, 12) == 1, "不足两列宽度时必须换到下一行");
    Check(LobbyCharacterGeometry.Columns(252, 120, 12) == 2, "恰好容纳两列时不多换行");
    Check(LobbyCharacterGeometry.Columns(80, 120, 12) == 1, "窄窗口仍至少保留一列");
    Near(LobbyCharacterGeometry.ContentHeight(13, 12, 144, 12), 300, "第十三个头像向下排，滚动内容包含两行");
    Near(LobbyCharacterGeometry.ContentHeight(7, 12, 144, 12), 144, "原版角色少时只占一行");
    Near(LobbyCharacterGeometry.ContentHeight(0, 12, 144, 12), 0, "空列表不制造可滚动空白");

    foreach (var (width, height) in new[] { (320f, 720f), (410f, 670f), (240f, 440f) })
    {
        var frame = LobbyCharacterGeometry.Portrait(width, height);
        Check(frame.Scale > 0 && frame.X <= 0 && frame.Y <= 0, "竖框裁剪不得出现左侧或上侧空白");
        Check(frame.X + 1920 * frame.Scale >= width - 0.01f, "背景必须覆盖竖框右边缘");
        Check(frame.Y + 1080 * frame.Scale >= height - 0.01f, "背景必须覆盖竖框下边缘");
        Near((width / 2 - frame.X) / frame.Scale, 1920 * LobbyPortraitCrop.Default.X / (float)LobbyPortraitCrop.Units, "默认将原画右侧三分之一区域中心对准竖框中心");
    }

    foreach (var crop in new[] { new LobbyPortraitCrop(-10, 10050, 0), new LobbyPortraitCrop(0,0,3333),
                 new LobbyPortraitCrop(10000,10000,30000), LobbyPortraitCrop.Default })
    foreach (var (width, height) in new[] { (420f, 560f), (170f, 160f), (600f, 800f) })
    {
        var frame = LobbyCharacterGeometry.Portrait(width, height, crop);
        Check(frame.X <= 0.001f && frame.Y <= 0.001f && frame.X + 1920 * frame.Scale >= width - 0.01f &&
              frame.Y + 1080 * frame.Scale >= height - 0.01f, "全部位置和缩放均覆盖取景框且不露白");
    }
    var panStart = new LobbyPortraitCrop(7000, 5000, 20000);
    var panned = LobbyCharacterGeometry.Pan(panStart, 30, 20, 400, 600, 1920, 1080);
    Check(panned.X < panStart.X && panned.Y < panStart.Y && panned.Zoom == panStart.Zoom, "向右下拖动只移动取景中心并保留缩放");
    Check(LobbyCharacterGeometry.Portrait(400, 600, panStart).Scale <
          LobbyCharacterGeometry.Portrait(400, 600, panStart with { Zoom = 30000 }).Scale, "放大提高等比缩放且保留中心");

    var drag = new LobbyCharacterDrag();
    drag.Begin(200, 80);
    Check(!drag.Move(195, 500), "小幅手抖仍视为点击");
    Check(!drag.End(), "未超过拖动阈值允许原生点击");
    drag.Begin(200, 80);
    Check(drag.Move(170, 500), "向上拖动进入滚动状态");
    Near(drag.ScrollOffset, 110, "向上拖动三十像素向下浏览三十像素");
    Check(drag.End(), "拖动结束必须抑制本次角色点击");
    drag.Begin(100, 20);
    drag.Move(300, 500);
    Near(drag.ScrollOffset, 0, "不能拖出列表顶部");
    drag.End();
    drag.Begin(300, 480);
    drag.Move(100, 500);
    Near(drag.ScrollOffset, 500, "不能拖出列表底部");
    drag.Cancel();
    Check(!drag.End() && !drag.Move(0, 500), "窗口退出后旧手势失效");
    Console.WriteLine($"LOBBY_CHARACTER_RULES_PASS checks={checks}");
}
catch (Exception exception)
{
    Console.Error.WriteLine($"LOBBY_CHARACTER_RULES_FAIL checks={checks}: {exception.Message}");
    Environment.ExitCode = 1;
}
