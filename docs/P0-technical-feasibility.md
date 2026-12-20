# ONI Plus P0 技术可行性研究报告

日期：2026-12-20  
范围：P0 技术可行性研究，仅新增研究文档，未修改游戏文件或项目代码。

## 1. 结论与建议

**总体结论：项目有条件可行。** 离线知识库、模块图鉴、游戏数据查询、蓝图文件导入与校验均有明确实现路径。核心不确定项集中在两处：语雀内容授权，以及 Blueprints Expanded 没有公开、稳定的“从外部选择蓝图并进入放置”接口。

建议采用以下决策：

| 决策 | 选择 | 理由 |
| --- | --- | --- |
| 内容与代码分发 | 代码与内容包分离，语雀原始资料默认只进入本地私有内容包 | 语雀知识库公开可读，但未发现再分发许可。代码、搜索索引和内容包可以独立升级，也便于授权后替换数据 |
| 游戏内 UI | P2 使用 PLib 4.x 以代码创建 UGUI/KScreen 面板 | 不依赖 Unity Editor 或 AssetBundle，规避 Unity 6000.3.17f1 的资产包版本锁定 |
| 蓝图后端 | Blueprints Expanded 7.9.2 为主适配目标，Blueprints fixed 2.4.9.10 作为旧格式导入与只读兼容 | Expanded 支持建筑设置迁移与旧格式导入。通过版本探测和适配层接入，避免重复实现蓝图引擎 |
| 蓝图放置交互 | 先完成 P0.5 实机原型，再锁定“一键进入放置”的实现 | 文件格式和选择 UI 已确认，但对外放置 API 缺失。需在真实游戏内验证反射交接或带一次确认的降级流程 |
| 运行时数据 | 面向当前游戏构建与 `netstandard2.1`，使用 Harmony 2.4.2，单主 DLL 交付 | 与当前游戏程序集、Blueprints Expanded 7.9.2 和 Blueprints fixed 2.4.9.10 的实际构建方式一致 |

### 1.1 分项可行性

| 能力 | 判断 | 证据强度 | 进入下一阶段的门禁 |
| --- | --- | --- | --- |
| 语雀资料离线读取与全文搜索 | 可行 | 真实网络抓取 1 篇成功，152 篇元数据可读 | 完整批量导出、附件与图片全量校验、授权确认 |
| 游戏内独立面板与图片查看 | 技术路径明确 | 游戏内 `KScreen`/`KScreenManager` 与 PLib UI 源码确认 | P0.5 在真实游戏中打开面板并通过输入、缩放、分辨率检查 |
| 模块图与可执行蓝图分离管理 | 可行 | JSON Schema 与内容包管线可强制区分 | P1 数据导入与 P4 校验用例通过 |
| 建筑、元素、配方、科技数据查询 | 可行 | 游戏内 `Assets`、`ElementLoader`、`Db` 等 API 已被现有 Mod 使用 | 运行时按需读取，处理 DLC 未启用和 Mod 建筑缺失 |
| Blueprints Expanded 文件兼容 | 可行 | 反编译只读核对 7.9.2 读写路径，本机 32 个真实蓝图全部为 v3 JSON 且解析成功 | 版本门禁、格式校验、旧格式导入测试 |
| Blueprints fixed 旧格式兼容 | 可行，功能受限 | MIT 源码确认二进制与 JSON 格式，无建筑设置迁移 | 作为导入源或降级路径，不承担主放置后端 |
| 点击蓝图进入地图放置 | 待实机验证 | 格式与公开类型已确认，缺少稳定公开放置 API | P0.5 验证直接交接、一次确认降级、冲突提示 |

## 2. 已验证事实

### 2.1 本机与目标环境

| 项目 | 验证结果 | 依据 |
| --- | --- | --- |
| 项目目录 | 空目录，含刚生成的 `docs/`，不是 Git 仓库 | 目录检查 |
| 游戏安装 | 已在 Steam 库中安装，AppID `457140` | `appmanifest_457140.acf` |
| 游戏更新 | Steam 构建号 `27244950`，最近更新时间 2026-12-09 UTC | `appmanifest_457140.acf` |
| 游戏版本锚点 | 官方更新公告构建号 `766861` | Steam News API，2026-12-09 |
| Unity 版本 | Unity Player `6000.3.17f1`，构建号 `cf0352b38e81` | 游戏 `Info.plist` |
| 游戏程序集 | `Assembly-CSharp.dll` 面向 `netstandard 2.1` | PE 元数据检查 |
| Harmony | 游戏自带 `0Harmony.dll` 版本 `2.4.2.0` | PE 元数据检查 |
| 本机 Mod 环境 | 已安装 Blueprints Expanded `7.9.2`、Planning Tool 等 | `mods/Steam` 与 `mod_info.yaml` |

当前运行环境参考值为 ONI 构建 `766861`、Unity `6000.3.17f1`、Harmony `2.4.2`、Mod API 版本 `2`。发布前需要随游戏构建重新验证。

### 2.2 语雀知识库

目标地址 `https://www.yuque.com/u25332524/ftq4u7` 于 2026-12-20 检查结果如下。

