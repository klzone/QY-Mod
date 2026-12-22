# 信任边界（QY-Mod）

> 适用范围：P0.5 原型与 P1 离线内容管线；状态见 [docs/CURRENT.md](CURRENT.md)。

## 我们保证什么

- 仓库声明的可构建契约：`src/OniPlus/OniPlus.csproj` 固定目标框架 `netstandard2.1`，由 `Directory.Build.props.example` 校验 9 个必需游戏程序集；`src/OniPlus/ILRepack.targets` 只把 `PLib.dll` 合并进 `OniPlus.dll`。
- 入口不把异常抛给游戏：快捷键注册、Harmony 补丁与面板操作均带异常边界；`PlayerController.OnKeyDown` 只在局内且按键未被消费时触发。
- 面板生命周期对称：`src/OniPlus/UI/OniPlusPrototypeScreen.cs` 的激活/停用成对设置并恢复滚轮与相机控制，关闭路径可重复调用。
- 对 Blueprints Expanded 的不确定性降级：反射集中、逐符号检查，缺失或版本偏离 7.9.2 时告警并禁用/降级探针；失败时回滚到 `SelectTool`。
- 仓库卫生：游戏 DLL、`local-refs/`、`Directory.Build.props`、`bin/`、`obj/` 与私有内容均由 `.gitignore` 排除，不入 Git。
- P1 离线边界：`tools/build_content_pack.py` 只读顶层 v3 蓝图与私有导出目录；损坏蓝图 JSON、路径穿越、符号链接逃逸硬拒绝，`--strict` 对缺失图片引用与缺失蓝图目录硬报错；凭证类文件不读取、不复制。

## 我们信任什么底座

- 游戏原版 Managed DLL：以 ONI 构建 `766861`、Unity `6000.3.17f1` 的运行时类型与 Harmony `2.4.2` 为准；本仓只引用，不重分发。
- PLib `4.26.0`：PackageReference 固定版本，`PUtil.InitLibrary()`、`PActionManager`、UI/KScreen 组件及 ILRepack 行为按该版本理解。
- Blueprints Expanded `7.9.2`：本仓依赖其已加载程序集与内部反射语义（`UseBlueprintTool`、`BlueprintSelectionScreen`、`ModAssets`、`BlueprintFileHandling`）；未加载时探针不可用。
- 本机工具链：.NET 8 SDK `8.0.428`（`~/.dotnet`）与本地 `local-refs/Managed/` 缓存可复现编译。
- 本机 Python 3.13 标准库用于 P1 私有内容包构建与校验（零外部依赖）。

## 我们不保证什么

- 已验收范围（2026-12-22）：ONI `U60-766861-SCRP` + Blueprints Expanded `7.9.2` 下 `Alt+O` 开关 3 次无输入锁死、滚轮/相机恢复、7/7 反射符号、32 张真实 v3 蓝图解析、探针 A/B 交接均通过；不保证其他版本、其他 Mod 组合、多人模式，以及放置后保存/重载设置保留（尚未人工确认）。
- 上游 Mod 破坏性变更：Blueprints Expanded 更新、移除或改签内部符号时，不保证探针仍可用；只能按当前版本检测并降级。
- 其他蓝图 Mod 的兼容性：只做检测与提示，不保证与它们协同工作。
- 未实现的 P2+ 功能：游戏内知识库/搜索/蓝图中心与 `OniPlus.Content` 读取端不在当前交付内；P1 仅交付本地私有 Schema、离线构建/检索管线与私有包实跑结果。
