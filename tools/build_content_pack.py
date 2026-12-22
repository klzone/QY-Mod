#!/opt/homebrew/bin/python3.13
"""Build or validate the local private OniPlus P1 content pack (stdlib only)."""
from __future__ import annotations

import argparse
import hashlib
import html
import json
import os
import re
import shutil
import sys
import unicodedata
from collections import Counter, defaultdict
from datetime import datetime, timezone
from pathlib import Path, PurePosixPath
from typing import Any
from urllib.parse import unquote, urlparse

SCHEMA_VERSION = 1
PACK_ID = "onipack-p1-local"
CONTENT_LICENSE = "private-local-no-redistribution"
DEFAULT_BLUEPRINTS_DIR = (
    Path.home()
    / "Library"
    / "Application Support"
    / "unity.Klei.Oxygen Not Included"
    / "blueprints"
)
IMAGE_EXTENSIONS = {".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg"}
SENSITIVE_STEM_RE = re.compile(
    r"(?:^|[._-])(?:cookie|cookies|credential|credentials|secret|secrets|token|tokens|"
    r"session|sessions|auth|password)(?:$|[._-])",
    re.IGNORECASE,
)
SENSITIVE_SUFFIXES = {".pem", ".key", ".p12", ".crt", ".sqlite", ".db"}
UUID_SUFFIX_RE = re.compile(r"_([A-Za-z0-9_-]{8,})$")
MD_IMAGE_RE = re.compile(r"!\[([^\]]*)\]\(([^)]+)\)")
HTML_IMAGE_RE = re.compile(
    r"<img\b[^>]*?\bsrc\s*=\s*[\"']([^\"']+)[\"'][^>]*>", re.IGNORECASE
)
MD_LINK_RE = re.compile(r"(?<!!)\[([^\]]*)\]\(([^)]+)\)")
HTML_LINK_RE = re.compile(
    r"<a\b[^>]*?\bhref\s*=\s*[\"']([^\"']+)[\"'][^>]*>", re.IGNORECASE
)
HEADING_LINE_RE = re.compile(r"^(#{1,6})\s+(.+?)\s*#*\s*$")
BOILERPLATE_LINE_RE = re.compile(
    r"^(?:作者|更新日期|原文地址|来源|编辑|最后更新)\s*[:：]"
)

FIELD_TITLE = 1
FIELD_TAG = 2
FIELD_BODY = 4

CHAPTER_TAGS = {
    "基础知识数据与游戏小技巧": "基础知识",
    "基地各类布局": "基地布局",
    "制氧模块": "制氧",
    "种植模块": "种植",
    "养殖模块": "养殖",
    "工业模块": "工业",
    "太空员舱内部布局": "火箭与太空",
    "间歇泉_火山开发": "火山与地热",
    "辐射相关": "辐射",
    "DLC太空_火箭相关": "火箭与太空",
    "本体太空_火箭相关": "火箭与太空",
    "各类小型装置": "小型装置",
    "旧的模块在此（旧模块都别抄）": "旧模块",
}

BLUEPRINT_NAME_TAG_RULES: list[tuple[str, tuple[str, ...]]] = [
    ("养殖", ("养殖", "喂养", "牧场", "畜牧", "繁殖", "孵化", "蛋卷", "哈奇", "甲虫", "狐鹿", "逸晰", "鹦鹉", "尖兽", "发光虫", "树鼠", "壁虎", "海牛")),
    ("种植", ("种植", "农田", "植物", "树", "麦", "玉米", "乔木", "花", "果", "灌木")),
    ("制氧", ("制氧", "氧气", "电解", "液氧", "液氢")),
    ("火山与地热", ("火山", "间歇泉", "喷孔", "地热", "储油石", "油石")),
    ("石化", ("裂化", "裂解", "炼油", "原油", "塑料", "压塑", "石油", "蒸馏", "乙醇")),
    ("冶炼与工业", ("炼钢", "炼铁", "炼钨", "精炼", "金属", "工业", "磷")),
    ("火箭与太空", ("火箭", "太空", "太阳能", "扫描", "太空员舱")),
    ("基地布局", ("基地", "布局", "开拓仓", "研究仓")),
    ("辐射", ("辐射", "反应堆")),
    ("消毒", ("消毒", "杀菌")),
    ("温控", ("冷却", "降温", "液冷", "保鲜", "厨房", "温控", "热量", "冷")),
    ("电力", ("发电", "电池", "电路", "电线", "电力", "电网", "蒸汽机", "电弧", "汞灯", "发电机")),
    ("液体管理", ("水库", "储水", "液库", "水门", "液")),
    ("自动化", ("自动化", "计时", "逻辑", "信号")),
]

BLUEPRINT_PREFAB_TAG_RULES: list[tuple[str, set[str]]] = [
    ("养殖", {"RanchStation", "CreatureFeeder", "CritterDropOff", "CritterPickUp", "ShearingStation", "MilkFeeder", "EggCracker", "AirBorneCritterCondo"}),
    ("种植", {"FarmTile", "HydroponicFarm", "PlanterBox"}),
    ("温控", {"SteamTurbine2", "SteamTurbine", "LiquidConditioner", "LiquidHeater", "ThermalBlock", "Refrigerator"}),
    ("制氧", {"Electrolyzer"}),
    ("石化", {"OilRefinery", "Polymerizer"}),
    ("冶炼与工业", {"MetalRefinery", "RockCrusher", "Kiln"}),
    ("辐射", {"HighEnergyParticleRedirector", "HighEnergyParticleSpawner", "NuclearResearchCenter", "HEPBattery"}),
    ("火箭与太空", {"RocketControlStation", "RocketInteriorGasOutput", "RocketInteriorPowerPlug", "ClusterTelescopeEnclosed", "OrbitalResearchCenter"}),
    ("自动化", {"LogicTimerSensor", "LogicGateAND", "LogicGateOR", "LogicGateNOT", "LogicGateFILTER", "LogicGateBUFFER", "LogicCritterCountSensor", "LogicSwitch"}),
    ("电力", {"PowerTransformer", "Battery", "BatterySmart", "HydrogenGenerator", "PetroleumGenerator", "MethaneGenerator", "SolarPanel", "ManualGenerator"}),
    ("液体管理", {"LiquidReservoir", "LiquidPump", "Desalinator", "WaterPurifier"}),
]


