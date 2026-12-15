"""Merge pending per-user workbook records without modifying contributors' JSON."""
import argparse
import hashlib
import json
import os
import re
import shutil
import sys
import tempfile
from copy import copy
from datetime import date, datetime, timedelta, timezone
from io import BytesIO
from pathlib import Path

from openpyxl import load_workbook
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.worksheet.hyperlink import Hyperlink
from openpyxl.utils import get_column_letter

ROOT = Path(__file__).resolve().parent
BOOKS = ("Project", "Test", "Error", "Archive")
HISTORY = "_JSON_Merge"
JST = timezone(timedelta(hours=9))


# Reject repeated fields instead of silently accepting the last value.
# Example: two "values" fields in one record abort the whole batch.
def _unique_object(pairs):
    obj = {}
    for key, value in pairs:
        if key in obj:
            raise ValueError(f"Duplicate JSON field: {key}")
        obj[key] = value
    return obj


# Validate the payload before looking at any workbook.
# Example: a blank ID or an Excel formula is rejected with its file and row number.
def _validate(record):
    if not isinstance(record, dict) or set(record) != {"sheet", "id", "before", "values"}:
        raise ValueError("Expected sheet, id, before and values")
    for field in ("sheet", "id"):
        value = record[field]
        if not isinstance(value, str) or not value.strip() or value.strip() != value or value.startswith("="):
            raise ValueError(f"Invalid {field}")
    if record["sheet"].casefold() == HISTORY.casefold():
        raise ValueError("Reserved sheet")
    for values in (record["values"], record["before"]):
        if values is None:
            continue
        if not isinstance(values, list) or not values:
            raise ValueError("Expected a non-empty array")
        for value in values:
            if isinstance(value, str):
                if not value or len(value) > 32767 or value.startswith("="):
                    raise ValueError("Empty text, formula or oversized string")
            elif value is not None and type(value) not in (int, float):
                raise ValueError("Use literal text, numbers or null")
    if len(record["id"]) > 255:
        raise ValueError("ID too long")
    if not record["values"] or not any(x is not None for x in record["values"]):
        raise ValueError("Missing values")


# Read all contributors, including when the operator has no local account.
# Example: min_Test.json and lee_Test.json are checked in the same pass.
def _read_changes(folder):
    changes = []
    for path in sorted(folder.iterdir()):
        if path.suffix.lower() != ".json":
            continue
        user, _, book = path.stem.rpartition("_")
        if not user or book not in BOOKS:
            raise ValueError(f"Invalid filename: {path.name}")
        try:
            rows = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=_unique_object)
            if not isinstance(rows, list):
                raise ValueError("Expected an array")
            seen = set()
            for index, row in enumerate(rows, 1):
                _validate(row)
                key = (row["sheet"], row["id"])
                if key in seen:
                    raise ValueError(f"Duplicate record {key}")
                seen.add(key)
                data = json.dumps([path.name, row], sort_keys=True, allow_nan=False).encode()
                changes.append((book, path.name, index, row, hashlib.sha256(data).hexdigest()))
        except ValueError as exc:
            raise ValueError(f"{path.name}: {exc}") from exc
    return changes


# Match a row by its first column, allowing for cover rows above the header.
# Example: the scan error sheet has a header at row 3 and data from row 4.
def _lookup(wb, sheet, key):
    if sheet not in wb.sheetnames:
        raise ValueError(f"Unknown sheet: {sheet}")
    ws = wb[sheet]
    header = next((i for i in (1, 3) if ws.cell(i, 1).value in ("ID", "테스트 ID", "Category")), None)
    if not header:
        raise ValueError(f"Missing ID header: {sheet}")
    design = ws.cell(header, 1).value == "Category"
    if design and len(key.split("|")) != 2:
        raise ValueError("Design ID must be Category|Principle")
    matches = []
    for i in range(header + 1, ws.max_row + 1):
        identity = str(ws.cell(i, 1).value or "")
        if design:
            identity += "|" + str(ws.cell(i, 2).value)
        if identity == key:
            matches.append(i)
    if len(matches) > 1:
        raise ValueError(f"Duplicate Excel ID: {sheet}/{key}")
    return ws, header, matches[0] if matches else None, 2 if design else 1


