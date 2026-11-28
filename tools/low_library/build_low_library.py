"""Low Library (Columbia), a game-scale model after the student's photo: grand steps with side walls and urns,
a portico of ten Ionic columns, the inscribed entablature and attic, side wings with windows, a low dome, and the
Alma Mater statue. Run: Blender -b --python tools/low_library/build_low_library.py -- <out folder> [--fbx]
Writes low_library.png (a preview render) and, with --fbx, low_library.fbx for the campus hub: deeper (the real
building is nearly square), without the statue (the game's own Alma Mater model stands there) or the plaza, the
inscriptions turned to meshes."""
import bpy, math, sys, os, mathutils

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["."]
OUT = os.path.abspath(args[0])
GAME = "--fbx" in args
DEEP = 30.0 if GAME else 0.0  # extra depth behind the portico for the game model
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def mat(name, color, rough=0.7, metal=0.0, noise=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; bs = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bs.inputs["Base Color"].default_value = (*color, 1); bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metal
    if noise:
        tex = nt.nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = 6
        ramp = nt.nodes.new("ShaderNodeMixRGB"); ramp.blend_type = "MULTIPLY"; ramp.inputs[0].default_value = noise
        ramp.inputs[1].default_value = (*color, 1)
        nt.links.new(tex.outputs["Fac"], ramp.inputs[2]); nt.links.new(ramp.outputs[0], bs.inputs["Base Color"])
    return m


STONE = mat("Limestone", (0.72, 0.64, 0.5), noise=0.3)
STONE_LIGHT = mat("LimestoneLight", (0.8, 0.73, 0.6), noise=0.25)
DARK = mat("Window", (0.05, 0.06, 0.07), rough=0.2)
DOOR = mat("Door", (0.18, 0.2, 0.2), rough=0.4, metal=0.3)
BRONZE = mat("Bronze", (0.12, 0.16, 0.13), rough=0.45, metal=0.8)
VERDIGRIS = mat("Verdigris", (0.25, 0.42, 0.38), rough=0.6, metal=0.3)
DOME = mat("Dome", (0.62, 0.62, 0.6), rough=0.6)
INK = mat("Inscription", (0.35, 0.32, 0.27), rough=0.8)


def box(name, size, loc, m=STONE):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object; o.name = name; o.scale = size; o.data.materials.append(m)
    return o


def cyl(name, r, h, loc, m=STONE_LIGHT, v=24):
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=h, location=loc)
    o = bpy.context.object; o.name = name; o.data.materials.append(m)
    return o


def text(body, size, loc, m=INK, depth=0.03):
    bpy.ops.object.text_add(location=loc, rotation=(math.radians(90), 0, 0))
    t = bpy.context.object; t.data.body = body; t.data.size = size; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"
    t.data.extrude = depth; t.data.materials.append(m)
    return t


# Coordinates: x across the facade, -y toward the viewer (south), z up. Metres, about real size.
GROUND = 0.0
TOP = 4.2          # the terrace the building stands on (top of the steps)
FRONT = 0.0        # the portico's front line

# Grand steps: two flights across the whole front, with a landing.
steps, rise, tread = 24, TOP / 24, 0.5
for i in range(steps):
    box(f"Step {i}", (64, tread * (steps - i) + 2, rise), (0, FRONT - 2.5 - tread * (steps - i) / 2 - 1, rise * (i + 0.5)), STONE_LIGHT)
# Side walls of the stairs, with pedestals and verdigris urns.
for sx in (-1, 1):
    box("Stair wall", (6, 16, TOP + 1.2), (sx * 35, FRONT - 9, (TOP + 1.2) / 2))
    box("Urn pedestal", (2.2, 2.2, 2.2), (sx * 35, FRONT - 13, TOP + 1.2 + 1.1))
    cyl("Urn", 0.7, 2.4, (sx * 35, FRONT - 13, TOP + 3.4 + 1.2), VERDIGRIS)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.9, location=(sx * 35, FRONT - 13, TOP + 5.1)); bpy.context.object.data.materials.append(VERDIGRIS)

