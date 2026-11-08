# 地图卡顿修复：0.6.98

对应报告：`logs/BugReport-2026_11_09_01_35_13`。该报告加载 0.6.97，集成战略禁用，单人存档有 64 个普通节点、零建筑筹码、零地块。最新日志的 484 条错误均为启动时的外部清单扫描错误，没有局内异常刷屏。

## 原因与改动

旧版给所有普通节点附加地块显示，每帧在检查地块是否存在之前调用外部地图兼容检测。实际 0Harmony.dll 的 `AccessTools.TypeByName` 在找不到类型时枚举全部程序集类型，不缓存缺失结果。禁用集成战略时，每个节点、每帧都会重复走此路径；地图控制器还会额外查询一次。

- `AstralRelicStoreMapHelper` 按仓库既有 `Lazy` 类型发现方式缓存三个外部类型及对应方法，包括缺失结果。首次局内调用才解析；本进程的 Mod 已在进入跑局前完成加载，不实现局中热加载。临时地图、秘密节点和第二幕开场方法的返回值仍逐次读取，原有异常保护和旧版本兜底保持不变。
- `NodePlatformCompatibility` 复用缓存后的存在性查询；建造执行时仍检查当前地图、节点、数量、占用和转场，没有跳过权威校验。
- `NodePlatformVisual` 在绑定、建造通知、恢复通知和重新入树时读取唯一的 `RunSavedData` 状态。空地块节点调用 `SetProcess(false)`，没有兼容探测、资源加载或鼠标查询。只有有地块的节点执行原有悬停和动画；派生显示引用不可独立修改玩法。
- 仅在场景树内订阅 `MapChanged`，离树解除订阅、停止处理并清理提示与补间。按通知坐标过滤，建造只唤醒目标地块。保留原节点提示、地图投票、拖动确认、联机动作、存档格式、随机结算及全部玩家文案。

修改前自检落实：先读两个指定 skill 与经验账本，核对当前运行时、原生地图创建链、RitsuLib BeforeAdd／AfterAdd 绑定时序、现有延迟缓存及建造提交后的通知顺序；不再把能编译或只有地块时能显示作为空地图性能证明。本轮没有修改人格、设置、技能、效果结算或网络协议。

## 测量与验证

测试在独立 Godot 进程中执行原生产 DLL 的地块组件和地图控制器，使用真实原版与 RitsuLib 类型。普通节点数与报告相同，布局固定为 4 × 16；原生容器初始化由测试子类隔离，不是完整游戏页面。两个 DLL 使用同一夹具，构建结束后顺序运行、预热后采样 6 帧。未用这组数据推算真实游戏 FPS。

| 项目 | 0.6.97 原 DLL | 0.6.98 修复 DLL，外部接口缺失 |
| --- | ---: | ---: |
| 采样帧数 | 6 | 6 |
| 64 个地块组件的逐帧调用 | 384 | 0 |
| 预热后的兼容类型查询 | 390 | 0 |
| 地块回调累计 CPU 时间 | 17,247.34 ms | 0 ms |
| 地块回调累计线程分配量 | 6,527,701,472 字节 | 0 字节 |
| 帧间隔中位采样值 | 2,908.69 ms | 6.89 ms |

分配量为累计分配而非常驻内存；零值仅指已关闭的空地块回调，不表示整个游戏没有分配。模拟外部接口存在时，同样没有预热后的类型查询，帧间隔约 6.89 ms。原始样本、DLL 哈希和检查数量见 [performance-validation.json](../../../_build_out/test-artifacts/node-platforms/performance-checks/records/performance-validation.json)。

实际执行：

- 27 项纯逻辑检查通过：`dotnet run --project doc/tests/NodePlatformChecks/NodePlatformChecks.csproj`。
- 原有 88 项隔离引擎检查通过：`tools/CheckNodePlatforms.ps1`，覆盖真实模型、三语提示、资源、建造结算器、原生命令与数据恢复。
- 性能基线 6 项检查通过；修复版缺失接口模式 21 项、接口存在模式 25 项通过。覆盖绑定先后顺序、空节点停用、目标唤醒、地图开关、移除再添加、读档恢复、筹码数量不重复扣除和订阅释放。
- 接口存在模式用可切换返回值的动态测试程序集验证临时地图和秘密节点的实时限制，不能称为真实集成战略实测。
- `git diff --check`、技能镜像检查通过。MSBuild 实际 804 个 Compile 项包含生产显示文件，不包含 `doc` 测试源码。
- 正常 bundle 构建自动从 0.6.97 递增到 0.6.98，业务项目和 loader 均零编译警告、零编译错误；PCK 的 19 项必要资源检查通过，完整 bundle 校验通过。Godot 导出末尾仍有一条 `_EDITOR_GET` 工具错误，构建脚本容忍该导出退出码；实际 PCK 存在并由引擎资源检查成功加载，不将其描述为完全无错误的工具日志。

初次测试夹具分别缺少原生偏好初始化、误用 Godot 内存加载程序集的空 `Location` 路径、让起点坐标与普通节点重合；已在夹具中修正并重新执行。以上只影响测试环境，没有因此扩改生产代码；表格采用最终通过的测量。