# Convert a workbook row to the same form as the JSON before-image.
# Example: an archive row includes the detail sheet's text after its date.
def _current(book, location):
    ws, _, i, keys = location
    if i is None:
        return None
    values = [cell.value for cell in ws[i][keys:]]
    if book == "Archive":
        link = ws.cell(i, 6).hyperlink
        if not link or not link.location:
            raise ValueError("Missing archive detail link")
        name = link.location.rsplit("!", 1)[0].strip("'").replace("''", "'")
        detail = ws.parent[name]
        registered = values[3]
        stamp = registered.strftime("%Y-%m-%d") if isinstance(registered, date) else str(registered)
        values = values[:3] + [stamp, name] + [detail.cell(j, 1).value for j in range(3, detail.max_row + 1)]
    return values


# Keep a topic and its index link together and preserve existing row styling.
# Example: K-005 adds both a 목차 row and a new detail tab with a return link.
def _archive(ws, i, key, values, existing):
    category, title, summary, stamp, name, *lines = values
    if not lines or not all(isinstance(x, str) for x in values):
        raise ValueError("Archive requires category, title, summary, date, sheet name and text lines")
    if not re.fullmatch(r"K-\d{3,}", key) or not name.startswith(key + " ") or len(name) > 31:
        raise ValueError("Invalid archive ID or tab name")
    wb = ws.parent
    if existing:
        if existing[3:5] != values[3:5]:
            raise ValueError("Keep existing archive date and tab name")
        detail = wb[name]
        if len(lines) < len(existing) - 5:
            raise ValueError("Refusing to truncate existing archive text")
    else:
        if name.casefold() in {s.casefold() for s in wb.sheetnames}:
            raise ValueError(f"Duplicate tab: {name}")
        detail = wb.create_sheet(name)
        detail.column_dimensions["A"].width = 110
        detail.freeze_panes = "A3"
    for n, text in enumerate([key + " · " + title, "← 목차로 돌아가기", *lines], 1):
        cell = detail.cell(n, 1)
        if cell.hyperlink and n > 2 and text != cell.value:
            raise ValueError(f"Linked text changed: {name}!A{n}")
        if cell.value is None:
            cell.alignment = Alignment(wrap_text=True, vertical="center")
            detail.row_dimensions[n].height = 48
            if n == 1:
                cell.font = Font(bold=True, color="FFFFFF", size=15)
                cell.fill = PatternFill("solid", fgColor="17304A")
        cell.value = text
    detail["A2"].hyperlink = Hyperlink(ref="A2", location="'목차'!A1")
    ws.cell(i, 6).hyperlink = Hyperlink(ref=f"F{i}", location="'" + name.replace("'", "''") + "'!A1")
    return [category, title, summary, date.fromisoformat(stamp), "시트 열기"]


# Write only the requested row, copying styles but never adjacent values.
# Example: a second scan test inherits the first test's wrapping and row height.
def _apply(book, location, key, values, existing):
    ws, header, row, keys = location
    i = row or ws.max_row + 1
    if row is None:
        ws.row_dimensions[i].height = ws.row_dimensions[i-1].height if i > header+1 else 85
        for c in range(1, ws.max_column+1):
            if i > header+1:
                ws.cell(i, c)._style = copy(ws.cell(i-1, c)._style)
            else:
                ws.cell(i, c).alignment = Alignment(wrap_text=True, vertical="center")
    if book == "Archive":
        values = _archive(ws, i, key, values, existing)
    if len(values) != ws.max_column - keys:
        raise ValueError(f"{ws.title}/{key}: expected {ws.max_column - keys} values")
    for j, value in enumerate((key.split("|") if keys == 2 else [key]) + values, 1):
        ws.cell(i, j).value = value
    if ws.auto_filter.ref:
        ws.auto_filter.ref = f"A{header}:{get_column_letter(ws.max_column)}{ws.max_row}"


