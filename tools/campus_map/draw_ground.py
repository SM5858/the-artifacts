"""Draws the campus ground (game/Assets/StreamingAssets/campus_map.png) from this folder's own data: no picture is read.

    blender -b --python tools/campus_map/draw_ground.py -- <out.png>

The picture covers map units x 300-720, y 200-860 (CampusHub.cs: CropLeft..CropBottom), y down, 4.87 px per unit.
CampusHub reads a cell's surface from its colour (grass: green well over red and blue; Low Plaza's brick: red well
over green and blue; anything else is paving), so the colours here keep to that.
"""
import bpy, numpy as np, sys, json, os

out = sys.argv[sys.argv.index("--") + 1]
here = os.path.dirname(os.path.abspath(__file__))
W, H = 2045, 3212
LEFT, TOP, RIGHT, BOTTOM = 300.0, 200.0, 720.0, 860.0
K = W / (RIGHT - LEFT)
rng = np.random.default_rng(7)
px = np.zeros((H, W, 3), np.float32)  # top-down here; flipped on saving
yy, xx = np.mgrid[0:H, 0:W]
ux, uy = LEFT + xx / K, TOP + yy / K


def span(a, b, lo, n):
    return max(0, int(round((a - lo) * K))), min(n, int(round((b - lo) * K)))


def fill(x0, y0, x1, y1, colour):
    (xa, xb), (ya, yb) = span(x0, x1, LEFT, W), span(y0, y1, TOP, H)
    px[ya:yb, xa:xb] = colour


def mask(x0, y0, x1, y1, m):
    (xa, xb), (ya, yb) = span(x0, x1, LEFT, W), span(y0, y1, TOP, H)
    m[ya:yb, xa:xb] = True


def box(a, s):
    c = np.cumsum(np.pad(a, ((s, s), (0, 0)), mode="edge"), 0); a = (c[2 * s:] - c[:-2 * s]) / (2 * s)
    c = np.cumsum(np.pad(a, ((0, 0), (s, s)), mode="edge"), 1); return (c[:, 2 * s:] - c[:, :-2 * s]) / (2 * s)