| 项目 | 结果 |
| --- | --- |
| 知识库名称 | 缺氧各种常用模块及数据大全 |
| 作者标注 | 大叔追云彩 |
| 访问状态 | `public=1`，无需登录即可打开页面 |
| 条目数 | `items_count=152` |
| TOC 结构 | 165 项，其中 `DOC` 152 项、`TITLE` 13 项 |
| 顶层分类 | 基础知识、基地布局、制氧、种植、养殖、工业、太空员舱、间歇泉与火山、辐射、本体太空与火箭、DLC 太空与火箭、小型装置、旧模块 |
| 再分发许可 | 页面元数据与目录中未发现许可声明，按“未取得授权”处理 |

真实抓取冒烟测试使用 `yuque-dl@1.0.87` 下载 1 篇公开文档到临时目录。结果如下。

- 成功生成 1 个 Markdown 文件。
- 文中 6 张图片全部下载到本地，Markdown 中 6 个图片引用均为本地路径，远程引用为 0。
- 该次单文档测试未覆盖附件、表格文档、画板文档和完整知识库。

结论：页面元数据和单文档导出可用。全量 152 篇的图片数、附件数、失败项与不支持类型需要在 P1 首次完整导入时统计。

### 2.3 蓝图 Mod 调研

#### 2.3.1 Blueprints fixed

| 项目 | 结果 |
| --- | --- |
| Steam 工坊 | `2435244304`，版本 `2.4.9.10`，`minimumSupportedBuild=535720`，Mod API 2 |
| 公开源码 | `Pt-Djefferson/ONIMods`，研究提交 `6ce06e5`，含 MIT 原版代码 |
| 原版来源 | `Mayall0513/oni-mods`，提交 `9b5abfc`，MIT |
| 支持内容 | Base Game、Spaced Out、Frosty Planet Pack |
| 入口 | `KMod.UserMod2`，Harmony 补丁注册工具，PLib 配置与本地化 |
| 存档位置 | `<Util.RootFolder()>/blueprints`，递归读取 `.blueprint` 与 `.json` |
| 热加载 | `FileSystemWatcher` 监听创建事件并自动加载蓝图 |
| 放置实现 | 通过 `BuildingDef.Instantiate` 生成建造指令，挖掘通过生成 `DigPlacer` 实现 |
| 兼容限制 | 不保存建筑设置。旧蓝图导入 Expanded 后不会获得设置迁移能力 |

关键源码位置：`Blueprints/Blueprint.cs`、`Blueprints/Utilities.cs`、`Blueprints/Visuals.cs`、`Blueprints/Integration.cs`。

#### 2.3.2 Blueprints Expanded

| 项目 | 结果 |
| --- | --- |
| Steam 工坊 | `3468585385`，版本 `7.9.2`，`minimumSupportedBuild=763796`，Mod API 2 |
| 程序集 | `BlueprintsV2.dll`，静态 ID `BlueprintsV2`，面向 `netstandard2.1`，引用 Harmony `2.4.2` 与游戏自带 Newtonsoft.Json |
| 源码可得性 | 工坊页与主仓库可访问。`BlueprintsV2` 子模块目标仓库在 2026-12-20 返回 404，程序集 PDB 中的 SourceLink 提交也无法拉取 |
| 功能 | 蓝图存储与放置、设置迁移、材料替换、预览列表、旋转翻转、说明 UI、沙盒元素、Planning Tool 集成 |
| 兼容性 | 明确导入原版与 Blueprints fixed 创建的旧蓝图，要求同时禁用其他蓝图 Mod 变体 |
| 支持内容 | 基础游戏及当前多个 DLC 标签 |
| 目录与监听 | 同样使用 `<Util.RootFolder()>/blueprints`，监听 `.blueprint` 与 `.json` 的创建和删除 |
| 加载顺序 | 先尝试二进制读取，首字符为 `{` 时回退 JSON 读取 |

工坊页说明：作者感谢 Mayall 允许以其 MIT 原版蓝图 Mod 代码作为基线。Blueprints Expanded 自身的完整源码未公开，本次对其 7.9.2 程序集仅做只读反编译核对，没有复制其代码或资源到项目。

#### 2.3.3 已确认的蓝图文件格式

Blueprints fixed 与 Expanded 均支持 `.blueprint` 文件。旧格式可能是二进制或 JSON。Expanded 写出的当前格式始终是 JSON，顶层带 `blueprintVersion`，值为 `3`。

旧版 JSON 的核心字段如下。

```json
{
  "friendlyname": "...",
  "buildings": [
    {
      "offset": { "x": 0, "y": 0 },
      "buildingdef": "PrefabID",
      "selected_elements": [0],
      "orientation": 0,
      "flags": 0
    }
  ],
  "digcommands": [ { "x": 0, "y": 0 } ]
}
```

Expanded v3 在此基础上增加以下字段。

- 顶层 `blueprintVersion: 3`、`userdesc`、`icon`、`icontint`、`worldNotes`、`planningtoolmod_shapecollection`、`metadata`。
- 建筑项中的 `buildingData` 数组，元素为 `{ "Key": "...", "Value": { ... } }`，用于保存建筑设置。
- 建筑项中的 `tempDisabled`，用于临时禁用该类建筑。
- 继续兼容旧 `flags` 字段，管线连接信息也可通过 `ConduitFlags` 建筑数据保存。