# Terrace and main mass.
box("Terrace", (72, 34 + DEEP, TOP), (0, FRONT + 15 + DEEP / 2, TOP / 2))
H = 17.0
box("Portico back wall", (34, 4, H), (0, FRONT + 5, TOP + H / 2))
box("Core", (40, 30 + DEEP, H + 2), (0, FRONT + 20 + DEEP / 2, TOP + (H + 2) / 2))
# Side wings with corner pavilions.
for sx in (-1, 1):
    box("Wing", (20, 26 + DEEP, H - 1), (sx * 28, FRONT + 15 + DEEP / 2, TOP + (H - 1) / 2))
    box("Pavilion", (8, 27 + DEEP, H), (sx * 34.5, FRONT + 14.5 + DEEP / 2, TOP + H / 2))
    box("Wing cornice", (20.5, 26.5 + DEEP, 0.8), (sx * 28, FRONT + 15 + DEEP / 2, TOP + H - 0.6), STONE_LIGHT)
    for row in range(2):
        for col in range(3):
            x = sx * (22 + col * 4.2)
            box("Window", (1.6, 0.3, 2.8 if row else 3.2), (x, FRONT + 1.9, TOP + 3.5 + row * 6.5), DARK)
    box("Pavilion window", (2, 0.3, 3.2), (sx * 34.5, FRONT + 0.85, TOP + 10), DARK)
# Recessed portico openings: doors and windows behind the columns.
for i, x in enumerate((-12, -6.5, 0, 6.5, 12)):
    box("Opening", (2.6, 0.3, 4.5 if x else 6.5), (x, FRONT + 2.9, TOP + (3.3 if x else 3.3)), DOOR if x == 0 else DARK)
    if x:
        box("Opening upper", (2.2, 0.3, 3), (x, FRONT + 2.9, TOP + 9.5), DARK)

# Ten Ionic columns: base, shaft, scroll capital.
for i in range(10):
    x = -16.2 + i * 3.6
    cyl("Column base", 0.95, 0.6, (x, FRONT, TOP + 0.3))
    cyl("Column", 0.75, H - 2.0, (x, FRONT, TOP + 0.6 + (H - 2.0) / 2))
    box("Capital", (2.0, 1.4, 0.8), (x, FRONT, TOP + H - 1.0), STONE_LIGHT)
    for sx in (-1, 1):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.28, minor_radius=0.13, location=(x + sx * 0.85, FRONT - 0.72, TOP + H - 1.05),
                                         rotation=(math.radians(90), 0, 0))
        bpy.context.object.data.materials.append(STONE_LIGHT)

# Entablature with the inscription, then the stepped attic with its own.
box("Architrave", (37, 3.4, 1.6), (0, FRONT + 0.6, TOP + H + 0.2), STONE_LIGHT)
box("Frieze", (37.5, 3.6, 1.8), (0, FRONT + 0.6, TOP + H + 1.9))
text("THE LIBRARY OF COLUMBIA UNIVERSITY", 0.95, (0, FRONT - 1.22, TOP + H + 1.9))
box("Cornice", (39, 4.4, 0.7), (0, FRONT + 0.6, TOP + H + 3.15), STONE_LIGHT)
box("Attic", (34, 6, 5.5), (0, FRONT + 3, TOP + H + 6.2))
text("KINGS COLLEGE FOUNDED IN THE PROVINCE OF NEW YORK", 0.7, (0, FRONT - 0.02, TOP + H + 7.2))
text("BY ROYAL CHARTER IN THE REIGN OF GEORGE II", 0.55, (0, FRONT - 0.02, TOP + H + 6.1))
box("Attic cornice", (35, 6.6, 0.7), (0, FRONT + 3, TOP + H + 9.2), STONE_LIGHT)
for sx in (-1, 1):
    box("Acroterion", (2.4, 2.4, 1.6), (sx * 16.5, FRONT + 1, TOP + H + 4.3), STONE_LIGHT)

# The dome: a drum and a low saucer, set back.
cyl("Drum", 11, 3.5, (0, FRONT + 20 + DEEP / 2, TOP + H + 10.5), STONE, v=64)
bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=11, location=(0, FRONT + 20 + DEEP / 2, TOP + H + 12))
dome = bpy.context.object; dome.name = "Dome"; dome.scale = (1, 1, 0.45); dome.data.materials.append(DOME)
cyl("Lantern rail", 3, 1, (0, FRONT + 20 + DEEP / 2, TOP + H + 17), STONE_LIGHT, v=32)

