"""Renders the bag icons for the six Columbia artifacts (StreamingAssets/icons/<id>.png, 256 px, transparent).

The Lion's Fang and the Blue Robe use their game models; the other four are simple stand-ins modelled here.
Run from the repo root: Blender -b --python tools/icons/render_icons.py
"""
import bpy, math, os, mathutils

ROOT = os.path.abspath(".")
ART = os.path.join(ROOT, "game/Assets/_Project/Art")
OUT = os.path.join(ROOT, "game/Assets/StreamingAssets/icons")
os.makedirs(OUT, exist_ok=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = engine
            break
        except TypeError:
            pass
    sc.render.resolution_x = sc.render.resolution_y = 256
    sc.render.film_transparent = True
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    return sc


def mat(name, color, metal=0.0, rough=0.5, emit=0.0, image=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    bs = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bs.inputs["Base Color"].default_value = (*color, 1)
    bs.inputs["Metallic"].default_value = metal
    bs.inputs["Roughness"].default_value = rough
    if emit:
        bs.inputs["Emission Color"].default_value = (*color, 1)
        bs.inputs["Emission Strength"].default_value = emit
    if image:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(image)
        m.node_tree.links.new(t.outputs[0], bs.inputs["Base Color"])
    return m


def put(obj, m):
    obj.data.materials.clear(); obj.data.materials.append(m)
    return obj


def add(op, m, **kw):
    getattr(bpy.ops.mesh, op)(**kw)
    return put(bpy.context.object, m)


def shoot(sc, name, view=(1.0, -1.5, 0.9)):
    objs = [o for o in sc.objects if o.type == "MESH"]
    pts = [o.matrix_world @ mathutils.Vector(c) for o in objs for c in o.bound_box]
    lo = mathutils.Vector([min(p[i] for p in pts) for i in range(3)])
    hi = mathutils.Vector([max(p[i] for p in pts) for i in range(3)])
    centre, radius = (lo + hi) / 2, (hi - lo).length / 2
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = radius * 2.05
    co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co)
    d = mathutils.Vector(view).normalized()
    co.location = centre + d * radius * 4
    co.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam.clip_end = radius * 10
    sc.camera = co
    for rot, energy in (((50, 10, 30), 3.5), ((60, -20, 210), 1.2)):
        l = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        l.data.energy = energy; l.rotation_euler = [math.radians(a) for a in rot]
        sc.collection.objects.link(l)
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)


def model(name, fbx, texture):
    sc = reset()
    bpy.ops.import_scene.fbx(filepath=os.path.join(ART, "Models/Artifacts", fbx))
    m = mat(name, (1, 1, 1), rough=0.6, image=os.path.join(ART, "Materials", texture))
    for o in sc.objects:
        if o.type == "MESH":
            o.data.materials.clear(); o.data.materials.append(m)
    shoot(sc, name)


model("columbia_lions_fang", "columbia_lions_fang.fbx", "ColumbiaLionsFang/ColumbiaLionsFang_BaseColor.png")
model("columbia_blue_robe", "columbia_blue_robe.fbx", "ColumbiaBlueRobe/ColumbiaBlueRobe_BaseColor.png")

# Wreath of Alma Mater: a laurel ring in gilded bronze.
sc = reset()
gold = mat("laurel", (0.72, 0.62, 0.25), metal=0.8, rough=0.35)
for i in range(30):
    a = i / 30 * math.tau
    for side in (-1, 1):
        leaf = add("primitive_uv_sphere_add", gold, segments=12, ring_count=8, radius=1,
                   location=(math.cos(a) * 1.0, math.sin(a) * 1.0, side * 0.07))
        leaf.scale = (0.26, 0.09, 0.03)
        leaf.rotation_euler = (side * 0.5, 0, a + math.pi / 2 + side * 0.6)