本机真实样本只读统计如下，样本名称与内容未写入项目。

| 指标 | 结果 |
| --- | --- |
| 蓝图文件 | 32 个 |
| JSON 解析失败 | 0 个 |
| 格式版本 | 32 个均为 `blueprintVersion=3` |
| 建筑配置总数 | 5676 条 |
| 挖掘指令总数 | 858 条 |
| 含 `buildingData` 的文件 | 32 个 |
| `buildingData` 条目总数 | 1266 条 |
| 主要设置键 | `BuildingEnabledButton`、`BuildingFacade`、`AccessControl`、`Door`、`Switch`、`TreeFilterable`、`Prioritizable`、`IThresholdSwitch` 等 |

这组真实数据验证了三点：当前文件确实是 v3 JSON，建筑设置迁移是核心数据，不能只保存建筑 ID、坐标和材料。

#### 2.3.4 扩展接口与关键缺口

主仓库中的 `BlueprintsV2_API` 提供了扩展说明，包括 `RegisterNonSolidTag`、`RegisterAdditionalBuildableCheck`，以及通过静态方法探测实现的建筑数据扩展协议。

- 如果第三方类实现静态方法 `Blueprints_GetData(GameObject)` 与 `Blueprints_SetData(GameObject, JObject)`，Expanded 会通过反射扫描程序集并注册数据存取器。
- 可通过 `Blueprints_ID()` 自定义数据键，通过 `Blueprints_OverridePriority()` 指定优先级。
- 这些方法解决的是第三方建筑如何存取附加数据，不提供蓝图列表、选择或放置控制。

反编译后确认，实际程序集中的 `BlueprintsV2.ModAPI.API_Methods` 与 `API_Consts` 是内部类型，主仓库的接口文件也只是声明片段，不能当作稳定编译期 SDK。

与放置相关的可用点如下。

- `Blueprint`、`BuildingConfig`、`BlueprintFolder`、`UseBlueprintTool` 等类型为公开类型。
- `UseBlueprintTool.OnBlueprintSelected(Blueprint)` 为公开方法。
- `BlueprintState` 为公开静态类，包含可视化与使用蓝图的静态方法，但流程仍依赖内部 `ModAssets` 状态。
- `UseBlueprintTool.OnActivateTool()` 会无条件打开 `BlueprintSelectionScreen`。该选择界面类型本身是内部类型。
- `BlueprintSelectionScreen.ShowWindow(...)` 为公开静态方法，但所属类型为内部类型，适合作为受版本约束的反射候选点。

因此，文件格式兼容已经明确，官方长期接口缺失。不能假设未来版本保持内部类型与字段不变，必须做程序集版本检查和能力探测。

### 2.4 游戏内独立面板

游戏程序集包含以下原生 UI 机制。

- `GameScreenManager` 提供 `ssOverlayCanvas` 等 UI 根节点。
- `KScreen` 提供激活、停用、排序和键盘事件分发。
- `KScreenManager` 维护界面栈，按排序键处理输入和模态界面。

PLib 4.x 提供 `PDialog`、`PPanel`、`PScrollPane`、`PButton`、`PLabel`、`PTextField`、`PGridPanel` 等代码式 UI 组件。`PDialog` 直接创建 Canvas、GraphicRaycaster 与 `KScreen`，并接入 `KScreenManager`。这满足独立面板需求，不需要克隆游戏私有 Prefab 层级。

图片查看可使用原生 UGUI `RawImage`、`Mask`/`RectMask2D` 与 `Texture2D.LoadImage` 实现，缩放与拖拽逻辑在自有组件中处理。中文文本可优先使用游戏自带 `LocText`、TMP 字体与本地化体系。

该方案的静态依据充分，真实渲染、输入拦截、滚动性能与多分辨率表现尚未在游戏中运行验证。

### 2.5 Mod 加载与打包约束

游戏 `KMod.DLLLoader` 的行为已从当前 `Assembly-CSharp.dll` 核对。

- 游戏加载 Mod 根目录下的所有顶层 `.dll`。
- 每个程序集最多包含一个 `KMod.UserMod2` 子类，否则该程序集中止加载。
- `OnLoad(Harmony)` 时执行补丁，全部 Mod 加载后调用 `OnAllModsLoaded(Harmony, IReadOnlyList<Mod>)`。
- `mod.yaml` 提供 `title`、`description`、`staticID`，`mod_info.yaml` 提供 `minimumSupportedBuild`、`version`、`APIVersion`，仍需按 DLC 填写内容兼容信息。

建议源码层按职责拆成多个项目，交付时合并为一个 `OniPlus.dll`。这样保留模块边界，也避免多 DLL 加载顺序和多个 `UserMod2` 的风险。

## 3. 目标架构

### 3.1 总体分层

```text
离线构建管线（开发机，不进入游戏运行时）
  Yuque/授权导出 → yuque-dl 原始快照（私有） → 结构化转换 → 内容包/索引 → 校验与授权门禁

游戏内运行时（单一 OniPlus.dll）
  Platform（KMod / Harmony / PLib / 日志 / 路径）
      └─ UI 层（PLib + UGUI）
             ├─ 知识库与全文搜索 → Content Repository / Search Index
             ├─ 模块图鉴与收藏 → 本地用户数据
             ├─ 游戏数据查询 → Game Data Adapter（运行时数据库）
             └─ 蓝图中心 → Blueprint Service
                                  ├─ Blueprints Expanded 适配器（主）
                                  ├─ Blueprints fixed 旧格式读取（兼容）
                                  └─ 文件交付/选择窗口降级路径
```

