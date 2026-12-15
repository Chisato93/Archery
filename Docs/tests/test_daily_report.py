"""Windows setup and evidence integration checks using isolated temporary projects."""
import base64
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest

DOCS = Path(__file__).resolve().parents[1]


@unittest.skipUnless(os.name == "nt", "Windows batch and PowerShell")
class DailyReportTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="report test ")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.docs = self.root / "Docs"
        (self.docs / "Agent").mkdir(parents=True)
        for path in ["Setting.bat", "Agent/report.ps1", "Agent/report.html"]:
            shutil.copyfile(DOCS / path, self.docs / path)
        (self.root / ".env.example").write_text("REPORT_TEST_VALUE=hidden-test-value\n")
        self.account = self.docs / "Info.Properties"
        self.account.write_text("UserAccount:{Tester}", encoding="utf8")
        self.entry = dict(id="TEST-01", status="FAIL", title="실패", summary="첫 실행", purpose="검증",
                          checks=[dict(name="값", expected="0", actual="<script>oops</script>")], details="A&B")

    def run_batch(self, entry=None, success=True):
        args = ["cmd.exe", "/d", "/c", r"Docs\Setting.bat"]
        if entry:
            (self.root / "input.json").write_text(json.dumps(entry, ensure_ascii=False), encoding="utf8")
            args.extend(["--evidence", "input.json"])
        result = subprocess.run(args, cwd=self.root, capture_output=True)
        self.assertEqual(result.returncode == 0, success, (result.stdout, result.stderr))

    def report(self):
        return next((self.docs / "Evidence").glob("*_Tester.html"))

    def test_setup_twice(self):
        self.run_batch()
        queue = self.docs / "JSON/Tester_Test.json"
        queue.write_text('[{"test":1}]')
        self.run_batch()
        path = self.report()
        html = path.read_text(encoding="utf8")
        self.assertEqual(queue.read_text(), '[{"test":1}]')
        self.assertNotIn("hidden-test-value", html)
        self.assertIn("설정 완료 2건", html)
        self.assertEqual([path], list(path.parent.iterdir()))
        links = re.findall(r'Docs/Evidence/(.+?)#(SETUP-\w+)', next((self.docs / "Log").glob("*")).read_text(encoding="utf8"))
        self.assertEqual(len(set(links)), 2)
        for file, key in links:
            self.assertEqual(file, path.name)
            self.assertIn(f'<article id="{key}">', html)

    def test_status_retry_image_and_other_user(self):
        self.run_batch(self.entry)
        image = DOCS.parent / "frontend/public/mock-target.png"
        self.run_batch(dict(self.entry, status="PARTIAL", images=[dict(path=str(image), caption="예제")]))
        self.run_batch(dict(self.entry, status="PASS"))
        html = self.report().read_text(encoding="utf8")
        for key in ("TEST-01", "TEST-01-2", "TEST-01-3"):
            self.assertEqual(html.count(f'id="{key}"'), 1)
            self.assertEqual(html.count(f'href="#{key}"'), 2)
        for match in ("통과 1건", "실패 1건", "부분 검증 1건", "검증 기록 3건", "&lt;script&gt;", "A&amp;B"):
            self.assertIn(match, html)
        self.assertIn(base64.b64encode(image.read_bytes()).decode(), html)
        self.assertFalse((self.root / ".env").exists())
        self.assertFalse((self.docs / "JSON").exists())
        self.account.write_text("UserAccount:{테스트}", encoding="utf8")
        self.run_batch(self.entry)
        self.assertEqual(len(list(self.report().parent.glob("*.html"))), 2)
        self.assertEqual(html, self.report().read_text(encoding="utf8"))

    def test_invalid_input_preserves_report(self):
        self.run_batch(self.entry)
        path = self.report()
        before = path.read_bytes()
        self.run_batch(dict(self.entry, id="../oops"), False)
        self.run_batch(dict(self.entry, images=[dict(path="missing.png")]), False)
        self.assertEqual(path.read_bytes(), before)
        path.write_text("incomplete")
        self.run_batch(self.entry, False)
        self.assertEqual(path.read_text(), "incomplete")
        self.assertEqual([path], list(path.parent.iterdir()))

    def test_locked_report_is_preserved(self):
        self.run_batch(self.entry)
        path = self.report()
        before = path.read_bytes()
        with open(str(path) + ".lock", "wb"):
            self.run_batch(self.entry, False)
        self.assertEqual(path.read_bytes(), before)
        self.run_batch(self.entry)
        self.assertIn('id="TEST-01-2"', path.read_text(encoding="utf8"))

    def test_midnight(self):
        code = """
        $ErrorActionPreference = 'Stop'
        $docs = (Resolve-Path 'Docs').Path
        . ([scriptblock]::Create([IO.File]::ReadAllText((Join-Path $docs 'Agent/report.ps1'))))
        $entry = [IO.File]::ReadAllText((Resolve-Path 'input.json').Path) | ConvertFrom-Json
        foreach ($utc in '2026-12-15T14:59:59Z','2026-12-15T15:00:00Z') {
            $now = [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId(([datetime]$utc).ToUniversalTime(), 'Tokyo Standard Time')
            Add-DailyEvidence $docs 'Tester' $entry $now
        }
        """
        (self.root / "input.json").write_text(json.dumps(self.entry))
        subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", code], cwd=self.root, check=True)
        for day in ["20261215", "20261216"]:
            self.assertTrue((self.docs / f"Evidence/{day}_Tester.html").exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