# Alma Mater: a seated bronze figure on a pedestal on the steps (preview only; the game places its own model).
SZ = TOP * 0.55
box("Alma Mater pedestal", (3.2, 3.2, 2.2), (0, FRONT - 13, SZ + 1.1), STONE_LIGHT)
text("ALMA MATER", 0.35, (0, FRONT - 14.62, SZ + 0.9))
box("Throne", (2.6, 1.8, 2.8), (0, FRONT - 12.4, SZ + 3.6), BRONZE)
bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=1.35, radius2=0.45, depth=3.0, location=(0, FRONT - 13.0, SZ + 3.7))
bpy.context.object.data.materials.append(BRONZE)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.42, location=(0, FRONT - 13.05, SZ + 5.6)); bpy.context.object.data.materials.append(BRONZE)
box("Lap", (2.2, 1.6, 0.6), (0, FRONT - 13.5, SZ + 3.0), BRONZE)
for sx in (-1, 1):
    a = cyl("Arm", 0.16, 1.7, (sx * 0.95, FRONT - 13.1, SZ + 5.25), BRONZE); a.rotation_euler = (0, sx * math.radians(55), 0)
s = cyl("Sceptre", 0.06, 2.6, (1.75, FRONT - 13.1, SZ + 6.0), BRONZE)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.3, location=(0, FRONT - 14.1, SZ + 2.5)); bpy.context.object.data.materials.append(BRONZE)  # the owl in her robe

# Sky, sun, camera like the photo: straight on from the foot of the steps.
w = bpy.data.worlds.new("Sky"); sc.world = w; w.use_nodes = True
# A deep blue sky seen by the camera; neutral daylight on the stone.
nt = w.node_tree; bg = nt.nodes["Background"]; bg.inputs[0].default_value = (0.05, 0.2, 0.7, 1); bg.inputs[1].default_value = 1.0
fill = nt.nodes.new("ShaderNodeBackground"); fill.inputs[0].default_value = (0.75, 0.78, 0.85, 1); fill.inputs[1].default_value = 0.45
path = nt.nodes.new("ShaderNodeLightPath"); mix = nt.nodes.new("ShaderNodeMixShader")
nt.links.new(path.outputs["Is Camera Ray"], mix.inputs[0]); nt.links.new(fill.outputs[0], mix.inputs[1]); nt.links.new(bg.outputs[0], mix.inputs[2])
nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs[0])
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 3.2
box("Plaza", (140, 60, 0.2), (0, FRONT - 40, -0.1), mat("Paving", (0.55, 0.52, 0.48), noise=0.3))
sun.rotation_euler = (math.radians(55), 0, math.radians(-35)); sc.collection.objects.link(sun)
cam = bpy.data.cameras.new("Cam"); cam.lens = 28
co = bpy.data.objects.new("Cam", cam); sc.collection.objects.link(co); sc.camera = co
co.location = (0, FRONT - 58, 6)
co.rotation_euler = (mathutils.Vector((0, FRONT + 5, 14)) - co.location).to_track_quat("-Z", "Y").to_euler()
for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        sc.render.engine = engine; break
    except TypeError:
        pass
sc.render.resolution_x, sc.render.resolution_y = 1600, 840
sc.view_settings.exposure = -0.2
sc.render.filepath = os.path.join(OUT, "low_library.png")
bpy.ops.render.render(write_still=True)
if GAME:
    statue = [o for o in list(bpy.data.objects) if o.type in ("MESH", "FONT") and o.location.y < FRONT - 11 and abs(o.location.x) < 3]
    print("removed for the game:", sorted(o.name for o in statue))
    for o in statue:  # the plaza goes too (it lies in front, at the centre)
        bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in sc.objects:
        if o.type == "FONT":
            o.select_set(True); bpy.context.view_layer.objects.active = o
    if bpy.context.selected_objects:
        bpy.ops.object.convert(target="MESH")
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "low_library.fbx"), object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL")
