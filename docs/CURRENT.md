# 当前状态

更新时间：2026-12-22

详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。

## ① 已锁定契约（Settled）

- 阶段事实：P0 技术可行性研究完成；P0.5-T2T3 原型已实机验收通过；P1 本地私有内容包 Schema 与离线构建/检索管线已落地；P2 游戏内双页签「知识库 + 蓝图中心」及左下角可拖动 HUD 入口图标已在 `feat/p2-ingame-ui` 实现并部署到 dev 目录（待主人实机验收）。
- 目标环境：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 实机 0 异常；Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- P0.5 实机验收（2026-12-22）：`Alt+O` 打开/关闭 3 次无输入锁死（`ConsumeMouseScroll=false`、相机恢复、`KScreen` 弹出均正常）；7/7 反射符号全 OK；32 张真实 v3 蓝图全解析；探针 A（一键直接蓝图交接，受控关闭选择窗 `selectedMatches=True`、`toolActive=True`）与探针 B（受管目录预选降级）双双通过。
- 构建与部署（P2 + HUD 入口）：.NET 8 SDK `8.0.428`（`~/.dotnet`）；`dotnet build src/OniPlus/OniPlus.csproj -c Release -p:DeployOniPlusMod=true` 0 Warning / 0 Error；ILRepack 仅合并 `PLib 4.26.0` 为单一 `OniPlus.dll`；部署 `mods/dev/OniPlus/` 含 `OniPlus.dll`（与 Release 同 SHA-256 `301117a591508da3cd47497cd5cbd924007b7be84bf22e0f0d2d35fa6bd0b58b`）、`mod.yaml`、`mod_info.yaml` 与本地忽略配置 `oniplus_local.json`（`content_pack_dir` 指向 `/Users/yvan/Code/QY-Mod/local-data/pack`），无多余 DLL。
- P2 数据层（隔离环境实跑）：`ContentPackLocator/Loader` 按 `ModInstallDir/content-pack` → `OniPlus/content-pack` → `oniplus_local.json` 优先级解析，校验 manifest `schema_version == 1`、`files[]` 大小/SHA-256 与 search-index 对齐；实跑加载 146 篇文章 / 32 张蓝图 / 4,126 张资源（932,694,700 bytes，4,255 次图片引用）。`SearchService` 倒排+子串联合搜索、章节/分类/收藏筛选通过；`FavoritesStore` 隔离路径落盘/重载通过；`..`、绝对路径、盘符、缺失文件均被拒绝；缺包时返回中文提示不抛异常。
- P2 图片策略：资源格式分布 JPEG 4,089（99.10%）、PNG 31（0.75%）、GIF 4（0.10%）、WebP 2（0.05%），合计 4,126；仅 PNG/JPG/JPEG 走 `LoadImage`，GIF/WebP 记录日志并显示占位提示。`ImageCache` 按需懒加载、LRU 上限 12 张，淘汰与面板关闭时显式 `UnityEngine.Object.Destroy(tex)`（运行时释放效果待实机观测）。
- P2 游戏内 UI：`OniPlusMainScreen`（`KScreen` + PLib 4.26）双页签；顶部标题、`知识库 (146)` / `蓝图中心 (32)`、Expanded 状态徽标与关闭 ×；知识库支持搜索/清空/回车、仅收藏、章节筛选、20 条分页、正文 ≤1,500 字分块、附图上一张/下一张按需加载；蓝图中心合并本机扫描与 `blueprints-index.json`，缺包时纯本机扫描仍可用；探针 A/B 复用 P0.5 已验证适配器入口；诊断日志含内容包统计；输入焦点态下不触发游戏热键，ESC 先退出输入焦点再关闭。
- P2 复用入口：`Alt+O` 开关 `OniPlusMainScreen`；`InputFocusGuard` 守卫 `KScreen.isEditing` / `TMP_InputField.isFocused` 与主菜单态；`OniPlusPrototypeScreen.cs` 已替换为模块化 UI 文件。
- P2 HUD 入口（新增）：仅在殖民地局内由 `Game.OnSpawn` 后置补丁创建，挂载于 `GameScreenManager.ssOverlayCanvas` 并随 `Game.OnCleanUp` / 场景销毁清理。默认位于左下安全区（左 14、底至少 190 Canvas 单位），运行时读取 `PlanScreen` 图标栏/展开面板、`ProductInfoScreen`、`ToolMenu`、`SpeedControlScreen`、`TopLeftControlScreen` 的屏幕矩形动态避让。图标为纯代码绘制的 64×64 圆角石青徽标纹理 + Sprite（青蓝描边、暖金蓝图网格与书页图腾），52×52 显示，原生 `ToolTip` 悬停提示，面板打开时金色描边/高亮。左键短按调用同源 `OniPlusMainScreen.Toggle()`，左/右键按住移动超过 6px 触发拖动，松手约束在屏幕可见边界内并避让障碍，归一化坐标（0..1）持久化到 `<app root>/OniPlus/ui-layout.json`（读写带异常保护、不进仓库）；销毁时显式 `UnityEngine.Object.Destroy` 释放自绘 Sprite 与 Texture2D。
- 探针 A：用 Expanded 自身机制加载蓝图，激活 `UseBlueprintTool` 后直接调用 `OnBlueprintSelected(Blueprint)`，并以 `KScreen.Show(false)` 受控关闭选择窗（本地 7.9.2 DLL 反编译确认 `OnActivateTool()` 会强制弹出 `BlueprintSelectionScreen.ShowWindow`）。
- 探针 B：复制选中蓝图到游戏用户目录下的 `blueprints/OniPlus-P05-Probe/`，重载预选后由用户在 Expanded 选择窗点击一次进入放置。
- P1 私有管线：`docs/P1-CONTENT-PACK-SCHEMA.md` 定义 `schema_version: 1`；`tools/build_content_pack.py` 纯 Python 3.13 标准库；`tests/test_content_pack.py` 合成夹具正反向 7/7 PASS（P2 期间复跑零退化）。实跑产出 `/Users/yvan/Code/QY-Mod/local-data/pack/`（私有、gitignore）：32/32 真实 v3 蓝图（5676 建筑、1266 设置数据）、语雀 146 篇 Markdown、13 个 TITLE 节点、4,126 张打包图片（4255 次引用，6 条 TOC 链接 404）。
- BlueprintsV2 反射全部集中在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，版本偏离 7.9.2 仅告警降级。
- 关键约束：Blueprints Expanded 无稳定公开放置 API，探针 B 为受管目录降级路径；语雀资料只进入本地私有内容包，原始导出与内容包永不入 Git。

