# 当前状态

更新时间：2026-12-22

详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。

## ① 已锁定契约（Settled）

- 阶段事实：P0 技术可行性研究完成；P0.5-T2T3 原型已实机验收通过；P1 本地私有内容包 Schema 与离线构建/检索管线已落地（未改 C#、未部署）。
- 目标环境：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 实机 0 异常；Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- P0.5 实机验收（2026-12-22）：`Alt+O` 打开/关闭 3 次无输入锁死（`ConsumeMouseScroll=false`、相机恢复、`KScreen` 弹出均正常）；7/7 反射符号全 OK；32 张真实 v3 蓝图全解析；探针 A（一键直接蓝图交接，受控关闭选择窗 `selectedMatches=True`、`toolActive=True`）与探针 B（受管目录预选降级）双双通过。
- 构建环境：.NET 8 SDK `8.0.428` 安装于 `~/.dotnet`；`feat/p05-prototype` 的 `src/OniPlus/` Release 编译 0 Warning / 0 Error，ILRepack 仅合并 `PLib 4.26.0` 为单一 `OniPlus.dll`，部署目录恰含 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml`。
- 原型入口：局内 `Alt+O` 开关 `OniPlusPrototypeScreen`（`KScreen`，ESC 与右上角 × 可关闭并释放滚轮/相机控制）；面板展示 ONI 构建、Blueprints Expanded 版本与冲突、反射符号摘要、本机 `.blueprint` 候选（版本/建筑数/设置数）与最近结果。
- 探针 A：用 Expanded 自身机制加载蓝图，激活 `UseBlueprintTool` 后直接调用 `OnBlueprintSelected(Blueprint)`，并以 `KScreen.Show(false)` 受控关闭选择窗（本地 7.9.2 DLL 反编译确认 `OnActivateTool()` 会强制弹出 `BlueprintSelectionScreen.ShowWindow`）。
- 探针 B：复制选中蓝图到游戏用户目录下的 `blueprints/OniPlus-P05-Probe/`，重载预选后由用户在 Expanded 选择窗点击一次进入放置。
- P1 私有管线：`docs/P1-CONTENT-PACK-SCHEMA.md` 定义 `schema_version: 1`（manifest/articles/blueprints-index/search-index）；`tools/build_content_pack.py` 纯 Python 3.13 标准库；`tests/test_content_pack.py` 合成夹具正反向 7/7 PASS。实跑产出 `/Users/yvan/Code/QY-Mod/local-data/pack/`（私有、gitignore）：32/32 真实 v3 蓝图（5676 建筑、1266 设置数据）、语雀 146 篇 Markdown、13 个 TITLE 节点、4168 张本地图片（4255 次引用，6 条 TOC 链接 404）。
- BlueprintsV2 反射全部集中在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，版本偏离 7.9.2 仅告警降级。
- 关键约束：Blueprints Expanded 无稳定公开放置 API，探针 B 为受管目录降级路径；语雀资料只进入本地私有内容包，原始导出与内容包永不入 Git。

## ② 当前未闭环项（Open）

- 尚待主人补充确认：蓝图放置后的保存/重载设置保留（本轮实机未覆盖该步骤）。
- 尚待主人确认：是否将 P0.5/P1 分支合并入 `main`（`main` 当前保持 `84266569` 未动）。
- 语雀公开知识库 152 篇中 6 篇拉取返回 HTTP 404（链接失效或非公开），待主人决定手动导出/补齐或接受 146 篇；未遇登录、验证码或限流阻塞。
- 下一步：进入 P2，由 `OniPlus.Content` 消费内容包并实现游戏内知识库/搜索/蓝图中心（本轮未改 C#）。

## ③ 已验证可复用资产（Reusable）

- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成并启用部署；两者均不入 Git。
- 源码事实：`src/OniPlus/OniPlus.csproj`、`src/OniPlus/ILRepack.targets`、`src/OniPlus/Platform/OniPlusMod.cs`、`src/OniPlus/UI/OniPlusPrototypeScreen.cs`、`src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs` 已落地；复用前先读 [惯性坑与黄金样例](HABITS-THAT-FAIL.md) 与 [信任边界](TRUST_BOUNDARY.md)。
- P1 资产：`tools/build_content_pack.py`（构建/校验/严格模式）、`tests/test_content_pack.py`（合成测试，不依赖真实语雀私有内容）、`docs/P1-CONTENT-PACK-SCHEMA.md`；私有包实跑位于 `/Users/yvan/Code/QY-Mod/local-data/pack/`（仅本机）。