### 3.2 模块划分

| 模块 | 职责 | 关键边界 |
| --- | --- | --- |
| `OniPlus.Platform` | `UserMod2` 入口、Harmony ID、PLib 初始化、路径、清理 | 保持 `OnLoad` 轻量，不解析大文件或访问未初始化的游戏数据库 |
| `OniPlus.Content` | 内容包发现、Manifest 校验、文章与资源读取、收藏读写 | 不直接依赖 Unity UI |
| `OniPlus.Search` | 加载预构建索引、查询、排序、过滤、中文二元组匹配 | 纯托管实现，不依赖 SQLite 原生库 |
| `OniPlus.GameData` | 查询建筑、元素、配方、科技并映射到知识条目 | 只保存 `prefabId` 等关联键，不复制游戏数值 |
| `OniPlus.UI` | 主窗口、分类树、搜索框、文章块渲染、图片缩放、图鉴与蓝图界面 | 通过接口隐藏具体控件与 PLib 细节 |
| `OniPlus.Blueprints.Abstractions` | `IBlueprintBackend`、`BlueprintCandidate`、校验结果、能力枚举 | 不引用 Blueprints Expanded 程序集 |
| `OniPlus.Blueprints.Expanded` | 版本探测、v3 校验、选中与放置交接 | 独立隔离在适配器内，可单独关闭 |
| `OniPlus.Blueprints.Fixed` | 旧二进制/JSON 读取、导入提示、降级能力 | 只读或导入用途 |
| `tools/` | 语雀同步、内容标准化、索引构建、样本校验、发布门禁 | 不随游戏 Mod 安装包发布到运行时 |

### 3.3 内容包布局

内容包放在独立目录，与 `OniPlus.dll` 分开。可分发内容和用户本地内容使用不同根目录。

```text
OniPlus/
  packs/<packId>/
    manifest.json
    taxonomy.json
    articles/<articleId>.json
    assets/sha256/<hash>.<ext>
    search/index.bin
    links.json
    blueprints/<blueprintId>/
      blueprint.blueprint
      meta.json
      preview.png
    licenses/
  user/
    favorites.json
    settings.json
```

游戏安装目录下的 `data/` 可放有明确授权的随 Mod 分发内容。用户本地内容放 `<Util.RootFolder()>/OniPlus/packs/`。同一 `packId` 冲突时给出明确提示，不静默覆盖。

### 3.4 数据模型

所有核心数据使用带 `schemaVersion` 的 JSON。不同实体使用明确的 `kind` 字段，禁止用文件扩展名猜测语义。

| 实体 | 关键字段 | 约束 |
| --- | --- | --- |
| `manifest` | `packId`、版本、`schemaVersion`、来源、内容许可、文件清单与 SHA-256 | 运行时先校验清单，再加载内容 |
| `article` | `id`、源 UUID、原始目录路径、标题、分类标签、更新时间、`blocks[]`、资源与关联 ID | 保留源目录，同时映射到统一分类 |
| `block` | `type`、文本或结构化内容、资源引用 | 只支持白名单类型，未知类型可降级为文本提示 |
| `asset` | `id`、媒体类型、相对路径、SHA-256、宽高、描述 | 只允许包内相对路径，拒绝远程 URL 与目录穿越 |
| `diagram` | `id`、标题、图片资产、分类、关联条目 | 只表达“模块图”，没有可执行字段 |
| `blueprint` | `id`、文件路径、格式版本、SHA-256、来源类型、验证记录、游戏构建、DLC、Mod 依赖、关联建筑 | 与模块图使用独立实体和界面标识 |
| `link` | 源实体、目标实体、关系类型、来源依据 | 支持文章、建筑、模块图、蓝图之间的多对多关联 |

蓝图来源字段至少包含以下取值。

- `captured_in_game`，在真实游戏地图中通过蓝图工具捕获。
- `imported_verified`，经授权导入的社区蓝图，带来源、校验与实机导入记录。
- `legacy_imported`，从 Blueprints fixed 旧格式经实机验证导入。

任何 `blueprint` 实体缺少来源与验证记录时，界面只展示为“不可放置内容”。管线不提供图片转蓝图步骤。

### 3.5 离线全文搜索

知识库规模为 152 篇，适合预构建索引和纯托管查询。

- 离线管线对标题、分类、正文生成中文二元组索引和英文小写词元索引。
- 短查询同时使用单字回退，标题与分类命中获得更高权重。
- 使用 BM25 风格打分，输出标题片段和正文摘要。
- 索引在构建时与内容包 SHA-256 绑定，版本不匹配时拒绝加载并提示重建。
- 不引入 SQLite 原生库，避免 Windows、macOS、Linux 发布包的原生依赖差异。

当语雀内容达到万篇规模时再评估专用搜索引擎。以当前 152 篇规模，自建索引的复杂度、可控性和离线稳定性更合适。

