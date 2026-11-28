"""Columbia campus buildings, game-scale models after the student's photos: Havemeyer, Uris, Butler Library, Lewisohn,
Mathematics, Earl, Hamilton, Dodge (Miller Theatre), Pulitzer, Furnald; and the big tree before Mathematics.
Run: Blender -b --python tools/campus_buildings/build_buildings.py -- <out folder> <name> [--fbx]
(names: havemeyer uris_hall butler_library lewisohn mathematics earl hamilton dodge pulitzer furnald big_tree)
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


def side_windows(ys, zs, x, w, h, out, m=DARK, surround=None, sw=0.35):
    for y in ys:
        for z in zs:
            if surround:
                box("Surround", (0.3, w + sw * 2, h + sw * 2), (x + out * 0.1, y, z), surround)
            box("Window", (0.3, w, h), (x + out * 0.2, y, z), m)


def arch(c, face, z, w, h, out=-1, axis="x", surround=STONE_LIGHT):
    """A round-headed window: c along the facade, face = the facade's plane, z its sill, h its full height."""
    rect = h - w / 2
    for m, grow, push in ((surround, 0.45, 0.1), (DARK, 0.0, 0.2)):
        if m is None:
            continue
        size = (w + grow * 2, 0.3, rect + grow) if axis == "x" else (0.3, w + grow * 2, rect + grow)
        loc = (c, face + out * push, z + rect / 2 - grow / 2) if axis == "x" else (face + out * push, c, z + rect / 2 - grow / 2)
        box("Arch window", size, loc, m)
        at = (c, face + out * push, z + rect) if axis == "x" else (face + out * push, c, z + rect)
        o = cyl("Arch head", w / 2 + grow, 0.3, at, m, v=20)
        o.rotation_euler = (math.radians(90), 0, 0) if axis == "x" else (0, math.radians(90), 0)


def mckim(W, D, H, floors, base=4.5, bay=3.4, margin=4.0, roof=4.0, rustic=False, bands=(), skip=(), caps=(),
          brick=None, quoins=True, sides=True, back=True):
    """The campus's brick-and-limestone block (McKim, Mead & White): a stone base, brick walls, stone quoins and
    belt courses, a cornice under a verdigris roof, and windows with stone surrounds on every side.
    skip: (x0, x1) stretches of the front left without windows (porticos, pavilions). Returns the front's y."""
    brick = brick or BRICK
    F = -D / 2
    box("Body", (W, D, H), (0, 0, H / 2), brick)
    box("Base", (W + 0.3, D + 0.3, base), (0, 0, base / 2), STONE_LIGHT)
    if rustic:
        z = 1.0
        while z < base - 0.4:
            box("Rustication", (W + 0.4, D + 0.4, 0.12), (0, 0, z), STONE); z += 1.1
    for z in bands:
        box("Band", (W + 0.35, D + 0.35, 0.45), (0, 0, z), STONE_LIGHT)
    if quoins:
        for ex in (-1, 1):
            for ey in (-1, 1):
                box("Quoin", (2.2, 2.2, H), (ex * (W / 2 - 0.95), ey * (D / 2 - 0.95), H / 2), STONE_LIGHT)
    box("Cornice", (W + 1.6, D + 1.6, 1.0), (0, 0, H + 0.3), STONE_LIGHT)
    box("Cornice copper", (W + 1.9, D + 1.9, 0.35), (0, 0, H + 0.95), COPPER)
    if roof > 0:
        hip_roof("Roof", W + 0.4, D + 0.4, H + 1.1, roof)
    else:
        box("Roof", (W, D, 0.4), (0, 0, H + 1.2), COPPER)
    xs = span(-W / 2 + margin, W / 2 - margin, bay)
    front = [x for x in xs if not any(a <= x <= b for a, b in skip)]
    ys = span(-D / 2 + margin, D / 2 - margin, bay)
    for i, (z, h) in enumerate(floors):
        windows(front, [z], F, 1.6, h, surround=STONE_LIGHT, sw=0.35)
        if i in caps:
            for x in front:
                box("Window cap", (2.8, 0.7, 0.4), (x, F - 0.3, z + h / 2 + 0.75), STONE_LIGHT)
        if back:
            windows(xs, [z], D / 2, 1.6, h, out=1, surround=STONE_LIGHT, sw=0.35)
        if sides:
            for ex in (-1, 1):
                side_windows(ys, [z], ex * W / 2, 1.6, h, ex, surround=STONE_LIGHT)
    return F


