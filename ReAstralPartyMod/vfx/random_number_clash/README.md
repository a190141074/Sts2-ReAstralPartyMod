# 单方卡牌拼点资源

来源为 `D:/MOD/APMM-anima/assets/ui-clash` 与 `godot/existing/battle-clash-godot-20261204/project-04` 的已归档 Fight_Com_Point。原归档只读，复制项的 SHA256、来源相对路径和数字字形坐标见 SOURCE.json。

point.tscn 根为 Node2D，Targets 位于 (0,0)，保留 18 个原 targetId、分组、初始控制页显隐及几何属性。所有图像使用原始 PNG 外部资源，未重编码；clash_library.res 与 visual.gd 保留归档原始字节。原生三动画为 PointChange、MaxPoint、ShowDiceEffect，路径依赖由隔离 Godot 检查。

Targets/n32_valm/Movie 是 90×90 TextureRect，供展示代码替换六帧；源 aMovie_Dice 的 swing=true、interval=33ms、repeatDelay=33ms 记录在 SOURCE.json。Targets/n38_org7/n51_a90c 保留原数字容器，由 C# 创建数字子节点。

digits/digit_0.tres 至 digit_9.tres 是原 hp02_TMP alpha SDF 图集的 AtlasTexture，Unicode 经 m_CharacterTable 关联 m_GlyphTable；按原 m_AtlasPadding 保留 9 像素距离场边距，并将 Unity 底部原点换成 Godot 顶部原点。原图 RGB 恒为零，只有 alpha 保存距离场，因此配合 digits/sdf.gdshader 使用，白字、黑轮廓、透明背景。TextureRect 先设置 ExpandMode.IgnoreSize，再用 KeepCentered 保持所有字形相同的图集像素比例；不得让窄字形单独放大以填满显示框。

默认 Show 使用用户确认的 0.6.189 通用正常拼点：双 AnimationPlayer 分别采样原效果及数字弹跳，完整展示为 1.65 秒。普通卡牌不按伤害结果自动启用特殊效果，位置上移及统一字号保留。

特殊拼点保留在显式 ShowSpecial 入口，使用 timelines.json 与 RandomNumberClashNativeAnimation 直接采样原始动作。数据保留 PointChange 的 5 条、MaxPoint 的 18 条及 ShowDiceEffect 的 48 条原动作；自定义贝塞尔、显隐、局部稳定抖动、请求尺寸与枢轴补偿也保留备用。该入口中 ShowDiceEffect 按原 1 秒播放，完整展示 2.04 秒；无限往返只采样到同条时间线最后有限端点。MaxPoint 只能在调用方显式调用特殊入口并提供范围上限时选择，普通出牌不会调用。

audio/point_change.wav 与 audio/max_point.wav 分别由归档 509 Role_Common_Fight_Dice、510 Role_Common_Fight_DiceMax 的真实 Wwise Vorbis 媒体解码为 PCM WAV，保留采样率及声道；来源、原件与输出 SHA256 见 SOURCE.json 的 runtimeAdaptation。正常入口始终使用普通声音，最大声音保留给显式特殊入口。每次揭示只播放一条提示，两个数位不重复叠加。Godot AudioStreamPlayer 使用游戏原生 SFX 总线，继承音效、主音量及失焦静音；生命周期跟随完整展示。

源归档的 candidate-partial 标签、原 gaps 与跨版本音频候选边界保留作为历史来源，不能改写成原版 FairyGUI/Wwise 完整运行还原证明。本适配覆盖有限本机出牌展示；无限尾段的原调度、源 Wwise 未解释的混音参数及正式游戏、双人行为仍需分别验证。