add("primitive_torus_add", gold, major_radius=1.0, minor_radius=0.03)
shoot(sc, "wreath_of_alma_mater", view=(0.3, -1.0, 1.3))

# Staff of Alma Mater: dark wood, gold fittings, a glowing orb in gold prongs.
sc = reset()
wood = mat("wood", (0.25, 0.14, 0.07), rough=0.7)
gold = mat("gold", (0.85, 0.68, 0.3), metal=1, rough=0.3)
orb = mat("orb", (0.45, 0.75, 1.0), rough=0.1, emit=2.5)
add("primitive_cylinder_add", wood, radius=0.07, depth=4, location=(0, 0, 0))
for z in (-1.95, 1.75, 0.2):
    add("primitive_cylinder_add", gold, radius=0.1, depth=0.14, location=(0, 0, z))
add("primitive_uv_sphere_add", orb, radius=0.28, location=(0, 0, 2.25))
for i in range(4):
    a = i / 4 * math.tau
    p = add("primitive_cylinder_add", gold, radius=0.025, depth=0.6, location=(math.cos(a) * 0.22, math.sin(a) * 0.22, 2.1))
    p.rotation_euler = (math.sin(a) * 0.35, -math.cos(a) * 0.35, 0)
for o in [o for o in sc.objects if o.type == "MESH"]:
    o.rotation_euler.y += 0.7; o.location = mathutils.Matrix.Rotation(0.7, 3, "Y") @ o.location
shoot(sc, "staff_of_alma_mater", view=(0.2, -1.5, 0.3))

# Columbia Lion's Pelt: a lion-head hood with a full mane.
sc = reset()
fur = mat("fur", (0.78, 0.56, 0.26), rough=0.9)
mane = mat("mane", (0.55, 0.3, 0.1), rough=0.95)
nose = mat("nose", (0.2, 0.1, 0.06), rough=0.6)
h = add("primitive_uv_sphere_add", fur, radius=1, location=(0, 0, 0)); h.scale = (1, 1.1, 0.85)
m = add("primitive_torus_add", mane, major_radius=1.0, minor_radius=0.42, location=(0, 0.15, -0.1)); m.rotation_euler = (math.radians(75), 0, 0)
tex = bpy.data.textures.new("clouds", "CLOUDS"); tex.noise_scale = 0.18
d = m.modifiers.new("d", "DISPLACE"); d.texture = tex; d.strength = 0.35
for x in (-0.55, 0.55):
    add("primitive_uv_sphere_add", fur, radius=0.22, location=(x, 0.1, 0.85))
s = add("primitive_uv_sphere_add", fur, radius=0.45, location=(0, -0.85, -0.25)); s.scale = (1, 0.8, 0.7)
add("primitive_uv_sphere_add", nose, radius=0.12, location=(0, -1.18, -0.1))
shoot(sc, "columbia_lions_pelt", view=(0.8, -1.5, 0.7))

# Columbia Blue Mortarboard: the cap, the square board, a gold button and tassel.
sc = reset()
blue = mat("blue", (0.42, 0.62, 0.88), rough=0.6)
gold = mat("tassel", (0.95, 0.78, 0.3), metal=0.3, rough=0.5)
add("primitive_cylinder_add", blue, radius=0.75, depth=0.55, location=(0, 0, 0))
b = add("primitive_cube_add", blue, size=1, location=(0, 0, 0.3)); b.scale = (2.1, 2.1, 0.07); b.rotation_euler.z = math.radians(45)
add("primitive_cylinder_add", gold, radius=0.08, depth=0.06, location=(0, 0, 0.36))
t = add("primitive_cylinder_add", gold, radius=0.025, depth=1.45, location=(0.72, 0, 0.36)); t.rotation_euler.y = math.radians(90)
add("primitive_cylinder_add", gold, radius=0.06, depth=0.7, location=(1.45, 0, 0.0))
shoot(sc, "columbia_blue_mortarboard", view=(0.7, -1.5, 1.0))