### 3.6 游戏内 UI

- 使用 PLib Actions 注册可改键的“打开 ONI Plus”动作。
- 主面板使用 `PDialog` 或继承 `KScreen` 的自有面板，父节点使用 `GameScreenManager.Instance.ssOverlayCanvas`。
- 布局采用左侧分类、中央列表、右侧详情的三栏结构，小分辨率下折叠为两级导航。
- 文章块由专用渲染器逐块构建，表格使用网格组件，代码块使用等宽文本，图片使用 `RawImage` 延迟加载。
- 图片查看器支持滚轮缩放、拖拽平移、重置与关闭，限制最大解码尺寸并维护 LRU 缓存。
- 蓝图卡片显示“可执行蓝图”标签、格式版本、依赖和验证状态。模块图卡片只显示图片与关联信息。
- 退出、切换存档和销毁实例时清理 KScreen 栈、画布、纹理缓存与事件监听。

### 3.7 游戏数据增强

建筑、元素、配方、科技数值在玩家打开相关页面时从当前游戏实例读取。

- 建筑定义来自 `Assets.GetBuildingDef` 与 `Assets.BuildingDefs`。
- 元素与材料来自 `ElementLoader`。
- 科技与配方来自 `Db.Get()` 下的科技、配方对象及 `BuildingDef.CraftRecipe`。
- 内容包只保存 `prefabId`、元素标签与关联关系，不保存会随版本变化的功率、产热、配方数量等数值。
- DLC 未启用、Mod 建筑未加载、创建新世界或切换存档时重新解析或清空缓存。
- 游戏数据库初始化完成前不执行查询，避免 `OnLoad` 阶段空引用。

### 3.8 蓝图中心与兼容策略

1. 蓝图文件在离线制作和导入阶段统一为 Expanded v3 JSON。社区旧文件先经过授权与结构校验，再在游戏内用 Expanded 导入验证。运行时默认只消费已校验的 v3 文件。
2. Blueprints Expanded 适配器在打开蓝图页时检查已启用 Mod、程序集名、版本、关键类型和方法签名。当前支持基线固定为 `7.9.2`，其他版本先显示“未验证版本”并禁止直接交接。
3. 点击“放置”时先做运行前校验，检查建筑定义、材料、DLC、可选 Mod、蓝图规模与 `buildingData` 处理器。存在缺失依赖时禁用放置并列出具体原因。
4. 首选交接方案是在 P0.5 中验证以下候选路径。
   - 反射取得已加载的 `Blueprint` 实例与 `UseBlueprintTool`，在工具激活后调用公开选择回调并关闭选择窗口。
   - 把内容包蓝图以受管文件形式写入专用子目录，唤起 Expanded 选择窗口并预选目标蓝图，再由玩家确认放置。
   - 向上游提出最小 API 建议，例如按路径或内容包 ID 打开放置模式。该方式维护成本最低。
5. 检测到 Blueprints Expanded、Blueprints fixed、原版 Blueprints 同时启用时，优先 Expanded，提示禁用重复变体，避免两个工具和文件监听同时运行。
6. 缺少 Expanded 时，知识库、图鉴、数据查询、蓝图预览和校验继续工作，放置按钮改为依赖说明。仅当后续明确要求“不安装任何蓝图 Mod 也能放置”时，再评估 MIT 许可的 Blueprints fixed 分支或独立极简放置器。
7. 多人环境下只调用本地 UI 交接路径，避免直接改写其他玩家或全局蓝图状态。

### 3.9 语雀批量导入方案

推荐两层来源优先级。

1. 作者授权导出或官方 Open API。官方 API 要求 `X-Auth-Token`，个人 Token 与团队 Token 有套餐限制，并共享每小时 5000 次、每秒 100 次的限制。跨账号公开知识库能否直接通过官方 API 拉取，需要先确认权限。
2. 在允许访问且获准整理知识库的前提下，使用 `yuque-dl@1.0.87` 作为公开页面与已有权限会话的导出工具。该工具使用语雀网页内部接口与 Cookie 会话，不属于官方稳定 API，需固定版本并做结果校验。

建议同步流程如下。

```bash
# 仅为示意。输出目录必须在仓库外，并在 .gitignore 中保护。
yuque-dl "https://www.yuque.com/u25332524/ftq4u7" \
  -d "$ONIPLUS_PRIVATE_DATA/yuque-raw" \
  --toc --incremental
```

- 首次下载保留 `--toc` 与默认图片、附件下载，不使用 `-i` 或 `--ignoreAttachments`。
- 需要登录会话时，由包装脚本从系统密钥存储或环境变量读取凭证，禁止写入仓库、日志、命令行示例或文档。
- 工具当前按文档顺序串行下载，失败后重新运行可继续。包装层需要增加重试、超时、进度校验和失败清单。
- 下载完成后扫描 Markdown，若仍存在远程图片或附件链接，则将该条目标记为失败，不能当作完整离线包发布。
- 统计全部文档、图片、附件、失败项与不支持类型。`yuque-dl` 对画板和 table 类型文档暂不支持，电子表格中的图表也有已知限制。
- 将 Markdown 和 HTML 转成允许列表内的结构化块，建立文章、模块图、建筑与蓝图的关联。
- 资源按 SHA-256 去重存储，生成搜索索引，校验内容包清单后原子切换到新版本。
- 原始快照默认只保存在私有数据目录。发布脚本检查 `contentLicense`，没有可再分发许可时拒绝写入 Mod 发布目录。

