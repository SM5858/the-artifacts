"""Cuts a bag icon (256 px, transparent) for a long held item out of its design picture on a plain background.

    blender -b --python tools/icons/cut_icon.py -- <design.png> <out.png> [corner]
    blender -b --python tools/icons/cut_icon.py -- <design.png> <out.png> upright <x0,y0,x1,y1>

The background is the colour of the picture's corners; whatever differs from it is kept, softly at the edge. The
item's long axis is found and turned to the icon's diagonal (bottom-left to top-right, as the other staff's icon),
its head (the end named by `corner`: "top" by default, the end nearer the picture's top) at the top right.
With `upright` (a pendant, a round thing) nothing is turned: what lies in the given box of the picture (pixels, from
the top left) is kept as it stands and fills the icon, and whatever the item's outline encloses is kept whole, so a
face the colour of the background is not cut out of it.
"""
import bpy, numpy as np, sys

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[0], args[1]
img = bpy.data.images.load(src)
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # top-down
rgb = px[:, :, :3]
corners = np.concatenate([rgb[:20, :20].reshape(-1, 3), rgb[:20, -20:].reshape(-1, 3), rgb[-20:, :20].reshape(-1, 3), rgb[-20:, -20:].reshape(-1, 3)])
bg = np.median(corners, axis=0)
dist = np.linalg.norm(rgb - bg, axis=2)
alpha = np.clip((dist - 0.035) / 0.05, 0.0, 1.0)
upright = len(args) > 2 and args[2] == "upright"
if upright:
    x0, y0, x1, y1 = [int(v) for v in args[3].split(",")]
    box = np.zeros((h, w), bool)
    box[y0:y1, x0:x1] = True
    # The background here is the colour along the box's own edge (a picture's backdrop is rarely one colour all over).
    edge = np.concatenate([rgb[y0, x0:x1], rgb[y1 - 1, x0:x1], rgb[y0:y1, x0], rgb[y0:y1, x1 - 1]])
    bg = np.median(edge, axis=0)
    dist = np.linalg.norm(rgb - bg, axis=2)
    alpha = np.clip((dist - 0.13) / 0.05, 0.0, 1.0) * box
    # Fill what the outline encloses: the background reached from the box's edge stays out, the rest is the item.
    solid = alpha[y0:y1, x0:x1] > 0.5
    out_side = np.zeros_like(solid)
    out_side[0, :] = ~solid[0, :]; out_side[-1, :] = ~solid[-1, :]; out_side[:, 0] = ~solid[:, 0]; out_side[:, -1] = ~solid[:, -1]
    while True:
        grown = out_side.copy()
        grown[1:, :] |= out_side[:-1, :]; grown[:-1, :] |= out_side[1:, :]; grown[:, 1:] |= out_side[:, :-1]; grown[:, :-1] |= out_side[:, 1:]
        grown &= ~solid
        if (grown == out_side).all(): break
        out_side = grown
    alpha[y0:y1, x0:x1] = np.maximum(alpha[y0:y1, x0:x1], (~out_side).astype(np.float32))

ys, xs = np.nonzero(alpha > 0.5)
pts = np.stack([xs, ys], 1).astype(np.float64)
centre = pts.mean(0)
axis = np.linalg.svd(pts - centre, full_matrices=False)[2][0]
if axis[1] > 0: axis = -axis               # toward the picture's top: the head
if upright: axis = np.array([0.0, -1.0])
along = (pts - centre) @ axis
across = (pts - centre) @ np.array([-axis[1], axis[0]])
half = max(along.max(), -along.min())
mid = (along.max() + along.min()) / 2

N = 256
diag = np.array([1.0, -1.0]) / np.sqrt(2)  # the icon's bottom-left to top-right, y down
side = np.array([1.0, 1.0]) / np.sqrt(2)
scale = (along.max() - along.min()) / (N * 1.32)   # source pixels per icon pixel: the item spans most of the diagonal
cmid = 0.0
if upright:
    diag, side = np.array([0.0, -1.0]), np.array([1.0, 0.0])
    scale = max(along.max() - along.min(), across.max() - across.min()) / (N * 0.94)
    cmid = (across.max() + across.min()) / 2
jj, ii = np.mgrid[0:N, 0:N]
p = np.stack([ii - (N - 1) / 2, jj - (N - 1) / 2], -1)
a = (p @ diag) * scale + mid
c = (p @ side) * scale + cmid
sx = centre[0] + a * axis[0] + c * -axis[1]
sy = centre[1] + a * axis[1] + c * axis[0]

# Box-filter the source over each icon pixel's footprint (the picture is several times larger than the icon).
k = max(1, int(round(scale)))
acc = np.zeros((N, N, 4), np.float64)
for dy in range(k):
    for dx in range(k):
        x = np.clip(np.round(sx + (dx - (k - 1) / 2)).astype(int), 0, w - 1)
        y = np.clip(np.round(sy + (dy - (k - 1) / 2)).astype(int), 0, h - 1)
        inside = (sx >= 0) & (sx < w) & (sy >= 0) & (sy < h)
        al = alpha[y, x] * inside
        acc[:, :, :3] += rgb[y, x] * al[..., None]
        acc[:, :, 3] += al
res = np.zeros((N, N, 4), np.float32)
nz = acc[:, :, 3] > 1e-6
res[nz, :3] = (acc[nz, :3] / acc[nz, 3:4])
res[:, :, 3] = acc[:, :, 3] / (k * k)

o = bpy.data.images.new("icon", N, N, alpha=True)
o.alpha_mode = "STRAIGHT"
o.pixels = res[::-1].ravel()
o.filepath_raw = out
o.file_format = "PNG"
o.save()
print("icon cut", out, "background", bg.round(3), "scale", round(float(scale), 2))