def portico(cx, F, n, width, z0, height, r=0.6, depth=2.4, label=None, pediment=False, door=True):
    """Columns standing out from the front, an entablature (with a name on it) and maybe a pediment."""
    for i in range(n):
        x = cx - width / 2 + i * width / (n - 1)
        cyl("Column base", r * 1.25, 0.5, (x, F - depth, z0 + 0.25), STONE_LIGHT)
        cyl("Column", r, height - 1.2, (x, F - depth, z0 + 0.5 + (height - 1.2) / 2), STONE_LIGHT)
        box("Capital", (r * 3, r * 2.2, 0.7), (x, F - depth, z0 + height - 0.35), STONE_LIGHT)
    box("Entablature", (width + 2.4, depth + 1.4, 1.8), (cx, F - depth / 2, z0 + height + 0.9), STONE_LIGHT)
    if label:
        text(label, 0.75, (cx, F - depth - 0.75, z0 + height + 0.9))
    if pediment:
        me = bpy.data.meshes.new("Pediment"); bm = bmesh.new()
        hw, top = width / 2 + 1.2, z0 + height + 1.8
        front = [bm.verts.new((cx + x, F - depth - 0.7, top + z)) for x, z in ((-hw, 0), (hw, 0), (0, hw * 0.32))]
        back = [bm.verts.new((cx + x, F + 0.5, top + z)) for x, z in ((-hw, 0), (hw, 0), (0, hw * 0.32))]
        bm.faces.new(front); bm.faces.new(list(reversed(back)))
        for i in range(3):
            j = (i + 1) % 3; bm.faces.new((front[i], back[i], back[j], front[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new("Pediment", me); sc.collection.objects.link(o); o.data.materials.append(STONE_LIGHT)
    if door:
        box("Door", (2.4, 0.4, 3.4), (cx, F - 0.2, z0 + 1.7), DOOR)


def dormers(xs, y, z, out=-1):
    for x in xs:
        box("Dormer", (2.6, 2.4, 1.8), (x, y, z + 0.9), COPPER)
        box("Dormer window", (1.8, 0.3, 1.2), (x, y + out * 1.2, z + 0.9), DARK)


def chimneys(points, z, h=4.5):
    for x, y in points:
        box("Chimney", (2.2, 2.2, h), (x, y, z + h / 2), BRICK)
        box("Chimney cap", (2.6, 2.6, 0.4), (x, y, z + h), STONE_LIGHT)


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


# --- Lewisohn Hall (faces east): stone-rusticated corners and centre bay, a columned door under a balcony,
# pedimented windows on the main floor, an attic over the cornice, chimneys behind. -----------------------------------
def lewisohn():
    W, D, H = 54.0, 21.0, 21.0
    floors = [(2.7, 2.4), (6.8, 3.0), (10.6, 2.8), (14.2, 2.6), (18.0, 2.2)]
    F = mckim(W, D, H, floors, base=1.4, bands=(4.8, 16.4), skip=((-4, 4),), caps=(1,), roof=2.5)
    box("Centre bay", (9, 0.8, H), (0, F - 0.4, H / 2), STONE_LIGHT)
    for ex in (-1, 1):
        cyl("Door column", 0.4, 4.2, (ex * 2.0, F - 1.6, 2.1), STONE_LIGHT)
    box("Balcony", (6.0, 2.4, 0.5), (0, F - 1.4, 4.45), STONE_LIGHT)
    box("Balustrade", (6.0, 0.35, 0.9), (0, F - 2.5, 5.1), STONE_LIGHT)
    box("Door", (2.4, 0.4, 3.6), (0, F - 0.9, 2.0), DOOR)
    windows([0], [z for z, _ in floors[1:]], F - 0.8, 1.6, 2.6, surround=STONE_LIGHT, sw=0.35)
    box("Pediment", (3.2, 0.7, 0.6), (0, F - 1.1, 8.9), STONE_LIGHT)
    box("Attic balustrade", (W + 1.2, D + 1.2, 1.2), (0, 0, H + 1.6), STONE_LIGHT)
    chimneys([(-18, 4), (18, 4), (-4, 6)], H + 1.2)
    return dict(cam=(-8, -70, 2), aim=(0, 0, 11), lens=32, sun=(-30, 0, -30))


# --- Mathematics Hall (faces east): a stone ground floor, brick above, a stone centre bay with a door between columns,
# an oculus in the attic, a verdigris hipped roof. -------------------------------------------------------------------
def mathematics():
    W, D, H = 56.0, 21.0, 19.0
    floors = [(2.4, 2.6), (6.6, 3.0), (10.4, 2.8), (14.0, 2.4)]
    F = mckim(W, D, H, floors, base=4.2, bands=(4.4, 12.4, 16.2), skip=((-5, 5),), roof=4.5)
    box("Centre bay", (10, 0.8, H), (0, F - 0.4, H / 2), STONE_LIGHT)
    for ex in (-1, 1):
        cyl("Door column", 0.45, 6.0, (ex * 1.9, F - 1.3, 3.0), STONE_LIGHT)
        windows([ex * 2.7], [8.6, 12.4], F - 0.8, 1.5, 2.6)
    box("Door lintel", (5.6, 1.8, 0.8), (0, F - 1.0, 6.4), STONE_LIGHT)
    box("Door", (2.4, 0.4, 3.6), (0, F - 0.9, 2.0), DOOR)
    windows([0], [10.4], F - 0.8, 1.6, 4.6)
    cyl("Oculus", 0.9, 0.4, (0, F - 0.9, 17.4), DARK).rotation_euler = (math.radians(90), 0, 0)
    for x in (-12, 12):
        cyl("Attic oculus", 0.7, 0.4, (x, F - 0.2, 17.4), DARK).rotation_euler = (math.radians(90), 0, 0)
    return dict(cam=(-10, -68, 2), aim=(0, 0, 10), lens=32, sun=(-30, 0, -30))


# --- Earl Hall (entrance east): a brick temple with stone pilasters, a portico of four columns under a pediment up a
# flight of steps, and a verdigris dome on a drum with round windows. -----------------------------------------------
def earl():
    W, D, H = 26.0, 28.0, 13.0
    by = 7.0                                  # the body's centre: the portico and steps are in front
    F = by - D / 2
    box("Base", (W + 0.4, D + 0.4, 2.0), (0, by, 1.0), STONE_LIGHT)
    box("Body", (W, D, H), (0, by, H / 2), BRICK)
    for ex in (-1, 1):
        box("Side bay", (3, D - 10, H - 1), (ex * (W / 2 + 1.5), by, (H - 1) / 2), BRICK)
        for y in span(F + 2, F + D - 2, 4.0):
            box("Pilaster", (0.5, 1.0, H - 2), (ex * W / 2 + ex * 0.25, y, H / 2 + 0.5), STONE_LIGHT)
        side_windows(span(F + 4, F + D - 4, 4.0), [4.0, 8.5], ex * (W / 2 + 3), 1.5, 2.6, ex, surround=STONE_LIGHT)
    box("Cornice", (W + 1.4, D + 1.4, 0.9), (0, by, H + 0.2), STONE_LIGHT)
    box("Roof", (W, D, 0.6), (0, by, H + 0.9), COPPER)
    # Portico: four columns, entablature, pediment; the door and windows behind; the steps.
    portico(0, F, 4, 16, 2.0, 10.5, r=0.75, depth=5.0, pediment=True, door=True)
    windows([-5.5, 5.5], [4.5, 8.8], F, 1.6, 2.6)
    for i in range(8):
        box("Step", (17 - i * 0.2, 7 - i * 0.6, 0.25), (0, F - 5.5 - 1 + i * 0.3, 0.125 + i * 0.25), STONE_LIGHT)
    for ex in (-1, 1):
        box("Step cheek", (1.2, 6, 2.2), (ex * 9.2, F - 6.8, 1.1), STONE_LIGHT)
    windows([-8, 0, 8], [4.5, 8.8], F + D, 1.6, 2.6, out=1, surround=STONE_LIGHT)
    # Drum with round windows, the dome, the lantern.
    cz = by + 2
    cyl("Drum", 8.0, 4.0, (0, cz, H + 3.2), BRICK, v=48)
    cyl("Drum cornice", 8.4, 0.6, (0, cz, H + 5.4), STONE_LIGHT, v=48)
    for k in range(10):
        a = k * math.tau / 10
        o = cyl("Drum oculus", 0.6, 0.4, (math.sin(a) * 8.05, cz - math.cos(a) * 8.05, H + 3.3), STONE_LIGHT, v=12)
        o.rotation_euler = (math.radians(90), 0, -a)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=8.0, location=(0, cz, H + 5.6))
    o = bpy.context.object; o.name = "Dome"; o.scale = (1, 1, 0.7); o.data.materials.append(COPPER)
    cyl("Lantern", 1.0, 2.0, (0, cz, H + 11.9), COPPER, v=16)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=1.0, location=(0, cz, H + 12.9))
    bpy.context.object.data.materials.append(COPPER)
    return dict(cam=(28, -48, 3), aim=(0, 4, 9), lens=30, sun=(-30, 0, 20))


# --- Hamilton Hall (front south): brick with stone banding on every floor, a columned entrance with its name, tall
# arched windows on the west end, dormers and chimneys on the verdigris roof. -----------------------------------------
def hamilton():
    W, D, H = 72.0, 20.0, 25.0
    floors = [(2.6, 2.4), (6.6, 2.6), (10.4, 2.6), (14.2, 2.6), (18.0, 2.4), (21.6, 2.2)]
    F = mckim(W, D, H, floors, base=4.6, bands=(4.8, 8.6, 12.4, 16.2, 20.0), skip=((2, 16),), roof=3.0, sides=False)
    portico(9, F, 4, 12, 4.8, 11.0, r=0.55, depth=1.8, label="HAMILTON")
    box("Entrance", (4.0, 0.4, 3.6), (9, F - 0.2, 1.8), DOOR)
    for y in (-4.5, 0, 4.5):
        arch(y, -W / 2, 5.4, 2.6, 7.4, out=-1, axis="y")
    side_windows([-4.5, 0, 4.5], [14.2, 18.0, 21.6], -W / 2, 1.6, 2.4, -1, surround=STONE_LIGHT)
    side_windows([-4.5, 0, 4.5], [z for z, _ in floors], W / 2, 1.6, 2.4, 1, surround=STONE_LIGHT)
    dormers([-6, 0, 6], F + 3.4, H + 1.1)
    chimneys([(-22, 3), (24, 3)], H + 1.1, 5.0)
    return dict(cam=(-60, -55, 2), aim=(0, 0, 12), lens=32, sun=(-30, 0, -40))


# --- Dodge Hall and Miller Theatre (front south, onto College Walk): a rusticated stone base, brick above with stone
# quoins, three tall arched windows on the east end, a verdigris cornice. --------------------------------------------
def dodge():
    W, D, H = 76.0, 24.0, 27.0
    floors = [(2.4, 2.2), (6.2, 2.6), (10.0, 2.6), (13.6, 2.4), (17.0, 2.4), (20.4, 2.4), (23.8, 2.0)]
    F = mckim(W, D, H, floors, base=5.0, rustic=True, bands=(5.2, 12.0, 22.4), roof=1.5)
    side_windows([-6, 0, 6], [z for z, _ in floors[3:]], W / 2, 1.6, 2.4, 1, surround=STONE_LIGHT)
    for y in (-6, 0, 6):
        arch(y, W / 2, 5.6, 3.2, 7.0, out=1, axis="y")
    box("Theatre entrance", (8, 0.4, 3.6), (W / 2 - 12, F - 0.2, 1.8), DOOR)
    box("Canopy", (10, 2.4, 0.4), (W / 2 - 12, F - 1.2, 4.0), COPPER)
    return dict(cam=(70, -62, 2), aim=(0, 0, 12), lens=30, sun=(-30, 0, 30))


# --- Pulitzer Hall (front south): a rusticated ground floor, arched windows above it, the Journalism portico of four
# Ionic columns, brick upper floors, a row of skylight dormers on the roof; arched windows on the east end too. ------
def pulitzer():
    W, D, H = 74.0, 19.0, 23.0
    floors = [(2.4, 2.2), (14.0, 2.6), (17.6, 2.4), (20.6, 1.8)]
    F = mckim(W, D, H, floors, base=5.0, rustic=True, bands=(5.2, 12.2), skip=((-W / 2 + 13, -W / 2 + 31),), roof=1.5)
    cx = -W / 2 + 22
    portico(cx, F, 4, 14, 5.2, 11.0, r=0.6, depth=2.2, label="JOURNALISM", door=False)
    box("Door", (2.6, 0.4, 3.6), (cx - 2, F - 0.2, 1.8), DOOR)
    for x in [x for x in span(-W / 2 + 4, W / 2 - 4, 4.6) if not (-W / 2 + 13 <= x <= -W / 2 + 31)]:
        arch(x, F, 6.0, 2.6, 5.6)
    for x in span(cx - 7, cx + 7, 3.6):
        arch(x, F + 0.5, 6.0, 2.2, 5.0, surround=None)
    for y in (-5, 0, 5):
        arch(y, W / 2, 6.0, 2.6, 5.6, out=1, axis="y")
    dormers(span(-W / 2 + 6, W / 2 - 6, 7.0), F + 3.0, H + 1.4)
    return dict(cam=(55, -60, 2), aim=(0, 0, 11), lens=30, sun=(-30, 0, 30))


# --- Furnald Hall (faces east): a tall brick residence hall with two projecting end pavilions, stone quoins and
# bands, dormers in a verdigris hipped roof. -------------------------------------------------------------------------
def furnald():
    W, D, H = 62.0, 20.0, 31.0
    floors = [(2.4, 2.2)] + [(5.6 + 2.9 * i, 2.0) for i in range(9)]
    F = mckim(W, D, H, floors, base=4.2, bands=(4.4, 7.4, 27.6), skip=((-W / 2, -W / 2 + 14), (W / 2 - 14, W / 2)),
              bay=3.0, roof=5.0)
    for ex in (-1, 1):
        px = ex * (W / 2 - 7)
        box("Pavilion", (14, 1.6, H), (px, F - 0.8, H / 2), BRICK)
        box("Pavilion base", (14.3, 1.9, 4.2), (px, F - 0.8, 2.1), STONE_LIGHT)
        for qx in (px - 6.4, px + 6.4):
            box("Pavilion quoin", (1.6, 2.0, H), (qx, F - 0.8, H / 2), STONE_LIGHT)
        windows(span(px - 5, px + 5, 3.2), [z for z, _ in floors], F - 1.6, 1.4, 2.0, surround=STONE_LIGHT, sw=0.3)
    dormers(span(-W / 2 + 10, W / 2 - 10, 4.0), F + 2.4, H + 1.1)
    return dict(cam=(-20, -80, 3), aim=(0, 0, 15), lens=32, sun=(-30, 0, -30))


# --- The big tree before Mathematics Hall, where the narrow paths cross: a thick trunk, spreading limbs, leaf masses. ---
BARK = mat("Bark", (0.22, 0.18, 0.14), noise=0.4)
LEAVES = mat("Leaves", (0.18, 0.36, 0.1), noise=0.4)


def big_tree():
    import random
    random.seed(7)
    cyl("Trunk", 0.9, 6.0, (0, 0, 3.0), BARK, v=12).scale = (1.0, 1.0, 1.0)
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=1.4, radius2=0.9, depth=1.2, location=(0, 0, 0.6))
    bpy.context.object.data.materials.append(BARK)
    for k in range(7):
        a = k * math.tau / 7 + random.uniform(-0.3, 0.3)
        tilt = math.radians(random.uniform(35, 55))
        length = random.uniform(5.5, 7.5)
        base = mathutils.Vector((0, 0, random.uniform(4.5, 6.0)))
        d = mathutils.Vector((math.sin(a) * math.sin(tilt), math.cos(a) * math.sin(tilt), math.cos(tilt)))
        o = cyl("Limb", 0.38, length, base + d * (length / 2), BARK, v=8)
        o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
        tip = base + d * length
        for j in range(3):
            c = tip + mathutils.Vector((random.uniform(-1.6, 1.6), random.uniform(-1.6, 1.6), random.uniform(-0.5, 1.5)))
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=random.uniform(2.2, 3.0), location=c)
            leaf = bpy.context.object; leaf.data.materials.append(LEAVES)
            leaf.scale = (1.0, 1.0, 0.75)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=3.8, location=(0, 0, 11.5))
    bpy.context.object.data.materials.append(LEAVES); bpy.context.object.scale = (1.2, 1.2, 0.7)
    return dict(cam=(0, -30, 4), aim=(0, 0, 7), lens=35, sun=(-30, 0, -30))


view = {"havemeyer": havemeyer, "uris_hall": uris_hall, "butler_library": butler_library, "lewisohn": lewisohn,
        "mathematics": mathematics, "earl": earl, "hamilton": hamilton, "dodge": dodge, "pulitzer": pulitzer,
        "furnald": furnald, "big_tree": big_tree}[NAME]()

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