### 3.10 安全与数据边界

- 游戏运行时只读本地内容包，不发起网络请求。
- 内容包不执行脚本或加载 DLL，只接受 JSON、图片与蓝图数据文件。
- 所有资源路径解析后必须仍位于内容包目录内。
- 对文件大小、JSON 深度、蓝图尺寸、建筑数与图片像素设置上限。
- 内容包与搜索索引均校验 SHA-256 和 `schemaVersion`。
- 收藏、设置与用户导入蓝图放在用户目录，升级内容包不覆盖。
- 蓝图进入目录前先做格式与来源检查，不执行未知来源的社区程序集。

## 4. 关键技术风险

| 风险 | 影响 | 触发证据 | 缓解措施 | 验证门禁 |
| --- | --- | --- | --- | --- |
| Blueprints Expanded 无稳定公开放置 API | 核心蓝图交互可能随版本失效 | `API_Methods` 为内部类型，激活工具强制打开选择窗口 | 独立适配层、版本白名单、能力探测、保留选择窗口降级路径、向上游提议 API | P0.5 实机原型与异常输入测试 |
| Expanded 内部实现变更 | 反射目标消失或行为变化 | 完整源码仓库当前不可访问 | 不直接依赖内部字段，所有反射集中封装并逐项探测 | 每个 ONI 与 Expanded 更新运行兼容测试 |
| 蓝图格式与建筑设置演进 | 蓝图无法导入或设置丢失 | `ReadJson` 没有严格校验 `blueprintVersion` | 我们的读取器先校验版本，保存版本、构建号与校验和，旧格式只做显式迁移 | v3 与旧格式夹具测试、真实蓝图抽样回归 |
| 游戏版本、DLC、Mod 依赖变化 | 建筑或材料缺失，放置失败 | 本地样本含 1266 条设置数据，键依赖游戏组件 | 运行时校验建筑、材料、设置处理器与 DLC，元数据记录构建号和依赖 | 每个目标构建回归首个蓝图集 |
| 多个蓝图 Mod 同时启用 | 工具冲突、事件重复、状态异常 | Expanded 工坊页明确要求禁用其他变体 | 启动与打开蓝图页时检测并提示，只启用一个后端 | 冲突组合测试 |
| 语雀网页接口与会话变化 | 批量导入中断或认证失效 | `yuque-dl` 使用网页内部接口与 `_yuque_session` Cookie | 固定版本、优先授权导出或官方 API、低并发重试、保留进度、校验产物 | 完整导入与再次增量导入测试 |
| 语雀文档类型限制 | 画板、部分表格、图表无法完整转换 | 工具源码明确对 BOARD/TABLE 抛错，Sheet 图表未支持 | P1 先做全量清单，支持白名单块类型，不支持项显式标记并保留来源链接 | 全量统计与抽样人工核对 |
| 语雀内容授权 | 无法公开发布 Mod 内容包 | 页面公开可读，但未发现许可声明 | 默认本地私有包，发布管线强制许可字段，取得书面授权后再分发 | 发布前授权审计 |
| 图片与长文 UI 性能 | 掉帧、内存增长、输入卡顿 | 152 篇正文与图片规模尚未统计 | 延迟加载、LRU、尺寸上限、分页或虚拟列表、离屏不保留纹理 | P2 在真实游戏与多种分辨率压测 |
| Unity 版本与 AssetBundle 锁定 | 自建 AssetBundle 无法加载 | 当前游戏使用 Unity `6000.3.17f1` | P2 使用 PLib 代码 UI，不引入资产包 | P0.5 面板实机验证 |
| PLib 与 Harmony 打包错误 | Mod 不加载或补丁冲突 | PLib 要求通过 ILRepack 合并，Harmony 需与游戏版本匹配 | 固定 PLib 与 Harmony 版本，合并私有依赖，不复制游戏 DLL | 干净安装包加载测试与 Player.log 检查 |
| 错误生成“伪蓝图” | 建造指令错误、存档风险 | 图片信息无法可靠推导建筑、材料、朝向与设置 | 数据模型强制来源和验证记录，只接受实机捕获或授权导入，沙盒自动化验证 | 每个首批蓝图都有实机验证记录 |

## 5. 开发依赖

