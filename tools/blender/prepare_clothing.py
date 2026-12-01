"""
Fits generated clothing (Tripo image-to-3D, imported by MCP for Blender) onto the rigged player and exports it skinned
to her skeleton, so it bends with her. Run inside Blender with the generation and the rigged player (rig_guardians.py:
rig("player"), so the scene has "player" and "player_rig") in the scene:

    exec(open("tools/blender/prepare_clothing.py").read())
    vest(repo)    # GEN_starter_vest -> Art/Models/Artifacts/hunters_vest.fbx, Art/Materials/HuntersVest/
    boots(repo)   # GEN_starter_boot -> Art/Models/Artifacts/hunters_boots.fbx (both feet), Art/Materials/HuntersBoots/
    pelt(repo)    # GEN_lions_pelt -> Art/Models/Artifacts/columbia_lions_pelt.fbx, Art/Materials/ColumbiaLionsPelt/

Each piece is decimated, turned to face -Y like her, scaled onto the part of her body it covers, pushed out wherever it
would sink into her, given her bone weights there (copied from her mesh, kept to the bones that should move it), and
exported with her armature using player.fbx's settings. CombatSandbox.WearArtifacts binds the mesh to her own bones by
name. The raw generations stay in art_source/generated (not in git).
"""

import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")) if "__file__" in globals() else None
GAME = "game/Assets/_Project/Art"


def _artifact_tools(repo):
    path = os.path.join(repo, "tools", "blender", "prepare_artifact.py")
    ns = {"__file__": path, "__name__": "prepare_artifact"}
    exec(compile(open(path).read(), path, "exec"), ns)
    return ns


def _coords(mesh):
    co = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def _weights(obj, groups):
    """Per vertex, the summed weight on these vertex groups."""
    index = {obj.vertex_groups[g].index for g in groups if g in obj.vertex_groups}
    out = np.zeros(len(obj.data.vertices))
    for v in obj.data.vertices:
        out[v.index] = sum(g.weight for g in v.groups if g.group in index)
    return out


def _body_part(body, groups, keep=None):
    """A BVH over the body's faces that these bones mainly move (and, with keep, whose vertices pass it)."""
    w = _weights(body, groups) >= 0.5
    co = _coords(body.data)
    if keep is not None:
        w &= keep(co)
    faces = [tuple(p.vertices) for p in body.data.polygons if all(w[i] for i in p.vertices)]
    return BVHTree.FromPolygons([Vector(c) for c in co], faces), co[w]


def _push_out(mesh, tree, outer, inner, passes=3, floor=None):
    """
    Moves every vertex that is inside the body, or closer to it than its clearance, out to that clearance along the
    body's normal: `outer` metres for faces looking away from the body, `inner` for the lining looking at it, so the
    two layers stay apart.
    """
    mesh.calc_loop_triangles() if hasattr(mesh, "calc_loop_triangles") else None
    for _ in range(passes):
        for v in mesh.vertices:
            hit = tree.find_nearest(v.co)
            if hit[0] is None:
                continue
            point, normal = hit[0], hit[1]
            need = outer if v.normal.dot(normal) >= 0 else inner
            if (v.co - point).dot(normal) < need:
                v.co = point + normal * need
            if floor is not None and v.co.z < floor:
                v.co.z = floor
        mesh.update()


def _skin(obj, body, rig, bones):
    """Copies the body's bone weights onto the clothing, keeps only `bones`, normalizes, and binds it to the rig."""
    obj.vertex_groups.clear()
    mod = obj.modifiers.new("weights", "DATA_TRANSFER")
    mod.object = body
    mod.use_vert_data = True
    mod.data_types_verts = {"VGROUP_WEIGHTS"}
    mod.vert_mapping = "POLYINTERP_NEAREST"
    mod.layers_vgroup_select_src = "ALL"
    mod.layers_vgroup_select_dst = "NAME"
    bpy.ops.object.select_all(action="DESELECT")
    obj.hide_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.datalayout_transfer(modifier=mod.name)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for g in list(obj.vertex_groups):
        if g.name not in bones:
            obj.vertex_groups.remove(g)
    fallback = obj.vertex_groups.get(bones[0]) or obj.vertex_groups.new(name=bones[0])
    for v in obj.data.vertices:
        total = sum(g.weight for g in v.groups)
        if total < 1e-4:
            fallback.add([v.index], 1.0, "REPLACE")
        else:
            for g in v.groups:
                g.weight /= total
    for m in [m for m in obj.modifiers if m.type == "ARMATURE"]:
        obj.modifiers.remove(m)
    obj.parent = rig
    obj.matrix_parent_inverse = Matrix.Identity(4)
    arm = obj.modifiers.new("Armature", "ARMATURE")
    arm.object = rig