## ② 当前未闭环项（Open）

- 尚待主人实机验收 P2 UI：`Alt+O` 打开/关闭与输入焦点守卫、搜索框打字/回车/清空、ESC 先退出焦点再关闭、分页/章节筛选/仅收藏、图片懒加载与 GIF/WebP 占位、收藏落盘、蓝图搜索与索引合并、探针 A/B 在新面板中的实际运行、关闭后滚轮/相机/KScreen 栈恢复。本轮仅完成编译、ILRepack、隔离数据层实跑与 Python 测试，未启动游戏。
- 尚待主人实机验收 HUD 入口：是否在左下安全区出现且不遮挡建造分类栏/展开面板/右下工具区、ToolTip 显示、左键点击开关与活动高亮、左/右键拖动与边界/避让回弹、跨分辨率保持位置、`ui-layout.json` 真实写入、主菜单无残留、以及关闭/退出殖民地后纹理与 Sprite 无泄漏。上述运行时行为本轮未在 Unity 实机验证。
- 尚待实机确认：`LoadImage` 通过 `UnityEngine.ImageConversion` 运行时反射调用（本机 `local-refs/Managed` 未缓存 `UnityEngine.ImageConversionModule.dll`），需在游戏内确认 PNG/JPG 解码显示与不支持格式占位。
- 尚待主人补充确认：蓝图放置后的保存/重载设置保留（本轮实机未覆盖该步骤）。
- 尚待主人确认：是否将 P0.5/P1/P2 分支合并入 `main`（`main` 当前保持 `ecc2467a` 未动）。
- 语雀公开知识库 152 篇中 6 篇拉取返回 HTTP 404（链接失效或非公开），待主人决定手动导出/补齐或接受 146 篇；未遇登录、验证码或限流阻塞。
- 下一步：主人实机验收 P2；若通过，再决定分支合并与后续蓝图放置保存/重载设置保留验证。

## ③ 已验证可复用资产（Reusable）

- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成并启用部署；两者均不入 Git。
- P2 源码：`src/OniPlus/Content/`（`ContentPackLocator`、`ContentPackLoader`、`ContentPackModels`、`SearchService`、`FavoritesStore`、`ImageCache`）；`src/OniPlus/UI/`（`OniPlusMainScreen` + `.Actions`、`KnowledgeTabView`、`BlueprintTabView`、`OniPlusHudButton`、`OniPlusHudIcon`、`UiLayoutStore`、`UiComponents`、`UiText`）；`src/OniPlus/Platform/`（`OniPlusMod`、`InputFocusGuard`）；复用前先读 [惯性坑与黄金样例](HABITS-THAT-FAIL.md) 与 [信任边界](TRUST_BOUNDARY.md)。
- P0.5 反射底座（P2 未改动）：`src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`、`BlueprintModDetector.cs`、`BlueprintFileProbe.cs`；构建配置 `src/OniPlus/OniPlus.csproj`、`ILRepack.targets`。
- P1 资产：`tools/build_content_pack.py`（构建/校验/严格模式）、`tests/test_content_pack.py`（合成测试，不依赖真实语雀私有内容）、`docs/P1-CONTENT-PACK-SCHEMA.md`；私有包实跑位于 `/Users/yvan/Code/QY-Mod/local-data/pack/`（仅本机）。