| 依赖 | 建议版本或约束 | 用途 | 获取方式 |
| --- | --- | --- | --- |
| Oxygen Not Included | 当前游戏构建 `766861`，Mod API 2 | 编译引用与真实运行验证 | 本机 Steam，不提交游戏文件 |
| .NET SDK | 8.x LTS 或更高，项目目标 `netstandard2.1` | 编译 Mod 与工具 | 官方 SDK |
| Harmony | `2.4.2`，只引用不随 Mod 重复发布 | Mod 加载与必要补丁 | 游戏自带或 `Lib.Harmony.Ref` |
| PLib | 固定 `4.26.0` 或经测试锁定的单一版本，NuGet | Actions、Options、代码式 UI、本地化 | NuGet |
| ILRepack | `ILRepack.Lib.MSBuild.Task` 2.x | 将 PLib 合并进单一 `OniPlus.dll` | NuGet |
| Newtonsoft.Json | 使用游戏程序集引用 | JSON 解析 | 游戏自带，不单独分发 |
| Unity Editor | P2 至 P4 非必需。若改用 AssetBundle，必须固定 `6000.3.17f1` | 资产包制作（备选） | Unity Hub |
| Node.js | 建议 18.4 以上，本机 `26.13.0` 已实测 | 运行 `yuque-dl` | 官方安装包 |
| yuque-dl | 固定 `1.0.87`，ISC 许可 | 语雀公开或授权内容导出 | npm |
| Python 与 uv | Python 3.12 环境，使用 `uv` 隔离依赖 | 内容标准化、索引、校验脚本 | 官方安装器与 uv |
| Python 包 | `markdown-it-py`、`Pillow`、`jsonschema`、`pytest` | Markdown 解析、图片处理、模式校验、测试 | PyPI |
| Blueprints Expanded | `7.9.2`，仅运行与兼容测试 | 主蓝图后端 | Steam 工坊，用户自行安装 |
| Blueprints fixed | `2.4.9.10`，仅兼容测试 | 旧格式与降级测试 | Steam 工坊，用户自行安装 |
| Git | 当前可用 | 版本管理（项目尚未初始化仓库） | 本机 |

本机当前缺口如下。

- `dotnet` 仅在本次研究的临时目录中使用，尚未作为项目工具链安装到 PATH。
- 本机没有 Unity Editor。采用代码式 UI 时，这不阻塞 P2 和 P3。
- 本机为 macOS ARM64，Windows 与 Linux 发布验证需要额外测试环境。
- 尚无项目代码、构建配置、测试夹具或 `.gitignore`。

## 6. 分阶段实施计划

估算按单人开发给出，需在 P0.5 后重新校准。

| 阶段 | 目标与交付 | 退出条件 | 粗估 |
| --- | --- | --- | --- |
| P0.5 实机技术原型 | 最小 Mod 面板、PLib 接入、Blueprints Expanded 7.9.2 交接与一张测试蓝图 | 真实游戏打开面板，能预览并在沙盒生成建造与挖掘指令，退出后无输入与相机锁死 | 2 至 4 天 |
| P1 知识库导入与整理 | 同步脚本、全量私有快照、统计报表、JSON 转换器、搜索索引、内容包校验 | 152 篇逐项有状态，无远程资源残留，失败和不支持类型有清单 | 3 至 5 天，取决于授权与附件 |
| P2 游戏内知识面板 | 内容包读取、搜索、分类、文章渲染、图片缩放、收藏、热键 | 断网可用，搜索与图片查看通过性能和分辨率检查 | 7 至 10 天 |
| P3 模块图鉴与数据关联 | 模块图分类、建筑与文章关联、游戏数据查询和反向入口 | 模块图与蓝图在数据模型和 UI 中明确区分，关联可跳转 | 4 至 6 天 |
| P4 蓝图中心 | Expanded 适配器、预览、依赖校验、放置交接、首批典型模块、来源记录 | 首批蓝图均在真实地图中完成放置与建造验证，冲突组合有保护 | 10 至 15 天 |
| P5 集成验收 | 离线、搜索、蓝图、兼容性、性能、授权与发布包检查 | 验收矩阵全部通过，无阻塞缺陷，发布包不含未授权素材 | 3 至 5 天 |

### 6.1 P0.5 必须先回答的问题

1. `UseBlueprintTool` 激活后，能否在当前 7.9.2 中稳定关闭选择窗口并进入选中蓝图的放置预览。
2. 若只能通过选择窗口完成，预先放入受管蓝图并预选目标后，用户需要几次点击，是否能接受。
3. 内容包路径下的蓝图文件能否直接构造 `Blueprint` 对象并完成预览与放置，是否需要复制到用户蓝图目录。
4. KScreen 栈、ESC 键、相机控制、鼠标滚轮与 PLib 面板是否存在输入冲突。
5. 构建、放置、保存、重载后，建筑设置与材料是否正确保留。

### 6.2 P1 数据验收项

- 文档总数、成功数、失败数、支持与不支持类型数。
- 图片总数、本地化数量、远程残留数量、附件数量与下载成功率。
- 每个内容包的来源 URL、作者、抓取时间、更新时间和 SHA-256。
- 所有文章可被结构化解析，所有资源引用存在且位于包内。
- 搜索索引与内容包版本一致，抽样查询能命中标题与正文。
- 发布目录中不存在 `private-local` 内容包。

### 6.3 P4 与 P5 蓝图验收项

- 使用 Blueprints Expanded 7.9.2 在真实游戏内验证首批典型模块，覆盖制氧、电力、自动化、温控等类别。
- 在正常模式确认生成建造与挖掘指令，并在可承受时间内完成至少一组典型模块的实际建造。
- 在沙盒/调试模式验证预览与设置迁移，确认建筑设置、材料、朝向与优先级符合蓝图。
- 保存、退出、重载存档后检查指令与已建设施状态。
- 验证缺少 DLC、缺少 Mod 建筑、材料不可用时的提示与禁用行为。
- 验证仅安装 Blueprints fixed、仅安装 Expanded、两者同时安装三种情况。
- 断网启动与全流程操作，日志中不出现外部网络请求与未处理异常。

