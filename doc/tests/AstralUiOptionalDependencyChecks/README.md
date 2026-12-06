# AstralUI 可选依赖检查

检查真实构建产物，而非重新编译带桩的生产类型。每个游戏目标分别传入匹配的游戏依赖目录。所有构建及日志输出保留在 B 盘。

```powershell
dotnet build doc/tests/AstralUiOptionalDependencyChecks/AstralUiOptionalDependencyChecks.csproj `
  -p:BaseIntermediateOutputPath="B:/Documents/re-astral-party-mod - beta/_build_out/optional-ritsulib/checker-obj/" `
  -p:OutputPath="B:/Documents/re-astral-party-mod - beta/_build_out/optional-ritsulib/checker-bin/"

dotnet _build_out/optional-ritsulib/checker-bin/AstralUiOptionalDependencyChecks.dll `
  <AstralUI.dll> <当前目标的游戏依赖目录> <GodotSharp目录> `
  --adapter <AstralUI.RitsuLib.dll>
```

隔离 AssemblyLoadContext 拒绝任何 STS2-RitsuLib 程序集，验证核心引用表、GetTypes、全部类型签名、原生初始化入口与真实 Normalize 本机取景逻辑。可选 adapter 使用元数据检查独立程序集身份、RitsuLib 引用及 Sidecar 实现，不在无前置上下文中加载。

此检查不启动游戏。准备房间挂载、关闭、无前置本机显示和真实双人取景同步仍需游戏证据，不能由类型扫描推断通过。
