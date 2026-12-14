"""Crop part of a PDF page (a slide) into a PNG, for software screenshots in a summary.

usage: python -I scripts/crop.py <file.pdf> <page> <x0> <y0> <x1> <y1> <out.png> [dpi]
  page     1-based page number (as in render.py's r<page>.png)
  x0..y1   the area to keep, as fractions of the page width/height (0..1), top-left origin.
           Example: 0.05 0.2 0.95 0.9 keeps the middle of the slide. Use 0 0 1 1 for the whole page.
  dpi      default 160

Look at the rendered page first (render.py), pick the window/dialog the step is about, crop only that,
then open the PNG to check it shows what the caption says.
"""
import os
import sys

import fitz  # pymupdf


def main(argv):
    if len(argv) not in (8, 9):
        print(__doc__)
        return 2
    pdf, page_no = argv[1], int(argv[2])
    x0, y0, x1, y1 = (float(v) for v in argv[3:7])
    out = argv[7]
    dpi = int(argv[8]) if len(argv) == 9 else 160
    if not (0 <= x0 < x1 <= 1 and 0 <= y0 < y1 <= 1):
        print("x0<x1 and y0<y1 must be fractions between 0 and 1")
        return 2
    doc = fitz.open(pdf)
    if not 1 <= page_no <= doc.page_count:
        print("page must be 1..%d" % doc.page_count)
        return 2
    page = doc[page_no - 1]
    r = page.rect
    clip = fitz.Rect(r.x0 + x0 * r.width, r.y0 + y0 * r.height, r.x0 + x1 * r.width, r.y0 + y1 * r.height)
    pix = page.get_pixmap(dpi=dpi, clip=clip)
    folder = os.path.dirname(os.path.abspath(out))
    os.makedirs(folder, exist_ok=True)
    pix.save(out)
    print("%s %dx%d" % (out, pix.width, pix.height))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
