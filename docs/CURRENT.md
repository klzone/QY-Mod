# 当前状态

更新时间：2026-12-22

详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。

## ① 已锁定契约（Settled）

- 阶段事实：P0 技术可行性研究完成；P0.5-T2T3 原型已实机验收通过；P1 本地私有内容包 Schema 与离线构建/检索管线已落地；P2 游戏内双页签「知识库 + 蓝图中心」及左下角可拖动 HUD 入口图标已在 `feat/p2-ingame-ui` 实现并部署。2026-12-22 20:15 主人实机确认 HUD 图标拖动/保存、点击开关、内容包完整加载、ImageCache 反射解码释放与关闭零锁死；显式 UGUI 排版重构与 P2D 五项 UX 升级已通过主人实机确认。P2E 微调（图示/文章图片最高 400% 缩放、双轴滚动防溢出、钉图上限放宽与结构简图高密度渲染）已实现并部署（待实机验收）。
- 目标环境：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 实机 0 异常；Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- P0.5 实机验收（2026-12-22）：`Alt+O` 打开/关闭 3 次无输入锁死（`ConsumeMouseScroll=false`、相机恢复、`KScreen` 弹出均正常）；7/7 反射符号全 OK；32 张真实 v3 蓝图全解析；探针 A（一键直接蓝图交接，受控关闭选择窗 `selectedMatches=True`、`toolActive=True`）与探针 B（受管目录预选降级）双双通过。
- 构建与部署（P2E 缩放升级）：.NET 8 SDK `8.0.428`（`~/.dotnet`）；`dotnet build src/OniPlus/OniPlus.csproj -c Release -p:DeployOniPlusMod=true` 0 Warning / 0 Error；ILRepack 仅合并 `PLib 4.26.0` 为单一 `OniPlus.dll`；部署 `mods/dev/OniPlus/` 含 `OniPlus.dll`（与 Release 同 SHA-256 `52c003bd823e5f251d484314c18f6e8d7c8316b218a2c2eec686bca27b9808e2`）、`mod.yaml`、`mod_info.yaml` 与本地忽略配置 `oniplus_local.json`（`content_pack_dir` 指向 `/Users/yvan/Code/QY-Mod/local-data/pack`），无多余 DLL。
- P2 数据层（隔离环境实跑）：`ContentPackLocator/Loader` 按 `ModInstallDir/content-pack` → `OniPlus/content-pack` → `oniplus_local.json` 优先级解析，校验 manifest `schema_version == 1`、`files[]` 大小/SHA-256 与 search-index 对齐；实跑加载 146 篇文章 / 32 张蓝图 / 4,126 张资源（932,694,700 bytes，4,255 次图片引用）。`SearchService` 倒排+子串联合搜索、章节/分类/收藏筛选通过；`FavoritesStore` 隔离路径落盘/重载通过；`..`、绝对路径、盘符、缺失文件均被拒绝；缺包时返回中文提示不抛异常。
- P2 图片策略：资源格式分布 JPEG 4,089（99.10%）、PNG 31（0.75%）、GIF 4（0.10%）、WebP 2（0.05%），合计 4,126；仅 PNG/JPG/JPEG 走 `LoadImage`，GIF/WebP 记录日志并显示占位提示。`ImageCache` 按需懒加载、LRU 上限 12 张，淘汰与面板关闭时显式 `UnityEngine.Object.Destroy(tex)`（运行时释放效果待实机观测）。
- P2 游戏内 UI（P2C 显式 UGUI 布局重构）：根窗口居中并按当前 Canvas 自适应（`width=Clamp(canvasW*0.84,920,1180)`、`height=Clamp(canvasH*0.82,620,760)`），外层标准 `VerticalLayoutGroup`（padding=14、spacing=10）。四条纵向区域互不挤压：Header 46px（标题 + 知识库/蓝图中心页签按钮 + Expanded 徽标 + ×）、Toolbar 40px（搜索框 min240/pref320 + 搜索/清空/仅收藏/章节或分类切换 + 命中数）、Body 双栏（左栏 min320/pref340 固定宽 + 右侧详情 min520 可伸缩；知识库与蓝图两个 Body 同存并严格只 `SetActive` 当前页签）、Footer 28px（内容包状态 + 最近操作）。列表与阅读区均为标准 `ScrollRect(vertical only)+RectMask2D Viewport+顶对齐(0,1)-(1,1) Content+VerticalLayoutGroup+ContentSizeFitter(PreferredSize)`，每篇文章/蓝图按钮为独立纵向行卡片（minHeight36/pref38/flexibleWidth1），正文按段落 ≤1,500 字分块并用 TMP 自动换行（`enableWordWrapping=true`、`Overflow`），附图区 34px 切换条 + 260px 固定高度预览盒（最大 560×260 保持宽高比）。打开面板与切换页签时显式调用 `Canvas.ForceUpdateCanvases()` 与 `LayoutRebuilder.ForceRebuildLayoutImmediate(...)`，并输出 `[OniPlus] LayoutCheck: root=WxH, leftList=WxH, rightDetail=WxH, listItem0=WxH, activeTab=...` 实机尺寸日志。搜索/收藏/章节/分类/分页/探针 A/B/诊断快照/输入焦点守卫行为保持不变。
- P2C 排版挤压根因（已核实）：旧实现完全依赖 PLib 4.26 隐式布局（`PPanel`/`BoxLayoutGroup`/`RelativeLayoutGroup`/`PScrollPane`）。根内容使用 `PPanel.BuildWithFixedSize(WindowSize)`，其 `Build` 在 `SetMinUISize(size)` 之前调用 `BoxLayoutGroup.LockLayout()`；此时面板尚未挂接到真实 Canvas，锁定的是子项 preferred/min 推算出的尺寸，锁定后 `SetLayoutHorizontal/Vertical` 直接跳过，后续实际 RectTransform 的宽高不会重新布局；同时滚动区 Content 缺少标准 `ContentSizeFitter`/顶对齐锚点，列表项 PLib `PButton` 只有 `FlexSize` 而无 `LayoutElement` 行高，Header/Toolbar/Footer 也无显式固定高度，导致内容宽高异常、文章与蓝图行无法独立纵向排布而挤在一起。本轮已改用显式 UGUI 组件彻底移除这些隐式推算。
- P2D/P2E UX 升级：① 字体整体放大：主标题 22pt 加粗、文章/蓝图标题 20pt 加粗、正文 16pt、详情/说明 15pt、列表项 16pt，列表行高增至 42–44px。② `SessionStateStore` 将当前页签、知识库选中文章/搜索词/章节/仅收藏/页码/附图索引/正文滚动位置/图片缩放与蓝图选中文件/分类/搜索词/仅收藏/页码/详情滚动位置/图示缩放持久化至 `<app root>/OniPlus/ui-state.json`（缩放字段 `image_zoom`/`visual_zoom` 兼容旧档缺失，读入 clamp 0.6–4.0），所有关闭路径保存、重开自动恢复；损坏安全回退。③ 图片缩放档位 60/80/100/125/150/200/250/300/350/400%（`ImageZoomIndexForFactor` 兼容旧档）；知识库文章附图与蓝图详情 `[攻略图示]`/`[结构简图]` 均使用固定可视区 + `RectMask2D` Viewport + 溢出时启用 `ScrollRect(horizontal=true, vertical=true)` 的内部双轴滚动，缩放后的图片按 100% 适配尺寸等比放大并在 Content 中居中，200%–400% 可拖动任意角落且不撑爆/遮挡右侧详情或底部按钮；`BlueprintSchematicRenderer` 基像素密度提升到目标 900px（格宽 22–52px、Point 采样）保证 400% 清晰。④ `OniPlusPinnedImageOverlay` 最大宽度放宽到 1500px，并按当前 Canvas 宽高 85% 安全比例及原图宽高比动态限幅（`min(1500, canvasW*0.85, (canvasH*0.85-titleH)*aspect)`），确保标题栏/工具栏/[×] 始终留在屏幕安全区内；仍使用 `ImageDecoder` 独立 `Texture2D`、拖动坐标写 `ui-layout.json` 的 `pinned_image`、透明度 100/75/45 循环、更换/关闭/`Game.OnCleanUp` 显式 `Destroy`。⑤ 蓝图分类/知识库章节为可点击按钮栏（选中金色、自动折行）；蓝图详情上方 `BlueprintGuideMatcher` 匹配 32/32 蓝图（120 条文章匹配、791 张攻略图、57 组/167 段摘要），支持 `[攻略图示]/[结构简图]`、上一张/下一张、缩放与钉图；`BlueprintLayoutAnalyzer` + `BlueprintSchematicRenderer` 解析 32/32 本机蓝图（5676 建筑/1266 设置、117 条施工提示），下方工程参数卡展示占地尺寸/建筑设置数/核心设备 Top/材料汇总/施工提示与关联攻略参考及 `[在知识库打开完整攻略 →]` 跳转；原探针 A/B、收藏、诊断日志按钮保留。
- P2 复用入口：`Alt+O` 开关 `OniPlusMainScreen`；`InputFocusGuard` 守卫 `KScreen.isEditing` / `TMP_InputField.isFocused` 与主菜单态；`OniPlusPrototypeScreen.cs` 已替换为模块化 UI 文件。
- P2 HUD 入口（新增）：仅在殖民地局内由 `Game.OnSpawn` 后置补丁创建，挂载于 `GameScreenManager.ssOverlayCanvas` 并随 `Game.OnCleanUp` / 场景销毁清理。默认位于左下安全区（左 14、底至少 190 Canvas 单位），运行时读取 `PlanScreen` 图标栏/展开面板、`ProductInfoScreen`、`ToolMenu`、`SpeedControlScreen`、`TopLeftControlScreen` 的屏幕矩形动态避让。图标为纯代码绘制的 64×64 圆角石青徽标纹理 + Sprite（青蓝描边、暖金蓝图网格与书页图腾），52×52 显示，原生 `ToolTip` 悬停提示，面板打开时金色描边/高亮。左键短按调用同源 `OniPlusMainScreen.Toggle()`，左/右键按住移动超过 6px 触发拖动，松手约束在屏幕可见边界内并避让障碍，归一化坐标（0..1）持久化到 `<app root>/OniPlus/ui-layout.json`（读写带异常保护、不进仓库）；销毁时显式 `UnityEngine.Object.Destroy` 释放自绘 Sprite 与 Texture2D。
- 探针 A：用 Expanded 自身机制加载蓝图，激活 `UseBlueprintTool` 后直接调用 `OnBlueprintSelected(Blueprint)`，并以 `KScreen.Show(false)` 受控关闭选择窗（本地 7.9.2 DLL 反编译确认 `OnActivateTool()` 会强制弹出 `BlueprintSelectionScreen.ShowWindow`）。
- 探针 B：复制选中蓝图到游戏用户目录下的 `blueprints/OniPlus-P05-Probe/`，重载预选后由用户在 Expanded 选择窗点击一次进入放置。
- P1 私有管线：`docs/P1-CONTENT-PACK-SCHEMA.md` 定义 `schema_version: 1`；`tools/build_content_pack.py` 纯 Python 3.13 标准库；`tests/test_content_pack.py` 合成夹具正反向 7/7 PASS（P2 期间复跑零退化）。实跑产出 `/Users/yvan/Code/QY-Mod/local-data/pack/`（私有、gitignore）：32/32 真实 v3 蓝图（5676 建筑、1266 设置数据）、语雀 146 篇 Markdown、13 个 TITLE 节点、4,126 张打包图片（4255 次引用，6 条 TOC 链接 404）。
- BlueprintsV2 反射全部集中在 `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`，版本偏离 7.9.2 仅告警降级。
- 关键约束：Blueprints Expanded 无稳定公开放置 API，探针 B 为受管目录降级路径；语雀资料只进入本地私有内容包，原始导出与内容包永不入 Git。

