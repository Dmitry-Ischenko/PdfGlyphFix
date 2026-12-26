"""Black-box regression checks. Fixtures are generated locally and never shipped."""
import base64
import hashlib
import json
import shutil
import os
import subprocess
import sys
import tempfile
from pathlib import Path

import pypdfium2 as pdfium
from pypdf import PdfReader, PdfWriter
from pypdf.generic import (ArrayObject, DecodedStreamObject, DictionaryObject,
                           NameObject as N, NumberObject as I)


def fixture(path, bad=False, ambiguous=False):
    pdf = PdfWriter()
    font = DecodedStreamObject()
    data = (Path(os.environ["WINDIR"]) / "Fonts/arial.ttf").read_bytes()
    font.set_data(data if not bad else b"invalid")
    font[N("/Length1")] = I(len(data))
    descriptor = DictionaryObject({
        N("/Type"): N("/FontDescriptor"), N("/FontName"): N("/Arial"),
        N("/FontFile2"): pdf._add_object(font), N("/Flags"): I(32),
        N("/FontBBox"): ArrayObject(map(I, [-700, -330, 2100, 1100])),
        N("/ItalicAngle"): I(0), N("/Ascent"): I(905), N("/Descent"): I(-212),
        N("/CapHeight"): I(716), N("/StemV"): I(80)})
    from pypdf.generic import TextStringObject as T
    widths = [3, 3, 300, 16, 16, 330, 19, 28, 550, 30, 30, 300, 570, 633, 750, 651, 651, 900]
    if ambiguous:
        widths.extend([1317, 1317, 600])
    cid = DictionaryObject({
        N("/Type"): N("/Font"), N("/Subtype"): N("/CIDFontType2"),
        N("/BaseFont"): N("/Arial"), N("/CIDToGIDMap"): N("/Identity"),
        N("/CIDSystemInfo"): DictionaryObject({
            N("/Registry"): T("Adobe"), N("/Ordering"): T("Identity"), N("/Supplement"): I(0)}),
        N("/FontDescriptor"): pdf._add_object(descriptor),
        N("/W"): ArrayObject(map(I, widths))})
    face = pdf._add_object(DictionaryObject({
        N("/Type"): N("/Font"), N("/Subtype"): N("/Type0"),
        N("/BaseFont"): N("/Arial"), N("/Encoding"): N("/Identity-H"),
        N("/DescendantFonts"): ArrayObject([pdf._add_object(cid)])}))
    for _ in range(2):
        page = pdf.add_blank_page(350, 100)
        page[N("/Resources")] = DictionaryObject({N("/Font"): DictionaryObject({N("/F"): face})})
        stream = DecodedStreamObject()
        suffix = b"0525" if ambiguous else b"001E"
        stream.set_data(b"BT /F 20 Tf 20 40 Td <024B0251023F024C0003028B00030014" + suffix + b"> Tj ET")
        page[N("/Contents")] = pdf._add_object(stream)
    pdf.write(path)


def run(code, *args):
    p = subprocess.run([exe, *args], capture_output=True, timeout=30)
    assert p.returncode == code, (args, p.returncode, p.stderr)
    return p.stdout


exe = Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory() as tmp:
    exe = Path(shutil.copy(exe, tmp))
    source = Path(tmp) / "Тест счета.pdf"
    out = source.with_name("Тест счета-PdfGlyphFix.pdf")
    assert b"--version" in run(0, "--help")
    assert b"PdfGlyphFix" in run(0, "--version")
    run(6, "--unknown")
    run(2, source)
    source.write_bytes(b"broken")
    run(3, source)
    graphics = PdfWriter()
    page = graphics.add_blank_page(350, 100)
    drawing = DecodedStreamObject()
    drawing.set_data(b"10 10 100 50 re S")
    page[N("/Contents")] = graphics._add_object(drawing)
    graphics.write(source)
    assert b"OCR" in run(0, "--analyze", source)
    run(9, source)
    assert not out.exists()
    fixture(source, bad=True)
    run(3, source)
    assert not out.exists()
    fixture(source)
    original = source.read_bytes()
    assert run(0, "--analyze", source).count(b"missing") == 1
    assert b"NFC U+003B" in run(0, "--analyze", source)
    run(6, source, source)
    run(0, source)
    saved = out.read_bytes()
    run(5, source, out)
    assert saved == out.read_bytes() and source.read_bytes() == original
    run(4, out)
    run(0, source, Path(tmp) / "explicit.pdf")
    assert len(PdfReader(out).pages) == 2
    with pdfium.PdfDocument(source) as a, pdfium.PdfDocument(out) as b:
        for index in range(2):
            x, y = a[index], b[index]
            assert x.render(scale=2).to_pil().tobytes() == y.render(scale=2).to_pil().tobytes()
            assert "СЧЕТ№1;" in y.get_textpage().get_text_range().replace(" ", "")
    # Arial on Windows shares glyph 1317 between Latin and Cyrillic schwa.
    fixture(source, ambiguous=True)
    target = Path(tmp) / "choice.pdf"
    run(7, source, target)
    assert b"unresolved" in run(0, "--analyze", source)
    assert not target.exists()
    data = (Path(os.environ["WINDIR"]) / "Fonts/arial.ttf").read_bytes()

    def number(pos, size=2):
        return int.from_bytes(data[pos:pos + size], "big")

    offsets = {data[i:i+4]: number(i + 8, 4) for i in range(12, 12 + 16 * number(4), 16)}
    size = 4 if number(offsets[b"head"] + 50) else 2
    start, end = [offsets[b"glyf"] + number(offsets[b"loca"] + i * size, size) * (4 // size)
                  for i in (1317, 1318)]
    store = Path(tmp) / "PdfGlyphFix.mappings.json"
    rule = dict(Font="Arial", GlyphId=1317, Candidates=["U+0259", "U+04D9"],
                Selected="U+04D9", Fingerprint="other")
    store.write_text(json.dumps([rule]))
    run(7, source, target)
    rule["Fingerprint"] = base64.b64encode(hashlib.sha256(data[start:end]).digest()).decode()
    store.write_text(json.dumps([rule]))
    assert b"saved U+04D9" in run(0, "--analyze", source)
    run(0, source, target)
    assert "ә" in PdfReader(target).pages[1].extract_text()
print("CLI, recovery, rendering and file safety checks passed.")