# Verify all staged files first, then back up and replace only changed workbooks.
# Example: if Test.xlsx is locked, restore any files already replaced in this run.
def _publish(root, documents, changed, originals, expected):
    folder = root / "Documents"
    with tempfile.TemporaryDirectory(dir=folder, prefix=".merge-") as temp:
        staged = Path(temp)
        for book in sorted(changed):
            path = staged / f"{book}.xlsx"
            documents[book].save(path)
            reopened = load_workbook(path)
            for (b, sheet, key), values in expected.items():
                if b == book and _current(b, _lookup(reopened, sheet, key)) != values:
                    raise ValueError(f"Saved data mismatch: {b}/{sheet}/{key}")
            reopened.close()
        backup = root / "Backups" / datetime.now(JST).strftime("%Y%m%d_%H%M%S_%f")
        backup.mkdir(parents=True)
        print(f"Backup: {backup}")
        for book in sorted(changed):
            path = folder / f"{book}.xlsx"
            (backup / path.name).write_bytes(originals[book])
        replaced = []
        try:
            for book in sorted(changed):
                path = folder / f"{book}.xlsx"
                if (folder / ("~$" + path.name)).exists() or path.read_bytes() != originals[book]:
                    raise ValueError(f"Workbook open or modified during merge: {path.name}")
                os.replace(staged / path.name, path)
                replaced.append(path)
        except BaseException:
            for path in reversed(replaced):
                shutil.copyfile(backup / path.name, staged / path.name)
                os.replace(staged / path.name, path)
            raise


# Compare changes against the same starting state before updating any records.
# Example: two authors writing different values to the same ID stop the merge.
def _merge(root, check):
    documents, originals, applied, expected, sources = {}, {}, {}, {}, {}
    changed = set()
    pending = []
    for book, filename, index, record, digest in _read_changes(root / "JSON"):
        if book not in documents:
            path = root / "Documents" / f"{book}.xlsx"
            originals[book] = path.read_bytes()
            wb = documents[book] = load_workbook(BytesIO(originals[book]))
            applied[book] = {r[0] for r in wb[HISTORY].values} if HISTORY in wb.sheetnames else set()
        if digest in applied[book]:
            continue
        sheet, key, values = record["sheet"], record["id"], record["values"]
        identity = (book, sheet, key)
        source = f"{filename} #{index}"
        if (root / "Documents" / ("~$" + book + ".xlsx")).exists():
            raise ValueError(f"Workbook open: {book}.xlsx")
        if book == "Archive" and sheet != "목차":
            raise ValueError(f"{source}: use 목차 for archive changes")
        if identity in expected and expected[identity] != values:
            raise ValueError(f"Conflict {identity}: {sources[identity]} vs {source}")
        expected[identity], sources[identity] = values, source
        location = _lookup(documents[book], sheet, key)
        current = _current(book, location)
        if current != values and current != record["before"]:
            raise ValueError(f"Conflict {identity}: {source} differs from Excel. Check before.")
        pending.append((identity, source, digest, current, location))
    written = set()
    for identity, source, digest, current, location in pending:
        book, sheet, key = identity
        wb = documents[book]
        if current != expected[identity] and identity not in written:
            _apply(book, location, key, expected[identity], current)
            written.add(identity)
            print(f"{source}: {book}/{sheet}/{key}")
        if HISTORY not in wb.sheetnames:
            wb.create_sheet(HISTORY).sheet_state = "veryHidden"
        wb[HISTORY].append([digest, source, sheet, key])
        changed.add(book)
    if changed and not check:
        _publish(root, documents, changed, originals, expected)
    print(f"{'Check' if check else 'Merge'}: {len(written)} rows, {len(pending)} new records, {len(changed)} workbooks.")
    return len(written)


def merge(root=ROOT, check=False):
    if check:
        return _merge(root, True)
    lock = root / "Documents" / ".merge-lock"
    try:
        lock.mkdir()
    except FileExistsError as exc:
        raise ValueError(f"Another merge may be running. Check {lock}") from exc
    try:
        return _merge(root, False)
    finally:
        lock.rmdir()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="Validate without saving")
    parser.add_argument("--snapshot", nargs=3, metavar=("BOOK", "SHEET", "ID"))
    args = parser.parse_args()
    try:
        if args.snapshot:
            book, sheet, key = args.snapshot
            if book not in BOOKS:
                raise ValueError("Unknown workbook")
            wb = load_workbook(ROOT / "Documents" / f"{book}.xlsx")
            values = _current(book, _lookup(wb, sheet, key))
            print(json.dumps(dict(sheet=sheet, id=key, before=values, values=values), ensure_ascii=False, indent=2))
        else:
            merge(check=args.check)
    except Exception as exc:
        print(f"Merge failed: {exc}", file=sys.stderr)
        sys.exit(1)