class BuildError(Exception):
    """Fatal input, schema, or path-safety violation."""


def _sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _sha256_file(path: Path) -> tuple[str, int]:
    digest = hashlib.sha256()
    size = 0
    with path.open("rb") as handle:
        while True:
            chunk = handle.read(1024 * 1024)
            if not chunk:
                break
            size += len(chunk)
            digest.update(chunk)
    return digest.hexdigest(), size


def _is_within(path: Path, root: Path) -> bool:
    try:
        path.resolve().relative_to(root.resolve())
        return True
    except ValueError:
        return False


def _is_sensitive_name(name: str) -> bool:
    low = name.lower()
    if low.startswith(".") and low not in {".", ".."}:
        return True
    if Path(low).suffix in SENSITIVE_SUFFIXES:
        return True
    stem = Path(low).stem if Path(low).suffix else low
    return bool(SENSITIVE_STEM_RE.search(stem)) or bool(SENSITIVE_STEM_RE.search(low))


def _rel_posix(path: Path, base: Path) -> str:
    return path.resolve().relative_to(base.resolve()).as_posix()


def _validate_relative_path(value: str, *, base: Path, label: str) -> Path:
    raw = value.replace("\\", "/")
    pure = PurePosixPath(raw)
    if pure.is_absolute() or raw.startswith("~") or re.match(r"^[A-Za-z]:[\\/]", raw):
        raise BuildError(f"absolute path rejected ({label}): {value}")
    if any(part == ".." for part in pure.parts):
        raise BuildError(f"path traversal rejected ({label}): {value}")
    if any(_is_sensitive_name(part) for part in pure.parts):
        raise BuildError(f"sensitive file rejected ({label}): {value}")
    candidate = (base / Path(*pure.parts)).resolve()
    if not _is_within(candidate, base):
        raise BuildError(f"path escapes content root ({label}): {value}")
    return candidate


def _split_markdown_target(raw: str) -> str:
    value = raw.strip()
    if value.startswith("<") and ">" in value:
        return value[1 : value.index(">")]
    parts = value.split()
    return parts[0] if parts else ""


def _resolve_reference(
    raw_target: str,
    source_file: Path,
    base: Path,
    *,
    kind: str,
    strict: bool,
    warnings: list[dict[str, str]],
) -> Path | None:
    target = _split_markdown_target(raw_target)
    if not target:
        raise BuildError(f"empty {kind} reference in {_rel_posix(source_file, base)}")
    parsed = urlparse(target)
    scheme = parsed.scheme.lower()
    if scheme:
        if scheme in {"http", "https"}:
            if kind == "link":
                return None
            warning = {
                "kind": f"remote_{kind}",
                "file": _rel_posix(source_file, base),
                "target": target[:200],
            }
            if strict:
                raise BuildError(
                    f"remote {kind} reference rejected in strict mode: "
                    f"{warning['file']} -> {warning['target']}"
                )
            warnings.append(warning)
            return None
        if kind == "link" and scheme in {"mailto", "tel"}:
            return None
        raise BuildError(
            f"unsupported {kind} reference scheme rejected: {scheme}: {target[:200]}"
        )
    if target.startswith("#"):
        return None
    decoded = unquote(target.replace("\\", "/"))
    pure = PurePosixPath(decoded)
    if pure.is_absolute() or re.match(r"^[A-Za-z]:[\\/]", decoded):
        raise BuildError(
            f"absolute {kind} reference rejected: {_rel_posix(source_file, base)} -> {decoded}"
        )
    if any(part == ".." for part in pure.parts):
        raise BuildError(
            f"path traversal rejected in {kind} reference: "
            f"{_rel_posix(source_file, base)} -> {decoded}"
        )
    if any(_is_sensitive_name(part) for part in pure.parts):
        raise BuildError(
            f"sensitive file {kind} reference rejected: "
            f"{_rel_posix(source_file, base)} -> {decoded}"
        )
    candidate = (source_file.parent / Path(*pure.parts)).resolve()
    if not _is_within(candidate, base):
        raise BuildError(
            f"{kind} reference escapes content root: "
            f"{_rel_posix(source_file, base)} -> {decoded}"
        )
    if kind == "image" and candidate.suffix.lower() not in IMAGE_EXTENSIONS:
        raise BuildError(f"unsupported image extension rejected: {decoded}")
    return candidate


def _clean_inline(text: str) -> str:
    cleaned = clean_markdown_text(text)
    return cleaned.splitlines()[0].strip() if cleaned else ""


def clean_markdown_text(text: str) -> str:
    """Strip common Markdown/HTML markup into readable plain text."""
    value = text.replace("\r\n", "\n").replace("\r", "\n")
    value = re.sub(r"<(script|style)\b[^>]*>.*?</\1\s*>", " ", value, flags=re.I | re.S)
    value = re.sub(r"<!--.*?-->", " ", value, flags=re.S)
    value = MD_IMAGE_RE.sub(" ", value)
    value = HTML_IMAGE_RE.sub(" ", value)
    value = re.sub(r"<br\s*/?>", "\n", value, flags=re.I)
    value = re.sub(
        r"</?(?:p|div|li|tr|h[1-6]|blockquote|section|article|table|ul|ol)\b[^>]*>",
        "\n",
        value,
        flags=re.I,
    )
    value = re.sub(r"</?(?:td|th)\b[^>]*>", " ", value, flags=re.I)
    value = re.sub(r"<[^>]+>", "", value)
    value = html.unescape(value).replace("\xa0", " ")
    value = re.sub(r"^\s*\[[^\]]+\]:\s*\S+.*$", "", value, flags=re.M)
    value = re.sub(r"!\[[^\]]*\]\([^)]*\)", "", value)
    value = re.sub(r"!\[[^\]]*\]\[[^\]]*\]", "", value)
    value = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", value)
    value = re.sub(r"\[([^\]]*)\]\[[^\]]*\]", r"\1", value)
    value = re.sub(r"`([^`]*)`", r"\1", value)
    value = re.sub(r"\*\*([^*]+)\*\*", r"\1", value)
    value = re.sub(r"__([^_]+)__", r"\1", value)
    value = re.sub(r"~~([^~]+)~~", r"\1", value)
    value = re.sub(r"(?<!\*)\*([^*\n]+)\*(?!\*)", r"\1", value)
    value = value.replace("**", "").replace("__", "").replace("`", "")

    lines: list[str] = []
    in_fence = False
    for raw_line in value.splitlines():
        line = raw_line.strip()
        if re.match(r"^(```|~~~)", line):
            in_fence = not in_fence
            continue
        if not in_fence:
            if re.match(r"^([-*_])(\s*\1){2,}$", line):
                lines.append("")
                continue
            if re.match(r"^\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?$", line):
                lines.append("")
                continue
            line = re.sub(r"^#{1,6}\s+", "", line)
            line = re.sub(r"^>\s*", "", line)
            line = re.sub(r"^[-*+]\s+", "", line)
            line = re.sub(r"^\d+[.)]\s+", "", line)
        if "|" in line:
            line = line.replace("|", " ")
        line = re.sub(r"[ \t]+", " ", line).strip()
        lines.append(line)
    result = "\n".join(lines)
    result = re.sub(r"\n{3,}", "\n\n", result)
    return result.strip()


