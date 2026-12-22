# 当前状态

更新时间：2026-12-21

详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。

## ① 已锁定契约（Settled）

- 阶段事实：P0 技术可行性研究完成；P0.5-T2T3 实机原型代码已落地并部署（PLib 独立测试面板 + Blueprints Expanded 7.9.2 探测与交接探针）。
- 目标环境：ONI 构建 `766861`、Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- 构建环境：.NET 8 SDK `8.0.428` 安装于 `~/.dotnet`；`feat/p05-prototype` 的 `src/OniPlus/` Release 编译 0 Warning / 0 Error，ILRepack 仅合并 `PLib 4.26.0` 为单一 `OniPlus.dll`，部署目录恰含 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml`。
- 原型入口：局内 `Alt+O` 开关 `OniPlusPrototypeScreen`（`KScreen`，ESC 与右上角 × 可关闭并释放滚轮/相机控制）；面板展示 ONI 构建、Blueprints Expanded 版本与冲突、反射符号摘要、本机 `.blueprint` 候选（版本/建筑数/设置数）与最近结果。
- 探针 A：用 Expanded 自身机制加载蓝图，激活 `UseBlueprintTool` 后直接调用 `OnBlueprintSelected(Blueprint)`，并以 `KScreen.Show(false)` 受控关闭选择窗（本地 7.9.2 DLL 反编译确认 `OnActivateTool()` 会强制弹出 `BlueprintSelectionScreen.ShowWindow`）。
- 探针 B：复制选中蓝图到游戏用户目录下的 `blueprints/OniPlus-P05-Probe/`，重载预选后由用户在 Expanded 选择窗点击一次进入放置。
- BlueprintsV2 反射全部集中在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，版本偏离 7.9.2 仅告警降级。
- 关键约束：Blueprints Expanded 无稳定公开放置 API，探针 B 为受管目录降级路径；语雀资料默认只进入本地私有内容包。

## ② 当前未闭环项（Open）

- P0.5-T2T3 尚未在游戏内人工验收。
- 下一步：按实机验收步骤在 ONI `766861` 内验证（启动 → 进殖民地 → `Alt+O` → 探针 A/B，核对 `Player.log` 的 `[OniPlus]` 前缀），再进入 P1 语雀私有导入。

## ③ 已验证可复用资产（Reusable）

- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成并启用部署；两者均不入 Git。
- 源码事实：`src/OniPlus/OniPlus.csproj`、`src/OniPlus/ILRepack.targets`、`src/OniPlus/Platform/OniPlusMod.cs`、`src/OniPlus/UI/OniPlusPrototypeScreen.cs`、`src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs` 已落地；复用前先读 [惯性坑与黄金样例](HABITS-THAT-FAIL.md) 与 [信任边界](TRUST_BOUNDARY.md)。
