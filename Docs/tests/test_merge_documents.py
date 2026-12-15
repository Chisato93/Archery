import json
import os
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from openpyxl import load_workbook

DOCS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(DOCS))
from merge_documents import BOOKS, HISTORY, merge


class MergeTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.docs = self.root / "Documents"
        self.docs.mkdir()
        self.queue = self.root / "JSON"
        self.queue.mkdir()
        for name in BOOKS:
            shutil.copyfile(DOCS / "Documents" / f"{name}.xlsx", self.docs / f"{name}.xlsx")
        self.before = self.contents()

    def contents(self):
        return {p.name: p.read_bytes() for p in self.docs.glob("*.xlsx") if not p.name.startswith("~$")}

    def write(self, name, *rows):
        (self.queue / f"{name}.json").write_text(json.dumps(rows, ensure_ascii=False), encoding="utf-8")

    def test_all_books_check_backup_and_repeat(self):
        self.write("kim_Project", dict(sheet="설계", id="test|example", before=None, values=["test"]))
        self.write("kim_Error", dict(sheet="스캔", id="ERR-TEST", before=None, values=["test", "bad input", 400, "BAD", "message", "retry"]))
        self.write("kim_Test", dict(sheet="홈", id="CASE-A", before=None, values=["A", "B", "C", "D"]))
        self.write("lee_Test", dict(sheet="홈", id="CASE-B", before=None, values=["A", "B", "C", "D"]))
        topic = ["Python", "새 항목", "요약", "2026-12-15", "K-99999 테스트", "설명", "두 번째 줄"]
        self.write("lee_Archive", dict(sheet="목차", id="K-99999", before=None, values=topic))
        self.assertEqual(merge(self.root, check=True), 5)
        self.assertEqual(self.contents(), self.before)
        self.assertFalse((self.root / "Backups").exists())
        self.assertEqual(merge(self.root), 5)
        backup = next((self.root / "Backups").iterdir())
        self.assertEqual({p.name: p.read_bytes() for p in backup.iterdir()}, self.before)
        after = self.contents()
        self.assertEqual(merge(self.root), 0)
        self.assertEqual(after, self.contents())
        archive = load_workbook(self.docs / "Archive.xlsx")
        self.assertEqual(archive[HISTORY].sheet_state, "veryHidden")
        self.assertEqual(archive[topic[4]]["A2"].hyperlink.location, "'목차'!A1")
        self.assertEqual(archive["목차"]["F4"].hyperlink.location, "'K-001 매직 넘버'!A1")
        self.assertEqual(archive["목차"].auto_filter.ref, f"A3:F{archive['목차'].max_row}")

    def test_conflict_same_id(self):
        for user in ("one", "two"):
            self.write(user + "_Test", dict(sheet="홈", id="T", before=None, values=[user, "B", "C", "D"]))
        with self.assertRaisesRegex(ValueError, "Conflict"):
            merge(self.root)
        self.assertEqual(self.contents(), self.before)

    def test_identical_changes_and_stale_update(self):
        record = dict(sheet="홈", id="T", before=None, values=["A", "B", "C", "D"])
        for user in ("one", "two"):
            self.write(user + "_Test", record)
        self.assertEqual(merge(self.root), 1)
        self.write("one_Test", dict(record, before=record["values"], values=["changed", "B", "C", "D"]))
        self.assertEqual(merge(self.root), 1)
        self.assertEqual(merge(self.root), 0)
        self.write("two_Test", dict(record, before=record["values"], values=["stale", "B", "C", "D"]))
        with self.assertRaisesRegex(ValueError, "Conflict"):
            merge(self.root)
        rows = list(load_workbook(self.docs / "Test.xlsx")["홈"].values)
        self.assertEqual([r[1] for r in rows if r[0] == "T"], ["changed"])

    def test_invalid_json_and_schema(self):
        for text in ("{", "{}", '[{"id":"A","id":"B"}]'):
            (self.queue / "one_Test.json").write_text(text)
            with self.assertRaises(ValueError):
                merge(self.root)
        for values in (["=1+1", "B", "C", "D"], ["short"]):
            self.write("one_Test", dict(sheet="홈", id="X", before=None, values=values))
            with self.assertRaises(ValueError):
                merge(self.root)
        self.assertEqual(self.contents(), self.before)

    def test_locked_and_failed_replace(self):
        self.write("one_Project", dict(sheet="설계", id="demo|demo", before=None, values=["x"]))
        self.write("one_Test", dict(sheet="홈", id="Z", before=None, values=["A", "B", "C", "D"]))
        real_replace = os.replace

        def replace(source, target):
            if target.name == "Test.xlsx":
                raise PermissionError("locked")
            real_replace(source, target)

        with patch("merge_documents.os.replace", side_effect=replace), self.assertRaises(PermissionError):
            merge(self.root)
        self.assertEqual(self.contents(), self.before)
        (self.docs / "~$Test.xlsx").touch()
        with self.assertRaisesRegex(ValueError, "open"):
            merge(self.root)
        self.assertEqual(self.contents(), self.before)