def extract_markdown_title(text: str) -> str:
    in_fence = False
    for line in text.splitlines():
        stripped = line.strip()
        if re.match(r"^(```|~~~)", stripped):
            in_fence = not in_fence
            continue
        if in_fence:
            continue
        match = HEADING_LINE_RE.match(stripped)
        if match:
            return _clean_inline(match.group(2))
    return ""


def split_markdown_sections(raw_text: str, title: str) -> list[dict[str, Any]]:
    sections: list[dict[str, Any]] = []
    heading = ""
    buffer: list[str] = []
    in_fence = False

    def flush() -> None:
        nonlocal heading, buffer
        body = clean_markdown_text("\n".join(buffer))
        if heading or body:
            sections.append({"index": len(sections), "heading": heading, "text": body})
        heading = ""
        buffer = []

    for line in raw_text.splitlines():
        stripped = line.strip()
        if re.match(r"^(```|~~~)", stripped):
            in_fence = not in_fence
            buffer.append(line)
            continue
        if not in_fence:
            match = HEADING_LINE_RE.match(stripped)
            if match:
                flush()
                heading = _clean_inline(match.group(2))
                continue
        buffer.append(line)
    flush()
    return sections


def _plain_text_from_sections(sections: list[dict[str, Any]], title: str) -> str:
    parts: list[str] = []
    for section in sections:
        heading = str(section.get("heading") or "")
        text = str(section.get("text") or "")
        if heading and not (section.get("index") == 0 and heading == title):
            parts.append(heading)
        if text:
            parts.append(text)
    return "\n\n".join(parts).strip()


def build_summary(plain_text: str, title: str, limit: int = 120) -> str:
    lines: list[str] = []
    for line in plain_text.splitlines():
        stripped = re.sub(r"\s+", " ", line).strip()
        if not stripped or stripped == title or BOILERPLATE_LINE_RE.match(stripped):
            continue
        lines.append(stripped)
        if len(" ".join(lines)) >= limit:
            break
    summary = " ".join(lines).strip()
    if len(summary) > limit:
        summary = summary[:limit].rstrip() + "…"
    return summary


def tokenize_for_search(text: str) -> tuple[set[str], set[str]]:
    """Return (terms, single_cjk_chars) for the inverted search index."""
    normalized = unicodedata.normalize("NFKC", text)
    terms: set[str] = set()
    chars: set[str] = set()
    for run in re.findall(r"[\u3400-\u4dbf\u4e00-\u9fff]+", normalized):
        for char in run:
            chars.add(char)
        for index in range(len(run) - 1):
            terms.add(run[index : index + 2])
    for raw in re.findall(r"[A-Za-z0-9_+\-]+", normalized):
        full = raw.lower()
        if len(full) >= 2 or full.isdigit():
            terms.add(full)
        for part in re.split(r"[_+\-]+", raw):
            if not part:
                continue
            for piece in re.split(r"(?<=[a-z0-9])(?=[A-Z])", part):
                token = piece.lower()
                if len(token) >= 2 or token.isdigit():
                    terms.add(token)
    return terms, chars


def _derive_article_tags(title: str, chapter_path: list[str]) -> list[str]:
    tags: list[str] = []
    seen: set[str] = set()

    def add(tag: str | None) -> None:
        if tag and tag not in seen:
            seen.add(tag)
            tags.append(tag)

    for part in chapter_path:
        add(CHAPTER_TAGS.get(part))
    haystack = (title + " " + " ".join(chapter_path)).lower()
    for tag, keywords in BLUEPRINT_NAME_TAG_RULES:
        if any(keyword.lower() in haystack for keyword in keywords):
            add(tag)
    if not tags:
        add("未分类")
    return tags[:8]


def _derive_blueprint_tags(name: str, prefab_counts: Counter[str]) -> list[str]:
    tags: list[str] = []
    seen: set[str] = set()

    def add(tag: str) -> None:
        if tag not in seen:
            seen.add(tag)
            tags.append(tag)

    haystack = name.lower()
    for tag, keywords in BLUEPRINT_NAME_TAG_RULES:
        if any(keyword.lower() in haystack for keyword in keywords):
            add(tag)
    prefabs = set(prefab_counts)
    for tag, signals in BLUEPRINT_PREFAB_TAG_RULES:
        if prefabs & signals:
            add(tag)
    if not tags:
        add("未分类")
    return tags[:8]


