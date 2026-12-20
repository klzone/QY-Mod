# 当前状态

更新时间：2026-12-20

- 当前阶段：P0 技术可行性研究完成；P0.5-T1 环境准备与最小项目骨架已落地，尚未做实机加载验证。
- 详细结论、架构、风险、依赖与计划见 [P0 技术可行性研究](P0-technical-feasibility.md)。
- 目标环境：ONI 构建 `766861`、Unity `6000.3.17f1`、Harmony `2.4.2`、`netstandard2.1`、Mod API 2。
- 构建环境：.NET 8 SDK `8.0.428` 安装于 `~/.dotnet`；`feat/p05-prototype` 分支的 `src/OniPlus/` 可 Release 编译，ILRepack 仅将 `PLib 4.26.0` 合并进单一 `OniPlus.dll`。
- 本地依赖：9 个必需游戏 Managed DLL 已缓存于 `local-refs/Managed/`；本地 `Directory.Build.props` 由 `Directory.Build.props.example` 生成，指向该缓存并启用部署；两者均不入 Git。
- 下一步：在 ONI 中加载已部署到 `~/Library/Application Support/unity.Klei.Oxygen Not Included/mods/dev/OniPlus/` 的 mod，验证启动日志与 PLib 初始化，再实现 PLib 独立面板与 Blueprints Expanded `7.9.2` 蓝图交接原型，之后进入 P1 语雀私有导入。
- 关键约束：Blueprints Expanded 缺少稳定公开放置 API。语雀页面未发现再分发许可，资料默认只进入本地私有内容包。
