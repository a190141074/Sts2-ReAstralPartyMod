# 星引擎原版 UI 资源与布局取证

当任务涉及星引擎／Astral Party 的准备房间、角色选择、背景调整、图标、FairyGUI 组件或交互参考时，先查询现有 APMM 资产维护库，再决定是否需要重新提取或找外部素材。本机入口是 `D:\MOD\APMM-next\APMM-asset-tools`；换机器时先从 APMM Next 的 `AGENTS.md` 与资产工具 `README.md` 确认实际位置和工具版本。

## 入口与能力

先查看 APMM 资产工具的 `AGENTS.md`、`README.md` 和本任务涉及的归档说明。用只读的 `help` 与 `doctor` 确认可用能力、基础解析器和历史归档状态：

```powershell
node D:/MOD/APMM-next/APMM-asset-tools/apmm-assets.mjs help
node D:/MOD/APMM-next/APMM-asset-tools/apmm-assets.mjs doctor
```

- 用 `lookup <资源名或ID>` 查中文名、纹理、FairyGUI 组件和代码成员；旧路径、别名或旧摘要用 `history`。先读返回的文件路径、快照、JSON Pointer 与 `sourceStatus`，不要把旧候选当成本次版本的已验证来源。
- 原版局内 UI 用 `ui inventory`／`ui export` 查看原包、图集和静态布局；动态场景用 `ui scenes` 发现、`ui scene <场景ID>` 导出单个场景。传入从当前配置或用户确认来源取得的真实游戏目录。
- 已有 FairyGUI 原包要还原工程时用 `layout restore --input <原包输入目录> --output <B盘新目录>`；不要自行重写 FGUI 字节解析或先去网上找重复素材。
- 已有索引无法定位某张图时，才按 APMM 插件协议使用 `assets scan` 发现，再用 `extract-selection` 精确提取；配置 ID、简中名称和纹理关联使用 `catalog extract`、`catalog inspect`。

新生成目录使用 `B:/APMM-next-work/asset-tools/...` 下的唯一新路径；历史 `archive/`、游戏安装目录及工具包只读，不覆盖既有快照或报告。每个结论保留实际来源路径、快照标识和内容摘要。

## 从布局到行为

还原场景可以回答控件名称、层级、尺寸、锚点、图集区域和相对位置；不能单独证明回调、状态保存、取消语义或联机同步。用组件 ID／代码成员查询定位候选类型后，再核对当前运行时程序集、原版代码或可用反编译结果中的实际回调链和生命周期。静态 FGUI 与当前游戏版本不一致时，先报告来源差异，不把猜测当作复刻依据。

复用“调整背景”流程时，逐项确认原版进入／退出编辑、拖动、滚轮或触控缩放、重置、取消恢复、确认保存和节点销毁时的语义；只借用已证实且适合本 Mod 的交互规则，不把原版单机本地设置误当作大厅权威状态。准备房间展示取景仍须遵守本技能的联机规则：本机编辑预览与房间同步数据分开，确认后的取景按现有权威链路同步，不能由展示刷新推进玩法状态或 RNG。

当原图、图标或图集切片已经在 APMM 索引／原包中时，优先定位并复用该来源；按图集坐标精确裁切并对照原始像素核验。只有索引和受控归档都没有目标资源，才继续扩大搜索范围。