def _scan_blueprints(
    directory: Path | None,
    *,
    strict: bool,
    warnings: list[dict[str, str]],
) -> tuple[list[dict[str, Any]], dict[str, Any]]:
    stats: dict[str, Any] = {
        "provided": bool(directory),
        "exists": False,
        "scanned": 0,
        "accepted": 0,
        "rejected": 0,
        "total_buildings": 0,
        "total_settings": 0,
    }
    if directory is None:
        return [], stats
    raw_dir = Path(directory)
    if not raw_dir.exists():
        warning = {"kind": "blueprints_dir_missing", "target": str(raw_dir)}
        if strict:
            raise BuildError(f"blueprints directory does not exist: {raw_dir}")
        warnings.append(warning)
        return [], stats
    if not raw_dir.is_dir():
        raise BuildError(f"blueprints directory is not a directory: {raw_dir}")
    root = raw_dir.resolve()
    stats["exists"] = True
    entries: list[dict[str, Any]] = []
    prefab_totals: Counter[str] = Counter()
    used_ids: set[str] = set()
    files = sorted(
        (
            item
            for item in root.iterdir()
            if item.is_file()
            and not item.name.startswith("._")
            and item.name.lower().endswith(".blueprint")
        ),
        key=lambda item: item.name.casefold(),
    )
    for path in files:
        if _is_sensitive_name(path.name):
            warnings.append({"kind": "skipped_sensitive_file", "file": path.name})
            continue
        if not _is_within(path.resolve(), root):
            raise BuildError(f"blueprint symlink escapes directory: {path.name}")
        data = path.read_bytes()
        try:
            text = data.decode("utf-8-sig")
        except UnicodeDecodeError as exc:
            raise BuildError(f"corrupt blueprint encoding rejected: {path.name}: {exc}") from exc
        try:
            document = json.loads(text)
        except json.JSONDecodeError as exc:
            raise BuildError(
                f"corrupt blueprint JSON rejected: {path.name}: "
                f"{exc.msg} (line {exc.lineno})"
            ) from exc
        if not isinstance(document, dict):
            raise BuildError(f"blueprint JSON root must be an object: {path.name}")
        version = document.get("blueprintVersion")
        if isinstance(version, bool) or not isinstance(version, int) or version != 3:
            raise BuildError(
                f"unsupported blueprintVersion rejected: {path.name}: {version!r} (expected 3)"
            )
        buildings = document.get("buildings")
        if not isinstance(buildings, list):
            raise BuildError(f"blueprint missing buildings list rejected: {path.name}")
        counts: Counter[str] = Counter()
        settings = 0
        for index, building in enumerate(buildings):
            if not isinstance(building, dict):
                raise BuildError(
                    f"blueprint building entry is not an object rejected: "
                    f"{path.name} buildings[{index}]"
                )
            building_data = building.get("buildingData", [])
            if building_data is None:
                building_data = []
            if not isinstance(building_data, list):
                raise BuildError(
                    f"blueprint buildingData is not a list rejected: "
                    f"{path.name} buildings[{index}]"
                )
            settings += len(building_data)
            prefab = building.get("buildingdef")
            if isinstance(prefab, str) and prefab.strip():
                counts[prefab.strip()] += 1
            else:
                warnings.append(
                    {
                        "kind": "blueprint_missing_buildingdef",
                        "file": path.name,
                        "target": f"buildings[{index}]",
                    }
                )
        friendly = document.get("friendlyname")
        name = friendly.strip() if isinstance(friendly, str) and friendly.strip() else path.stem
        base_id = "bp-" + _sha256_bytes(path.name.encode("utf-8"))[:12]
        blueprint_id = base_id
        suffix = 2
        while blueprint_id in used_ids:
            blueprint_id = f"{base_id}-{suffix}"
            suffix += 1
        used_ids.add(blueprint_id)
        top_prefabs = [
            {"prefab_id": prefab_id, "count": count}
            for prefab_id, count in sorted(
                counts.items(), key=lambda pair: (-pair[1], pair[0])
            )[:10]
        ]
        tags = _derive_blueprint_tags(name, counts)
        entry = {
            "id": blueprint_id,
            "name": name,
            "file": path.name,
            "blueprint_version": version,
            "building_count": len(buildings),
            "settings_count": settings,
            "distinct_prefab_count": len(counts),
            "top_prefabs": top_prefabs,
            "tags": tags,
            "sha256": _sha256_bytes(data),
            "valid": True,
        }
        entries.append(entry)
        prefab_totals.update(counts)
        stats["scanned"] += 1
        stats["accepted"] += 1
        stats["total_buildings"] += len(buildings)
        stats["total_settings"] += settings
    stats["prefab_totals"] = [
        {"prefab_id": prefab_id, "count": count}
        for prefab_id, count in sorted(
            prefab_totals.items(), key=lambda pair: (-pair[1], pair[0])
        )[:20]
    ]
    return entries, stats


def _discover_yuque_base(root: Path) -> Path:
    if (root / "index.md").is_file():
        return root
    direct_md = [item for item in root.iterdir() if item.is_file() and item.suffix.lower() == ".md"]
    if direct_md:
        return root
    subdirs = [
        item
        for item in root.iterdir()
        if item.is_dir()
        and not item.name.startswith(".")
        and item.name.lower() not in {"img", "images", "assets"}
    ]
    if len(subdirs) == 1 and any(subdirs[0].rglob("*.md")):
        return subdirs[0]
    return root


def _strip_uuid_suffix(part: str) -> str:
    stripped = UUID_SUFFIX_RE.sub("", part).strip()
    return stripped or part


def _load_progress(base: Path) -> tuple[list[dict[str, Any]], int] | None:
    progress_path = base / "progress.json"
    if not progress_path.exists():
        return None
    if not progress_path.is_file():
        raise BuildError(f"progress.json is not a file: {progress_path}")
    if not _is_within(progress_path.resolve(), base):
        raise BuildError(f"progress.json escapes content root: {progress_path}")
    try:
        document = json.loads(progress_path.read_text(encoding="utf-8-sig"))
    except (json.JSONDecodeError, UnicodeDecodeError) as exc:
        raise BuildError(f"corrupt progress.json rejected: {exc}") from exc
    if not isinstance(document, list):
        raise BuildError("corrupt progress.json rejected: root must be a list")
    docs: list[dict[str, Any]] = []
    title_nodes = 0
    for index, entry in enumerate(document):
        if not isinstance(entry, dict):
            raise BuildError(f"corrupt progress.json rejected: entries[{index}] is not an object")
        toc = entry.get("toc")
        if not isinstance(toc, dict):
            raise BuildError(f"corrupt progress.json rejected: entries[{index}].toc is not an object")
        toc_type = toc.get("type")
        if toc_type == "TITLE":
            title_nodes += 1
        elif toc_type == "DOC":
            docs.append(entry)
    return docs, title_nodes


