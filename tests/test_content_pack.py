"""Synthetic-fixture tests for the private P1 content pack builder (stdlib only)."""
from __future__ import annotations

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
TOOLS_DIR = REPO_ROOT / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import build_content_pack as bcp  # noqa: E402


def write_text(path: Path, text: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def write_json(path: Path, document: object) -> None:
    write_text(path, json.dumps(document, ensure_ascii=False, indent=2))


def write_fake_png(path: Path, payload: bytes = b"fake-png-bytes") -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + payload)


def make_valid_blueprint(name: str = "测试养殖蓝图") -> dict[str, object]:
    return {
        "blueprintVersion": 3,
        "friendlyname": name,
        "buildings": [
            {
                "buildingdef": "RanchStation",
                "offset": {"x": 0, "y": 0},
                "selected_elements": [1],
                "buildingData": [{"key": "a"}],
            },
            {
                "buildingdef": "FarmTile",
                "offset": {"x": 1, "y": 0},
                "selected_elements": [2],
            },
            {
                "buildingdef": "CreatureFeeder",
                "buildingData": [{"key": "b"}, {"key": "c"}],
            },
        ],
    }


def make_yuque_fixture(root: Path) -> Path:
    kb = root / "合成知识库"
    write_text(
        kb / "index.md",
        "# 合成知识库\n\n"
        "## 制氧模块\n\n"
        "- [合成制氧指南](开篇_AAAA1111BBBB.md)\n"
        "- [高压制氧](制氧模块_CCCC2222DDDD/高压制氧_EEEE3333FFFF.md)\n"
        "- [缺失文档](制氧模块_CCCC2222DDDD/缺失_GGGG4444HHHH.md)\n",
    )
    write_json(
        kb / "progress.json",
        [
            {
                "path": "开篇_AAAA1111BBBB.md",
                "contentUpdatedAt": "2026-12-20T00:00:00Z",
                "toc": {
                    "type": "DOC",
                    "title": "合成制氧指南",
                    "uuid": "AAAA1111BBBB",
                },
            },
            {
                "path": "制氧模块_CCCC2222DDDD",
                "toc": {"type": "TITLE", "title": "制氧模块", "uuid": "CCCC2222DDDD"},
            },
            {
                "path": "制氧模块_CCCC2222DDDD/高压制氧_EEEE3333FFFF.md",
                "contentUpdatedAt": "2026-12-21T00:00:00Z",
                "toc": {
                    "type": "DOC",
                    "title": "高压制氧",
                    "uuid": "EEEE3333FFFF",
                },
            },
        ],
    )
    write_fake_png(kb / "img" / "AAAA1111BBBB" / "a.png", b"image-a")
    write_text(
        kb / "开篇_AAAA1111BBBB.md",
        "# 合成制氧指南\n\n"
        '<font style="color:red;">作者：合成作者</font>\n\n'
        '<font style="color:blue;">更新日期：2026年1月1日</font>\n\n'
        "## 概述\n\n"
        "**缺氧** 制氧模块以 \x60电解\x60 为核心，参考 [外部资料](https://example.com/doc)。\n\n"
        "![示意图](./img/AAAA1111BBBB/a.png)\n\n"
        "| 名称 | 数量 |\n| --- | --- |\n| 电解器 | 2 |\n",
    )
    write_fake_png(kb / "制氧模块_CCCC2222DDDD" / "img" / "EEEE3333FFFF" / "b.png", b"image-b")
    write_text(
        kb / "制氧模块_CCCC2222DDDD" / "高压制氧_EEEE3333FFFF.md",
        "# 高压制氧\n\n"
        "高压制氧配合蒸汽发电与液冷降温，使用多张图片。\n\n"
        "![图1](./img/EEEE3333FFFF/b.png)\n\n"
        "![图1重复](./img/EEEE3333FFFF/b.png)\n",
    )
    write_text(kb / ".env", "YUQUE_TOKEN=do-not-read-or-copy")
    write_json(kb / "cookies.json", {"_yuque_session": "do-not-read-or-copy"})
    return root