def noise(s):
    g = rng.random((H // s + 2, W // s + 2)).astype(np.float32)
    return box(np.kron(g, np.ones((s, s), np.float32))[:H, :W], max(1, s // 2))


def unit(n):
    return (n - n.min()) / (n.max() - n.min())


ASPHALT = np.array([0.33, 0.34, 0.36], np.float32)
SIDEWALK = np.array([0.72, 0.71, 0.68], np.float32)
BLOCK = np.array([0.80, 0.79, 0.75], np.float32)
PAVING = np.array([0.88, 0.81, 0.68], np.float32)
CURB = np.array([0.60, 0.56, 0.48], np.float32)
STEP_A, STEP_B = np.array([0.80, 0.76, 0.68], np.float32), np.array([0.66, 0.62, 0.55], np.float32)
PLAZA = np.array([0.80, 0.78, 0.74], np.float32)
BRICK = np.array([0.60, 0.25, 0.18], np.float32)
GRASS_DARK, GRASS_LIGHT = np.array([0.24, 0.42, 0.14], np.float32), np.array([0.42, 0.62, 0.24], np.float32)

# ---- The streets round the campus, and the blocks between them (edges in map units) ----
px[:] = ASPHALT
BROADWAY, AMSTERDAM = (332.0, 370.0), (652.0, 674.0)
NORTH_STREET, SOUTH_STREET = (246.0, 260.0), (816.0, 826.0)
columns = {  # each strip of blocks, and the cross streets that cut it
    (LEFT, BROADWAY[0]): [NORTH_STREET, (620.0, 640.0), (722.0, 733.0), SOUTH_STREET],
    (BROADWAY[1], AMSTERDAM[0]): [NORTH_STREET, SOUTH_STREET],
    (AMSTERDAM[1], RIGHT): [NORTH_STREET, (340.0, 350.0), (433.0, 443.0), (620.0, 640.0), (722.0, 733.0), SOUTH_STREET],
}
for (x0, x1), streets in columns.items():
    y = TOP
    for s0, s1 in streets + [(BOTTOM, BOTTOM)]:
        a0, a1 = (x0 if x0 == LEFT else x0 + 0), (x1 if x1 == RIGHT else x1)
        fill(a0, y, a1, s0, SIDEWALK)
        fill(a0 + (0 if x0 == LEFT else 3), y + (0 if y == TOP else 3), a1 - (0 if x1 == RIGHT else 3), s0 - (0 if s0 == BOTTOM else 3), BLOCK)
        y = s1
# Lane lines: a broken line down each street's middle.
dash = (np.floor((ux + uy) / 4.0) % 2 == 0)
for (a, b), vertical in ((AMSTERDAM, True), (NORTH_STREET, False), (SOUTH_STREET, False)):
    mid = (a + b) / 2
    line = (np.abs(ux - mid) < 0.25) if vertical else (np.abs(uy - mid) < 0.25)
    px[line & dash & (px[:, :, 0] < 0.4)] = (0.78, 0.76, 0.7)

grass_mask = np.zeros((H, W), bool)
curb_mask = np.zeros((H, W), bool)
# Broadway's planted median, broken at the crossings.
for y0, y1 in ((262.0, 616.0), (644.0, 718.0), (737.0, 812.0), (830.0, BOTTOM)):
    mask(346.5, y0 - 0.4, 356.5, y1 + 0.4, curb_mask)
    mask(347.0, y0, 356.0, y1, grass_mask)

# ---- The campus: paving, with the lawns on it ----
fill(375.0, 278.0, 650.0, 812.0, PAVING)
for x0, y0, x1, y1 in json.load(open(os.path.join(here, "lawns.json"))):
    mask(x0 - 0.3, y0 - 0.3, x1 + 0.3, y1 + 0.3, curb_mask)
    mask(x0, y0, x1, y1, grass_mask)

# Paving and blocks get a faint mottle, so large plain areas are not flat colour.
mottle = (unit(0.6 * noise(120) + 0.4 * noise(24)) - 0.5)[..., None]
px += mottle * 0.05 * (px[:, :, :1] > 0.5)

# The stairs (CampusHub.cs: Stairs with steps), as treads in two tones.
STAIRS = (
    (456.0, 647.6, 570.0, 651.8, "N", 8), (405.7, 676.4, 425.0, 681.5, "N", 8), (600.0, 674.0, 619.0, 680.5, "N", 8),
    (460.0, 604.5, 565.0, 611.0, "N", 8), (488.9, 566.0, 535.7, 579.0, "N", 12), (460.0, 588.0, 466.5, 593.6, "W", 12),
    (558.5, 588.0, 565.0, 593.6, "E", 12), (497.0, 546.4, 527.0, 558.7, "N", 12), (465.0, 387.0, 472.0, 399.0, "N", 15),
    (550.0, 390.0, 573.0, 402.0, "N", 15),
)
for x0, y0, x1, y1, rises, steps in STAIRS:
    for i in range(steps):
        a, b = i / steps, (i + 1) / steps
        tone = STEP_A if i % 2 == 0 else STEP_B
        if rises == "N": fill(x0, y0 + (y1 - y0) * a, x1, y0 + (y1 - y0) * b, tone)
        else: fill(x0 + (x1 - x0) * a, y0, x0 + (x1 - x0) * b, y1, tone)

# Low Plaza: pale stone, with ten squares framed in red brick, five across and two down, between the fountains.
PX0, PY0, PX1, PY1 = 486.5, 579.3, 538.0, 601.8
fill(PX0, PY0, PX1, PY1, PLAZA)
cell_w, cell_h = (PX1 - PX0 - 12.0) / 5, (PY1 - PY0 - 1.0) / 2
for i in range(5):
    for j in range(2):
        x, y = PX0 + 6.0 + i * cell_w, PY0 + 0.5 + j * cell_h
        fill(x + 0.6, y + 0.6, x + cell_w - 0.6, y + cell_h - 0.6, BRICK)
        fill(x + 2.0, y + 2.0, x + cell_w - 2.0, y + cell_h - 2.0, PLAZA)
        fill(x + 3.2, y + 3.2, x + cell_w - 3.2, y + cell_h - 3.2, BRICK)
        fill(x + 4.0, y + 4.0, x + cell_w - 4.0, y + cell_h - 4.0, PLAZA)

# Curbs, then grass: value noise at three scales, mowing stripes, fine grain.
px[curb_mask & ~grass_mask] = CURB
n = unit(0.5 * noise(160) + 0.3 * noise(40) + 0.2 * noise(8))
stripes = 0.5 + 0.5 * np.sign(np.sin(xx / K * 2 * np.pi / 12.0))
t = np.clip(0.65 * n + 0.2 * rng.random((H, W)).astype(np.float32) + 0.15 * stripes, 0, 1)[..., None]
px[grass_mask] = (GRASS_DARK + (GRASS_LIGHT - GRASS_DARK) * t)[grass_mask]

img = bpy.data.images.new("ground", W, H, alpha=False)
rgba = np.ones((H, W, 4), np.float32); rgba[:, :, :3] = np.clip(px[::-1], 0, 1)
img.pixels = rgba.ravel()
img.filepath_raw = out; img.file_format = "PNG"; img.save()
print("ground drawn", out)
