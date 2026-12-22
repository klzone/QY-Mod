# ONI / PLib Mod 惯性坑（QY-Mod）

> 仅基于本仓 `src/OniPlus/` 与 `docs/CURRENT.md` 的已落代码；动手前先核对对应黄金样例。

## 惯性坑

1. **外置盘扫描与本地引用缺失。** 严禁扫描 `/Volumes/2T游戏`；先用 `Directory.Build.props.example` 生成本机 `Directory.Build.props`，让 `GameManagedDir` 指向本地 `local-refs/Managed/`（9 个必需 DLL，均已 gitignore），否则构建会停在缺少 `Assembly-CSharp.dll` 或 `0Harmony.dll` 等引用。
2. **ILRepack 合并范围失控。** `src/OniPlus/ILRepack.targets` 只合并 `OniPlus.dll` 与 `PLib.dll`，再删除输出目录中的 `PLib.dll`/`PLib.xml`。绝不把 `0Harmony.dll`、`BlueprintsV2.dll`、Unity 或游戏程序集合入 `InputAssemblies`，否则类型重复或运行加载冲突。
3. **忽略 PLib 与 BlueprintsV2 的类型别名。** `src/OniPlus/OniPlus.csproj` 给 `BlueprintsV2` 设了 `<Aliases>BlueprintsV2</Aliases>`，需要其 API 的文件必须 `extern alias BlueprintsV2`；不要让两个程序集里的 PLib 类型进入同一全局命名空间。
4. **把 Blueprints Expanded 当稳定公共 API。** 7.9.2 的 `OnActivateTool()` 固定调用 `BlueprintSelectionScreen.ShowWindow(...)` 强制弹窗；`OnBlueprintSelected(Blueprint)` 等是内部反射。全部反射只放在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，逐项检查符号，缺失程序集或版本偏离 7.9.2 时告警并禁用/降级探针，不抛异常进游戏。
5. **探针忘记收尾。** 探针 A 激活 `UseBlueprintTool` 并直接交接后，必须用 `KScreen.Show(false)`（失败再 `Deactivate()`）关闭选择窗，并核对 `ModAssets.SelectedBlueprint` 与 `ToolActive`；失败回滚要切回 `SelectTool`，避免工具半激活。探针 B 是受管目录副本降级路径，需要重载并在 Expanded 选择窗预选后由用户点击一次。
6. **KScreen 关闭后不恢复输入与相机。** `OnActivate` 保存 `CameraController.Instance.DisableUserCameraControl` 原值并设置 `ConsumeMouseScroll=true`；`OnDeactivate`/`CloseScreen` 必须幂等恢复滚轮、相机原值并清空 EventSystem 选中对象。ESC、右上角 × 与 `Alt+O` 三条关闭路径都不能漏。
7. **协程挂在会被销毁的面板上。** 探针前先 `CloseScreen()`，随后把协程挂到 `Game.Instance.StartCoroutine(...)`（主菜单或离局时为 null，直接拒绝），并先 `yield return null` 两次，等面板完成停用/销毁、释放输入后再调用适配器；不要在 `OniPlusMainScreen` 自身启动长任务。
8. **PlayerController 按键消费守卫写错。** `PlayerController.OnKeyDown` 的 Harmony Prefix 先判 `Game.Instance == null || e == null || e.Consumed`，再用 `e.TryConsume(action.GetKAction())`，命中后触发面板并返回 `false`，其余返回 `true`；面板自己的 `OnKeyDown` 才吞掉未消费按键，避免菜单或快捷键穿透。
9. **只看构建/日志噪声或扫描范围错误。** 仅改 `src/OniPlus/` 后运行 `dotnet build src/OniPlus/OniPlus.csproj -c Release`，先 `grep -E 'error|warning'` 过滤；蓝图扫描只用 `BlueprintFileProbe` 的顶层 `*.blueprint`，跳过 `._*` 且要求 `blueprintVersion == 3`，不要递归扫用户目录或外部盘。

## What to copy（黄金样例索引表）

| 用途 | 仓库中真实文件 |
| --- | --- |
| 构建与依赖 | `src/OniPlus/OniPlus.csproj` |
| 仅合 PLib 的 ILRepack | `src/OniPlus/ILRepack.targets` |
| 入口与 Harmony 按键守卫 | `src/OniPlus/Platform/OniPlusMod.cs` |
| KScreen 生命周期、输入恢复与协程 | `src/OniPlus/UI/OniPlusMainScreen.cs`、`src/OniPlus/UI/OniPlusMainScreen.Actions.cs`、`src/OniPlus/Platform/InputFocusGuard.cs` |
| 内容包读取、检索、收藏与图片缓存 | `src/OniPlus/Content/ContentPackLocator.cs`、`ContentPackLoader.cs`、`SearchService.cs`、`FavoritesStore.cs`、`ImageCache.cs` |
| 双页签 UI 与正文分块 | `src/OniPlus/UI/KnowledgeTabView.cs`、`BlueprintTabView.cs`、`UiComponents.cs`、`UiText.cs` |
| 蓝图交接与反射降级 | `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs` |
| Mod 版本与冲突探测 | `src/OniPlus/Blueprints/BlueprintModDetector.cs` |
| 只读蓝图扫描与 v3 校验 | `src/OniPlus/Blueprints/BlueprintFileProbe.cs` |
| 本机配置模板 | `Directory.Build.props.example` |
| 当前真实状态与验收 | `docs/CURRENT.md` |
