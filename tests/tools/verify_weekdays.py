"""Check a fixed Friday with an ignored statutory holiday in the v2 exports."""
import sys
from pathlib import Path

from openpyxl import load_workbook
from pypdf import PdfReader

root = Path(sys.argv[1])
book = load_workbook(root / "weekdays.xlsx")
calendar = book["달력형"]
header, = (cell for row in calendar for cell in row
           if cell.value == "2026-12-25\n성탄절")
assert calendar.cell(header.row + 1, header.column).value == "가상가람\n당직 · 고정"
assert header.fill.fgColor.rgb == "FFEDF1F5"
people = book["사람별"]
assert people["Z3"].value == "25\n성탄절"
assert people["A4"].value == "가상가람"
assert people["Z4"].value == "당·고정"
for form in ("Wall", "Calendar", "Person"):
    source = root / f"{form}.pdf"
    pdf = PdfReader(source)
    pages = [page.extract_text() for page in pdf.pages]
    assert pages and all(text.strip() for text in pages), form
    text = "".join("".join(pages).split())
    assert all(value in text for value in ("성탄절", "가상가람", "고정")), form
    assert b"/FontFile2" in source.read_bytes(), form
print("PASS v2 calendar/person XLSX and all three PDF forms")
for form, expected_markers in (("Wall", 5), ("Calendar", 5), ("Person", 10)):
    source = root / f"Shared-{form}.pdf"
    pages = [page.extract_text() for page in PdfReader(source).pages]
    text = "".join("".join(pages).split())
    assert "가상가람" in text and "가상나래" in text, form
    assert text.count("고정") == expected_markers, form
print("PASS v2 shared fixed seat marks in all three PDF forms")
