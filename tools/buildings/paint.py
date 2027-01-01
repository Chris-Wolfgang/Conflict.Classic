"""Paints the buildings of the board as pictures with a see-through background.

usage: paint.py [folder for the pictures] [name ...]

Each building is a small height field, seen from above at a slant and lit by the
same sun as the land in wwwroot/js/land-painter.js. Its shadow on the ground is part
of the picture. All lengths are in board units: a hex is 60 wide.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

SIZE = 100          # width and height of a picture in units
CENTER = (50, 60)   # where the middle of the hex is; there is more room above, for smoke
OUT = 4             # pixels for a unit in the finished picture
P = 8               # the same while painting; the picture is made smaller at the end
SLANT = .45         # how far a spot moves up the picture for each unit of height
GROUND = .5         # height of the land around a building
N = SIZE * P
COLORS = {'blue': (.10, .24, .58), 'red': (.60, .10, .08), 'neutral': (.45, .43, .40)}
PLAIN, WINDOWS, CHIMNEY, RUBBLE = 2, 1, 3, 6     # what the side of a wall looks like

Y, X = np.mgrid[0:N, 0:N].astype(np.float32) / P
X, Y = X - CENTER[0], Y - CENTER[1]


def rgb(*v):
    return np.array(v, np.float32)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def soft(start, end, x):
    t = np.clip((x - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def noise(size, rough, seed):
    """Irregular values around 0 with deviation 1; the largest features are about `size` units."""
    f = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.rfftfreq(N)[None]) * P
    a = np.fft.rfft2(np.random.default_rng(seed).standard_normal((N, N)))
    n = np.fft.irfft2(a * (f ** 2 + (1 / size) ** 2) ** (-rough / 2), (N, N))
    return ((n - n.mean()) / n.std()).astype(np.float32)


BROAD, PATCHES, GRAIN, FINE, SPOTS = noise(40, 2.2, 5), noise(9, 2, 6), noise(2.2, 1.6, 7), noise(.7, 1, 8), noise(6, 2.4, 41)
GRASS = rgb(.31, .33, .155)


class Scene:
    """The land around one building, and what stands on it."""

    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.high = np.full((N, N), GROUND, np.float32)
        self.color = np.broadcast_to(GRASS, (N, N, 3)).copy()
        self.cover = np.zeros((N, N), np.float32)     # 1 where the land is not seen any more
        self.wall = np.zeros((N, N), np.uint8)
        self.wall_color = np.zeros((N, N, 3), np.float32)
        self.fires, self.smoke = [], []

    def put(self, k, top, color, wall=None, wall_color=None):
        """Raises the spots in `k` to the height `top`."""
        self.high = np.where(k, top, self.high)
        self.color = np.where(k[..., None], color, self.color)
        self.cover = np.where(k, 1, self.cover)
        if wall:
            self.wall = np.where(k, wall, self.wall).astype(np.uint8)
            self.wall_color = np.where(k[..., None], wall_color, self.wall_color)

    def box(self, x, y, w, d, h, roof, side, wall=WINDOWS, z=0, shape=None):
        """A box of width w, depth d and height h; `shape` adds the form of its roof."""
        u, t = X - x, Y - y
        k = (abs(u) < w / 2) & (abs(t) < d / 2)
        top = GROUND + z + h + (shape(u, t) if shape else 0)
        rim = ((abs(u) > w / 2 - .35) | (abs(t) > d / 2 - .35)) & (shape is None) & (h > 1)
        top = top + .45 * rim
        roof = np.asarray(roof, np.float32) * (1 + .05 * FINE + .05 * GRAIN)[..., None] * np.where(rim, 1.18, 1)[..., None]
        self.put(k & (top >= self.high - 1), top, roof, wall, np.asarray(side, np.float32))

    def paving(self, k, color, strength=1.):
        k = k * strength
        self.color = mix(self.color, rgb(*color) * (1 + .06 * FINE + .05 * PATCHES)[..., None], k)
        self.cover = np.maximum(self.cover, k)

    def chimney(self, x, y, r, h, jagged=0.):
        d = np.hypot(X - x, Y - y)
        edge = rgb(.50, .46, .42) if jagged else rgb(.62, .60, .57)
        self.put(d < r, GROUND + h + jagged * rubble(), np.where((d < r * .6)[..., None], rgb(.045, .045, .045), edge), CHIMNEY, rgb(.56, .40, .33))

    def char(self, k, strength=1.):
        self.color = mix(self.color, rgb(.05, .046, .042), np.clip(k * strength, 0, 1).astype(np.float32))

    def hole(self, k, floor, lumps, side_color):
        """Burns a hole into a roof, down to rubble on the floor."""
        brick = rgb(.45, .33, .27)
        color = np.where((GRAIN > .9)[..., None], brick * .75, np.where((SPOTS > 1.1)[..., None], side_color * .45, rgb(.17, .155, .14) * (1 + .25 * GRAIN)[..., None]))
        self.put(k, GROUND + floor + np.clip(lumps, 0, 3), color, RUBBLE, brick * .5)


def rubble():
    return .9 * PATCHES + .45 * GRAIN


def rect(w, d, x=0., y=0., edge=.3, turn=0.):
    u, t = X * np.cos(turn) + Y * np.sin(turn) - x, -X * np.sin(turn) + Y * np.cos(turn) - y
    return soft(edge, -edge, np.maximum(abs(u) - w / 2, abs(t) - d / 2))


def city(seed):
    """Blocks of houses; all streets run north-south or east-west. Higher houses in the middle."""
    s = Scene(seed)
    away = np.hypot(X, Y)
    s.paving(soft(20.5, 17.5, away + 1.2 * PATCHES), (.37, .36, .33), .9)
    for o in (-12.2, -.2, 11.8):
        s.paving(rect(38, 2.3, 0, o, .2) * soft(21, 19, away), (.17, .17, .175))
        s.paving(rect(2.3, 38, o, 0, .2) * soft(21, 19, away), (.17, .17, .175))
    roofs = [(.50, .48, .45), (.38, .37, .36), (.56, .53, .47), (.44, .26, .19), (.47, .30, .22), (.30, .31, .33)]
    sides = [(.55, .50, .42), (.47, .45, .42), (.60, .56, .50), (.46, .33, .26)]
    places = [(a + b, c + d) for c in (-18, -6.2, 5.8, 17.6) for d in (-2.35, 2.35) for a in (-18, -6.2, 5.8, 17.6) for b in (-2.35, 2.35)]
    for x, y in places:
        r = np.hypot(x, y)
        if r > 19 or s.rng.random() < .14:
            continue
        w, d = s.rng.uniform(3.4, 4.3, 2)
        h = max(1.8, s.rng.uniform(2, 5) + (s.rng.random() < .5) * max(0, 12 - r) * .75)
        s.box(x, y, w, d, h, roofs[s.rng.integers(6)], sides[s.rng.integers(4)])
        if h > 5:
            s.box(x + .3, y - .2, 1.1, 1.1, 1., (.6, .6, .6), (.5, .5, .5), PLAIN, h)
    return s


def airport():
    s = Scene(1)
    turn = -.52
    lane = lambda w, d, x, y, edge: rect(w, d, x, y, edge, turn)
    s.paving(lane(50, 13, 0, 6, .5), (.30, .33, .16), .7)
    s.paving(lane(48, 8.5, 0, 6, .15), (.15, .15, .155))
    s.paving(lane(27, 10, 0, -7.5, .3), (.42, .42, .40))
    for u in (-9, 9):
        s.paving(lane(2.4, 7, u, -.6, .2), (.24, .24, .245))
    for u in np.arange(-16, 17, 4.):
        s.paving(lane(2.2, .45, u, 6, .1), (.85, .85, .82))
    for u in (-21, 21):
        for t in (3.6, 4.8, 6, 7.2, 8.4):
            s.paving(lane(2.6, .55, u, t, .1), (.85, .85, .82))
    c, e = np.cos(turn), np.sin(turn)
    u, t = X * c + Y * e, -X * e + Y * c
    for o in (-8.5, 1.5):
        k = (abs(u - o) < 4.25) & (abs(t + 9.5) < 3.5)
        roof = rgb(.50, .53, .52) * (1 + .05 * FINE + .05 * GRAIN)[..., None]
        s.put(k, GROUND + 1.6 + 2.3 * np.sqrt(np.clip(1 - ((u - o) / 4.3) ** 2, 0, 1)), roof, PLAIN, rgb(.45, .47, .46))
    k = (abs(u - 10.5) < 1.5) & (abs(t + 10) < 1.5)
    s.put(k, GROUND + 7, rgb(.25, .32, .36), WINDOWS, rgb(.66, .64, .60))
    return s


def land_factory(side):
    s, color = Scene(2), rgb(*COLORS[side])
    s.paving(rect(41, 36, edge=.6), (.40, .39, .36))
    s.box(-2, -4, 32, 17, 5.5, color * 1.05, (.45, .33, .27), shape=lambda u, t: 2.3 * ((u / 5.4) % 1))
    s.box(-9, 11, 13, 6.5, 3.5, (.42, .42, .41), (.50, .46, .40))
    s.box(7.5, 11, 12, 5.5, 2.6, color * .8, (.5, .46, .4))
    for y in (-9, -3):
        s.chimney(17.5, y, 1.35, 16.5)
    return s


def hangar(s, x, color):
    wall = (.50, .50, .49)
    s.box(x, -4, 17, 17, 3.2, color * 1.1, wall, PLAIN, shape=lambda u, t: 4.2 * np.sqrt(np.clip(1 - (u / 8.6) ** 2, 0, 1)))
    s.box(x, -4, 17.3, 1., 3.2, (.78, .78, .76), wall, PLAIN, shape=lambda u, t: 4.4 * np.sqrt(np.clip(1 - (u / 8.7) ** 2, 0, 1)))


def air_factory(side):
    s, color = Scene(3), rgb(*COLORS[side])
    s.paving(rect(41, 36, edge=.6), (.40, .39, .36))
    for x in (-9.6, 9.6):
        hangar(s, x, color)
        s.paving(rect(7, 9, x, 9.5), (.25, .25, .255))
    s.paving(rect(37, 4.5, 0, 13.5), (.25, .25, .255))
    s.box(0, 8, 4, 4, 8, (.35, .37, .40), (.62, .60, .56))
    return s


def burnt_yard(s, places):
    for x, y, r, strength in places:
        s.char(soft(r * 1.25, r * .35, np.hypot(X - x, (Y - y) * 1.15) + 1.3 * rubble()), strength)
    yard = (abs(X) < 19.5) & (abs(Y) < 17)
    for turn, x in ((.5, 3), (-.9, -6), (1.9, 12)):
        crack = abs((X - x) * np.sin(turn) - (Y - 9) * np.cos(turn) + .8 * rubble()) < .16
        s.color = np.where((crack & yard)[..., None], s.color * .35, s.color)


def debris(s, x, y, r):
    k = (np.hypot(X - x, (Y - y) * 1.3) + 2.2 * rubble() < r) & (GRAIN > .35) & (s.high < 1.2)
    s.put(k, GROUND + .35 + .55 * GRAIN.clip(0, 2), np.where((FINE > 0)[..., None], rgb(.41, .30, .24), rgb(.30, .285, .26)), RUBBLE, rgb(.30, .285, .26))


def land_ruin(side):
    """The land factory burnt through, with one chimney across the yard."""
    s, color, n = Scene(2), rgb(*COLORS[side]), rubble()
    s.paving(rect(41, 36, edge=.6), (.40, .39, .36))
    burnt_yard(s, ((5, 7, 15, .9), (-12, 7, 11, .8), (16, -3, 10, .75), (-19, -5, 7, .6), (2, 16, 9, .6)))
    s.box(-2, -4, 32, 17, 5.5, color * 1.05, (.45, .33, .27), shape=lambda u, t: 2.3 * ((u / 5.4) % 1))
    s.box(-9, 11, 13, 6.5, 3.5, (.42, .42, .41), (.50, .46, .40))
    s.box(7.5, 11, 12, 5.5, 2.6, color * .55, (.5, .46, .4))
    hall, roof = (abs(X + 2) < 15.2) & (abs(Y + 4) < 7.7), (abs(X + 2) < 16) & (abs(Y + 4) < 8.5)
    d = np.minimum(np.minimum(np.hypot(X - 6.5, (Y + 4.5) * .9) - 8.4, np.hypot(X + 11, Y + .5) - 5.2), np.hypot(X + 4, Y + 9.5) - 3.3) + .75 * n
    s.char(np.maximum(soft(3.2, .2, d) * .95, np.clip(.34 + .22 * n, .12, .8)) * roof)
    s.hole(hall & (d < 0), .5, 1.1 * n + .5, color)
    gap = (X > 3) & (X < 10.5) & (abs(Y - 4.1) < .8) & (d < 3)
    s.high = np.where(gap, np.minimum(s.high, 2.6 + 1.3 * n), s.high)     # the front wall is broken open
    for x in (1.9, 5., 8.4, 11.4):                                          # bare beams
        s.put(hall & (d < .2) & (abs(X - x) < .28) & (Y < -1.5 + 2 * BROAD + x * .15), GROUND + 5.6, rgb(.13, .10, .085), RUBBLE, rgb(.04, .03, .026))
    store = (abs(X + 9) < 6.1) & (abs(Y - 11) < 2.85)
    d = np.hypot(X + 6, (Y - 12.2) * 1.1) - 3.2 + .6 * n
    s.char(soft(2.5, 0, d) * store, .85)
    s.hole(store & (d < 0), .3, n + .3, color)
    s.chimney(17.5, -9, 1.35, 16.5)
    s.chimney(17.5, -3, 1.45, 3.4, .9)
    c, e = np.cos(2.05), np.sin(2.05)
    u, t = (X - 16.9) * c + (Y + .2) * e, -(X - 16.9) * e + (Y + .2) * c
    for start, end, off in ((.6, 5.6, 0.), (6.3, 10.6, .5), (11.3, 14.2, -.3)):
        bricks = np.where((u % 4 > 3.1)[..., None], rgb(.62, .60, .57), rgb(.56, .40, .33)) * np.where(n > 1.1, .45, 1.)[..., None]
        k = (u > start) & (u < end) & (abs(t - off) < 1.35)
        s.put(k, GROUND + 1.35 + 1.35 * np.sqrt(np.clip(1 - ((t - off) / 1.35) ** 2, 0, 1)), bricks, RUBBLE, bricks * .6)
    debris(s, 10, 5.5, 6.5)
    s.smoke = [(5.5, -5.5, 2.)]
    s.fires = [(3.6, -3.6, 1.6, 2.3), (8.6, -5.8, 1.6, 1.8), (-10.8, .2, 1.6, 1.9), (-6.4, 11.6, 1., 1.5)]
    return s


def air_ruin(side):
    """The air factory burnt through: bare ribs over the right hangar, a hole in the left one, the tower broken off."""
    s, color, n = Scene(3), rgb(*COLORS[side]), rubble()
    s.paving(rect(41, 36, edge=.6), (.40, .39, .36))
    for x in (-9.6, 9.6):
        s.paving(rect(7, 9, x, 9.5), (.25, .25, .255))
    s.paving(rect(37, 4.5, 0, 13.5), (.25, .25, .255))
    burnt_yard(s, ((9, 7, 13, .9), (-9, 7, 9, .7), (19, -4, 8, .7), (0, 15, 10, .6), (-19, -8, 6, .5)))
    for x in (-9.6, 9.6):
        hangar(s, x, color)
    halls = (abs(abs(X) - 9.6) < 8.5) & (abs(Y + 4) < 8.5)
    inner = (abs(abs(X) - 9.6) < 8.) & (abs(Y + 4) < 8.)
    d = np.minimum(np.hypot(X - 9.2, (Y + 3) * .85) - 7.6, np.hypot(X + 8, Y + 6.5) - 4.1) + .75 * n
    s.char(np.maximum(soft(3.2, .2, d) * .95, np.clip(.34 + .22 * n, .12, .8)) * halls)
    s.hole(inner & (d < 0), .4, 1.1 * n + .5, color)
    gap = (X > 6) & (X < 13) & (Y > 3.3) & (Y < 4.6)
    s.high = np.where(gap & (s.cover > 0) & halls, np.minimum(s.high, 1.6 + 1.1 * n), s.high)
    arch = 3.2 + 4.2 * np.sqrt(np.clip(1 - ((abs(X) - 9.6) / 8.6) ** 2, 0, 1))
    for y, limit in ((-10., 18), (-7., 18), (-4., 13), (-1., 9)):           # bare ribs; the front ones have come down
        s.put(inner & (d < .2) & (abs(Y - y) < .3) & (X < limit + n), GROUND + arch - .2, rgb(.13, .10, .085), RUBBLE, rgb(.04, .03, .026))
    k = (abs(X) < 2) & (abs(Y - 8) < 2)
    s.put(k, GROUND + 3.4 + 1. * n, rgb(.20, .19, .18) * (1 + .2 * GRAIN)[..., None], WINDOWS, rgb(.40, .38, .35))
    u, t = (X + 3) * .94 + (Y - 11) * .34, -(X + 3) * .34 + (Y - 11) * .94
    s.put((abs(u + 3) < 2.6) & (abs(t) < 1.7), GROUND + 2.3 + .5 * n, rgb(.30, .32, .34) * np.where(n > .8, .45, 1)[..., None], WINDOWS, rgb(.45, .43, .40))
    debris(s, 7, 8, 6)
    debris(s, -3, 11, 4)
    s.smoke = [(8.5, -4.5, 2.)]
    s.fires = [(6.6, -2.8, 1.6, 2.3), (12., -5.4, 1.6, 1.9), (-8.4, -5.4, 1.6, 1.9), (1., 7.8, 3.4, 1.3)]
    return s


def light(s):
    """Sun and sky on the scene, before it is seen at a slant. Returns the color and the shadow."""
    up, turn = np.radians(42), np.radians(218)
    x, y = np.cos(turn), np.sin(turn)
    gy, gx = (np.clip(g, -3, 3) for g in np.gradient(s.high, 1 / P))
    length = np.sqrt(1 + gx * gx + gy * gy)
    sun = np.clip((-(gx * x + gy * y) * np.cos(up) + np.sin(up)) / length, 0, 1)
    shadow = np.zeros_like(s.high)
    for i in range(1, int(s.high.max() / np.tan(up) * P) + 1):
        over = np.roll(s.high, (-round(y * i), -round(x * i)), (0, 1)) - s.high - i / P * np.tan(up)
        shadow = np.maximum(shadow, np.clip(over * P * .35, 0, 1))
    shadow = ndimage.gaussian_filter(shadow, .12 * P)
    hollow = np.clip((ndimage.gaussian_filter(s.high, 1.6 * P) - s.high) * .11, 0, .45) + np.clip((ndimage.gaussian_filter(s.high, 5 * P) - s.high) * .03, 0, .2)
    lit = (sun * (1 - shadow))[..., None] * rgb(1.95, 1.80, 1.52) + ((.72 + .28 / length) * (1 - hollow))[..., None] * rgb(.50, .60, .74)
    return s.color * lit, shadow


def slanted(s, color, shadow):
    """For each row of the picture the nearest surface that reaches up to it."""
    seen, cover = color.copy(), s.cover.copy()
    for d in range(1, int(s.high.max() * SLANT * P) + 1):
        z = d / (SLANT * P)
        rows, columns = np.nonzero(s.high[d:] >= z)
        at = rows + d
        h, wall = s.high[at, columns], s.wall[at, columns]
        step = h - s.high[np.minimum(at + 1, N - 1), columns]
        front = s.wall_color[at, columns] * (1.15 + .25 * np.clip(z / 8, 0, 1)) * (1 - .55 * shadow[np.minimum(at + 2, N - 1), columns])[:, None]
        glass = (wall == WINDOWS) & ((columns / P % 1.05) < .62) & (z % 1.15 > .38) & (z > .5)
        front = np.where(glass[:, None], rgb(.13, .17, .22), front)
        front = front * np.where((wall == CHIMNEY) & (z % 4 > 3.1), 2., 1)[:, None]
        is_front = (wall > 0) & (step > .8) & (h - z > .12)
        # Low ground never hides what is behind it.
        keep = s.cover[at, columns] >= 1
        new = np.where(is_front[:, None], front, color[at, columns])
        seen[rows[keep], columns[keep]] = new[keep]
        cover[rows[keep], columns[keep]] = 1
    return seen, cover


def developed(color):
    """From light to the colors of the screen, as in land-painter.js."""
    c = color * .50
    c = np.clip(c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14), 0, 1) ** (1 / 2.2)
    c = (c - .5) * 1.04 + .5
    gray = c.mean(-1, keepdims=True)
    return np.clip(gray + (c - gray) * 1.08, 0, 1)


def paste(picture, x, y, z, r, draw, blur):
    """Draws something in the air: `draw` gets a canvas, its middle and the pixels for a unit."""
    R = int(r * P)
    layer = Image.new('RGBA', (2 * R, 2 * R))
    draw(ImageDraw.Draw(layer), R, P)
    at = (int((x + CENTER[0]) * P) - R, int((y - z * SLANT + CENTER[1]) * P) - R)
    picture.alpha_composite(layer.filter(ImageFilter.GaussianBlur(blur * P)), (max(0, at[0]), max(0, at[1])))


def flames(s, picture):
    for x, y, z, h in s.fires:
        paste(picture, x, y, z, 7, lambda d, c, k: d.ellipse((c - 3.4 * k, c - 3 * k, c + 3.4 * k, c + 2.4 * k), fill=(255, 120, 20, 95)), .6)

        def fire(d, c, k):
            for width, height, color in ((1., 1., (226, 70, 8, 235)), (.68, .74, (255, 150, 20, 245)), (.36, .45, (255, 236, 130, 255))):
                for off, part in ((-.62, .62), (0, 1.), (.6, .72)):
                    left, w, top, lean = c + off * h * .75 * k, h * .46 * width * k, h * 1.55 * part * height * k, s.rng.normal(0, .12) * h * k
                    d.polygon([(left - w, c), (left - w * .75, c - top * .35), (left - w * .15 + lean, c - top * .7), (left + lean * 1.6, c - top),
                               (left + w * .45 + lean, c - top * .55), (left + w, c - top * .2), (left + w * .8, c + .25 * k * h * width)], fill=color)
        paste(picture, x, y, z, 7, fire, .1)
    for x, y, z in s.smoke:
        for i in range(60):        # narrow over the fire, then up and off to the right
            f = i / 59
            r, gray = 1.5 + f * 5.6, int(26 + 62 * f)
            paste(picture, x + 1 + f * f * 20 + s.rng.normal(0, .5 + f), y - 1.5 - f * 23 + s.rng.normal(0, .3 + .8 * f), z + 5, r + 5,
                  lambda d, c, k: d.ellipse((c - r * k, c - r * k, c + r * k, c + r * k), fill=(gray, gray, gray - 2, int(135 * (1 - f) ** 1.15))), .3 * (.35 + f) * 1.8)


def picture_of(s):
    color, shadow = light(s)
    seen, cover = slanted(s, color, shadow)
    shown = developed(seen)
    # Where the land is seen, the picture only makes it darker: shadow and soot.
    land = developed(GRASS * (rgb(1.95, 1.80, 1.52) * np.float32(np.sin(np.radians(42))) + rgb(.50, .60, .74)))
    dark = np.clip(1 - (shown / land).mean(-1), 0, 1)
    dark = np.where(dark < .02, 0, dark)
    alpha = cover + (1 - cover) * dark
    out = shown * (cover / np.maximum(alpha, 1e-6))[..., None]
    result = Image.fromarray((np.dstack([out, alpha]) * 255 + .5).astype(np.uint8), 'RGBA')
    flames(s, result)
    return result.resize((SIZE * OUT, SIZE * OUT), Image.Resampling.LANCZOS)


PICTURES = {f'city-{i}': (lambda i=i: city(10 + i)) for i in range(1, 5)} | {'airport': airport}
for name, make in (('land-factory', land_factory), ('air-factory', air_factory), ('destroyed-land-factory', land_ruin), ('destroyed-air-factory', air_ruin)):
    PICTURES |= {f'{name}-{side}': (lambda make=make, side=side: make(side)) for side in COLORS}

if __name__ == '__main__':
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parents[2] / 'src/Wolfgang.Conflict.Classic.UI.Blazor/wwwroot/images/buildings'
    folder.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[2:] or PICTURES:
        file = folder / f'{name}.webp'
        picture_of(PICTURES[name]()).save(file, quality=88, method=6)
        print(name, file.stat().st_size // 1024, 'KB')
