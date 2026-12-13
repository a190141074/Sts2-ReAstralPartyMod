# 角色选择人像默认取景配置

角色 Mod 作者可以在 Mod 根目录（与 Mod 清单同级）的 `astral_character.json` 为一个或多个角色指定默认位置和缩放。读取位置来自本体 `ModManager.Mods` 中实际加载条目的 `mod.path`，同时适用于本地 Mod 与创意工坊安装目录；禁用、重复及加载失败的条目会跳过。此文件作为独立 JSON 随包分发，不能只打入 PCK。配置只影响准备房间的人像展示，不会改动角色模型、原生选择状态或玩法状态。不再扫描通用的 `character.json`，避免与其他 Mod 的配置冲突。

```json
{
  "characters": {
    "YOUR_CHARACTER_ID": {
      "offset": { "x": 96, "y": -54 },
      "zoom": 1.25
    }
  }
}
```

`YOUR_CHARACTER_ID` 使用角色模型的完整 ID（例如 `CHARACTER_ENTRY`）。`x` 和 `y` 是相对内置默认取景中心的像素偏移，坐标以原图 `1920×1080` 为基准；正 `x` 向右，正 `y` 向下。允许小数，导出时会保留取景刻度精度。`zoom` 是相对内置取景的倍率，省略时为 `1`；允许范围为 `0.3333～3`，同时仍保证背景覆盖取景框。上例右移 96 像素、上移 54 像素，并放大至 1.25 倍。

没有配置或没有该角色条目时使用内置默认构图。玩家手动调整并保存的本机取景优先于作者默认值；双击编辑区域会恢复该角色的作者默认值。房间同步仍由当前角色所有者提交取景，房主负责广播最终展示值。

## 在游戏中导出

在普通选角画面调整当前角色后，点击预览、取景按钮旁的门形导出图标。预览总览或准备后隐藏此入口。导出会先提交当前手势，再在本体 `getlogs` 使用的游戏用户数据目录写出 `astral_character.json`，随后自动打开文件管理器并定位文件。将该文件放进角色 Mod 根目录即可随包分发。

连续导出会合并已有文件，保留其他角色、背景、预设及未知扩展字段，只更新当前背景的默认取景。已有文件损坏或无法解析时停止导出并保留原文件。导出文件不影响正在加载的作者配置缓存；重新启动游戏后读取随 Mod 安装的默认值。

## 多背景与预设的预留结构

背景使用角色当前 `CharacterSelectBg` 的完整资源路径标识；预设使用作者定义的稳定名称。以下字段已支持解析与无损保留，目前不提供背景或预设的切换按钮，也不新增相关的选择同步协议。

```json
{
  "schema": 1,
  "characters": {
    "YOUR_CHARACTER_ID": {
      "offset": { "x": 0, "y": 0 },
      "zoom": 1,
      "default_preset": "wide",
      "presets": {
        "wide": { "zoom": 1.1 },
        "close_up": { "zoom": 1.8 }
      },
      "backgrounds": {
        "res://YourMod/backgrounds/day.tscn": {
          "default_preset": "portrait",
          "presets": {
            "portrait": { "offset": { "x": 96, "y": -54 }, "zoom": 1.25 },
            "wide": { "zoom": 1 }
          }
        },
        "res://YourMod/backgrounds/night.tscn": {
          "offset": { "x": -192, "y": 0 },
          "zoom": 1.5
        }
      }
    }
  }
}
```

解析顺序为角色通用值、角色默认预设、当前背景通用值、当前背景默认预设；后者只覆盖自己声明的分量。省略 `default_preset` 时尝试名为 `default` 的预设，没有则沿用通用值。内部解析及导出入口已接受可选的背景和预设 ID，便于以后接入切换界面；当前默认选择不会产生第二份网络权威状态。

## AstralUI 共存与玩家点位