def _extract_images_and_links(
    raw_text: str,
    source_file: Path,
    base: Path,
    *,
    strict: bool,
    warnings: list[dict[str, str]],
    image_cache: dict[Path, tuple[str, int]],
    asset_jobs: dict[str, Path],
    asset_sha: dict[str, str],
    asset_sizes: dict[str, int],
) -> tuple[str, list[dict[str, Any]], int]:
    images: list[dict[str, Any]] = []
    seen_assets: set[str] = set()
    image_references = 0

    def add_image(alt: str, raw_target: str) -> None:
        nonlocal image_references
        image_references += 1
        resolved = _resolve_reference(
            raw_target,
            source_file,
            base,
            kind="image",
            strict=strict,
            warnings=warnings,
        )
        if resolved is None:
            return
        if not resolved.is_file():
            warning = {
                "kind": "missing_image",
                "file": _rel_posix(source_file, base),
                "target": _split_markdown_target(raw_target)[:200],
            }
            if strict:
                raise BuildError(
                    f"missing image reference rejected in strict mode: "
                    f"{warning['file']} -> {warning['target']}"
                )
            warnings.append(warning)
            return
        if resolved not in image_cache:
            image_cache[resolved] = _sha256_file(resolved)
        digest, size = image_cache[resolved]
        extension = resolved.suffix.lower()
        asset_rel = f"assets/{digest}{extension}"
        asset_jobs[asset_rel] = resolved
        asset_sha[asset_rel] = digest
        asset_sizes[asset_rel] = size
        if asset_rel not in seen_assets:
            seen_assets.add(asset_rel)
            images.append(
                {
                    "asset": asset_rel,
                    "sha256": digest,
                    "bytes": size,
                    "alt": _clean_inline(alt)[:120],
                }
            )

    def replace_md_image(match: re.Match[str]) -> str:
        add_image(match.group(1), match.group(2))
        return ""

    text = MD_IMAGE_RE.sub(replace_md_image, raw_text)

    def replace_html_image(match: re.Match[str]) -> str:
        add_image("", match.group(1))
        return ""

    text = HTML_IMAGE_RE.sub(replace_html_image, text)

    def validate_link(raw_target: str) -> None:
        resolved = _resolve_reference(
            raw_target,
            source_file,
            base,
            kind="link",
            strict=strict,
            warnings=warnings,
        )
        if resolved is not None and not resolved.exists():
            warning = {
                "kind": "missing_link",
                "file": _rel_posix(source_file, base),
                "target": _split_markdown_target(raw_target)[:200],
            }
            if strict:
                raise BuildError(
                    f"missing link reference rejected in strict mode: "
                    f"{warning['file']} -> {warning['target']}"
                )
            warnings.append(warning)

    for match in MD_LINK_RE.finditer(text):
        validate_link(match.group(2))
    for match in HTML_LINK_RE.finditer(text):
        validate_link(match.group(1))
    return text, images, image_references


