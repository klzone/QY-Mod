# OniPlus P1 内容包契约（schema_version: 1）

> 权威产出：`tools/build_content_pack.py`；消费方：P2 托管代码。包默认位于 `/Users/yvan/Code/QY-Mod/local-data/pack/`，属于本地私有数据，永不入 Git。

## 目录布局

```text
pack/
  manifest.json          构建时间、来源统计、SHA-256 与文件清单
  articles.json          文章元数据（正文引用指向 articles/<id>.json）
  blueprints-index.json  本机顶层 v3 蓝图索引与分类标签
  search-index.json      中文二元组 + 英文小写词元倒排索引
  articles/<articleId>.json  plain_text 与 sections[]
  assets/<sha256><ext>   按内容哈希去重的本地图片
```

## 通用约束

- 所有 JSON 为 UTF-8 无 BOM，`schema_version` 固定为 `1`。
- 文件内路径均为相对包根的 POSIX 路径；解析后必须仍在包目录内。绝对路径、`..`、符号链接逃逸在任何模式都硬拒绝；远程图片不入包（非严格告警，`--strict` 硬拒绝）；`--strict` 下缺失图片引用或缺失蓝图目录直接失败（退出码 2）。
- 构建器只读取允许扩展名的内容文件，跳过凭证类文件名（`.env`、cookie/token/secret/auth 等），不产生也不复制任何凭证字段。
- 内容包只含 JSON 与图片，不执行脚本或加载 DLL。`content_license` 为 `private-local-no-redistribution`，未取得书面授权前不得进入 Mod 发布目录。

## manifest.json

| 字段 | 含义 |
| --- | --- |
| `schema_version` / `pack_id` / `generated_at` | 契约版本、固定包 ID、UTC ISO-8601 构建时间 |
| `content_license` | 固定 `private-local-no-redistribution` |
| `code_content_separation` | 声明代码与内容独立分发；本地私有包不得入 Git 或未授权发布 |
| `sources.yuque` | `provided`、`exists`、`articles`、`toc_document_nodes`、`toc_title_nodes`、`toc_doc_links`、`missing_toc_docs_count`、`missing_toc_docs[]`、`image_references`、`source_image_files`、`packed_asset_files`、`packed_asset_bytes` |
| `sources.blueprints` | `source_dir`、`scanned`、`accepted`、`rejected`、`total_buildings`、`total_settings`、`prefab_totals[]` |
| `files[]` | 除 manifest 外的全部 JSON 产物：`path`、`bytes`、`sha256` |
| `assets` | `count`、`bytes`、`digest`（排序后的 `path\tsha256` 聚合哈希）、`path_template`、`hash_in_filename` |
| `warnings[]` | 非严格模式下的缺失图片/链接等告警；严格模式直接失败 |

校验顺序：读取 manifest → 校验 `schema_version` → 逐个核对 `files[].bytes/sha256` → 校验文章正文与图片引用存在；资产文件名即 SHA-256，可按需校验内容。

## articles.json

`articles[]` 每项含 `id`、`title`、`chapter_path[]`（去 UUID 的章节路径）、`summary`（清洗后短摘要）、`body_ref`（`articles/<id>.json`）、`images[]`、`image_count`、`tags[]`、`source`（`relative_path`、`uuid`、`updated_at`）。`images[]` 每项为 `asset`、`sha256`、`bytes`、`alt`。

正文文件 `articles/<id>.json` 含 `schema_version`、`id`、`title`、`plain_text`（清洗后的纯文本）与 `sections[]`（`index`、`heading`、`text`）。清洗移除 HTML 标签、Markdown 强调/代码/链接语法与表格竖线，保留标题层级与段落。

## blueprints-index.json

只扫描用户蓝图目录顶层的 `*.blueprint`（跳过 `._*` 与子目录），逐文件解析并要求 `blueprintVersion == 3` 与 `buildings[]`。损坏 JSON、非 v3 或非法结构会硬拒绝并退出。

`blueprints[]` 每项含 `id`、`name`（`friendlyname`）、`file`（相对文件名）、`blueprint_version`、`building_count`、`settings_count`（`buildingData` 项数之和）、`distinct_prefab_count`、`top_prefabs[]`（按 `buildingdef` 计数取前 10，字段 `prefab_id`、`count`）、`tags[]`、`sha256`、`valid`。顶层另含 `blueprint_count` 与全局 `prefab_totals[]`（前 20）。

`tags[]` 自动推导：先按名称关键词映射主题（养殖、种植、制氧、火山与地热、石化、冶炼与工业、火箭与太空、基地布局、辐射、消毒、温控、电力、液体管理、自动化），再按主要 prefab 信号补标签，无命中记 `未分类`。

## search-index.json

顶层字段：`schema_version`、`tokenizer`（`cjk-bigram+ascii-lower-inverted`）、`field_bits`（`title=1`、`tag=2`、`body=4`）、`doc_count`、`term_count`、`char_count`、`docs[]`、`terms`、`chars`。

- `docs[]` 顺序即 `doc_index`，含 `id`、`kind`（`article`/`blueprint`）、`title`、`tags[]`、`ref`。
- `terms` 为 `token -> [[doc_index, field_mask], ...]`；中文按连续汉字切二元组，英文/数字按小写词元并拆分 camelCase/下划线/连字符，蓝图 prefabId 也以 `body` 位入索引。
- `chars` 为单汉字回退：`char -> [[doc_index, field_mask], ...]`，供单字查询使用。当前不含拼音词典，别名可在构建时追加到 `terms`。
- 查询时对输入做同样切词，命中记分按 `title > tag > body` 加权；索引与 manifest 一同版本校验，不匹配时拒绝加载并重建。

## 构建与严格模式

```bash
/opt/homebrew/bin/python3.13 tools/build_content_pack.py \
  --yuque-dir /Users/yvan/Code/QY-Mod/local-data/yuque-raw \
  --blueprints-dir "$HOME/Library/Application Support/unity.Klei.Oxygen Not Included/blueprints" \
  --out-dir /Users/yvan/Code/QY-Mod/local-data/pack --strict
```

`--yuque-dir` 省略或不存在时仅构建蓝图索引，并在 manifest 标记 `articles=0`（严格模式同样允许）。`--strict` 将缺失引用与缺失蓝图目录升级为硬错误；损坏蓝图 JSON、路径穿越、符号链接逃逸在任何模式都硬拒绝。已生成包可用 `--validate-only --out-dir <dir>` 校验。