AstralUI（星引擎风格UI）独立提供选角与准备界面；原星引擎模组完整保留同样的界面。准备房间实际进入及刷新时，若 `ReAstralPartyMod` 已成功加载，AstralUI 让位，不挂载另一套界面、不建立取景同步会话，也不访问玩家偏好；禁用、重复和加载失败的宿主条目不算成功加载。星辉、人格和拓展等玩法设置仍归原模组所有。

两边共用当前账号的 `mod_data/ReAstralPartyMod/lobby-portrait-crops.json`。星引擎通过 `ProfileManager.GetFilePath` 的全局范围及固定存储标识 `ReAstralPartyMod` 解析；AstralUI 通过同一个原生账号存储根目录追加相同路径，无需 RitsuLib。不在 `mod_data/AstralUI/` 创建第二份。`Characters` 按角色 ID 保存玩家位置与缩放，`PreviewPrepareLayout` 保存本机预览开关。它与供作者分发的 `astral_character.json` 是两份不同用途的文件。

玩家已保存的点位优先于作者默认值。只有本机编辑会写入本机文件；远端取景只用于当前房间展示。进入新大厅或账号变化时重新读取；保存前合并磁盘最新内容，只更新编辑项并保留其他角色和未知字段，再原子替换文件。损坏文件保留并告警，安装包不会覆盖玩家点位。

AstralUI 的基础界面、裁切、预览、导出及本地点位保存均可在未安装 RitsuLib 时使用。检测到 RitsuLib 成功加载时才按需载入 `AstralUI.RitsuLib.dll` 通信适配器，通过可选 Sidecar 通道 `AstralUI/lobby_portrait_crop_v1` 交换取景。核心程序集不静态引用 RitsuLib，不要求队友安装 AstralUI；双方及房主支持时沿用玩家提交、房主确认转发的同步链，缺少通道时保留本地 UI 和取景，不阻止准备或开局。原星引擎玩法模组继续依赖 RitsuLib，其安装及联机要求保持。

## 两项目同步维护

原项目的 `tools/astral-ui-sync.json` 列明受管文件：选角与准备界面代码、裁切模型和存储、取景同步、对应补丁、原始 PNG 和中文字体，以及简中、英文、日文 `lobby_character` 文案。独立项目位于 `B:\Documents\AstralModPack\astral-ui`，拥有独立构建、命名空间、资源根与 Godot UID。同步不复制 `.uid`、`.import`、Godot 缓存和构建产物，也不同步两个项目各自的启动、打包配置及 `Scripts`、`Compat` 平台适配。受管代码使用 `ASTRAL_UI_STANDALONE` 条件分支隔离独立模组的无前置路径，通信适配器单独编译共享的 `LobbyPortraitCropRitsuChannel.cs`。

在任一项目根目录运行同步工具；以下从原项目同步到独立项目，再执行只读差异检查：

```powershell
./tools/SyncAstralUI.ps1 -Source Host
./tools/SyncAstralUI.ps1 -Source Host -Check
```

从独立项目向原项目同步时使用 `-Source AstralUI`。可通过 `-HostRoot` 和 `-AstralUiRoot` 指定实际位置。修改准备界面功能后必须同步并通过检查；工具执行命名映射，固定共享存储及宿主检测标识 `ReAstralPartyMod` 保持不变。未提交的人工目标差异或已暂存差异会在写入前整批拒绝；源中已删除而目标仍存在的受管文件只报告，不自动删除。上次由工具生成且未再编辑的内容可继续同步，本机摘要记录位于被忽略的 `_build_out/astral-ui-sync/state.json`。

本项目保留 `0.111.1` 与 `0.115.0` 双目标，独立项目的目标以其自身配置为准。各目标使用匹配的真实游戏和 RitsuLib 依赖分别构建。不得用旧 DLL/PCK 复制替代新功能构建，也不得因本次只验证一个目标而删除另一个变体。构建导出、完整 bundle 安装哈希和真实游戏表现分别验收，静态检查不能证明双人联机实测通过。
