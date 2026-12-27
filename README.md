# OniPlus

《缺氧》（Oxygen Not Included）的局内知识与蓝图中心，以及顶部周期任务提醒 Mod。

**当前版本：v0.6.0**

**快捷入口**

- [中文详细说明](docs/USER-GUIDE.zh-CN.md)
- [Release v0.6.0](https://github.com/klzone/QY-Mod/releases/tag/v0.6.0)
- [SHA256SUMS.txt](https://github.com/klzone/QY-Mod/releases/download/v0.6.0/SHA256SUMS.txt)
- [问题反馈（Issues）](https://github.com/klzone/QY-Mod/issues)

> **截图说明**：当前仓库与 Release 暂无可用原创截图，没有包含游戏截图、录屏、游戏原画、第三方图片或私有内容包图片。
>
> **实机验证说明**：v0.6.0 发布未在游戏中完成完整实机验收。周期任务 HUD 的最新视觉与交互、到期提醒与自动暂停、Blueprints Expanded 放置探针仍需在实机环境中复验。

## 主要功能

- **主面板**：局内按 `Alt+O` 或点击左下角 OniPlus HUD 图标打开，包含“知识库”和“蓝图中心”两个页签。
- **知识库**：读取本机私有内容包，支持文章搜索、章节与收藏筛选、图文阅读、图片缩放和独立钉图窗口。内容包未配置时知识库不可用，界面会显示配置说明与重试入口。
- **蓝图中心**：只读扫描本机顶层有效 v3 `.blueprint`，合并内容包索引后展示标签、分类、攻略与结构简图，并提供写入诊断日志及 Blueprints Expanded 放置探针。
- **周期任务提醒**：顶部显示周期胶囊、本机时间 `HH:mm` 和近期待办，支持多模板、多分类、悬停下拉、到期自动暂停与完成／跳过／延迟 5 周期决策，以及已完成任务复盘。
- **本地数据**：收藏、界面状态、布局与周期任务保存在用户本机 ONI 数据目录的 `OniPlus/` 下，不绑定单个存档。

## 版本与依赖

| 项目 | 说明 |
| --- | --- |
| Mod 版本 | `0.6.0` |
| 最低游戏构建 | `766861` |
| 文档验证环境 | ONI `U60-766861-SCRP`、Unity `6000.3.17f1`、Harmony `2.4.2` |
| Mod API 与框架 | Mod API v2，`netstandard2.1` |
| 运行时依赖 | 游戏自带的 `0Harmony`、`Newtonsoft.Json` 与 Unity 模块；PLib `4.26.0` 已合并进单一 `OniPlus.dll` |
| 可选依赖 | Blueprints Expanded `7.9.2`，仅用于蓝图放置探针；未安装或版本偏离时降级提示 |
| 知识库数据 | 需要单独准备的本地私有内容包，Release 不包含内容包 |

## 安装快速步骤

1. 打开 [Release v0.6.0](https://github.com/klzone/QY-Mod/releases/tag/v0.6.0)，下载 `OniPlus-0.6.0.zip`。
2. 可选：按下方“校验”步骤核对 SHA-256。
3. 解压得到 `OniPlus` 文件夹，内部应直接包含 `OniPlus.dll`、`mod.yaml`、`mod_info.yaml`。
4. 将整个 `OniPlus` 文件夹放入 ONI 的 `mods` 目录，例如 `mods/Local/OniPlus`。不同启动器的 `mods` 路径可能不同，请以游戏 Mod 列表实际识别的位置为准。
5. 启动游戏，在 Mod 列表中启用 OniPlus，加载一个殖民地存档，然后按 `Alt+O` 或点击左下角 HUD 图标打开主面板。

加载成功时，`Player.log` 中通常会出现 `[OniPlus] P2 loaded (Knowledge + Blueprint Center, panel hotkey Alt+O).`。升级、停用、卸载、排障和完整界面说明请阅读 [中文详细说明](docs/USER-GUIDE.zh-CN.md)。

## 私有内容包提示

- Release 与仓库均不包含私有内容包、文章或攻略图片。
- 可按详细说明使用 `tools/build_content_pack.py` 在本机构建内容包，并放置到 Mod 目录的 `content-pack`、用户数据目录的 `OniPlus/content-pack`，或通过 `oniplus_local.json` 的 `content_pack_dir` 指定位置。
- 未配置内容包时，底部状态显示“内容包：未配置（知识库不可用，蓝图中心正常）”，知识库会给出配置方式与“重新加载内容包”按钮。
- 内容包仅供本机私有使用，`content_license` 固定为 `private-local-no-redistribution`。未取得书面授权，不得再分发其中的文章、图片或索引。

## 校验

从 Release 下载 `SHA256SUMS.txt` 及对应资产后，在下载目录执行：

macOS 或 Linux：

```bash
shasum -a 256 -c SHA256SUMS.txt
```

Windows PowerShell：

```powershell
Get-FileHash .\OniPlus-0.6.0.zip -Algorithm SHA256
```

计算出的 SHA-256 应同时匹配 [SHA256SUMS.txt](https://github.com/klzone/QY-Mod/releases/download/v0.6.0/SHA256SUMS.txt)、`OniPlus-0.6.0.zip.sha256` 与 Release 正文中的校验值。

## 开发者构建与测试

构建需要本机合法安装的游戏引用程序集与 Blueprints Expanded 引用，并通过被 Git 忽略的本地配置文件指定路径。构建、部署、无引擎单测、Python 内容包单测和发布资产说明见 [中文详细说明第 10 节](docs/USER-GUIDE.zh-CN.md#10-开发者构建测试与校验)。

不要把游戏 DLL、本机构建配置、私有内容包、凭证或任何未授权素材提交到仓库。

## 版权与许可

- 当前仓库没有 `LICENSE` 文件，GitHub 也未识别到许可证。除权利人另行书面授权外，源码、文档与原创内容的版权归各自权利人所有，未授予开源许可。
- `Oxygen Not Included`、`Klei`、`Unity`、`Harmony`、`Newtonsoft.Json`、`Blueprints Expanded` 等名称与相关程序集、素材的权利归各自权利人所有。
- `PLib 4.26.0` 的包元数据标注为 MIT。Harmony、Newtonsoft.Json、ILRepack 及其他第三方组件的完整许可与再分发合规，应以各自上游许可证文件为准并由发布者复核，本仓库不代表所有依赖已经完成许可审计。
- 本 README 与中文详细说明均为原创文字说明，未使用受版权保护的游戏画面、第三方图片、录屏或未授权字体。

## 数据与隐私

OniPlus 的 Mod 源码不包含网络请求实现，不上传收藏、周期任务、内容包或蓝图数据。`Player.log` 与“写入诊断日志”可能包含本机路径、蓝图文件名与筛选信息，公开分享前请先脱敏。游戏本体、启动器和其他 Mod 的日志行为不在本 Mod 审查范围内。

## 反馈

请通过 [GitHub Issues](https://github.com/klzone/QY-Mod/issues) 报告问题。提交时建议附上 Mod 版本、ONI 构建号、是否启用 Blueprints Expanded、复现步骤，以及脱敏后的 `[OniPlus]` 日志片段。请勿上传私有内容包、游戏 DLL、本机配置、凭证或未获授权的图片与文档。