日志目录：`_build_out/test-artifacts/node-platforms/`。构建为 `build-performance-fix-0.6.98.log`；原有引擎回归为 `engine-check-0.6.98.log`；三个性能模式为 `latest/map-performance-{baseline,missing,present}.log`。重跑基线使用保留的 `performance-baseline-0.6.97` 程序集目录，原 DLL 哈希与用户报告一致。

## 安装与剩余实测

完整 bundle 的 9 个文件已备份并安装到 `D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod`；源包、备份、目标包逐文件 SHA256 核对通过。根 manifest 为 0.6.98，根变体索引与实际 DLL／PCK 匹配。备份位置与全部哈希见 [performance-installation.json](../../../_build_out/test-artifacts/node-platforms/performance-checks/records/performance-installation.json)。本次修复目标为游戏 v0.107.1；0.111.0 变体维持原包内容。

安装后以游戏自身 `SlayTheSpire2.exe --headless --quit-after 5000` 启动并自动退出。`game-startup-0.6.98.log` 第 18824 行确认实际从游戏 mods 选择 v0.107.1 变体，DLL／PCK 哈希与安装记录完全相同；第 19446 行版本为 0.6.98；第 19411 行必需补丁成功，89 applied／1 个既有可选目标 ignored／0 failed；第 19474–19475 行两个地块 Hook 注册，第 19972 行自动注册 512 succeeded／0 failed，第 20602 行延后补丁 8 项成功。进程已自动退出。日志仍包含外部清单错误及无窗口退出资源警告，不宣称整个 Mod 组合无报错；该探测未进入玩家跑局。

仍需真实游戏验证：加载报告存档并打开地图，对照帧时间；真实鼠标长按、拖拽取消、快速悬停和缩放；集成战略临时地图进入／返回；双人客户端建造与投票、保存／重连、逐端数量及 checksum。此次没有真实第二客户端，隔离夹具中的两个玩家模型不构成联机实测。

## 全部受影响文件与局部树

```text
ReAstralPartyMod.json                              版本递增
ReAstralPartyCardCode/
  Utils/AstralRelicStoreMapHelper.cs                外部接口及缺失结果缓存
  MapPlatforms/NodePlatformCompatibility.cs         复用缓存存在性查询
  Screens/MapPlatforms/NodePlatformVisual.cs        状态通知刷新、按需处理、退订清理
doc/tasks/node-platforms/
  delivery.md                                     链接本次后续修复
  performance-fix.md                              本记录、验收边界和文件清单
_build_out/test-artifacts/node-platforms/          以下为本机忽略档案
  performance-checks/
    CheckNodePlatforms.ps1                        可独立复跑的本地测试入口
    source/
      Harness.cs                                  本次性能分支和既有引擎测试的快照
      ModelSetup.cs                               既有模型初始化快照
      MapPerformanceChecks.cs                     帧测量、兼容接口与生命周期断言
      PerformanceMapPoint.cs                      隔离原生节点初始化
      PerformanceMapScreen.cs                     隔离原生页面初始化
      PerformanceVisual.cs                        生产组件的回调计量
    records/
      performance-validation.json                 最终性能样本与检查结果
      performance-installation.json               安装、备份与逐文件哈希
    originals/                                    调整前的脚本与说明快照
    history/                                      九次历史运行工程及 bin/obj，516 个文件
    runs/                                         迁移后新运行的独立工程与日志
    archive-index.json                            10 项源文件复制或移动索引及哈希
    history-index.json                            历史运行文件原路径与哈希
    relocation-check.log                          迁移后的针对性复跑日志
```

## 临时测试归档纠正

此前将本轮临时性能测试误放进正式测试目录，未沿用用户要求的本地忽略方式。现已将四个新增测试源码、两份验证／安装 JSON，以及性能测试入口和 Harness 扩展归入已有忽略目录。原 `doc/tests/NodePlatformGodot/Harness.cs` 和 `tools/CheckNodePlatforms.ps1` 仅撤除本轮扩展，保持与 HEAD 一致；原有正式测试未移动或忽略。

九个临时运行目录包含工程、源码和编译产物，已逐文件核对 SHA256 后集中归档。原始脚本和记录保留快照；本地入口重新定位仓库根目录，从同目录的 `source` 读取测试源码，后续运行工程及日志写入 `runs`，不覆盖历史证据。既有日志、基线 DLL 和安装备份已位于相同的忽略档案根目录，无需再次移动。

复跑入口：`_build_out/test-artifacts/node-platforms/performance-checks/CheckNodePlatforms.ps1 -Performance missing`。本次只整理测试资料及文档，不重建生产 Mod、不递增版本、不重新安装。仍使用已安装的 0.6.98。

迁移验证：526 项原始文件哈希一致，归档时已有的 596 个文件全部命中 Git 忽略规则；随后写入的 `relocation-validation.json` 同样位于忽略目录。迁移后 21 项检查通过，入口语法及文档链接有效，正式测试目录与入口无性能夹具残留引用。主项目实际 804 个 Compile 项中临时测试为零，生产显示代码仍包含；已安装包的 9 个文件哈希未变。最终 Git 工作区只保留生产修复、版本和交付说明的变化。
