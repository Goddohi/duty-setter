"""Check saved PDF resources and PNG evidence independently of the WPF renderer."""
import argparse
from itertools import product
from pathlib import Path

from PIL import Image
from pypdf import PdfReader


def check_png(path, width, height):
    with Image.open(path) as image:
        assert abs(image.width / image.height - width / height) < .003, path.name
        darkest, brightest = image.convert("L").getextrema()
        assert darkest < 110 and brightest > 245, path.name


def check_pdf(path, paper, direction):
    width, height = (595.276, 841.89) if paper == "A4" else (841.89, 1190.551)
    if direction == "Landscape":
        width, height = height, width
    reader = PdfReader(path)
    assert reader.pages, path.parent.name
    for page in reader.pages:
        assert abs(float(page.mediabox.width) - width) < .05, path.parent.name
        assert abs(float(page.mediabox.height) - height) < .05, path.parent.name
        assert "2026년" in page.extract_text(), path.parent.name
        fonts = page["/Resources"]["/Font"]
        assert fonts, path.parent.name
        unicode_fonts = 0
        for ref in fonts.values():
            font = ref.get_object()
            desc = font["/DescendantFonts"][0] if "/DescendantFonts" in font else font
            assert "Malgun Gothic" in font["/BaseFont"], path.parent.name
            assert len(desc["/FontDescriptor"]["/FontFile2"].get_data()) > 1000, path.parent.name
            unicode_fonts += "/ToUnicode" in font
        assert unicode_fonts > 0, path.parent.name
    return reader, width, height


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("matrix", type=Path)
    parser.add_argument("packaged", type=Path)
    args = parser.parse_args()

    combinations = product(("Wall", "Calendar", "Person"), ("A4", "A3"),
                           ("Landscape", "Portrait"), (6, 7, 30), ("Full", "Surname"))
    page_count = 0
    for form, paper, direction, people, names in combinations:
        case = args.matrix / f"{form}-{paper}-{direction}-{people}-{names}"
        reader, width, height = check_pdf(case / "근무표.pdf", paper, direction)
        pages = len(reader.pages)
        assert len(list(case.glob("page-*.png"))) == pages, case.name
        for index in range(1, pages + 1):
            check_png(case / f"page-{index:02d}.png", width, height)
        page_count += pages

    reader, width, height = check_pdf(args.packaged / "버튼-벽걸이형.pdf", "A4", "Landscape")
    assert len(reader.pages) == 1
    text = reader.pages[0].extract_text()
    assert "12월" in text and "확정" in text and "변경된" not in text
    # The packaged F-OWN fixture preserves the confirmed snapshot and one manual edit.
    for name, count in {"김하늘": 6, "박지훈": 5, "이서연": 5, "최유진": 5, "정하늘": 5}.items():
        assert text.count(name) == count, (name, text.count(name), count)
    check_png(args.packaged / "버튼-벽걸이형.png", width, height)
    print(f"PASS: 72 PDFs, {page_count} page PNGs, packaged button export, embedded Malgun, A4/A3 geometry")


if __name__ == "__main__":
    main()