def _scan_yuque(
    directory: Path | None,
    *,
    strict: bool,
    warnings: list[dict[str, str]],
    image_cache: dict[Path, tuple[str, int]],
    asset_jobs: dict[str, Path],
    asset_sha: dict[str, str],
    asset_sizes: dict[str, int],
) -> dict[str, Any]:
    stats: dict[str, Any] = {
        "provided": bool(directory),
        "exists": False,
        "articles": 0,
        "toc_document_nodes": 0,
        "toc_title_nodes": 0,
        "toc_doc_links": 0,
        "missing_toc_docs_count": 0,
        "image_references": 0,
        "source_image_files": 0,
    }
    empty = {
        "articles": [],
        "bodies": {},
        "stats": stats,
        "missing_toc_docs": [],
    }
    if directory is None:
        warnings.append({"kind": "yuque_dir_not_provided", "target": ""})
        return empty
    raw_dir = Path(directory)
    if not raw_dir.exists():
        warnings.append(
            {"kind": "yuque_dir_missing_build_blueprints_only", "target": str(raw_dir)}
        )
        return empty
    if not raw_dir.is_dir():
        raise BuildError(f"yuque directory is not a directory: {raw_dir}")
    root = raw_dir.resolve()
    stats["exists"] = True
    base = _discover_yuque_base(root)
    if not _is_within(base, root):
        raise BuildError(f"yuque content base escapes input directory: {base}")

    progress = _load_progress(base)
    doc_specs: list[dict[str, Any]] = []
    if progress is not None:
        docs, title_nodes = progress
        stats["toc_document_nodes"] = len(docs)
        stats["toc_title_nodes"] = title_nodes
        seen_paths: set[str] = set()
        for entry in docs:
            raw_path = entry.get("path")
            if not isinstance(raw_path, str) or not raw_path.strip():
                raise BuildError("corrupt progress.json rejected: DOC entry missing path")
            if _is_sensitive_name(PurePosixPath(raw_path.replace("\\", "/")).name):
                warnings.append({"kind": "skipped_sensitive_file", "file": raw_path})
                continue
            source_file = _validate_relative_path(raw_path, base=base, label="progress DOC path")
            rel_posix = _rel_posix(source_file, base)
            if rel_posix in seen_paths:
                warnings.append({"kind": "duplicate_progress_entry", "file": rel_posix})
                continue
            seen_paths.add(rel_posix)
            if not source_file.is_file():
                warning = {"kind": "missing_progress_doc", "file": rel_posix}
                if strict:
                    raise BuildError(f"missing progress DOC file rejected in strict mode: {rel_posix}")
                warnings.append(warning)
                continue
            toc = entry.get("toc") if isinstance(entry.get("toc"), dict) else {}
            doc_specs.append(
                {
                    "source_file": source_file,
                    "rel_posix": rel_posix,
                    "title": toc.get("title") if isinstance(toc.get("title"), str) else None,
                    "uuid": toc.get("uuid") if isinstance(toc.get("uuid"), str) else None,
                    "updated_at": entry.get("contentUpdatedAt")
                    if isinstance(entry.get("contentUpdatedAt"), str)
                    else None,
                }
            )
    else:
        md_files = sorted(
            (
                item
                for item in base.rglob("*.md")
                if item.is_file() and item.resolve() != (base / "index.md").resolve()
            ),
            key=lambda item: _rel_posix(item, base).casefold(),
        )
        for source_file in md_files:
            if not _is_within(source_file, base):
                raise BuildError(
                    f"markdown symlink escapes content root: {source_file.name}"
                )
            rel_posix = _rel_posix(source_file, base)
            if _is_sensitive_name(source_file.name):
                warnings.append({"kind": "skipped_sensitive_file", "file": rel_posix})
                continue
            match = UUID_SUFFIX_RE.search(source_file.stem)
            doc_specs.append(
                {
                    "source_file": source_file,
                    "rel_posix": rel_posix,
                    "title": None,
                    "uuid": match.group(1) if match else None,
                    "updated_at": None,
                }
            )
        stats["toc_document_nodes"] = len(doc_specs)

    articles: list[dict[str, Any]] = []
    bodies: dict[str, bytes] = {}
    used_ids: set[str] = set()
    for spec in doc_specs:
        source_file: Path = spec["source_file"]
        rel_posix = spec["rel_posix"]
        try:
            raw_text = source_file.read_text(encoding="utf-8-sig")
        except UnicodeDecodeError as exc:
            raise BuildError(f"corrupt markdown encoding rejected: {rel_posix}: {exc}") from exc
        embedded_title = extract_markdown_title(raw_text)
        title = spec["title"] or embedded_title or _strip_uuid_suffix(source_file.stem)
        title = title.strip()
        stripped_rel = PurePosixPath(rel_posix)
        chapter_path = [_strip_uuid_suffix(part) for part in stripped_rel.parent.parts]
        text_no_images, images, image_references = _extract_images_and_links(
            raw_text,
            source_file,
            base,
            strict=strict,
            warnings=warnings,
            image_cache=image_cache,
            asset_jobs=asset_jobs,
            asset_sha=asset_sha,
            asset_sizes=asset_sizes,
        )
        stats["image_references"] += image_references
        sections = split_markdown_sections(text_no_images, title)
        plain_text = _plain_text_from_sections(sections, title)
        summary = build_summary(plain_text, title)
        tags = _derive_article_tags(title, chapter_path)

        raw_id = spec["uuid"] or ("doc-" + _sha256_bytes(rel_posix.encode("utf-8"))[:12])
        article_id = re.sub(r"[^A-Za-z0-9_-]+", "-", raw_id).strip("-") or "doc"
        if article_id in used_ids:
            article_id = f"{article_id}-{_sha256_bytes(rel_posix.encode('utf-8'))[:6]}"
            counter = 2
            candidate = article_id
            while candidate in used_ids:
                candidate = f"{article_id}-{counter}"
                counter += 1
            article_id = candidate
        used_ids.add(article_id)
        body_ref = f"articles/{article_id}.json"
        body_document = {
            "schema_version": SCHEMA_VERSION,
            "id": article_id,
            "title": title,
            "plain_text": plain_text,
            "sections": sections,
        }
        bodies[body_ref] = _json_bytes(body_document)
        source = {
            "relative_path": rel_posix,
            "uuid": spec["uuid"],
            "updated_at": spec["updated_at"],
        }
        articles.append(
            {
                "id": article_id,
                "title": title,
                "chapter_path": chapter_path,
                "summary": summary,
                "body_ref": body_ref,
                "images": images,
                "image_count": len(images),
                "tags": tags,
                "source": source,
            }
        )

    toc_index = base / "index.md"
    missing_toc_docs: list[dict[str, str]] = []
    if toc_index.is_file() and not _is_sensitive_name(toc_index.name):
        try:
            toc_text = toc_index.read_text(encoding="utf-8-sig")
        except UnicodeDecodeError as exc:
            raise BuildError(f"corrupt root index.md encoding rejected: {exc}") from exc
        for match in MD_LINK_RE.finditer(toc_text):
            raw_target = _split_markdown_target(match.group(2))
            parsed = urlparse(raw_target)
            if parsed.scheme or raw_target.startswith("#"):
                continue
            stats["toc_doc_links"] += 1
            decoded = unquote(raw_target.replace("\\", "/"))
            pure = PurePosixPath(decoded)
            if pure.is_absolute() or any(part == ".." for part in pure.parts):
                raise BuildError(f"path traversal rejected in root index.md link: {decoded}")
            candidate = (base / Path(*pure.parts)).resolve()
            if not _is_within(candidate, base):
                raise BuildError(f"root index.md link escapes content root: {decoded}")
            if not candidate.is_file():
                missing_toc_docs.append(
                    {
                        "title": match.group(1)[:200],
                        "target": decoded[:300],
                    }
                )
    stats["missing_toc_docs_count"] = len(missing_toc_docs)
    stats["articles"] = len(articles)
    stats["source_image_files"] = len(
        {path for path in image_cache.keys() if _is_within(path, base)}
    )
    return {
        "articles": articles,
        "bodies": bodies,
        "stats": stats,
        "missing_toc_docs": missing_toc_docs,
    }


def _build_search_index(
    articles: list[dict[str, Any]],
    bodies: dict[str, bytes],
    blueprints: list[dict[str, Any]],
) -> dict[str, Any]:
    docs: list[dict[str, Any]] = []
    terms_postings: dict[str, list[list[int]]] = defaultdict(list)
    chars_postings: dict[str, list[list[int]]] = defaultdict(list)

    def index_text(doc_index: int, text: str | None, mask: int) -> None:
        if not text:
            return
        terms, chars = tokenize_for_search(text)
        for term in terms:
            postings = terms_postings[term]
            if postings and postings[-1][0] == doc_index:
                postings[-1][1] |= mask
            else:
                postings.append([doc_index, mask])
        for char in chars:
            postings = chars_postings[char]
            if postings and postings[-1][0] == doc_index:
                postings[-1][1] |= mask
            else:
                postings.append([doc_index, mask])

    for article in articles:
        doc_index = len(docs)
        body_bytes = bodies.get(article["body_ref"])
        if body_bytes is None:
            raise BuildError(f"missing article body blob: {article['body_ref']}")
        body_doc = json.loads(body_bytes.decode("utf-8"))
        docs.append(
            {
                "id": article["id"],
                "kind": "article",
                "title": article["title"],
                "tags": article["tags"],
                "ref": f"articles.json#{article['id']}",
            }
        )
        index_text(doc_index, article["title"], FIELD_TITLE)
        index_text(doc_index, " ".join(article["tags"]), FIELD_TAG)
        index_text(doc_index, body_doc.get("plain_text", ""), FIELD_BODY)

    for blueprint in blueprints:
        doc_index = len(docs)
        docs.append(
            {
                "id": blueprint["id"],
                "kind": "blueprint",
                "title": blueprint["name"],
                "tags": blueprint["tags"],
                "ref": f"blueprints-index.json#{blueprint['id']}",
            }
        )
        index_text(doc_index, blueprint["name"], FIELD_TITLE)
        index_text(doc_index, " ".join(blueprint["tags"]), FIELD_TAG)
        index_text(
            doc_index,
            " ".join(item["prefab_id"] for item in blueprint["top_prefabs"]),
            FIELD_BODY,
        )

    return {
        "schema_version": SCHEMA_VERSION,
        "tokenizer": "cjk-bigram+ascii-lower-inverted",
        "field_bits": {"title": FIELD_TITLE, "tag": FIELD_TAG, "body": FIELD_BODY},
        "doc_count": len(docs),
        "term_count": len(terms_postings),
        "char_count": len(chars_postings),
        "docs": docs,
        "terms": {key: terms_postings[key] for key in sorted(terms_postings)},
        "chars": {key: chars_postings[key] for key in sorted(chars_postings)},
    }