## ② 当前未闭环项（Open）

- 尚待主人实机复验 P2 显式 UGUI 排版修复：`LayoutCheck` 日志中的 root/leftList/rightDetail/listItem0 尺寸是否正常、文章与蓝图是否逐行显示并可分别滚动、搜索/分页/收藏/章节分类/附图切换是否正常、蓝图详情顶部操作条（含探针 A/B 与诊断日志）是否完整可点、关闭后滚轮/相机/KScreen 栈是否恢复。本轮完成编译、ILRepack、隔离数据实跑与 Python 测试，未启动游戏。
- 尚待主人实机验收 HUD 入口补充项：2026-12-22 20:15 实机已确认创建、点击开关与拖动位置保存；ToolTip/高亮、避让细节、跨分辨率位置保持、主菜单无残留与退出殖民地后纹理/Sprite 释放仍待主人补充确认。
- P2D 五项升级已由主人实机确认通过（仅提出将图片缩放上限从 200% 提升到 400% 的微调），P2E 微调项待实机复验如下。
- 尚待主人实机验收 P2E 缩放升级：文章图片与蓝图攻略图示/结构简图 125%–400% 档位、内部双轴 ScrollRect 拖动/滚轮查看角落且不撑爆布局、高倍结构简图锐利度、会话 `ui-state.json` 缩放字段保存/旧档恢复、悬浮钉图放大到近 1500px/85% 屏幕安全上限且 `[×]` 与工具栏始终可见可关；本轮仅编译与隔离状态 clamp 测试，未启动游戏。
- 尚待实机确认：`LoadImage` 通过 `UnityEngine.ImageConversion` 运行时反射调用（本机 `local-refs/Managed` 未缓存 `UnityEngine.ImageConversionModule.dll`），需在游戏内确认 PNG/JPG 解码显示与不支持格式占位。
- 尚待主人补充确认：蓝图放置后的保存/重载设置保留（本轮实机未覆盖该步骤）。
- 尚待主人确认：是否将 P0.5/P1/P2 分支合并入 `main`（`main` 当前保持 `ecc2467a` 未动）。
- 语雀公开知识库 152 篇中 6 篇拉取返回 HTTP 404（链接失效或非公开），待主人决定手动导出/补齐或接受 146 篇；未遇登录、验证码或限流阻塞。
- 下一步：主人实机验收 P2；若通过，再决定分支合并与后续蓝图放置保存/重载设置保留验证。