def _export(obj, rig, repo):
    """The texture set and the skinned FBX, with player.fbx's export settings (rig_guardians.export)."""
    textures = _artifact_tools(repo)["export_textures"](obj, repo)
    bpy.ops.object.select_all(action="DESELECT")
    for o in (obj, rig):
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(repo, GAME, "Models", "Artifacts", f"{obj.name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y",
        secondary_bone_axis="X", use_armature_deform_only=True, bake_anim=False, path_mode="STRIP",
        embed_textures=False,
    )
    return {"fbx": path, "textures": textures, "tris": sum(len(p.vertices) - 2 for p in obj.data.polygons)}


def _place(obj, turn_z, lo, hi):
    """Bakes into the mesh: a turn about Z (degrees), then a per-axis scale and a move that put its box at lo..hi."""
    obj.matrix_world = Matrix.Identity(4)
    obj.data.transform(Matrix.Rotation(math.radians(turn_z), 4, "Z"))
    co = _coords(obj.data)
    a, b = co.min(0), co.max(0)
    scale = (np.array(hi) - np.array(lo)) / (b - a)
    obj.data.transform(Matrix.Translation(Vector(lo)) @ Matrix.Diagonal((*scale, 1.0)) @ Matrix.Translation(Vector(-a)))
    obj.data.update()


TORSO = ["Hips", "Spine", "Chest", "Neck", "Shoulder_L", "Shoulder_R"]


def vest(repo=REPO, source="GEN_starter_vest", tris=14000, hem=0.985, top=1.445, ease=0.016):
    """
    Hunter's Vest: the generation faces +X, so it is turned to -Y; its box is set to her torso's box between the hem
    and the top of her shoulders plus `ease` all round; then it is pushed clear of her torso.
    """
    tools = _artifact_tools(repo)
    obj = tools["decimate"](source, "hunters_vest", tris, repo)
    body, rig = bpy.data.objects["player"], bpy.data.objects["player_rig"]
    tree, torso = _body_part(body, TORSO, keep=lambda co: (co[:, 2] > hem - 0.05) & (co[:, 2] < top + 0.02))
    band = torso[(torso[:, 2] > hem) & (torso[:, 2] < top - 0.12)]  # below the shoulders, where the vest is a tube
    lo = (band[:, 0].min() - ease, band[:, 1].min() - ease, hem)
    hi = (band[:, 0].max() + ease, band[:, 1].max() + ease, top)
    _place(obj, -90.0, lo, hi)
    _push_out(obj.data, tree, outer=0.011, inner=0.004)
    _skin(obj, body, rig, ["Chest", "Spine", "Hips", "Shoulder_L", "Shoulder_R"])
    return _export(obj, rig, repo)


