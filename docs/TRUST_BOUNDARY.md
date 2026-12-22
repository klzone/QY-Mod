# 信任边界（QY-Mod）

> 适用范围：P0.5 原型、P1 离线内容管线与 P2 游戏内 UI/内容读取端；状态见 [docs/CURRENT.md](CURRENT.md)。

## 我们保证什么

- 仓库声明的可构建契约：`src/OniPlus/OniPlus.csproj` 固定目标框架 `netstandard2.1`，由 `Directory.Build.props.example` 校验 9 个必需游戏程序集；`src/OniPlus/ILRepack.targets` 只把 `PLib.dll` 合并进 `OniPlus.dll`。
- 入口不把异常抛给游戏：快捷键注册、Harmony 补丁与面板操作均带异常边界；`PlayerController.OnKeyDown` 只在局内且按键未被消费时触发。
- 面板生命周期对称（P2）：`OniPlusMainScreen` 激活/停用成对设置并恢复滚轮与相机控制，清空 EventSystem 选中态与 `ImageCache`，关闭路径（`Alt+O`、ESC、×、探针触发）幂等；`InputFocusGuard` 在主菜单及 `KScreen.isEditing` / `TMP_InputField.isFocused` 焦点态下不吞玩家输入，搜索框聚焦时 ESC 先退出焦点再关闭。
- 内容包读取边界（P2）：只读本地 `schema_version == 1` 包，加载前校验 manifest、`files[]` 大小/SHA-256、文章正文与资源存在及 search-index 对齐；所有相对路径规范化后必须位于包根内部，硬拒绝 `..`、绝对路径、盘符与文件符号链接逃逸；缺包或校验失败只显示清晰中文配置提示，不抛未捕获异常且不影响蓝图中心本机扫描。
- 图片缓存边界（P2）：4,126 张本地图片绝不预加载；`ImageCache` 按需懒加载当前可见图，LRU 上限 12 张，淘汰与面板销毁调用 `UnityEngine.Object.Destroy(tex)` 显式释放。PNG/JPG/JPEG 经 `LoadImage` 解码；GIF/WebP 或解码失败记录日志并显示占位，不崩溃。
- 收藏边界（P2）：`FavoritesStore` 只写 `<app root>/OniPlus/favorites.json`（如 `~/Library/Application Support/unity.Klei.Oxygen Not Included/OniPlus/favorites.json`），读写均带异常保护，绝不写入仓库；磁盘不可写时仍可在内存中操作。
- 对 Blueprints Expanded 的不确定性降级：反射集中、逐符号检查，缺失或版本偏离 7.9.2 时告警并禁用/降级探针；失败时回滚到 `SelectTool`。
- 仓库卫生：游戏 DLL、`local-refs/`、`Directory.Build.props`、`bin/`、`obj/` 与私有内容均由 `.gitignore` 排除，不入 Git。
- P1 离线边界：`tools/build_content_pack.py` 只读顶层 v3 蓝图与私有导出目录；损坏蓝图 JSON、路径穿越、符号链接逃逸硬拒绝，`--strict` 对缺失图片引用与缺失蓝图目录硬报错；凭证类文件不读取、不复制。

## 我们信任什么底座

- 游戏原版 Managed DLL：以 ONI 构建 `766861`、Unity `6000.3.17f1` 的运行时类型与 Harmony `2.4.2` 为准；本仓只引用，不重分发。
- PLib `4.26.0`：PackageReference 固定版本，`PUtil.InitLibrary()`、`PActionManager`、UI/KScreen 组件及 ILRepack 行为按该版本理解。
- Blueprints Expanded `7.9.2`：本仓依赖其已加载程序集与内部反射语义（`UseBlueprintTool`、`BlueprintSelectionScreen`、`ModAssets`、`BlueprintFileHandling`）；未加载时探针不可用。
- 本机工具链：.NET 8 SDK `8.0.428`（`~/.dotnet`）与本地 `local-refs/Managed/` 缓存可复现编译。
- `LoadImage` 运行时模块：本机编译缓存未含 `UnityEngine.ImageConversionModule.dll`，P2 通过运行时反射调用 `UnityEngine.ImageConversion.LoadImage`（PNG/JPG）；假设 Unity 6 运行时该模块存在且签名稳定，缺失时安全降级为占位提示。
- 本机 Python 3.13 标准库用于 P1 私有内容包构建与校验（零外部依赖）。

## 我们不保证什么

- 已验收范围（2026-12-22）：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 下 `Alt+O` 开关 3 次无输入锁死、滚轮/相机恢复、7/7 反射符号、32 张真实 v3 蓝图解析、探针 A/B 交接均通过；不保证其他版本、其他 Mod 组合、多人模式，以及放置后保存/重载设置保留（尚未人工确认）。
- P2 尚未实机验收：本轮只验证 Release 编译 0 Warning/0 Error、ILRepack 单 DLL 与部署 SHA-256、隔离环境数据层实跑（146/32/4,126、检索、收藏落盘、路径拒绝、缺包降级）以及 `tests/test_content_pack.py` 7/7；游戏内 UI 交互、真实图片解码/显存释放、收藏真实路径写入、探针 A/B 在双页签面板中的运行均需主人实机确认，未验证前不保证。
- 图片格式与大小：GIF/WebP（本包共 6 张）及任何 Unity `LoadImage` 不支持的编码只显示占位；超大图片解码完全由 Unity 负责，不保证低显存环境峰值，仅保证缓存上限 12 张并及时释放。
- 上游 Mod 破坏性变更：Blueprints Expanded 更新、移除或改签内部符号时，不保证探针仍可用；只能按当前版本检测并降级。
- 其他蓝图 Mod 的兼容性：只做检测与提示，不保证与它们协同工作。
- P2+ 功能：蓝图放置后的保存/重载设置保留、内容包自动更新/热重载、拼音检索词典等不在当前交付内。
