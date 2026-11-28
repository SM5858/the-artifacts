"""Havemeyer Hall, Uris Hall and Butler Library (Columbia), game-scale models after the student's photos.
Run: Blender -b --python tools/campus_buildings/build_buildings.py -- <out folder> <havemeyer|uris_hall|butler_library> [--fbx]
Writes <name>.png (a preview render, framed like the photo) and, with --fbx, <name>.fbx for the campus hub: one
mesh, one material slot per surface (the hub maps them by name), inscriptions turned to meshes.

Coordinates: x across the main facade, -y toward the viewer (the facade's front), z up; metres at about real size,
the footprint in proportion to the hub's map footprint (CampusHub.Buildings), which the hub fits it to."""
import bpy, bmesh, math, sys, os, mathutils

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [".", "havemeyer"]
OUT, NAME = os.path.abspath(args[0]), args[1]
GAME = "--fbx" in args
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def mat(name, color, rough=0.7, metal=0.0, noise=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; bs = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bs.inputs["Base Color"].default_value = (*color, 1); bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metal
    if noise:
        tex = nt.nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = 6
        mix = nt.nodes.new("ShaderNodeMixRGB"); mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = noise
        mix.inputs[1].default_value = (*color, 1)
        nt.links.new(tex.outputs["Fac"], mix.inputs[2]); nt.links.new(mix.outputs[0], bs.inputs["Base Color"])
    return m


STONE = mat("Limestone", (0.72, 0.64, 0.5), noise=0.3)
STONE_LIGHT = mat("LimestoneLight", (0.8, 0.73, 0.6), noise=0.25)
PALE = mat("Concrete", (0.74, 0.71, 0.63), noise=0.2)
BRICK = mat("Brick", (0.24, 0.085, 0.06), noise=0.35)
RED = mat("BrickRed", (0.55, 0.14, 0.1), noise=0.2)
DARK = mat("Window", (0.05, 0.06, 0.07), rough=0.2)
GLASS = mat("Glass", (0.3, 0.42, 0.55), rough=0.15, metal=0.3)
DOOR = mat("Door", (0.18, 0.2, 0.2), rough=0.4, metal=0.3)
COPPER = mat("Verdigris", (0.3, 0.5, 0.42), rough=0.6, metal=0.3)
INK = mat("Inscription", (0.35, 0.32, 0.27), rough=0.8)


def box(name, size, loc, m=STONE):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object; o.name = name; o.scale = size; o.data.materials.append(m)
    return o


def cyl(name, r, h, loc, m=STONE_LIGHT, v=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=h, location=loc)
    o = bpy.context.object; o.name = name; o.data.materials.append(m)
    return o


def text(body, size, loc, m=INK, depth=0.05):
    bpy.ops.object.text_add(location=loc, rotation=(math.radians(90), 0, 0))
    t = bpy.context.object; t.data.body = body; t.data.size = size; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"
    t.data.extrude = depth; t.data.materials.append(m)
    return t


def hip_roof(name, w, d, z, rise, m=COPPER):
    """A hipped roof over a w x d rectangle centred on the origin, eaves at z."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    r = min(w, d) / 2
    base = [bm.verts.new(p) for p in ((-w / 2, -d / 2, z), (w / 2, -d / 2, z), (w / 2, d / 2, z), (-w / 2, d / 2, z))]
    if w >= d:
        a, b = bm.verts.new((-w / 2 + r, 0, z + rise)), bm.verts.new((w / 2 - r, 0, z + rise))
        for f in ((base[0], base[1], b, a), (base[1], base[2], b), (base[2], base[3], a, b), (base[3], base[0], a)):
            bm.faces.new(f)
    else:
        a, b = bm.verts.new((0, -d / 2 + r, z + rise)), bm.verts.new((0, d / 2 - r, z + rise))
        for f in ((base[0], base[1], a), (base[1], base[2], b, a), (base[2], base[3], b), (base[3], base[0], a, b)):
            bm.faces.new(f)
    bm.faces.new(list(reversed(base)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); o.data.materials.append(m)
    return o


def windows(xs, zs, y, w, h, out=-1, m=DARK, surround=None, sw=0.5, key=False):
    """Windows on a facade parallel to x at depth y (out = which way it faces: -1 front, +1 back)."""
    for x in xs:
        for z in zs:
            if surround:
                box("Surround", (w + sw * 2, 0.3, h + sw * 2), (x, y + out * 0.1, z), surround)
            box("Window", (w, 0.3, h), (x, y + out * 0.2, z), m)
            if key and surround:
                box("Keystone", (0.7, 0.4, 0.9), (x, y + out * 0.25, z + h / 2 + 0.3), surround)


def side_windows(ys, zs, x, w, h, out, m=DARK):
    for y in ys:
        for z in zs:
            box("Window", (0.3, w, h), (x + out * 0.2, y, z), m)


def span(a, b, step):
    n = max(1, int(round((b - a) / step)))
    return [a + (b - a) * (i + 0.5) / n for i in range(n)]


# --- Havemeyer Hall: brick and limestone, five storeys, a verdigris hipped roof with chimneys. ---------------------
def havemeyer():
    W, D, H = 85.0, 30.0, 21.0
    F = -D / 2
    box("Plinth", (W + 0.8, D + 0.8, 1.4), (0, 0, 0.7), STONE)
    box("Body", (W, D, H), (0, 0, H / 2), BRICK)
    for z, t in ((4.6, 0.6), (16.6, 0.5)):
        box("Belt course", (W + 0.4, D + 0.4, t), (0, 0, z), STONE_LIGHT)
    box("Cornice", (W + 1.4, D + 1.4, 1.0), (0, 0, H + 0.2), STONE_LIGHT)
    # Pavilions: the centre with a pediment and a porch, the two ends; limestone quoins at their edges.
    for cx, pw, proj in ((0, 18, 1.6), (-W / 2 + 7, 14, 0.9), (W / 2 - 7, 14, 0.9)):
        box("Pavilion", (pw, proj, H), (cx, F - proj / 2, H / 2), BRICK)
        box("Pavilion cornice", (pw + 1, proj + 1, 1.0), (cx, F - proj / 2, H + 0.2), STONE_LIGHT)
        for ex in (-1, 1):
            box("Quoin", (1.8, proj + 0.4, H), (cx + ex * (pw / 2 - 0.7), F - proj / 2, H / 2), STONE_LIGHT)
    for ex in (-1, 1):  # side corners
        box("Corner quoin", (1.8, D + 0.4, H), (ex * (W / 2 - 0.7), 0, H / 2), STONE_LIGHT)
    # Pediment over the centre pavilion.
    me = bpy.data.meshes.new("Pediment"); bm = bmesh.new()
    pts = [(-9.5, 0, 0), (9.5, 0, 0), (0, 0, 3.4)]
    front = [bm.verts.new((x, F - 1.9, H + 0.7 + z)) for x, _, z in pts]
    back = [bm.verts.new((x, F + 1.0, H + 0.7 + z)) for x, _, z in pts]
    bm.faces.new(front); bm.faces.new(list(reversed(back)))
    for i in range(3):
        j = (i + 1) % 3; bm.faces.new((front[i], back[i], back[j], front[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("Pediment", me); sc.collection.objects.link(o); o.data.materials.append(STONE_LIGHT)
    cyl("Oculus", 0.8, 0.3, (0, F - 2.05, H + 2.0), DARK).rotation_euler = (math.radians(90), 0, 0)
    # Porch: two columns, a balcony slab and balustrade, the door.
    for ex in (-1, 1):
        cyl("Porch column", 0.45, 5.0, (ex * 2.2, F - 3.6, 2.5), STONE_LIGHT)
    box("Balcony", (6.6, 2.6, 0.6), (0, F - 3.0, 5.3), STONE_LIGHT)
    box("Balustrade", (6.6, 0.4, 1.0), (0, F - 4.1, 6.1), STONE_LIGHT)
    box("Door", (2.6, 0.3, 3.6), (0, F - 1.75, 3.0), DOOR)
    # Windows: five storeys of bays; stone surrounds, keystones on the ground floor; the end pavilions paired.
    floors = [(2.9, 2.6), (7.2, 2.8), (10.6, 2.6), (13.9, 2.4), (18.8, 2.0)]
    bays = [x for x in span(-W / 2 + 14, W / 2 - 14, 3.4) if abs(x) > 9.5]
    for i, (z, h) in enumerate(floors):
        windows(bays, [z], F, 1.6, h, surround=STONE_LIGHT, sw=0.35, key=(i == 0))
        windows([-3.5, 3.5] + ([0] if i else []), [z], F - 1.6, 1.6, h, surround=STONE_LIGHT, sw=0.35, key=(i == 0))
        for ex in (-1, 1):
            windows([ex * (W / 2 - 9.5), ex * (W / 2 - 4.5)], [z], F - 0.9, 1.6, h, surround=STONE_LIGHT, sw=0.35, key=(i == 0))
        windows(span(-W / 2 + 3, W / 2 - 3, 3.4), [z], D / 2, 1.6, h, out=1)
        for ex in (-1, 1):
            side_windows(span(-D / 2 + 3, D / 2 - 3, 3.4), [z], ex * W / 2, 1.6, h, ex)
    hip_roof("Roof", W + 0.6, D + 0.6, H + 0.7, 5.5)
    for x, y in ((-30, 4), (-12, 6), (14, 6), (31, 4)):
        box("Chimney", (2.6, 2.6, 6.0), (x, y, H + 5.5), BRICK)
        box("Chimney cap", (3.0, 3.0, 0.5), (x, y, H + 8.6), STONE_LIGHT)
    return dict(cam=(-30, -62, 3), aim=(0, 0, 13), lens=30, sun=(-35, 0, -40))


# --- Uris Hall: a limestone base with deep-set windows, a glazed tower with stone fins, the red brick block behind. ---
def uris_hall():
    W, D = 78.0, 63.0
    F = -D / 2
    BW, BD, BH = 62.0, 30.0, 17.0       # the base block
    by = F + 7 + BD / 2                  # its centre (steps in front)
    # Steps up to the terrace across the front, with low parapets.
    for i in range(5):
        box("Step", (BW + 4 - i * 0.6, 7 - i * 1.2, 0.3), (0, F + 3.5 + i * 0.6, 0.15 + i * 0.3), PALE)
    for ex in (-1, 1):
        box("Parapet", (8, 0.8, 1.4), (ex * (BW / 2 + 4), F + 3, 0.7), PALE)
    box("Base", (BW, BD, BH), (0, by, BH / 2 + 1.5), PALE)
    for ex in (-1, 1):
        box("Side block", (7, BD - 4, BH - 3), (ex * (BW / 2 + 3.5), by + 2, (BH - 3) / 2 + 1.5), PALE)
    bf = by - BD / 2
    # Base facade: two rows of framed square windows either side, small squares by the centre, loggia piers below.
    xs = [-25, -18, -11, 11, 18, 25]
    windows(xs, [12.2, 7.7], bf, 2.2, 2.2, surround=PALE, sw=0.9)
    windows([-6.5, 6.5], [12.2, 7.7], bf, 1.1, 1.1)
    for x in xs + [-6.5, 6.5]:
        box("Loggia", (2.4, 0.3, 4.2), (x - 1.4 if abs(x) > 7 else x, bf - 0.2, 3.6), DARK)
        if abs(x) > 7:
            box("Loggia", (0.9, 0.3, 4.2), (x + 1.6, bf - 0.2, 3.6), DARK)
    # The centre: a verdigris grille rising over the entrance.
    box("Grille back", (4.8, 0.3, 8.5), (0, bf - 0.2, 10.0), DARK)
    for i in range(9):
        box("Grille bar", (0.18, 0.4, 8.5), (-2.2 + i * 0.55, bf - 0.35, 10.0), COPPER)
    box("Grille cap", (5.2, 0.6, 0.5), (0, bf - 0.35, 14.4), COPPER)
    box("Entrance", (4.2, 0.3, 3.4), (0, bf - 0.2, 3.2), DOOR)
    for i in range(6):
        box("Door mullion", (0.12, 0.4, 3.4), (-1.8 + i * 0.72, bf - 0.35, 3.2), STONE_LIGHT)
    # The tower: stone end piers, a glass curtain between stone fins, a louvred crown.
    TW, TD, TH = 46.0, 22.0, 44.0
    ty = bf + 2 + TD / 2
    tf = ty - TD / 2
    box("Tower core", (TW - 10, TD - 1, TH), (0, ty + 0.5, TH / 2), GLASS)
    for ex in (-1, 1):
        box("Tower pier", (5, TD, TH), (ex * (TW / 2 - 2.5), ty, TH / 2), PALE)
    for i in range(16):
        x = -(TW / 2 - 5) + i * (TW - 10) / 15
        box("Fin", (0.6, 1.4, TH - BH - 1.5), (x, tf - 0.2, BH + 1.5 + (TH - BH - 1.5) / 2), PALE)
    for z in range(int(BH + 4), int(TH - 2), 3):
        box("Mullion", (TW - 10, 0.25, 0.2), (0, tf + 0.25, z), STONE_LIGHT)
    box("Crown", (TW - 10, TD - 3, 1.6), (0, ty, TH + 0.8), DARK)
    for i in range(30):
        box("Louvre", (0.15, TD - 2.6, 1.4), (-(TW - 11) / 2 + i * (TW - 11) / 29, ty, TH + 0.9), STONE_LIGHT)
    box("Tower cap", (TW + 0.4, TD + 0.4, 0.5), (0, ty, TH + 0.1), PALE)
    # The red brick block behind, east side (the old Uris), with a white grid of window bands.
    rx, rw, rd, rh = 24.0, 28.0, 26.0, 25.0
    ry = D / 2 - rd / 2
    box("Red block", (rw, rd, rh), (rx, ry, rh / 2), RED)
    box("Red block top", (rw - 4, rd - 4, 3), (rx, ry, rh + 1.5), PALE)
    for side, (y, out) in enumerate(((ry - rd / 2, -1), (ry + rd / 2, 1))):
        windows(span(rx - rw / 2 + 2, rx + rw / 2 - 2, 3.2), list(range(4, int(rh), 3)), y, 1.8, 1.4, out=out, surround=PALE, sw=0.25)
    side_windows(span(ry - rd / 2 + 2, ry + rd / 2 - 2, 3.2), list(range(4, int(rh), 3)), rx + rw / 2, 1.8, 1.4, 1)
    # Plain windows on the base's sides and back so the hub's high camera finds no blank walls.
    for ex in (-1, 1):
        side_windows(span(by - BD / 2 + 3, by + BD / 2 - 3, 4), [7.7, 12.2], ex * (BW / 2 + 7), 2, 2, ex)
    windows(span(-BW / 2 + 3, 6, 4), [7.7, 12.2], by + BD / 2, 2, 2, out=1)
    return dict(cam=(0, -135, 8), aim=(0, 0, 22), lens=32, sun=(-30, 0, -25))


# --- Butler Library: a rusticated ground floor, fourteen bays of tall windows behind Ionic columns, the names of the
# ancients on the frieze, brick-panelled end pavilions with arched windows, a top storey under a verdigris cornice. ---
def butler_library():
    W, D = 94.0, 58.0
    F = -D / 2
    CW, PW, OW = 58.0, 12.0, 6.0           # centre, end pavilions, outer wings (widths)
    H = 25.0
    box("Plinth", (W - 2 * OW + 1, D, 1.0), (0, 0, 0.5), STONE)
    box("Centre", (CW, D - 2, H), (0, 1, H / 2), STONE)
    for ex in (-1, 1):
        px = ex * (CW / 2 + PW / 2)
        box("Pavilion", (PW, D, H), (px, 0, H / 2), STONE)
        box("Brick panel", (PW - 4, 0.3, 12), (px, F - 0.1, 13.5), BRICK)
        box("Arched window", (3.0, 0.4, 4.0), (px, F - 0.2, 11.0), DARK)
        cyl("Arch", 1.5, 0.4, (px, F - 0.2, 13.0), DARK, v=24).rotation_euler = (math.radians(90), 0, 0)
        box("Arch surround", (4.2, 0.3, 6.6), (px, F - 0.15, 11.6), STONE_LIGHT)
        windows([px - 2.2, px + 2.2], [19.6], F, 1.4, 2.0)
        windows([px - 2.5, px + 2.5], [3.2], F, 1.8, 2.4, surround=STONE_LIGHT, sw=0.3)
        ox = ex * (W / 2 - OW / 2)
        box("Outer wing", (OW, D - 6, H - 5), (ox, 3, (H - 5) / 2), STONE)
        windows([ox], [3.2, 9, 14.5], F + 3, 1.6, 2.4)
        box("Wing cornice", (OW + 0.6, D - 5.4, 0.6), (ox, 3, H - 5), STONE_LIGHT)
    # Rusticated ground floor: grooves and windows, the door with its lanterns.
    for z in (1.6, 2.8, 4.0, 5.2):
        box("Rustication", (CW, 0.2, 0.12), (0, F - 0.05, z), STONE_LIGHT)
    windows([x for x in span(-CW / 2 + 1, CW / 2 - 1, 4.0) if abs(x) > 3], [3.2], F, 1.8, 2.4, surround=STONE_LIGHT, sw=0.3)
    box("Door surround", (4.6, 0.4, 5.6), (0, F - 0.2, 3.0), STONE_LIGHT)
    box("Door", (2.8, 0.5, 4.2), (0, F - 0.25, 2.3), DOOR)
    for ex in (-1, 1):
        box("Lantern", (0.6, 0.6, 1.2), (ex * 3.6, F - 0.8, 6.2), DOOR)
    # The colonnade: fifteen Ionic columns on a ledge, tall dark windows between with mullions.
    box("Ledge", (CW - 2, 1.6, 0.8), (0, F - 0.6, 6.6), STONE_LIGHT)
    n = 15
    xs = [-(CW / 2 - 4) + i * (CW - 8) / (n - 1) for i in range(n)]
    for x in xs:
        cyl("Column base", 0.75, 0.5, (x, F - 1.0, 7.25), STONE_LIGHT)
        cyl("Column", 0.6, 10.6, (x, F - 1.0, 12.8), STONE_LIGHT)
        box("Capital", (1.7, 1.3, 0.6), (x, F - 1.0, 18.4), STONE_LIGHT)
    for a, b in zip(xs, xs[1:]):
        x = (a + b) / 2
        box("Tall window", (b - a - 1.6, 0.3, 9.4), (x, F - 0.2, 13.0), DARK)
        for k in range(1, 4):
            box("Mullion", (0.1, 0.4, 9.4), (x - (b - a - 1.6) / 2 + k * (b - a - 1.6) / 4, F - 0.3, 13.0), STONE)
        box("Transom", (b - a - 1.6, 0.4, 0.15), (x, F - 0.3, 16.0), STONE)
        box("Sill panel", (b - a - 1.8, 0.3, 0.9), (x, F - 0.15, 8.0), DARK)
    # Entablature with the names, the upper storey and the top cornice.
    box("Architrave", (CW + PW * 2, 0.8, 1.0), (0, F - 0.4, 19.2), STONE_LIGHT)
    text("HOMER · HERODOTUS · SOPHOCLES · PLATO · ARISTOTLE · DEMOSTHENES · CICERO · VERGIL", 0.8, (0, F - 0.85, 20.3))
    box("Frieze", (CW + PW * 2, 0.6, 1.4), (0, F - 0.3, 20.3), STONE)
    box("Cornice", (CW + PW * 2 + 1.2, 1.6, 0.7), (0, F - 0.4, 21.3), STONE_LIGHT)
    windows(span(-CW / 2 - PW + 2, CW / 2 + PW - 2, 3.6), [23.2], F, 1.4, 2.0)
    box("Top cornice", (CW + PW * 2 + 1.0, D + 1.0, 0.8), (0, 0, H + 0.4), COPPER)
    TW = CW + 4
    box("Top storey", (TW, D - 8, 5.5), (0, 2, H + 3.5), STONE)
    windows(span(-TW / 2 + 2, TW / 2 - 2, 3.2), [H + 3.4], F + 4, 1.3, 2.0)
    box("Crest", (TW + 1.0, D - 7, 0.7), (0, 2, H + 6.5), COPPER)
    for ex in (-1, 1):
        box("Side block", (6, D - 10, 4), (ex * (TW / 2 + 3), 3, H + 2.7), STONE)
    # The back and the sides: plain rows of windows.
    windows(span(-W / 2 + OW + 2, W / 2 - OW - 2, 3.6), [3.2, 8, 12.8, 17.6, 23.2], D / 2, 1.6, 2.4, out=1)
    for ex in (-1, 1):
        side_windows(span(F + 5, D / 2 - 3, 3.6), [3.2, 9, 14.5], ex * W / 2, 1.6, 2.4, ex)
        side_windows(span(F + 3, D / 2 - 3, 3.6), [19.6, 23.2], ex * (W / 2 - OW), 1.6, 2.0, ex)
    return dict(cam=(0, -118, 3), aim=(0, 0, 14), lens=32, sun=(-30, 0, -20))


view = {"havemeyer": havemeyer, "uris_hall": uris_hall, "butler_library": butler_library}[NAME]()

# Sky (deep blue for the camera, neutral fill on the stone), sun, ground, camera like the photo.
w = bpy.data.worlds.new("Sky"); sc.world = w; w.use_nodes = True
nt = w.node_tree; bg = nt.nodes["Background"]; bg.inputs[0].default_value = (0.1, 0.3, 0.75, 1); bg.inputs[1].default_value = 1.0
fill = nt.nodes.new("ShaderNodeBackground"); fill.inputs[0].default_value = (0.75, 0.78, 0.85, 1); fill.inputs[1].default_value = 0.45
path = nt.nodes.new("ShaderNodeLightPath"); mix = nt.nodes.new("ShaderNodeMixShader")
nt.links.new(path.outputs["Is Camera Ray"], mix.inputs[0]); nt.links.new(fill.outputs[0], mix.inputs[1]); nt.links.new(bg.outputs[0], mix.inputs[2])
nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs[0])
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 3.2
sun.rotation_euler = tuple(math.radians(a) for a in (55, 0, view["sun"][2])); sc.collection.objects.link(sun)
ground = box("Lawn", (300, 300, 0.2), (0, -120, -0.1), mat("Grass", (0.2, 0.4, 0.12), noise=0.3))
cam = bpy.data.cameras.new("Cam"); cam.lens = view["lens"]
co = bpy.data.objects.new("Cam", cam); sc.collection.objects.link(co); sc.camera = co
co.location = view["cam"]
co.rotation_euler = (mathutils.Vector(view["aim"]) - co.location).to_track_quat("-Z", "Y").to_euler()
for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        sc.render.engine = engine; break
    except TypeError:
        pass
sc.render.resolution_x, sc.render.resolution_y = 1400, 800
sc.view_settings.exposure = -0.2
sc.render.filepath = os.path.join(OUT, NAME + ".png")
bpy.ops.render.render(write_still=True)

if GAME:
    bpy.data.objects.remove(ground)
    bpy.ops.object.select_all(action="DESELECT")
    for o in sc.objects:
        if o.type == "FONT":
            o.select_set(True); bpy.context.view_layer.objects.active = o
    if bpy.context.selected_objects:
        bpy.ops.object.convert(target="MESH")
    # One mesh for the whole building (one draw per material in the hub).
    bpy.ops.object.select_all(action="DESELECT")
    meshes = [o for o in sc.objects if o.type == "MESH"]
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    bpy.context.object.name = NAME
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL")
    print("tris:", sum(len(p.vertices) - 2 for p in bpy.context.object.data.polygons))