def boots(repo=REPO, source="GEN_starter_boot", tris=7000, top=0.27, ease=0.012):
    """
    Hunter's Boots: the generation is one boot, toe to -Y. A copy is fitted over each of her feet (over the boots her
    model already wears): turned to the foot bone's heading, its box set to that foot's box plus `ease`, pushed clear
    of the foot and shin, and the two joined into one mesh. The right boot is the mirror of the left.
    """
    tools = _artifact_tools(repo)
    one = tools["decimate"](source, "hunters_boots", tris, repo)
    body, rig = bpy.data.objects["player"], bpy.data.objects["player_rig"]
    parts = []
    for side, mirror in (("L", False), ("R", True)):
        obj = one if side == "L" else one.copy()
        if side == "R":
            obj.data = one.data.copy()
            bpy.context.scene.collection.objects.link(obj)
        foot = rig.data.bones[f"Foot_{side}"]
        heading = (foot.tail_local - foot.head_local).to_2d()
        yaw = math.degrees(math.atan2(heading.x, -heading.y))  # 0 when the foot points to -Y; + turns the toe to +X
        tree, verts = _body_part(body, [f"Foot_{side}", f"LowerLeg_{side}"], keep=lambda co: co[:, 2] < top + 0.05)
        # Fit in the foot's own heading: turn her foot's vertices back to -Y, box them there, place, then turn the boot.
        back = Matrix.Rotation(math.radians(-yaw), 4, "Z")
        centre = Vector((*np.median(verts[verts[:, 2] < 0.12][:, :2], axis=0), 0.0))
        local = np.array([(back @ (Vector(v) - centre))[:] for v in verts[verts[:, 2] < top]])
        lo = (local[:, 0].min() - ease, local[:, 1].min() - ease, 0.0)
        hi = (local[:, 0].max() + ease, local[:, 1].max() + ease, top)
        obj.matrix_world = Matrix.Identity(4)
        if mirror:
            obj.data.transform(Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0)))
            obj.data.flip_normals()
        _place(obj, 0.0, lo, hi)
        obj.data.transform(Matrix.Translation(centre) @ back.inverted())
        obj.data.update()
        _push_out(obj.data, tree, outer=0.006, inner=0.002, floor=0.0)
        parts.append(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = one
    bpy.ops.object.join()
    _skin(one, body, rig, ["Foot_L", "Foot_R", "LowerLeg_L", "LowerLeg_R"])
    return _export(one, rig, repo)


def _inside(mesh, tree, depth):
    """Per vertex: whether it lies more than `depth` metres inside the body."""
    out = np.zeros(len(mesh.vertices), dtype=bool)
    for v in mesh.vertices:
        hit = tree.find_nearest(v.co)
        if hit[0] is not None:
            out[v.index] = (v.co - hit[0]).dot(hit[1]) < -depth
    return out


def _smooth_weights(obj, passes):
    """Averages each vertex's bone weights with its neighbours', so the mesh bends as one soft sheet with no creases."""
    mesh = obj.data
    n, groups = len(mesh.vertices), list(obj.vertex_groups)
    w = np.zeros((n, len(groups)))
    for v in mesh.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    edges = np.array([e.vertices[:] for e in mesh.edges])
    count = np.zeros(n)
    np.add.at(count, edges[:, 0], 1)
    np.add.at(count, edges[:, 1], 1)
    for _ in range(passes):
        total = np.zeros_like(w)
        np.add.at(total, edges[:, 0], w[edges[:, 1]])
        np.add.at(total, edges[:, 1], w[edges[:, 0]])
        w = 0.5 * w + 0.5 * total / np.maximum(count, 1)[:, None]
    w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
    for gi, group in enumerate(groups):
        for vi in range(n):
            if w[vi, gi] > 1e-3:
                group.add([vi], float(w[vi, gi]), "REPLACE")
            else:
                group.remove([vi])


def pelt(repo=REPO, source="GEN_lions_pelt", tris=22000, height=0.52, top=1.914, centre=(-0.06, -0.085)):
    """
    Columbia Lion's Pelt: a lion's head worn as a hood, its mane falling to her shoulders. It looks like bronze but is
    worn like a hide [the student, 2026-11-30]: skinned to her head, neck, shoulders and chest with the weights smoothed
    across the whole mesh, so it turns with her head and drapes on her shoulders instead of sitting on her as one
    rigid piece.

    The generation faces +X, so it is turned to -Y; scaled as a whole to `height` with its crown at `top` and its middle
    over her head (`centre`, x and y), which puts her face in the open jaws. The lining that falls inside her head and
    neck is cut away (it would only poke through her), and the mane is pushed clear of her shoulders.
    """
    tools = _artifact_tools(repo)
    obj = tools["decimate"](source, "columbia_lions_pelt", tris, repo)
    body, rig = bpy.data.objects["player"], bpy.data.objects["player_rig"]
    obj.matrix_world = Matrix.Identity(4)
    obj.data.transform(Matrix.Rotation(math.radians(-90.0), 4, "Z"))
    co = _coords(obj.data)
    a, b = co.min(0), co.max(0)
    scale = height / (b[2] - a[2])
    obj.data.transform(Matrix.Translation(Vector((centre[0], centre[1], top - height))) @ Matrix.Scale(scale, 4)
                       @ Matrix.Translation(Vector((-(a[0] + b[0]) / 2, -(a[1] + b[1]) / 2, -a[2]))))
    obj.data.update()

    # Cut away what is buried in her head and neck.
    head, _ = _body_part(body, ["Head", "Neck"])
    buried = _inside(obj.data, head, 0.004)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(buried[v.index] for v in f.verts)], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # The mane rests on her shoulders and chest, not in them.
    torso, _ = _body_part(body, ["Chest", "Shoulder_L", "Shoulder_R", "Spine"])
    _push_out(obj.data, torso, outer=0.008, inner=0.004)

    _skin(obj, body, rig, ["Head", "Neck", "Chest", "Shoulder_L", "Shoulder_R", "Spine"])
    _smooth_weights(obj, 10)
    return _export(obj, rig, repo)
