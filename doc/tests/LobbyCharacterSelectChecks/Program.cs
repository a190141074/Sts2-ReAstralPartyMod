// 用途：验证选角窗口的纵向布局、人像裁剪和拖动防误选，不替代原生场景和联机实机检查。
using ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;
using ReAstralPartyMod.ReAstralPartyCardCode.Settings;

var checks = 0;
void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
    checks++;
}
void Near(float value, float expected, string name) => Check(Math.Abs(value - expected) < 0.01f, name);

try
{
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
