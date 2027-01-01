"""Builds the game's pixel font from glyphs.txt.

Usage: python make_font.py <output.woff> [<sheet.png>]
Needs fontTools; the optional sheet, for looking at the letters, needs Pillow.
"""
import pathlib
import sys

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

PIXEL = 128  # font units; a letter's cell is 8 x 8 pixels
ROWS = 7
ALSO = {"-": "\u2013\u2014\u2212", "'": "\u2019"}  # characters that share a shape


def read_glyphs():
    glyphs, name = {}, None
    for line in (pathlib.Path(__file__).parent / "glyphs.txt").read_text(encoding="utf-8").splitlines():
        if line.startswith("=") and len(line) == 2:
            name = line[1]
            glyphs[name] = []
        elif name and len(glyphs[name]) < ROWS:
            assert len(line) == ROWS and set(line) <= {"#", "."}, (name, line)
            glyphs[name].append(line)
    assert all(len(rows) == ROWS for rows in glyphs.values())
    return glyphs


def outline(rows):
    """The edges around the ink, so that no seams show between its pixels."""
    edges = set()
    for r, row in enumerate(rows):
        for x, ink in enumerate(row):
            if ink == "#":
                y = ROWS - 1 - r
                corners = [(x, y), (x, y + 1), (x + 1, y + 1), (x + 1, y)]
                for a, b in zip(corners, corners[1:] + corners[:1]):
                    if (b, a) in edges:
                        edges.remove((b, a))
                    else:
                        edges.add((a, b))
    pen = TTGlyphPen(None)
    while edges:
        start, at = min(edges)
        edges.remove((start, at))
        path = [start]
        while at != start:
            path.append(at)
            step = min(e for e in edges if e[0] == at)
            edges.remove(step)
            at = step[1]
        bends = [p for i, p in enumerate(path)
                 if (path[i - 1][0] == p[0]) != (p[0] == path[(i + 1) % len(path)][0])]
        pen.moveTo((bends[0][0] * PIXEL, bends[0][1] * PIXEL))
        for x, y in bends[1:]:
            pen.lineTo((x * PIXEL, y * PIXEL))
        pen.closePath()
    return pen.glyph()


def build(glyphs, target):
    shapes = {".notdef": TTGlyphPen(None).glyph(), "space": TTGlyphPen(None).glyph()}
    characters = {ord(" "): "space", 0xA0: "space"}
    for character, rows in glyphs.items():
        name = f"uni{ord(character):04X}"
        shapes[name] = outline(rows)
        for c in character + character.lower() + ALSO.get(character, ""):
            characters[ord(c)] = name
    font = FontBuilder(8 * PIXEL, isTTF=True)
    font.setupGlyphOrder(list(shapes))
    font.setupCharacterMap(characters)
    font.setupGlyf(shapes)
    font.setupHorizontalMetrics({n: (8 * PIXEL, getattr(font.font["glyf"][n], "xMin", 0) or 0) for n in shapes})
    font.setupHorizontalHeader(ascent=ROWS * PIXEL, descent=-PIXEL)
    font.setupNameTable({"familyName": "Conflict Pixel", "styleName": "Regular"})
    font.setupOS2(sTypoAscender=ROWS * PIXEL, sTypoDescender=-PIXEL, usWinAscent=ROWS * PIXEL, usWinDescent=PIXEL)
    font.setupPost()
    font.font["head"].created = font.font["head"].modified = 0  # the same glyphs give the same file
    font.font.recalcTimestamp = False
    font.font.flavor = "woff"
    font.save(target)


def sheet(glyphs, target):
    from PIL import Image
    image = Image.new("L", (16 * 8, (len(glyphs) + 15) // 16 * 9))
    for i, rows in enumerate(glyphs.values()):
        for r, row in enumerate(rows):
            for x, ink in enumerate(row):
                if ink == "#":
                    image.putpixel((i % 16 * 8 + x, i // 16 * 9 + r), 255)
    image.resize((image.width * 7, image.height * 7), Image.NEAREST).save(target)


if __name__ == "__main__":
    drawn = read_glyphs()
    build(drawn, sys.argv[1])
    if len(sys.argv) > 2:
        sheet(drawn, sys.argv[2])