## 7. 尚未验证事项

以下内容在 P0 没有真实运行证据，不能当作已完成结论。

- 游戏内 PLib 独立面板的真实加载、输入、渲染与性能。
- ONI Plus 对 Blueprints Expanded 的一键放置交接。
- Blueprints Expanded 与 Blueprints fixed 的旧格式实机导入回归。
- 语雀知识库 152 篇的完整图片、附件数量与下载成功率。
- 语雀不支持文档类型的实际数量。
- Blueprints fixed 在 Blueprints Expanded 未安装时的降级体验。
- Windows 与 Linux 构建、路径编码与运行验证。
- 多显示器、高 DPI、中文输入法与不同 UI 缩放下的表现。

## 8. 来源与验证依据

| 来源 | 位置 | 用途与证据类型 |
| --- | --- | --- |
| 本机游戏安装 | Steam 库 `appmanifest_457140.acf`、`OxygenNotIncluded.app/Contents/Info.plist`、`Resources/Data/Managed` | 文件事实：构建、Unity、Harmony、目标框架 |
| 本机游戏程序集 | `Assembly-CSharp.dll`、`Assembly-CSharp-firstpass.dll` | 静态检查：`KMod` 加载、`KScreen`、`GameScreenManager` |
| Blueprints Expanded 工坊 | https://steamcommunity.com/sharedfiles/filedetails/?id=3468585385 | 工坊描述、版本、功能与冲突提示 |
| Blueprints fixed 工坊 | https://steamcommunity.com/sharedfiles/filedetails/?id=2435244304 | 工坊描述、版本、源码与许可说明 |
| 原版 Blueprints 工坊 | https://steamcommunity.com/sharedfiles/filedetails/?id=1814341183 | 原版来源说明 |
| Blueprints fixed 源码 | https://github.com/Pt-Djefferson/ONIMods/tree/6ce06e5883b54276cab5bab2fa341c976d94ef67 | 静态检查：MIT 源码、格式、监听、工具和放置路径 |
| 原版 Blueprints 源码 | https://github.com/Mayall0513/oni-mods/tree/9b5abfc5d7ed2a6bfccfe62a0a9e335bb516cc6e | 静态检查：MIT 许可与来源 |
| Sgt 主仓库 | https://github.com/Sgt-Imalas/Sgt_Imalas-Oni-Mods/tree/582ed7bda2413db152324f607eed64c0bcee6977 | 静态检查：`BlueprintsV2_API` 扩展协议与示例 |
| Blueprints Expanded 7.9.2 程序集 | 本机 Mod 目录及工坊下载包 | 静态检查：只读反编译核对 v3 格式、内部类型与工具激活行为 |
| 本机蓝图文件 | 用户蓝图目录，只读聚合统计，不输出名称与内容 | 脚本运行结果：32 个文件、0 解析失败、全部 v3、1266 条设置数据 |
| PLib 源码与说明 | https://github.com/peterhaneve/ONIMods/tree/d46d8d48a234659132e85e63cc01b4db33628aef | 静态检查：MIT、PLibUI、ILRepack 要求、KScreen 集成 |
| PLib 包版本 | https://www.nuget.org/packages/PLib/4.26.0 | 依赖版本确认 |
| 语雀目标知识库 | https://www.yuque.com/u25332524/ftq4u7 | 真实网络读取：公开状态、作者、152 篇元数据 |
| 语雀开放 API 说明 | https://www.yuque.com/yuque/developer/openapi 与 https://www.yuque.com/yuque/developer/api | 官方文档：Token、权限、限流 5000 次/小时与 100 次/秒 |
| yuque-dl 仓库 | https://github.com/gxr404/yuque-dl/tree/3add6af5fd05f1e54cbf15b3236c5478ba1f7dce | 静态检查与操作说明：v1.0.87、命令参数、增量与限制 |
| yuque-dl 冒烟测试 | 临时目录，不位于项目目录 | 真实运行结果：1 篇 Markdown，6 张图片全部本地化 |
| Steam 新闻 API | `ISteamNews/GetNewsForApp/v2/?appid=457140` | 官方公告：2026-12-09 更新构建 766861 |

证据分类说明。

- **文件事实**：本机安装版本、工坊元数据、仓库文件与许可。
- **静态检查**：源码阅读、只读反编译和元数据检查。
- **脚本或测试运行结果**：本机 32 个蓝图聚合解析、语雀元数据解析、导出文件图片引用统计。
- **真实运行结果**：语雀网络读取与 `yuque-dl` 单文档冒烟导出。ONI 游戏内运行尚未执行。

## 9. 下一步

1. 确认语雀内容整理与分发授权范围。未取得书面授权前，只建立私有本地内容包。
2. 完成 P0.5 实机原型，重点验证 PLib 面板和 Blueprints Expanded 7.9.2 的蓝图交接。
3. 在 P0.5 结果基础上确定“一键放置”或“预选后确认一次”的交互，再冻结 P4 范围。
4. 启动 P1 全量导入并产出第一篇统计报告。全量导入先放私有数据目录，不进入公开发布包。