def _json_bytes(document: Any, *, compact: bool = False) -> bytes:
    if compact:
        text = json.dumps(document, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    else:
        text = json.dumps(document, ensure_ascii=False, sort_keys=True, indent=2)
    return (text + "\n").encode("utf-8")


def _prepare_out_dir(out_dir: Path, input_dirs: list[Path | None]) -> Path:
    raw_out = Path(out_dir)
    if raw_out.exists() and not raw_out.is_dir():
        raise BuildError(f"output path is not a directory: {raw_out}")
    resolved_out = raw_out.resolve()
    home = Path.home().resolve()
    if resolved_out in {Path("/").resolve(), home, (home / "Library").resolve()}:
        raise BuildError(f"refusing unsafe output directory: {resolved_out}")
    for directory in input_dirs:
        if directory is None or not directory.exists():
            continue
        resolved_input = directory.resolve()
        if resolved_out == resolved_input or _is_within(resolved_out, resolved_input):
            raise BuildError(f"output directory must be outside input directory: {resolved_out}")
        if _is_within(resolved_input, resolved_out):
            raise BuildError(f"input directory must not be inside output directory: {resolved_input}")
    if raw_out.exists():
        entries = list(raw_out.iterdir())
        if entries and not (raw_out / "manifest.json").is_file():
            raise BuildError(
                f"refusing to overwrite non-empty output directory without manifest.json: {raw_out}"
            )
    return raw_out


def _write_atomic(path: Path, data: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_name(path.name + ".tmp")
    temp.write_bytes(data)
    os.replace(temp, path)


def build_pack(
    *,
    yuque_dir: Path | None,
    blueprints_dir: Path | None,
    out_dir: Path,
    strict: bool = False,
    generated_at: str | None = None,
) -> dict[str, Any]:
    out_path = _prepare_out_dir(out_dir, [yuque_dir, blueprints_dir])
    warnings: list[dict[str, str]] = []
    image_cache: dict[Path, tuple[str, int]] = {}
    asset_jobs: dict[str, Path] = {}
    asset_sha: dict[str, str] = {}
    asset_sizes: dict[str, int] = {}

    blueprints, blueprint_stats = _scan_blueprints(
        blueprints_dir, strict=strict, warnings=warnings
    )
    yuque = _scan_yuque(
        yuque_dir,
        strict=strict,
        warnings=warnings,
        image_cache=image_cache,
        asset_jobs=asset_jobs,
        asset_sha=asset_sha,
        asset_sizes=asset_sizes,
    )
    articles = yuque["articles"]
    bodies: dict[str, bytes] = yuque["bodies"]

    articles_index = {
        "schema_version": SCHEMA_VERSION,
        "article_count": len(articles),
        "articles": articles,
    }
    blueprints_index = {
        "schema_version": SCHEMA_VERSION,
        "blueprint_count": len(blueprints),
        "source": "user_top_level_blueprints",
        "blueprints": blueprints,
        "prefab_totals": blueprint_stats.get("prefab_totals", []),
    }
    search_index = _build_search_index(articles, bodies, blueprints)

    json_payloads: dict[str, bytes] = {
        "articles.json": _json_bytes(articles_index),
        "blueprints-index.json": _json_bytes(blueprints_index),
        "search-index.json": _json_bytes(search_index, compact=True),
    }
    for rel_path, data in bodies.items():
        json_payloads[rel_path] = data

    file_entries = [
        {
            "path": rel_path,
            "bytes": len(data),
            "sha256": _sha256_bytes(data),
        }
        for rel_path, data in sorted(json_payloads.items())
    ]
    asset_digest = hashlib.sha256()
    for rel_path in sorted(asset_jobs):
        asset_digest.update(f"{rel_path}\t{asset_sha[rel_path]}\n".encode("utf-8"))
    yuque_stats = dict(yuque["stats"])
    yuque_stats["packed_asset_files"] = len(asset_jobs)
    yuque_stats["packed_asset_bytes"] = sum(asset_sizes.values())
    manifest = {
        "schema_version": SCHEMA_VERSION,
        "pack_id": PACK_ID,
        "generated_at": generated_at
        or datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
        "content_license": CONTENT_LICENSE,
        "code_content_separation": (
            "OniPlus code is distributed separately from this content pack. "
            "This local-private pack must never enter Git or a Mod release "
            "without written redistribution permission."
        ),
        "sources": {
            "yuque": {
                **yuque_stats,
                "missing_toc_docs": yuque["missing_toc_docs"],
            },
            "blueprints": {
                "source_dir": str(Path(blueprints_dir)) if blueprints_dir else None,
                **{key: value for key, value in blueprint_stats.items() if key != "prefab_totals"},
                "prefab_totals": blueprint_stats.get("prefab_totals", []),
            },
        },
        "files": file_entries,
        "assets": {
            "count": len(asset_jobs),
            "bytes": sum(asset_sizes.values()),
            "digest": asset_digest.hexdigest(),
            "path_template": "assets/<sha256><ext>",
            "hash_in_filename": True,
        },
        "warnings": warnings,
    }
    manifest_bytes = _json_bytes(manifest)

    out_path.mkdir(parents=True, exist_ok=True)
    for rel_path, data in json_payloads.items():
        target = out_path / rel_path
        if not _is_within(target.parent, out_path):
            raise BuildError(f"generated path escapes output directory: {rel_path}")
        _write_atomic(target, data)
    for rel_path, source in sorted(asset_jobs.items()):
        target = out_path / rel_path
        if not _is_within(target.parent, out_path):
            raise BuildError(f"asset path escapes output directory: {rel_path}")
        if target.is_file() and target.stat().st_size == asset_sizes[rel_path]:
            continue
        target.parent.mkdir(parents=True, exist_ok=True)
        temp = target.with_name(target.name + ".tmp")
        shutil.copyfile(source, temp)
        os.replace(temp, target)
    _write_atomic(out_path / "manifest.json", manifest_bytes)

    warning_counts = Counter(item.get("kind", "unknown") for item in warnings)
    return {
        "schema_version": SCHEMA_VERSION,
        "out_dir": str(out_path),
        "generated_at": manifest["generated_at"],
        "articles": len(articles),
        "blueprints": len(blueprints),
        "assets": len(asset_jobs),
        "files": len(file_entries),
        "warnings": len(warnings),
        "warning_counts": dict(sorted(warning_counts.items())),
        "yuque": {
            key: value
            for key, value in yuque_stats.items()
            if key not in {"missing_toc_docs"}
        },
        "blueprint_stats": {
            key: value
            for key, value in blueprint_stats.items()
            if key != "prefab_totals"
        },
        "manifest_sha256": _sha256_bytes(manifest_bytes),
    }


def validate_pack(pack_dir: Path, *, verify_assets: bool = True) -> list[str]:
    errors: list[str] = []
    root = Path(pack_dir)
    manifest_path = root / "manifest.json"
    if not manifest_path.is_file():
        return [f"missing manifest.json: {manifest_path}"]
    try:
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    except (json.JSONDecodeError, UnicodeDecodeError) as exc:
        return [f"corrupt manifest.json: {exc}"]
    if not isinstance(manifest, dict):
        return ["manifest.json root must be an object"]
    if manifest.get("schema_version") != SCHEMA_VERSION:
        errors.append(f"unsupported manifest schema_version: {manifest.get('schema_version')!r}")
    files = manifest.get("files")
    if not isinstance(files, list) or not files:
        errors.append("manifest.files must be a non-empty list")
        files = []
    listed: set[str] = set()
    for entry in files:
        if not isinstance(entry, dict):
            errors.append("manifest.files entry is not an object")
            continue
        rel_path = entry.get("path")
        if not isinstance(rel_path, str):
            errors.append("manifest.files entry missing path")
            continue
        pure = PurePosixPath(rel_path.replace("\\", "/"))
        if pure.is_absolute() or any(part == ".." for part in pure.parts):
            errors.append(f"manifest path traversal rejected: {rel_path}")
            continue
        target = root / Path(*pure.parts)
        if not _is_within(target, root):
            errors.append(f"manifest path escapes pack: {rel_path}")
            continue
        if not target.is_file():
            errors.append(f"missing pack file: {rel_path}")
            continue
        data = target.read_bytes()
        if len(data) != entry.get("bytes"):
            errors.append(f"byte size mismatch: {rel_path}")
        if _sha256_bytes(data) != entry.get("sha256"):
            errors.append(f"sha256 mismatch: {rel_path}")
        listed.add(pure.as_posix())
    for required in ("articles.json", "blueprints-index.json", "search-index.json"):
        if required not in listed:
            errors.append(f"manifest.files missing required file: {required}")
    articles_path = root / "articles.json"
    if articles_path.is_file():
        try:
            articles_doc = json.loads(articles_path.read_text(encoding="utf-8"))
        except (json.JSONDecodeError, UnicodeDecodeError) as exc:
            errors.append(f"corrupt articles.json: {exc}")
        else:
            if not isinstance(articles_doc, dict) or articles_doc.get("schema_version") != SCHEMA_VERSION:
                errors.append("articles.json schema_version mismatch")
            else:
                articles = articles_doc.get("articles")
                if not isinstance(articles, list):
                    errors.append("articles.json articles must be a list")
                else:
                    for article in articles:
                        if not isinstance(article, dict):
                            errors.append("articles.json article is not an object")
                            continue
                        body_ref = article.get("body_ref")
                        if not isinstance(body_ref, str) or body_ref not in listed:
                            errors.append(
                                f"article body_ref not listed in manifest.files: "
                                f"{article.get('id')}"
                            )
                        images = article.get("images")
                        if not isinstance(images, list):
                            continue
                        for image in images:
                            if not isinstance(image, dict):
                                errors.append("article image entry is not an object")
                                continue
                            asset_rel = image.get("asset")
                            if not isinstance(asset_rel, str):
                                errors.append("article image missing asset")
                                continue
                            pure = PurePosixPath(asset_rel)
                            if pure.is_absolute() or any(part == ".." for part in pure.parts):
                                errors.append(f"asset path traversal rejected: {asset_rel}")
                                continue
                            asset_path = root / Path(*pure.parts)
                            if not _is_within(asset_path, root):
                                errors.append(f"asset path escapes pack: {asset_rel}")
                                continue
                            if not asset_path.is_file():
                                errors.append(f"missing asset: {asset_rel}")
                                continue
                            if asset_path.stem != image.get("sha256"):
                                errors.append(f"asset filename hash mismatch: {asset_rel}")
                            if verify_assets:
                                digest, size = _sha256_file(asset_path)
                                if digest != image.get("sha256"):
                                    errors.append(f"asset sha256 mismatch: {asset_rel}")
                                if size != image.get("bytes"):
                                    errors.append(f"asset byte size mismatch: {asset_rel}")
    return errors


def _parse_args(argv: list[str] | None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Build or validate the private OniPlus P1 content pack."
    )
    parser.add_argument(
        "--yuque-dir",
        type=Path,
        default=None,
        help="Private yuque-dl output directory (optional; missing builds articles=0).",
    )
    parser.add_argument(
        "--blueprints-dir",
        type=Path,
        default=DEFAULT_BLUEPRINTS_DIR,
        help="Top-level user blueprints directory (read-only, non-recursive).",
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        required=True,
        help="Private content pack output directory outside Git-tracked paths.",
    )
    parser.add_argument(
        "--strict",
        action="store_true",
        help="Fail on missing referenced images or missing input directories.",
    )
    parser.add_argument(
        "--validate-only",
        action="store_true",
        help="Validate an existing pack in --out-dir and exit.",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = _parse_args(argv)
    if args.validate_only:
        errors = validate_pack(args.out_dir, verify_assets=True)
        print(
            json.dumps(
                {"valid": not errors, "errors": errors},
                ensure_ascii=False,
                indent=2,
            )
        )
        return 0 if not errors else 1
    try:
        summary = build_pack(
            yuque_dir=args.yuque_dir,
            blueprints_dir=args.blueprints_dir,
            out_dir=args.out_dir,
            strict=args.strict,
        )
    except BuildError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
