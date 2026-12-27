# OniPlus 中文详细说明（v0.6.0）

本文面向安装和使用 OniPlus 的玩家，以及需要构建、测试或排查问题的开发者。内容依据 v0.6.0 源码、Release 记录与仓库文档整理，核对日期为 2026-12-27。

> **配图说明**：当前仓库与 Release 暂无可用原创截图，本次也没有上传游戏截图、录屏、游戏原画、第三方图片或私有内容包图片。本文使用纯文字、表格和 Mermaid 文本流程图说明操作与数据流。

## 目录

- [1. 项目简介与版本信息](#1-项目简介与版本信息)
- [2. 安装、升级、启停与卸载](#2-安装升级启停与卸载)
- [3. 首次使用与加载验证](#3-首次使用与加载验证)
- [4. 主面板入口与界面](#4-主面板入口与界面)
- [5. 知识库与钉图](#5-知识库与钉图)
- [6. 蓝图中心](#6-蓝图中心)
- [7. 本地私有内容包](#7-本地私有内容包)
- [8. 周期任务 HUD 与设定](#8-周期任务-hud-与设定)
- [9. 常见问题与排障](#9-常见问题与排障)
- [10. 开发者构建、测试与校验](#10-开发者构建测试与校验)
- [11. 已知限制与未验证项](#11-已知限制与未验证项)
- [12. 数据、隐私、版权与反馈](#12-数据隐私版权与反馈)

## 1. 项目简介与版本信息

OniPlus 是《缺氧》（Oxygen Not Included，简称 ONI）的局内辅助 Mod，包含两块功能：

1. **知识与蓝图中心**：通过 `Alt+O` 或左下角 HUD 图标打开。知识库支持检索、分类、收藏、图文阅读和钉图。蓝图中心只读扫描本机蓝图文件，并提供关联攻略和 Blueprints Expanded 放置探针。
2. **周期任务 HUD**：在殖民地顶部显示当前周期附近的待办提醒，支持多模板、多分类、到期提醒、暂停决策和完成复盘。

### 版本与兼容目标

| 项目 | 值 | 依据 |
| --- | --- | --- |
| Mod 版本 | `0.6.0` | `src/OniPlus/mod_info.yaml` |
| Mod 标识 | `OniPlus` | `src/OniPlus/mod.yaml`（`staticID`、`title`） |
| 最低游戏构建 | `766861` | `mod_info.yaml` 的 `minimumSupportedBuild` |
| 文档验证环境 | ONI `U60-766861-SCRP`、Unity `6000.3.17f1`、Harmony `2.4.2` | 仓库开发文档与 Release 记录 |
| Mod API 版本 | `2` | `mod_info.yaml` 的 `APIVersion` |
| 编译目标框架 | `netstandard2.1` | `src/OniPlus/OniPlus.csproj` |
| 运行时依赖 | 游戏自带的 `0Harmony`、`Newtonsoft.Json` 与 Unity 模块 | `OniPlus.csproj` 编译引用；Mod 不捆绑这些程序集 |
| 可选蓝图层依赖 | Blueprints Expanded `7.9.2`（`BlueprintsV2.dll`） | 蓝图中心探针适配基线 |
| 内容包 | 单独准备的本地私有内容包，不随 Release 分发 | `docs/P1-CONTENT-PACK-SCHEMA.md` 与加载器源码 |

构建依赖方面，项目使用 NuGet 包 `PLib 4.26.0`、`ILRepack.Lib.MSBuild.Task 2.0.48` 与 `Lib.Harmony.Ref 2.4.2`。ILRepack 只把 PLib 合并进单一的 `OniPlus.dll`，不会合并游戏、Unity、Harmony 或 Blueprints Expanded 程序集。

## 2. 安装、升级、启停与卸载

### 路径占位说明

本文使用以下占位符，避免把任何本机绝对路径写进文档。

| 占位符 | 含义 |
| --- | --- |
| `<ModInstallDir>` | 放置 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml` 的 Mod 安装目录 |
| `<app root>` | 当前用户的 ONI 数据根目录，即 `blueprints` 文件夹的父目录 |
| `<private-pack-dir>` | 你自行构建或放置的私有内容包目录，需包含 `manifest.json` |

`<app root>` 在运行时会优先按 `KMod.Manager.GetDirectory()` 的父目录推导出 `blueprints/` 再取其父目录。推导失败时使用平台默认路径：

- macOS：`~/Library/Application Support/unity.Klei.Oxygen Not Included/blueprints`
- Windows：`<Documents>/Klei/OxygenNotIncluded/blueprints`
- Linux：`~/.config/unity3d/Klei/Oxygen Not Included/blueprints`

OniPlus 的本机数据目录固定为 `<app root>/OniPlus/`。

### 从 Release 安装

1. 打开 Release 页面 <https://github.com/klzone/QY-Mod/releases/tag/v0.6.0>，下载 `OniPlus-0.6.0.zip`。
2. 解压后得到 `OniPlus` 文件夹，里面应直接包含三个文件：`OniPlus.dll`、`mod.yaml`、`mod_info.yaml`。
3. 将整个 `OniPlus` 文件夹放入 ONI 的 `mods` 目录。常见做法是放在 `mods/Local/` 下，使 `<ModInstallDir>` 通常为 `.../mods/Local/OniPlus`。不同启动器的 `mods` 根目录位置可能不同，请以游戏 Mod 列表实际识别的目录为准。
4. 启动游戏，在 Mod 列表中启用 `OniPlus`。
5. 进入或加载一个殖民地存档，按 `Alt+O` 或点击左下角 OniPlus HUD 图标验证是否打开主面板。

ZIP 内容如下：

```text
OniPlus/
├── OniPlus.dll
├── mod.yaml
└── mod_info.yaml
```

### 升级

1. 退出游戏。
2. 备份旧的 `<ModInstallDir>` 与 `<app root>/OniPlus/` 数据目录。
3. 用新版本 ZIP 解压出的 `OniPlus` 文件夹替换旧 Mod 安装目录中的 DLL 与两份 YAML。
4. 重新启动游戏，确认 Mod 列表中 OniPlus 已启用，再用下文的加载验证方法检查。

当前仓库没有提供游戏运行中热加载的承诺，升级前请退出游戏。

### 启用与停用

- **停用**：在游戏 Mod 列表中关闭 OniPlus，或在退出游戏后移走 Mod 安装目录。
- **重新启用**：在 Mod 列表中重新勾选 OniPlus，并加载殖民地。主菜单没有游戏实例，快捷键不会响应。

### 卸载

1. 退出游戏，并在 Mod 列表中停用 OniPlus。
2. 删除 `<ModInstallDir>`。
3. 如需清除本机设置、收藏、收藏的 UI 状态与周期任务模板，可一并删除 `<app root>/OniPlus/`。不删除该目录也不会影响游戏存档，只是再次安装时会沿用旧数据。

### 本机数据文件

`<app root>/OniPlus/` 中会保存以下本地文件。它们与 ONI 存档互相独立，切换存档时仍会沿用。

| 文件 | 用途 |
| --- | --- |
| `favorites.json` | 知识库文章、蓝图收藏 |
| `ui-layout.json` | 主面板、钉图窗口、HUD 等位置与尺寸布局 |
| `ui-state.json` | 页签、筛选、缩放等界面会话状态 |
| `cycle-tasks.json` | 周期任务模板、分类、任务进度与 HUD 位置（当前 schema 2，可读取 schema 1） |

> 维护提示：`docs/CURRENT.md` 中仍把周期任务配置写作 `cycle-countdown.json`，这是过期描述。当前 v0.6.0 源码与界面实际使用 `cycle-tasks.json`，请以本文和源码为准。

## 3. 首次使用与加载验证

按以下步骤做一次最小验证：

1. 在 Mod 列表中确认 `OniPlus` 已启用。
2. 进入一个殖民地存档。
3. 按 `Alt+O`，或左键点击屏幕左下角的 OniPlus HUD 图标。
4. 如果主面板打开，顶部应显示标题“OniPlus · 知识与蓝图中心”，页签为“知识库”和“蓝图中心”。
5. 查看底部状态栏。未配置私有内容包时会显示“内容包：未配置（知识库不可用，蓝图中心正常）”。配置成功后显示“内容包：已加载（n 篇 / n 蓝图 / n 图片）”。
6. 打开 Unity 的 `Player.log`，搜索 `[OniPlus]`。加载成功时通常会出现：

```text
[OniPlus] P2 loaded (Knowledge + Blueprint Center, panel hotkey Alt+O).
```

`Player.log` 的具体路径取决于操作系统与启动器，本仓库没有提供统一的固定位置。请通过启动器的日志入口、Unity 默认日志目录或系统搜索找到它，并搜索 `[OniPlus]` 前缀。

快速自检表：

| 检查项 | 通过表现 |
| --- | --- |
| Mod 已加载 | `Player.log` 出现 `[OniPlus] P2 loaded`，且无反复出现的加载异常 |
| 主面板可打开 | 局内按 `Alt+O` 或点击左下角 HUD 图标出现主面板 |
| 周期任务 HUD | 顶部出现周期胶囊与待办行，左侧显示本地系统时间 `HH:mm` |
| 知识库 | 底部显示内容包已加载后可检索文章；未配置时显示配置说明与重试按钮 |
| 蓝图中心 | 能列出本机顶层的有效 v3 `.blueprint` 文件；没有文件时列表为空并说明原因 |
| Expanded 徽章 | 未安装或版本不符时会降级显示，蓝图探针不可用 |

## 4. 主面板入口与界面

### 快捷键与 HUD 入口

- **主面板快捷键**：`Alt+O`。只在局内、按键事件未被消费且焦点不在文本输入框时切换主面板。
- **HUD 图标**：屏幕左下角 52×52 安全区定位，并带避障逻辑。左键单击切换主面板。按住拖动超过 6 像素进入拖动状态并保存位置。界面提示文字虽提到右键，但当前代码只保证左键点击与拖动行为，建议使用左键操作。

### 主面板布局

- 标题：“OniPlus · 知识与蓝图中心”。
- 页签：“知识库 (n)”与“蓝图中心 (n)”。
- 顶栏：Blueprints Expanded 状态徽章、“周期任务”按钮、关闭按钮 `×`。
- 底栏：内容包状态与最近一次操作结果。
- 关闭方式：点击顶栏 `×` 或按 `ESC`。搜索框处于输入焦点时，第一次 `ESC` 先释放焦点，第二次 `ESC` 才关闭面板。
- 关闭主面板时会恢复滚轮、相机与游戏输入，并清理文章图片缓存。
- 主面板、周期任务设定窗与到期决策窗互斥。打开其中一个时，其他提醒会延迟到当前窗口关闭后再处理。

## 5. 知识库与钉图

### 内容来源与未配置表现

知识库完全依赖本地私有内容包。Release 不包含文章、攻略图片或私有索引。

- 未配置内容包时，知识库右侧显示“知识库尚未配置本地内容包”，列出配置方式、尝试过的路径和诊断信息，并提供“重新加载内容包”按钮。
- 内容包校验失败时，显示“知识库内容包校验失败”、具体原因和重试按钮。
- 上述两种情况下，蓝图中心仍可使用，只是无法使用内容包提供的标签、分类、关联攻略与结构简图。

### 搜索、筛选与收藏

- 每页显示 20 条文章。
- 搜索范围包括文章标题、章节、标签与正文，支持清空搜索。
- 分词行为：中文按连续汉字二元组检索，单字查询可回退到单字匹配；英文按小写词元匹配。结果权重按标题高于标签或章节、标签或章节高于正文排序。当前没有拼音词典，不能使用拼音检索。
- 支持“仅看收藏”、章节筛选和收藏文章。收藏保存在 `<app root>/OniPlus/favorites.json`。
- 文章详情包含正文、章节、标签和附图。点击收藏后可在“仅看收藏”中快速找回。

### 图片查看与缩放

- 当前支持的附图档位为：`60%`、`80%`、`100%`、`125%`、`150%`、`200%`、`250%`、`300%`、`350%`、`400%`，默认 `100%`。
- 放大到 `100%` 以上后可双轴拖动或使用滚轮查看细节。
- 图片按需解码，内存中最多保留 12 张 LRU 纹理，超出时释放最久未使用的纹理，关闭主面板时也会清理缓存。
- 支持解码 `.png`、`.jpg`、`.jpeg`。GIF、WebP 或解码失败时显示占位或错误提示，不会静默显示错误图片。

### 钉图窗口

在知识库文章图片或蓝图关联攻略图片处点击“📌 钉在屏幕上”，可打开独立置顶窗口，便于一边看图一边建造。

- 窗口默认宽度 480，宽度范围为 260–1500，并受屏幕高度 85% 的上限约束。
- 可按住标题栏或图片区域拖动窗口，位置会写入本机 UI 布局数据。
- `[-]`、`[+]` 每次按 1.2 倍缩放窗口。
- 透明度按钮在 `100%`、`75%`、`45%` 三档循环。透明度不持久化，重新打开会恢复为 `100%`。
- `[×]` 关闭窗口并释放独立纹理。
- 全局只保留一个钉图实例，再次钉图会替换旧窗口。

## 6. 蓝图中心

### 扫描规则与目录

蓝图中心优先读取 `<app root>/blueprints/`，只读扫描该目录**顶层**的 `*.blueprint` 文件：

- 不递归子目录。
- 跳过 `._*` 系统附带文件。
- 仅把 `blueprintVersion == 3` 且包含 `buildings[]` 的文件视为有效蓝图。
- 损坏的 JSON、非 v3 文件、缺少 `buildings` 列表的文件会显示对应的无效原因。

蓝图中心不会修改你的原始 `.blueprint` 文件。只有你点击“选择窗放置（兜底）”探针时，才会把选中文件复制到受管子目录 `blueprints/OniPlus-P05-Probe/`。

### 内容包的作用

- **没有内容包时**：蓝图中心仍可扫描本机顶层蓝图，提供基础列表、搜索和本机文件信息，但标签、分类、关联攻略和内容包结构预览有限。
- **加载内容包后**：本地蓝图会与内容包中的蓝图索引合并，可显示标签、分类、关联攻略与结构简图。

### 列表、搜索与详情

- 每页显示 20 条蓝图。
- 支持按名称、标签、文件名或内容包索引中的 `prefabId` 搜索，支持“仅看收藏”与分类筛选。收藏保存在 `favorites.json`。
- 详情区显示工程参数、占地尺寸、建筑与设置数量、核心 prefab、材料汇总、施工提示、本机文件状态、关联攻略和结构简图。
- 关联攻略中的附图可翻页、缩放和钉图。
- 结构简图来自对本地 `.blueprint` 的解析，用途是展示建筑构成与布局关系，不代表游戏内原始截图。

### 放置探针

蓝图详情提供三个操作按钮：

| 按钮 | 行为 |
| --- | --- |
| `[一键放置（直连）]` | 关闭 OniPlus 主面板，调用 Blueprints Expanded 加载选中蓝图，直接交给 `UseBlueprintTool` 并受控关闭其选择窗。若交接失败，尝试回滚到 `SelectTool` 并记录日志。 |
| `[选择窗放置（兜底）]` | 把选中蓝图复制到 `blueprints/OniPlus-P05-Probe/`，重载并激活 Expanded 选择窗，预选该蓝图，再由用户点击一次进入放置。 |
| `[写入诊断日志]` | 把运行环境、Mod 与冲突状态、反射符号、内容包统计、图片缓存、蓝图目录扫描、当前筛选与最近结果写入 `Player.log`，前缀为 `[OniPlus]`。 |

探针使用条件：你需要在局内，存在本机有效的 v3 蓝图文件，并且 Blueprints Expanded 已安装、已启用且版本与基线 `7.9.2` 一致。未安装、未启用或版本偏离时，探针会显示未执行原因或降级提示。

直连探针流程：

```mermaid
flowchart TD
    A["选择本机有效 v3 蓝图"] --> B{"局内且 Blueprints Expanded 7.9.2 可用？"}
    B -- "否" --> X["显示未执行原因，不触发放置"]
    B -- "是" --> C["关闭 OniPlus 主面板"]
    C --> D["由 Expanded 加载蓝图并激活 UseBlueprintTool"]
    D --> E["直接交接给 UseBlueprintTool"]
    E --> F{"交接成功？"}
    F -- "是" --> G["受控关闭选择窗并进入放置模式"]
    F -- "否" --> H["尝试回滚到 SelectTool 并写入日志"]
```

兜底探针流程：

```mermaid
flowchart TD
    A["选择本机有效 v3 蓝图"] --> B{"局内且 Blueprints Expanded 7.9.2 可用？"}
    B -- "否" --> X["显示未执行原因，不触发放置"]
    B -- "是" --> C["复制蓝图到 blueprints/OniPlus-P05-Probe/"]
    C --> D["重载并激活 Expanded 选择窗"]
    D --> E["预选该蓝图"]
    E --> F["由用户在 Expanded 选择窗点击一次进入放置"]
```

如果启用了其他蓝图 Mod，OniPlus 会记录“优先 Blueprints Expanded”的冲突警告。版本偏离基线时也会告警并降级。本版本不保证多个蓝图 Mod 可以共存，也不保证放置后的蓝图配置在保存、重载后完整保留。

## 7. 本地私有内容包

### 为什么需要单独配置

知识库文章、攻略图片与蓝图索引属于可选的私有内容，不随仓库或 Release 分发。你可以用仓库自带的 `tools/build_content_pack.py` 从自己的私有资料生成内容包，再把内容包放在本机由 OniPlus 读取。

> **分发边界**：内容包只用于本机私有使用。包内 `content_license` 固定为 `private-local-no-redistribution`。未取得内容权利人的书面授权，不得把内容包、其中的文章、图片或索引上传到公开仓库、Release、网盘或其他公开位置。

### 查找优先级

OniPlus 按以下顺序查找内容包，命中第一个包含 `manifest.json` 的目录后停止：

1. `<ModInstallDir>/content-pack/
2. `<app root>/OniPlus/content-pack/`
3. `<ModInstallDir>/oniplus_local.json` 中 `content_pack_dir` 指向的目录

```mermaid
flowchart TD
    A["启动或重新加载内容包"] --> B{"<ModInstallDir>/content-pack 有 manifest.json？"}
    B -- "是" --> OK["采用该目录并执行完整校验"]
    B -- "否" --> C{"<app root>/OniPlus/content-pack 有 manifest.json？"}
    C -- "是" --> OK
    C -- "否" --> D["读取 <ModInstallDir>/oniplus_local.json"]
    D --> E{"content_pack_dir 指向的目录有 manifest.json？"}
    E -- "是" --> OK
    E -- "否" --> N["界面显示未配置或无效原因与重试按钮"]
```

### 配置示例

方式一：把内容包目录直接放到 `<ModInstallDir>/content-pack`，或者创建指向内容包目录的 `content-pack` 符号链接。

方式二：在 `<ModInstallDir>/oniplus_local.json` 写入：

```json
{
  "content_pack_dir": "<private-pack-dir>"
}
```

`content_pack_dir` 支持以下写法：

- 绝对路径；
- 以 `~` 或 `~/` 开头的用户主目录路径；
- 相对于 `<ModInstallDir>` 的路径。

Windows 路径在 JSON 中需正确转义反斜杠，或者改用正斜杠。`oniplus_local.json` 不存在、字段缺失、为空或解析失败时，会记录警告并按未配置处理。

修改配置或内容包后，可在知识库的空状态面板点击“重新加载内容包”，无需重启游戏。

### 内容包契约与安全校验

内容包契约版本为 `schema_version: 1`。加载器会执行以下检查，任一失败都会拒绝加载并显示原因：

- `manifest.json` 存在，schema 版本为 1。
- `manifest.json` 的 `files[]` 逐项包含 `path`、`bytes`、`sha256`，实际文件大小与 SHA-256 均需一致。
- `files[]` 必须列出 `articles.json`、`blueprints-index.json`、`search-index.json` 三份必需产物。
- 文章与蓝图索引引用的记录、文件、图片与资产需要存在且一致。
- 所有相对路径必须留在内容包根目录内部，拒绝绝对路径、盘符、`..` 路径段与符号链接路径逃逸。
- 内容只包含 JSON 数据与图片。加载器不执行包内脚本，也不加载包内 DLL。

包目录通常包含：

```text
<private-pack-dir>/
├── manifest.json
├── articles.json
├── blueprints-index.json
├── search-index.json
├── articles/
│   └── <article-id>.json
└── assets/
    └── <图片文件>
```

### 使用构建器生成或校验内容包

构建脚本只依赖 Python 3 标准库。它的 shebang 指向 macOS Homebrew 的 Python 3.13 路径，但可以用系统中的 `python3` 显式调用。

从私有导出资料生成内容包：

```bash
python3 tools/build_content_pack.py \
  --yuque-dir <yuque-dir> \
  --blueprints-dir <blueprints-dir> \
  --out-dir <private-pack-dir> \
  --strict
```

- `--yuque-dir` 是可选的私有资料导出目录。省略该参数或该目录不存在时，仍可生成只包含蓝图索引的内容包，`articles` 数量为 0，严格模式同样允许。
- `--blueprints-dir` 指定顶层用户蓝图目录，只读且不递归。省略时使用脚本默认蓝图目录，建议始终显式传入，避免误读其他位置。
- `--out-dir` 必填，输出目录应放在 Git 未跟踪的本机私有位置，不要放进仓库、Release 或 `docs/`。
- `--strict` 下缺失引用图片、缺失输入目录会构建失败，构建失败退出码为 2。损坏蓝图与路径越界在任何模式下都会被硬拒绝。

只校验已有内容包：

```bash
python3 tools/build_content_pack.py --validate-only --out-dir <private-pack-dir>
```

校验结果以 JSON 输出，包含 `valid` 与 `errors`。合法时退出码为 0，否则退出码为 1。

## 8. 周期任务 HUD 与设定

### 数据与显示周期

- 数据保存在 `<app root>/OniPlus/cycle-tasks.json`，当前 schema 2，可读取 schema 1，与 ONI 存档独立。
- 游戏内显示周期为 `rawCycle + 1`。
- 周期任务数据使用临时文件替换写入，失败时回退为复制后删除。
- 若 `cycle-tasks.json` 损坏，会先备份为同目录下的 `cycle-tasks.corrupt-yyyyMMdd-HHmmss.json`（重名时追加后缀），再回退到内置默认模板，并在日志中记录警告。

### HUD 外观与展示规则

- 默认位于屏幕顶部并避让原生顶栏与通知区，可拖动调整位置。
- 左侧独立 `HH:mm` 时钟使用 `DateTime.Now` 读取本地系统时间，显示的是现实时间，不是游戏周期时间。
- 右侧最多显示 5 行待办。
- 只显示剩余不超过 20 周期的待办。存在 20 周期内待办时，更远任务不会显示在胶囊上；全部任务都超过 20 周期时，只显示最近的 1 条；没有待办时显示一行空闲占位。
- 鼠标悬停时展开下拉，列出所有已启用模板的全部任务与简略状态，按目标周期升序排列。移开后延迟 0.5 秒收起。下拉最高 300 高，行高 46，可滚动查看。
- 剩余比例着色规则：剩余比例不高于 20% 为红橙危险区，20%–50% 为黄橙警告过渡区，高于 50% 逐步过渡到青绿安全区。
- 到期任务以 0.8 秒周期红闪，使用未缩放时间，因此游戏暂停时仍继续闪烁。
- HUD 支持拖动：左键按住移动超过 6 像素只保存位置，不会触发点击；短按左键才触发点击操作。

### 点击、到期提醒与暂停

- 左键短按 HUD：当前有待办到期时打开“到期任务提醒”，否则打开“周期任务设定”。
- 到期检查发生在进入殖民地时的初始检查，以及 `GameHashes.NewDay` 和周期变化时。
- 到期提醒出现时，游戏会默认自动暂停，并打开逐条决策窗。每条到期任务可选择：完成、跳过、延迟 5 周期。
- 延迟后的目标周期按 `Max(原目标周期, 当前显示周期) + 5` 计算，界面按钮文字为“延迟 5 周期”。
- 关闭提醒窗口不会自动解除暂停，继续游戏由你决定。
- 周期任务设定窗或主面板打开时，到期提醒会延迟到窗口关闭后补处理。若在设定窗中新增或编辑出已到期任务，HUD 胶囊只会红闪，由你点击后再打开决策窗。

### 周期任务设定窗

点击顶栏“周期任务”按钮或短按 HUD 可打开展示“周期任务设定”的窗口。可用操作包括：

- HUD 开关、刷新 HUD。
- 保存模板、另存为、新建空白、删除模板，以及模板 chips 切换。
- 重置当前模板任务或全部启用模板任务。
- 任务表单：目标周期为正整数，选择内置分类或自定义分类，标题必填，备注可选。
- 对任务执行新增、编辑、删除、完成、跳过、恢复。
- 已完成任务会展示实际完成周期、原定目标与延期次数，便于复盘。

内置分类为：生存基建、能源工业、隔热控温、探索火箭、自定义，可继续新增自定义分类。

内置模板与默认状态：

| 模板 | 默认状态 | 目标周期 |
| --- | --- | --- |
| 标准开荒节奏 | 已启用 | 10、30、50、80、100 |
| 紧凑速通节奏 | 未启用 | 15、35、60、90 |
| 空白模板 | 未启用 | 无任务 |

HUD 每 2 个显示周期重建并保存一次进度，并带有每 2 秒的健康自愈检查，以及暂停、全屏管理等抑制逻辑。

> 版本说明：v0.6.0 发布记录包含实机反馈修复项，但本次发布未重新启动游戏做完整验收。周期 HUD 的最新视觉与交互、到期弹窗和暂停联动仍需在实机环境中复验。

## 9. 常见问题与排障

### 先看日志

绝大多数加载与校验问题都会写入 `Player.log`，请先搜索 `[OniPlus]`。蓝图详情的 `[写入诊断日志]` 会写入更完整的环境、扫描与筛选信息，但其中可能包含本机路径、选中筛选和最近结果，公开分享前请先删除个人路径与私有内容信息。

### 常见现象与可核实原因

| 现象 | 可能原因 | 处理方式 |
| --- | --- | --- |
| Mod 列表没有 OniPlus，或日志没有 `P2 loaded` | 文件夹层级不对、缺少 DLL 或 YAML、Mod 未启用、游戏构建低于 `766861` | 确认解压后的 `OniPlus/` 直接包含三件套，确认启用并在满足最低构建的游戏中测试，查看 `Player.log` 异常 |
| `Alt+O` 不响应 | 仍在主菜单、处于文本输入、按键被其他 Mod 或原生界面消费 | 先加载殖民地，点击空白处释放输入焦点，再试 HUD 图标 |
| 知识库显示“尚未配置本地内容包” | 未放置 `content-pack`、`oniplus_local.json` 缺失或内容包缺少 `manifest.json` | 按第 7 节配置后点击“重新加载内容包”，对照界面列出的尝试路径检查 |
| 知识库显示“内容包校验失败” | schema 不符、文件大小或 SHA-256 不匹配、缺少必需 JSON、引用缺失或路径越界 | 看界面原因和 `[OniPlus]` 警告，重新运行构建器或 `--validate-only` 校验 |
| `oniplus_local.json` 不生效 | JSON 语法错误、字段名不是 `content_pack_dir`、路径转义错误 | 修正 JSON 后点击“重新加载内容包”，日志会记录解析警告 |
| 蓝图中心列表为空 | 蓝图目录不存在、只在子目录放了文件、被识别的只有 `._*` 文件 | 把有效 `.blueprint` 放到 `<app root>/blueprints/` 顶层，并确认文件不是隐藏附带文件 |
| 蓝图显示无效 | JSON 损坏、`blueprintVersion` 不是 3、缺少 `buildings[]` | 用 Blueprints Expanded 重新导出或检查文件内容，界面会显示具体无效原因 |
| Expanded 徽章降级，探针按钮不执行 | 未安装或未启用 Blueprints Expanded、版本偏离基线 `7.9.2`、存在其他蓝图 Mod 冲突、反射成员缺失 | 确认 Expanded 已启用且版本匹配，查看日志的冲突与反射告警 |
| 探针执行中失败或工具未保持激活 | Expanded 实例未就绪、交接后 `ToolActive` 为 false、选择窗未显示 | 查看 `[OniPlus]` 日志中的探针阶段与 `SelectTool` 回滚信息，改用兜底探针复测 |
| 周期任务变成默认模板 | `cycle-tasks.json` 损坏后回退 | 在同目录寻找 `cycle-tasks.corrupt-*.json` 备份，修复 JSON 后替换 `cycle-tasks.json` |
| 周期 HUD 时间与游戏周期不一致 | 左侧 `HH:mm` 是本地系统时间，游戏周期是右侧区域 | 这是设计行为，不是读取游戏时间错误 |
| 文章图片显示占位或加载失败 | 图片格式为 GIF/WebP、文件缺失、SHA-256 校验不符或解码失败 | 用 `.png`、`.jpg`、`.jpeg` 重新构建内容包，查看 `[OniPlus]` 警告 |

### 反馈问题时建议附带

可在 GitHub Issues 提交问题时附带以下脱敏信息：

- Mod 版本号与 ONI 构建号；
- 是否安装 Blueprints Expanded、版本号及是否启用其他蓝图 Mod；
- 问题现象与复现步骤；
- `Player.log` 中 `[OniPlus]` 相关日志片段，先删除本机路径、私人存档信息与私有内容包内容。

不要上传私有内容包、游戏 DLL、本机配置或任何未获授权的图片与文档。

## 10. 开发者构建、测试与校验

### 构建前置

1. 安装 .NET SDK。项目编译目标为 `netstandard2.1`，测试项目目标为 `net8.0`。
2. 复制 `Directory.Build.props.example` 为 `Directory.Build.props`。该文件被 Git 忽略，不要提交。
3. 配置被忽略的本地路径属性：
   - `GameManagedDir`：指向 ONI 的 `Managed` 目录，或你本机一份被 Git 忽略的引用缓存目录。
   - `BlueprintsV2Dir`：指向包含 `BlueprintsV2.dll` 的 Blueprints Expanded 安装目录。
   - 可选 `OniDevModsDir`：本地 Mod 开发目录，用于自动部署。
   - 可选 `DeployOniPlusMod`：设为 `true` 或构建时传 `-p:DeployOniPlusMod=true` 才会部署。
4. 构建前会检查 `GameManagedDir` 中是否存在 9 个游戏或 Unity 程序集：`Assembly-CSharp.dll`、`Assembly-CSharp-firstpass.dll`、`0Harmony.dll`、`Newtonsoft.Json.dll`、`UnityEngine.dll`、`UnityEngine.CoreModule.dll`、`UnityEngine.UI.dll`、`Unity.TextMeshPro.dll`、`UnityEngine.InputLegacyModule.dll`。

只从你有权使用的本地游戏安装或缓存读取这些 DLL。不要提交 `Directory.Build.props`、本机引用缓存、`bin/`、`obj/`、游戏 DLL 或凭证。

### 构建

```bash
dotnet build src/OniPlus/OniPlus.csproj -c Release
```

如需构建后复制到本机开发 Mod 目录：

```bash
dotnet build src/OniPlus/OniPlus.csproj -c Release -p:DeployOniPlusMod=true
```

构建会生成合并了 PLib 的单一 `OniPlus.dll`，并删除输出目录中的 `PLib.dll` 与 `PLib.xml`。可选部署只复制 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml`。

### 测试

无引擎单测：

```bash
dotnet test tests/OniPlus.Tests/OniPlus.Tests.csproj -c Release --nologo
```

测试项目只链接 `CycleCountdown` 下 9 个不依赖 Unity 或 ONI 引擎的纯逻辑文件，不会启动游戏，也不会加载游戏程序集。

Python 内容包管线单测：

```bash
python3 tests/test_content_pack.py
```

### Release v0.6.0 记录与本次复核

| 项目 | 结果 | 证据类型 |
| --- | --- | --- |
| Release 构建 | 0 Warning / 0 Error | 原 Release 发布记录，本次文档补充未重跑构建 |
| C# 无引擎单测 | 126/126 通过 | 原 Release 发布记录，本次文档补充未重跑 |
| Python 内容包单测 | 7/7 通过 | 本次文档补充时重新运行 `python3 tests/test_content_pack.py` 通过 |
| 游戏实机验收 | 未完成完整复验 | 原 Release 明确说明未启动游戏做实机验收 |

### Release 产物与 SHA-256 校验

Release 页面：<https://github.com/klzone/QY-Mod/releases/tag/v0.6.0>

当前 Release 共有 5 个资产，本次只更新 Release 正文，不改动以下资产：

| 资产 | 大小（bytes） | 资产 SHA-256 |
| --- | --- | --- |
| `OniPlus-0.6.0.zip` | 270602 | `ae039b33af764cbbf9389c37afaddcaabaa02b7dbb99ae1cd47a0b39f416368c` |
| `OniPlus-0.6.0.zip.sha256` | 84 | `6b7bab55233383ae321af2649fca3cc0d2fb8b2245d5e600a2885ab6c01440a7` |
| `OniPlus.dll` | 666624 | `0d0091d10c60e32d761e9adb5fccdf63e15de1cdf43db619a7cc97acd42059f8` |
| `RELEASE_NOTES-0.6.0.md` | 2478 | `b1c2326721d3c7a1d5ed92cf0d0f93449be9126847bccd6839b14b6abe0b1241` |
| `SHA256SUMS.txt` | 251 | `436696aa62b249598b820adb089bd059d2327b78e8c8d5877b867866d91c62bf` |

ZIP 内文件 SHA-256：

| 文件 | SHA-256 |
| --- | --- |
| `OniPlus/OniPlus.dll` | `0d0091d10c60e32d761e9adb5fccdf63e15de1cdf43db619a7cc97acd42059f8` |
| `OniPlus/mod.yaml` | `a962fc1ed587414f24179f3e0ccdb6deb4010bf507a69d9d862d03dfac3fa8ab` |
| `OniPlus/mod_info.yaml` | `5cf9e359688001baa9f7ca9aba5bcbd9df94de0a7d7a131dfcee1d555fc13032` |

下载 Release 的 5 个资产后，在资产所在目录执行校验：

macOS 或 Linux：

```bash
shasum -a 256 -c SHA256SUMS.txt
```

或计算单个文件：

```bash
shasum -a 256 OniPlus-0.6.0.zip
sha256sum OniPlus-0.6.0.zip
```

Windows PowerShell：

```powershell
Get-FileHash .\OniPlus-0.6.0.zip -Algorithm SHA256
```

Windows 命令提示符：

```cmd
certutil -hashfile OniPlus-0.6.0.zip SHA256
```

`SHA256SUMS.txt` 包含 `OniPlus-0.6.0.zip`、`OniPlus.dll` 与 `RELEASE_NOTES-0.6.0.md` 三项校验值。`OniPlus-0.6.0.zip.sha256` 为压缩包单独校验文件。原 Release 的 5 个下载资产在 2026-12-27 已完整下载并执行 `shasum -a 256 -c SHA256SUMS.txt`，三项均为 OK；ZIP 单独校验文件也与压缩包匹配。

## 11. 已知限制与未验证项

- **暂无截图**：仓库、历史发布资产、`docs/` 与 `dist/` 中没有可合法公开的原创截图。此说明与 Release 不包含任何游戏画面、录屏或第三方图片。
- **知识库需要额外内容包**：Release 不包含私有内容包。未配置时知识库不可用，蓝图中心的标签、分类和关联攻略也受限。
- **蓝图扫描范围有限**：只读取蓝图目录顶层 `.blueprint`，不递归子目录，不支持非 v3 蓝图。
- **Blueprint Expanded 兼容性有限**：探针基线为 `7.9.2`，版本偏离会降级。与其他蓝图 Mod 共存、放置后保存重载配置保留均不保证。
- **实机验收未完成**：原 Release 明确说明未启动游戏做完整实机验收。HUD 最新视觉与交互、到期提醒与自动暂停、蓝图直连与兜底探针仍需实机复验。
- **图片与检索限制**：文章图片只支持 PNG/JPEG 解码。搜索不提供拼音词典。钉图全局仅一个实例，透明度不持久化。
- **周期任务显示窗口**：HUD 胶囊最多展示 5 行，只显示剩余不超过 20 周期的任务，全部更远时只显示最近 1 条；完整任务需悬停下拉或打开设定窗查看。
- **跨平台验证**：构建目标为 `netstandard2.1`，文档验证环境为 ONI `U60-766861-SCRP`。其他操作系统、启动器、游戏构建或 Mod 组合未经本次逐项验证。
- **没有开源许可证**：仓库未提供 `LICENSE`，不授予开源许可，详见下节。

## 12. 数据、隐私、版权与反馈

### 数据与隐私

- OniPlus 的可执行源码不包含 HTTP/WebSocket 等网络请求实现，不向远程服务器上传收藏、周期任务、内容包或蓝图数据。
- 个人数据保存在本机 `<app root>/OniPlus/` 的 JSON 文件中，不上传、不加密。使用共享电脑时请自行管理目录权限与备份。
- 私有内容包及其图片保留在本机私有目录，不应进入 Git、Release 或公开网盘。
- `Player.log` 与“[写入诊断日志]”可能记录本机路径、蓝图文件名、搜索与筛选内容。公开提交日志前请先脱敏。
- 上述结论只针对 OniPlus 源码。游戏本体、启动器、其他 Mod 或系统日志行为不在本次审查范围内。

### 版权、许可与第三方材料

- 当前 GitHub 仓库未包含 `LICENSE` 文件，GitHub 仓库元数据也没有检测到许可证。除权利人另行书面授权外，仓库内源码、文档与原创内容的版权归各自权利人所有，未授予开源许可。
- `Oxygen Not Included`、`Klei`、`Unity`、`Harmony`、`Newtonsoft.Json`、`Blueprints Expanded` 等名称与相关程序集、素材的权利归各自权利人所有。OniPlus 仅描述兼容性与互操作关系。
- NuGet 依赖中，`PLib 4.26.0` 的包元数据标注为 MIT。`Harmony`、`Newtonsoft.Json`、`ILRepack`、测试框架及其他第三方组件的完整许可与再分发合规，应以各自上游许可证文件为准并由发布者复核。本说明不构成法律意见，也不代表所有依赖已完成许可审计。
- 本次未新增许可证，也未上传任何游戏截图、录屏、游戏原画、第三方图片、未授权字体、复制粘贴的受版权保护文案或私有内容包素材。
- 维护者提示：公开仓库与 Release 不应包含本机绝对路径、私有内容包、凭证或未授权媒体。发布前可检查当前文件树与历史文档中的路径示例；若发现风险，应通过后续提交脱敏当前版本，不改写既有发布历史。

### 反馈渠道

当前仓库没有 README，也没有在仓库中提供额外邮箱、QQ、Discord 或社区群信息。可用的反馈渠道为 GitHub Issues：

- <https://github.com/klzone/QY-Mod/issues>

提交前请先阅读仓库现有 Issues，避免重复报告，并删除日志中的本机路径与私有材料。