## ③ 已验证可复用资产（Reusable）

- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成并启用部署；两者均不入 Git。
- P2/P2D 源码：`src/OniPlus/Content/`（`ContentPackLocator`、`ContentPackLoader`、`ContentPackModels`、`SearchService`、`FavoritesStore`、`ImageCache`、`ImageDecoder`、`SessionStateStore`、`BlueprintGuideMatcher`）；`src/OniPlus/Blueprints/`（既有 P0.5 三文件未改；新增 `BlueprintLayoutAnalyzer`、`BlueprintSchematicRenderer`）；`src/OniPlus/UI/`（`OniPlusMainScreen` + `.Actions`/`.Session`、`KnowledgeTabView`、`BlueprintTabView`、`BlueprintVisualPanel`、`BlueprintDetailView`、`OniPlusPinnedImageOverlay`、`OniPlusHudButton`、`OniPlusHudIcon`、`UiLayoutStore`、`UiComponents`、`UiText`）；`src/OniPlus/Platform/`（`OniPlusMod`、`InputFocusGuard`）；复用前先读 [惯性坑与黄金样例](HABITS-THAT-FAIL.md) 与 [信任边界](TRUST_BOUNDARY.md)。
- P0.5 反射底座（P2 未改动）：`src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`、`BlueprintModDetector.cs`、`BlueprintFileProbe.cs`；构建配置 `src/OniPlus/OniPlus.csproj`、`ILRepack.targets`。
- P1 资产：`tools/build_content_pack.py`（构建/校验/严格模式）、`tests/test_content_pack.py`（合成测试，不依赖真实语雀私有内容）、`docs/P1-CONTENT-PACK-SCHEMA.md`；私有包实跑位于 `/Users/yvan/Code/QY-Mod/local-data/pack/`（仅本机）。
