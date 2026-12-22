# QY-Mod Agent Routing

> 先读 [docs/CURRENT.md](docs/CURRENT.md)。本仓仅改 `src/OniPlus/`，长文档按标题搜索（`rg -n '^#{1,3} '`），不整篇通读。

## 改动 / 查阅路由

| 你要修改或查阅的内容 | 先读这里 |
| --- | --- |
| 当前阶段、验收状态与下一步 | `docs/CURRENT.md` |
| 常见惯性坑、黄金样例 | `docs/HABITS-THAT-FAIL.md` |
| 可信底座与不保证边界 | `docs/TRUST_BOUNDARY.md` |
| 构建、ILRepack 与本地路径配置 | `src/OniPlus/OniPlus.csproj`、`src/OniPlus/ILRepack.targets`、`Directory.Build.props.example` |
| Mod 入口、热键与 `PlayerController.OnKeyDown` | `src/OniPlus/Platform/OniPlusMod.cs` |
| KScreen 面板、输入恢复与协程 | `src/OniPlus/UI/OniPlusMainScreen.cs`、`src/OniPlus/UI/OniPlusMainScreen.Actions.cs`、`src/OniPlus/Platform/InputFocusGuard.cs` |
| 内容包加载、检索、收藏与图片缓存 | `src/OniPlus/Content/ContentPackLocator.cs`、`ContentPackLoader.cs`、`SearchService.cs`、`FavoritesStore.cs`、`ImageCache.cs` |
| Blueprints Expanded 反射与探针 | `src/OniPlus/Blueprints/BlueprintsExpandedAdapter.cs`、`src/OniPlus/Blueprints/BlueprintModDetector.cs` |
| 蓝图只读扫描与 v3 校验 | `src/OniPlus/Blueprints/BlueprintFileProbe.cs` |
| 背景、风险与阶段计划 | `docs/P0-technical-feasibility.md`（只查相关小节） |

## 3 条致命红线

1. 严禁扫描 `/Volumes/2T游戏`；游戏 DLL 一律走 `GameManagedDir`（本机缓存见 `Directory.Build.props.example` 指向的 `local-refs/Managed/`）。
2. 严禁将游戏 DLL、`Directory.Build.props`、`bin/`、`obj/`、`local-refs/` 入 Git；提交前核对 `git status` 只含预期源码/文档。
3. 仅改 `src/OniPlus/` 后运行 `dotnet build src/OniPlus/OniPlus.csproj -c Release`；日志先 `grep -E 'error|warning'` 过滤。
