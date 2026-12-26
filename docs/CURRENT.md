# 当前状态

更新时间：2026-12-26

详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。复用前先读 [惯性坑与黄金样例](HABITS-THAT-FAIL.md) 与 [信任边界](TRUST_BOUNDARY.md)。

## ① 已锁定契约（Settled）

- 阶段事实：P0 技术可行性研究完成；P0.5-T2T3 原型、P1 本地私有内容包管线、P2 游戏内双页签「知识库 + 蓝图中心」与 HUD 入口已在独立分支实现并部署（P2 已获主人实机确认，P2E 待复验）；P3-A 周期倒计时已在分支 `Yvan/feat/p3a-cycle-countdown`（基线 `main` @ `77e4ee7`）完成实现、单测、Release 构建与部署；实机复测反馈的胶囊左侧黑框无字与下拉列表缺文字两项显示缺陷已按 ONI-P3A-UI-TEXT-FIX 修复并重新部署，待主人实机复验。
- 目标环境：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 实机 0 异常；Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- P0.5 实机验收（2026-12-22）：`Alt+O` 开关/关闭 3 次无输入锁死（`ConsumeMouseScroll=false`、相机恢复、`KScreen` 弹出正常）；7/7 反射符号全 OK；32 张真实 v3 蓝图全解析；探针 A（受控关闭选择窗 `selectedMatches=True`、`toolActive=True`）与探针 B（受管目录预选降级）双双通过。
- 构建与部署（P3-A ONI-P3A-UI-TEXT-FIX，2026-12-26 实跑）：.NET 8 SDK `8.0.428`（`~/.dotnet`）；`dotnet build src/OniPlus/OniPlus.csproj -c Release -p:DeployOniPlusMod=true` 0 Warning / 0 Error；ILRepack 仅合并 `PLib 4.26.0` 为单一 `OniPlus.dll`（621,056 bytes）；部署于 `~/Library/Application Support/unity.Klei.Oxygen Not Included/mods/dev/OniPlus/`，含 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml` 与既有本地忽略配置 `oniplus_local.json`，无多余游戏/Harmony DLL；`src/OniPlus/bin/Release/netstandard2.1/OniPlus.dll` 与部署副本 SHA-256 一致（`e0dc3547580e9fb7707473d5acc2d27679f029dac3ef3786078a22961cc71097`）。
- P3-A 周期倒计时（纯逻辑与 Unity 表现层分离）：
  - 纯逻辑层 `src/OniPlus/CycleCountdown/` 中 `CycleTaskModels` / `CycleTaskCalculator` / `CycleTaskStore` / `CycleReminderPlanner` 无 UnityEngine 依赖，可由现有无 Unity 单测工程直接测试；表现层 `CycleCountdownHud`（+ `.Views`）/ `CycleCountdownSettingsScreen`（+ `.Views`）/ `CycleCountdownDecisionDialog` / `CycleCountdownUiSupport` 由 `Game.OnSpawn` 后置补丁创建并挂载 `GameScreenManager.ssOverlayCanvas`，`Game.OnCleanUp` 与场景销毁显式清理且可重复调用；与 `OniPlusMainScreen` 互斥单锁，`InputFocusGuard` 已纳入设定窗输入焦点。
  - 业务规则：表现层统一以 `displayCycle = rawCycle + 1` 对齐全链路；顶部中央 270×26 紧凑 HUD 胶囊左侧倒计时徽章（高 24，文本盒净高 24、字号 11 单行）、右侧最近待办标题（文本盒净高 24、字号 11、超长省略号截断，与徽章共用已加载中文字体）与比例色（剩余比例为 0–20% 紧急红橙、20–50% 警示黄橙、50–100% 安全青绿，`remaining <= 0` 进入红闪脉冲，脉冲基于 `Time.unscaledTime`）；悬停下拉按 `targetCycle` 升序（同周期按持久化创建序号稳定排序），胶囊 + 无缝桥接 + 下拉组成统一悬停区，由纯逻辑 `HoverCloseStateMachine` 接收调用方传入的 unscaled delta 累计满 0.5s 关闭，移回立即取消；下拉宽 310（原 620 的 1/2）、最高 300，行高 46（标题/状态文本盒各 20、字号 11/10 单行，310 宽时标题列净宽 201 ≥ 120），左周期倒计时 + 右任务标题与简短状态/分类紧凑排列，默认 5 条任务一次完整显示、超过时滚动；布局几何与配色对比度统一由无引擎依赖的 `CycleCountdownHudLayout` / `CycleCountdownHudPalette` 提供并被渲染代码与单测共同引用；HUD 显隐、偏移、模板、分类、任务状态与创建序号持久化到 `<app root>/OniPlus/cycle-countdown.json`（与 `ui-layout.json` / `ui-state.json` 同级的独立本地 JSON，原子替换写盘，损坏文件备份并回退内置默认模板，不绑定 ONI 存档）。
  - 模板与交互：内置 3 套模板（标准开荒 10/30/50/80/100、紧凑速通 15/35/60/90、空白模板）与内置分类（生存基建/能源工业/隔热控温/探索火箭/自定义），支持新建自定义分类、切换/保存/另存/新建空白/删除模板、重置全部待办（`ResetAllProgress` 保留当前任务清单与未保存修改，清除状态与 snooze 并将延迟任务恢复为模板原目标）；`GameHashes.NewDay` 与进入游戏/初始化检查到期任务，自动调用 `SpeedControlScreen.Pause(false)` 并逐条弹出决策窗（完成/跳过/延迟 5 周期，延迟后 `newTarget = Max(target, current) + 5`、`spanStartCycle = newTarget - 5`、`span = 5`、`snoozeCount++`）；设定窗或决策窗打开期间不叠加弹窗，设定窗打开期间的 NewDay 到期先记录待提醒、关闭后再弹；左键未超 6px 阈值短按胶囊打开设定窗或到期决策窗（按住移动超过阈值进入左键拖动并持久化偏移，抬起不弹窗，右键拖动已移除；顶栏 HUD 显隐/模板切换/保存/另存/删除/重置；任务列表编辑/删除/完成/跳过/恢复；表单要求正整数目标周期、分类或自定义分类、非空标题、可选备注）；设定窗收窄至 780–900×560–680，决策窗收窄至 600–720×300–600，保持输入框与按钮完整可读。
- P3-A 验证实跑（2026-12-26）：
  - 单测命令：`~/.dotnet/dotnet test tests/OniPlus.Tests/OniPlus.Tests.csproj -c Release --nologo` → 失败 0 / 通过 73 / 跳过 0 / 总计 73（88 ms）；新增 `CycleCountdownHudLayoutTests` 8 项：胶囊/下拉净宽高与字高下限、旧裁切高度反例、310/240 列宽合计与标题列 ≥120、默认 5 行完整容量、正反向 WCAG 4.5:1 对比度边界。
  - 正向覆盖：`GetDisplayCycle` 0→1 与 9→10；10 周期 vs 30 周期跨度比例、1.0/0.5/0.2/0 边界与分段连续/单调色阶；同周期双任务不除零与按创建序号稳定排序；提前完成/跳过/恢复后最近待办前移与颜色切换；延迟 +5 的已到期/未到期 `newTarget` 规则、固定 5 周期跨度、重排及脱离红闪；悬停状态机桥接保持、回移取消、0.49s 未关、0.50s 关闭、中途回移重置、暂停时调用方 unscaled delta 累计；紧凑胶囊/下拉倒计时与标题纯逻辑映射；内置 3 模板内容校验、模板切换/另存/新建空白/删除、自定义分类、任务状态与 snooze 重置、HUD 显隐与偏移 JSON 往返；提醒规划器首次检查、NewDay 单次弹窗、多任务单窗、设定窗期间延迟提醒、设定窗内新增已到期任务仅关闭后红闪不自动暂停。
  - 反向覆盖：损坏 JSON 与不支持 schema/缺失数组备份损坏文件后回退内置默认值；非法/空白目标周期、空标题、无效模板或分类操作被拒绝且状态不变；空白/重复分类与非法颜色被拒绝；配置路径解析异常安全且位于 `<app root>/OniPlus/`、与存档无关。
- P2/P2D/P2E 既有事实（保留）：P2 内容包加载 146 篇文章 / 32 张蓝图 / 4,126 张资源；显式 UGUI 双页签布局、`ImageCache` LRU 上限 12、搜索/收藏/章节/分类/图示匹配/钉图与 HUD 入口已实现；P2D 五项升级已由主人实机确认；P2E 图片最高 400% 缩放、内部双轴滚动、`ui-state.json` 会话状态兼容旧档、蓝图结构简图与钉图 85% 安全区已部署（待实机复验）。`ImageCache` 关闭/淘汰时显式销毁纹理，GIF/WebP 仅占位。蓝图反射集中在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，版本偏离 7.9.2 仅告警降级。P1 私有管线 Schema 见 `docs/P1-CONTENT-PACK-SCHEMA.md`，`tools/build_content_pack.py` 与 `tests/test_content_pack.py`（7/7 PASS，不依赖真实语雀私有内容）。

## ② 当前未闭环项（Open）

- P3-A 周期倒计时已完成纯逻辑与布局/对比度单测、Release 构建、ILRepack 部署与 SHA-256 核对，未启动游戏；ONI-P3A-UI-TEXT-FIX 为针对实机反馈的定向修复，待主人复验胶囊左徽章倒计时文本、下拉全部 5 行标题/状态/分类与滚动，以及其余实机表现：HUD 胶囊在真实分辨率与原生顶栏/通知栏下的安全区与居中对齐、悬停桥接与 0.5 秒关闭、左键短按/拖动分离与跨会话位置恢复、紧凑胶囊/下拉/设定窗/决策窗排版与中文可读性、红闪脉冲与比例变色、`NewDay` 自动暂停与逐条决策窗（完成/跳过/延迟 5 周期）、全部处理后恢复倒计时且不强迫解除暂停、设定窗与 `OniPlusMainScreen` 互斥及 TMP 输入/ESC/WASD/滚轮/相机恢复、`Game.OnCleanUp` 或场景破坏重建后的可重复清理与无残留日志。
- 尚待主人实机复验 P2 显式 UGUI 排版修复：`LayoutCheck` 日志中的 root/leftList/rightDetail/listItem0 尺寸、文章/蓝图逐行显示与滚动、搜索/分页/收藏/章节分类/附图切换、蓝图详情顶部操作条完整可点、关闭后滚轮/相机/KScreen 栈恢复。
- 尚待主人实机验收 P2E 缩放升级：125%–400% 档位、内部双轴 ScrollRect 拖动/滚轮查看角落且不撑爆布局、高倍结构简图锐利度、`ui-state.json` 缩放字段保存/旧档恢复、钉图放大到近 1500px/85% 屏幕安全上限且 `[×]` 与工具栏可见可关。
- 尚待主人补充确认：HUD 入口 ToolTip/高亮、避让细节、跨分辨率位置保持、主菜单无残留与退出殖民地后纹理/Sprite 释放；蓝图放置后的保存/重载设置保留；`LoadImage` 通过 `UnityEngine.ImageConversion` 运行时反射调用（本机 `local-refs/Managed` 未缓存 `UnityEngine.ImageConversionModule.dll`），需在游戏内确认 PNG/JPG 解码显示与不支持格式占位。
- 语雀公开知识库 152 篇中 6 篇拉取 HTTP 404（链接失效或非公开），待主人决定手动导出/补齐或接受 146 篇；未遇登录、验证码或限流阻塞。
- 尚待主人确认是否将 P0.5/P1/P2/P3-A 分支合并入 `main`（`main` 当前保持 `77e4ee7` 未动；P3-A 分支不 push、不合并）。

## ③ 已验证可复用资产（Reusable）

- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成并启用部署；两者均不入 Git。
- P3-A 源码与测试：`src/OniPlus/CycleCountdown/`（`CycleTaskModels.cs`、`CycleTaskCalculator.cs`、`CycleTaskStore.cs`、`CycleReminderPlanner.cs`、`CycleCountdownHud.cs`、`CycleCountdownHud.Views.cs`、`CycleCountdownHudLayout.cs`、`CycleCountdownHudPalette.cs`、`CycleCountdownSettingsScreen.cs`、`CycleCountdownSettingsScreen.Views.cs`、`CycleCountdownDecisionDialog.cs`、`CycleCountdownUiSupport.cs`）；无 Unity 测试工程 `tests/OniPlus.Tests/OniPlus.Tests.csproj`（`CycleCountdownCalculatorTests.cs`、`CycleCountdownStoreTests.cs`、`CycleCountdownReminderTests.cs`、`CycleCountdownHudLayoutTests.cs`，`dotnet test` 73/73 通过）。
- P2/P2D 源码：`src/OniPlus/Content/`（`ContentPackLocator`、`ContentPackLoader`、`ContentPackModels`、`SearchService`、`FavoritesStore`、`ImageCache`、`ImageDecoder`、`SessionStateStore`、`BlueprintGuideMatcher`）；`src/OniPlus/Blueprints/`（P0.5 三文件 + `BlueprintLayoutAnalyzer`、`BlueprintSchematicRenderer`）；`src/OniPlus/UI/`（`OniPlusMainScreen` + `.Actions`/`.Session`、`KnowledgeTabView`、`BlueprintTabView`、`BlueprintVisualPanel`、`BlueprintDetailView`、`OniPlusPinnedImageOverlay`、`OniPlusHudButton`、`OniPlusHudIcon`、`UiLayoutStore`、`UiComponents`、`UiText`）；`src/OniPlus/Platform/`（`OniPlusMod`、`InputFocusGuard`，已接入 P3-A 创建/清理、主屏互斥与输入焦点）。
- P0.5 反射底座与 P1 资产：`BlueprintsExpandedAdapter.cs`、`BlueprintModDetector.cs`、`BlueprintFileProbe.cs`；构建配置 `src/OniPlus/OniPlus.csproj`、`ILRepack.targets`；`tools/build_content_pack.py`、`tests/test_content_pack.py`、`docs/P1-CONTENT-PACK-SCHEMA.md`。私有内容包实跑位于 `/Users/yvan/Code/QY-Mod/local-data/pack/`（仅本机，不入 Git）。