class ContentPackTests(unittest.TestCase):
    def run_cli(self, *args: object) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(TOOLS_DIR / "build_content_pack.py"), *map(str, args)],
            capture_output=True,
            text=True,
            check=False,
        )

    def test_positive_build_and_manifest_validation(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            yuque_dir = make_yuque_fixture(tmp / "yuque-raw")
            blueprints_dir = tmp / "blueprints"
            write_json(
                blueprints_dir / "测试养殖蓝图.blueprint",
                make_valid_blueprint("测试养殖蓝图"),
            )
            write_text(blueprints_dir / "._ignored.blueprint", "{broken hidden metadata")
            write_text(blueprints_dir / "note.txt", "not a blueprint")
            write_json(blueprints_dir / "OniPlus-P05-Probe" / "copy.blueprint", make_valid_blueprint())
            out_dir = tmp / "pack"

            summary = bcp.build_pack(
                yuque_dir=yuque_dir,
                blueprints_dir=blueprints_dir,
                out_dir=out_dir,
                strict=True,
                generated_at="2026-12-22T00:00:00Z",
            )
            self.assertEqual(summary["schema_version"], 1)
            self.assertEqual(summary["articles"], 2)
            self.assertEqual(summary["blueprints"], 1)
            self.assertEqual(summary["assets"], 2)
            self.assertEqual(summary["warnings"], 0)
            self.assertEqual(bcp.validate_pack(out_dir, verify_assets=True), [])

            manifest = json.loads((out_dir / "manifest.json").read_text(encoding="utf-8"))
            self.assertEqual(manifest["schema_version"], 1)
            self.assertEqual(manifest["content_license"], "private-local-no-redistribution")
            self.assertIn("separately", manifest["code_content_separation"])
            self.assertEqual(manifest["generated_at"], "2026-12-22T00:00:00Z")
            self.assertEqual(manifest["sources"]["yuque"]["articles"], 2)
            self.assertEqual(manifest["sources"]["yuque"]["toc_title_nodes"], 1)
            self.assertEqual(manifest["sources"]["yuque"]["missing_toc_docs_count"], 1)
            self.assertEqual(len(manifest["sources"]["yuque"]["missing_toc_docs"]), 1)
            self.assertEqual(manifest["sources"]["blueprints"]["accepted"], 1)
            self.assertEqual(manifest["sources"]["blueprints"]["total_buildings"], 3)
            self.assertEqual(manifest["sources"]["blueprints"]["total_settings"], 3)
            self.assertEqual(manifest["assets"]["count"], 2)
            listed_paths = {entry["path"] for entry in manifest["files"]}
            self.assertIn("articles.json", listed_paths)
            self.assertIn("blueprints-index.json", listed_paths)
            self.assertIn("search-index.json", listed_paths)
            self.assertIn("articles/AAAA1111BBBB.json", listed_paths)

            articles = json.loads((out_dir / "articles.json").read_text(encoding="utf-8"))
            self.assertEqual(articles["schema_version"], 1)
            self.assertEqual(articles["article_count"], 2)
            first = next(item for item in articles["articles"] if item["id"] == "AAAA1111BBBB")
            self.assertEqual(first["title"], "合成制氧指南")
            self.assertEqual(first["chapter_path"], [])
            self.assertEqual(first["tags"][0], "制氧")
            self.assertIn("缺氧", first["summary"])
            self.assertNotIn("作者：合成作者", first["summary"])
            self.assertEqual(first["image_count"], 1)
            self.assertTrue((out_dir / first["images"][0]["asset"]).is_file())
            body = json.loads((out_dir / first["body_ref"]).read_text(encoding="utf-8"))
            self.assertIn("缺氧", body["plain_text"])
            self.assertNotIn("<font", body["plain_text"])
            self.assertNotIn("**", body["plain_text"])
            self.assertNotIn("https://example.com", body["plain_text"])
            self.assertGreaterEqual(len(body["sections"]), 2)
            self.assertEqual(body["sections"][1]["heading"], "概述")
            second = next(item for item in articles["articles"] if item["id"] == "EEEE3333FFFF")
            self.assertEqual(second["chapter_path"], ["制氧模块"])
            self.assertIn("制氧", second["tags"])
            self.assertEqual(second["image_count"], 1)

            blueprints = json.loads(
                (out_dir / "blueprints-index.json").read_text(encoding="utf-8")
            )
            self.assertEqual(blueprints["blueprint_count"], 1)
            blueprint = blueprints["blueprints"][0]
            self.assertEqual(blueprint["name"], "测试养殖蓝图")
            self.assertEqual(blueprint["file"], "测试养殖蓝图.blueprint")
            self.assertEqual(blueprint["blueprint_version"], 3)
            self.assertEqual(blueprint["building_count"], 3)
            self.assertEqual(blueprint["settings_count"], 3)
            self.assertEqual(blueprint["top_prefabs"][0]["prefab_id"], "CreatureFeeder")
            self.assertIn("养殖", blueprint["tags"])
            self.assertIn("种植", blueprint["tags"])
            self.assertTrue(blueprint["valid"])

            search = json.loads((out_dir / "search-index.json").read_text(encoding="utf-8"))
            self.assertEqual(search["schema_version"], 1)
            self.assertEqual(search["doc_count"], 3)
            self.assertIn("制氧", search["terms"])
            self.assertIn("氧", search["chars"])
            self.assertIn("ranchstation", search["terms"])
            self.assertIn("creaturefeeder", search["terms"])
            article_doc_indices = [
                index
                for index, doc in enumerate(search["docs"])
                if doc["id"] == "AAAA1111BBBB"
            ]
            self.assertEqual(len(article_doc_indices), 1)
            article_idx = article_doc_indices[0]
            self.assertTrue(
                any(posting[0] == article_idx for posting in search["terms"]["缺氧"])
            )
            self.assertTrue(
                any(posting[0] == article_idx and posting[1] & bcp.FIELD_BODY for posting in search["terms"]["制氧"])
            )

            for secret in ("do-not-read-or-copy", "_yuque_session"):
                for name in ("manifest.json", "articles.json", "search-index.json"):
                    self.assertNotIn(
                        secret,
                        (out_dir / name).read_text(encoding="utf-8"),
                    )
            self.assertFalse(any("cookie" in p.name.lower() for p in out_dir.rglob("*")))
            self.assertFalse(any(p.name == ".env" for p in out_dir.rglob("*")))

            (out_dir / "articles.json").write_text(
                (out_dir / "articles.json").read_text(encoding="utf-8") + " ",
                encoding="utf-8",
            )
            errors = bcp.validate_pack(out_dir, verify_assets=True)
            self.assertTrue(any("sha256 mismatch" in error for error in errors))

    def test_markdown_cleaning_and_chinese_search_tokens(self) -> None:
        raw = (
            '<font style="color:#FBDE28;">作者：测试</font>\n\n'
            "# 缺氧模块\n\n"
            "- **制氧** 与 \x60电解\x60 使用 [参考](https://example.com/a)\n\n"
            "![图](img/a.png)\n\n"
            "| 名称 | 数量 |\n| --- | --- |\n| 电解器 | 2 |\n"
        )
        cleaned = bcp.clean_markdown_text(raw)
        self.assertNotIn("<font", cleaned)
        self.assertNotIn("**", cleaned)
        self.assertNotIn("![", cleaned)
        self.assertNotIn("https://example.com", cleaned)
        self.assertIn("制氧", cleaned)
        self.assertIn("电解器", cleaned)
        self.assertEqual(bcp.extract_markdown_title(raw), "缺氧模块")

        terms, chars = bcp.tokenize_for_search("SteamTurbine 蒸汽发电 合成制氧 缺氧")
        for expected in ("蒸汽", "汽发", "发电", "制氧", "合成", "缺氧", "steam", "turbine", "steamturbine"):
            self.assertIn(expected, terms)
        self.assertIn("氧", chars)
        self.assertIn("汽", chars)

    def test_corrupt_blueprint_json_and_wrong_version_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            blueprints_dir = tmp / "blueprints"
            write_text(blueprints_dir / "损坏.blueprint", "{not valid json")
            out_dir = tmp / "pack"
            with self.assertRaises(bcp.BuildError) as ctx:
                bcp.build_pack(
                    yuque_dir=None,
                    blueprints_dir=blueprints_dir,
                    out_dir=out_dir,
                    strict=False,
                )
            self.assertIn("corrupt blueprint JSON rejected", str(ctx.exception))
            self.assertIn("损坏.blueprint", str(ctx.exception))
            self.assertFalse((out_dir / "manifest.json").exists())
            result = self.run_cli(
                "--yuque-dir",
                tmp / "missing-yuque",
                "--blueprints-dir",
                blueprints_dir,
                "--out-dir",
                out_dir,
            )
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("corrupt blueprint JSON rejected", result.stderr)

        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            blueprints_dir = tmp / "blueprints"
            write_json(
                blueprints_dir / "旧版.blueprint",
                {"blueprintVersion": 2, "friendlyname": "旧版", "buildings": []},
            )
            with self.assertRaises(bcp.BuildError) as ctx:
                bcp.build_pack(
                    yuque_dir=None,
                    blueprints_dir=blueprints_dir,
                    out_dir=tmp / "pack",
                    strict=False,
                )
            self.assertIn("unsupported blueprintVersion rejected", str(ctx.exception))

    def test_path_traversal_image_and_file_references_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            outside_image = tmp / "outside.png"
            write_fake_png(outside_image, b"outside")
            outside_md = tmp / "outside.md"
            write_text(outside_md, "# outside")

            for label, markdown in (
                ("image", "![escaped](../outside.png)\n"),
                ("file", "[escaped](../outside.md)\n"),
            ):
                with self.subTest(kind=label):
                    kb = tmp / f"kb-{label}"
                    write_text(kb / "文章_AAAA1111BBBB.md", "# 标题\n\n" + markdown)
                    with self.assertRaises(bcp.BuildError) as ctx:
                        bcp.build_pack(
                            yuque_dir=kb,
                            blueprints_dir=None,
                            out_dir=tmp / f"pack-{label}",
                            strict=False,
                        )
                    self.assertIn("path traversal rejected", str(ctx.exception))
                    self.assertFalse((tmp / f"pack-{label}" / "manifest.json").exists())

    def test_strict_missing_image_and_illegal_directory_fail(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            kb = tmp / "yuque"
            write_text(
                kb / "文章_BBBB2222CCCC.md",
                "# 缺图文章\n\n正文内容。\n\n![缺失](./img/missing.png)\n",
            )
            non_strict_out = tmp / "pack-non-strict"
            summary = bcp.build_pack(
                yuque_dir=kb,
                blueprints_dir=None,
                out_dir=non_strict_out,
                strict=False,
            )
            self.assertEqual(summary["warning_counts"].get("missing_image"), 1)
            manifest = json.loads(
                (non_strict_out / "manifest.json").read_text(encoding="utf-8")
            )
            self.assertTrue(any(item["kind"] == "missing_image" for item in manifest["warnings"]))
            self.assertEqual(bcp.validate_pack(non_strict_out, verify_assets=True), [])

            strict_out = tmp / "pack-strict"
            with self.assertRaises(bcp.BuildError) as ctx:
                bcp.build_pack(
                    yuque_dir=kb,
                    blueprints_dir=None,
                    out_dir=strict_out,
                    strict=True,
                )
            self.assertIn("missing image reference rejected in strict mode", str(ctx.exception))
            self.assertFalse((strict_out / "manifest.json").exists())
            empty_blueprints = tmp / "empty-blueprints"
            empty_blueprints.mkdir()
            result = self.run_cli(
                "--yuque-dir",
                kb,
                "--blueprints-dir",
                empty_blueprints,
                "--out-dir",
                tmp / "pack-cli-strict",
                "--strict",
            )
            self.assertEqual(result.returncode, 2)
            self.assertIn("missing image reference rejected in strict mode", result.stderr)

            illegal_file = tmp / "not-a-directory.txt"
            write_text(illegal_file, "file")
            illegal_out = tmp / "pack-illegal"
            result = self.run_cli(
                "--yuque-dir",
                illegal_file,
                "--blueprints-dir",
                empty_blueprints,
                "--out-dir",
                illegal_out,
                "--strict",
            )
            self.assertEqual(result.returncode, 2)
            self.assertIn("not a directory", result.stderr)
            self.assertFalse((illegal_out / "manifest.json").exists())

    def test_missing_yuque_dir_builds_blueprints_only_with_articles_zero(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            blueprints_dir = tmp / "blueprints"
            write_json(
                blueprints_dir / "测试蓝图.blueprint",
                make_valid_blueprint("测试蓝图"),
            )
            out_dir = tmp / "pack"
            result = self.run_cli(
                "--yuque-dir",
                tmp / "yuque-not-present",
                "--blueprints-dir",
                blueprints_dir,
                "--out-dir",
                out_dir,
                "--strict",
            )
            self.assertEqual(result.returncode, 0, result.stderr)
            summary = json.loads(result.stdout)
            self.assertEqual(summary["articles"], 0)
            self.assertEqual(summary["blueprints"], 1)
            manifest = json.loads((out_dir / "manifest.json").read_text(encoding="utf-8"))
            self.assertFalse(manifest["sources"]["yuque"]["exists"])
            self.assertEqual(manifest["sources"]["yuque"]["articles"], 0)
            articles = json.loads((out_dir / "articles.json").read_text(encoding="utf-8"))
            self.assertEqual(articles["article_count"], 0)
            self.assertEqual(bcp.validate_pack(out_dir, verify_assets=True), [])

    def test_sensitive_markdown_and_symlink_escape_are_not_read(self) -> None:
        with tempfile.TemporaryDirectory() as raw_tmp:
            tmp = Path(raw_tmp)
            kb = tmp / "yuque"
            write_text(kb / "正常文档_CCCC3333DDDD.md", "# 正常\n\n正文。\n")
            write_text(kb / "secrets.md", "# secret\n\nTOPSECRET-DO-NOT-READ\n")
            out_dir = tmp / "pack"
            summary = bcp.build_pack(
                yuque_dir=kb,
                blueprints_dir=None,
                out_dir=out_dir,
                strict=True,
            )
            self.assertEqual(summary["articles"], 1)
            self.assertEqual(summary["warnings"], 1)
            for path in out_dir.rglob("*.json"):
                self.assertNotIn(
                    "TOPSECRET-DO-NOT-READ", path.read_text(encoding="utf-8")
                )

            outside = tmp / "outside.png"
            write_fake_png(outside, b"outside")
            link = kb / "img" / "link.png"
            link.parent.mkdir(parents=True, exist_ok=True)
            try:
                link.symlink_to(outside)
            except OSError:
                self.skipTest("symlink unavailable")
            write_text(
                kb / "逃逸_EEEE4444FFFF.md",
                "# 逃逸\n\n![link](./img/link.png)\n",
            )
            with self.assertRaises(bcp.BuildError) as ctx:
                bcp.build_pack(
                    yuque_dir=kb,
                    blueprints_dir=None,
                    out_dir=tmp / "pack-escape",
                    strict=False,
                )
            self.assertIn("escapes content root", str(ctx.exception))


if __name__ == "__main__":
    unittest.main()
