#!/usr/bin/env python3
"""Planche de contrôle des étals d'artisan, hors Unity (Blender en module Python, comme les autres kits de l'atelier).

    dotnet run --project src/EdS.Cli -c Release -- etals /tmp/etals.json
    python -I scripts/atelier/etals/planche_etals.py /tmp/etals.json <dossier de sortie> [garnis|etats|pieces|hiver|nuit|mesures|pres:… ...]

Les maillages sont ceux du jeu (EdS.Runtime.StallBuild, écrits par « eds etals ») ; les modèles du lot C sont posés comme le fait StallView
(même place, même taille). La lumière, elle, est celle de Blender : c'est un contrôle des formes et des matières, pas une capture de Unity. Comme
dans Unity, une face vue de dos ne se dessine pas (un trou se verrait). SAMPLES : qualité du rendu (32 par défaut).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
LOTC = os.path.join(ROOT, "unity", "Assets", "EdS", "Modeles", "LotC")
ATLAS = os.path.join(ROOT, "unity", "Assets", "EdS", "Interface", "Resources", "EdsEtals", "etals.jpg")
CACHE = {}
LYING = Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Rotation(-math.pi / 2, 4, "Z")   # couché sur son flanc le plus large, comme StallView


def material(name, image, tint=(1, 1, 1), snow=False, glow=0.0, guard=True):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t, b = m.node_tree, m.node_tree.nodes["Principled BSDF"]
    out = t.nodes["Material Output"]
    b.inputs["Roughness"].default_value = 0.85
    i = t.nodes.new("ShaderNodeTexImage")
    i.image = bpy.data.images.load(image, check_existing=True)
    mix = t.nodes.new("ShaderNodeMixRGB")
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (*(c ** 2.2 for c in tint), 1)   # la teinte de Unity est en sRGB
    t.links.new(i.outputs[0], mix.inputs[1])
    color = mix.outputs[0]
    if snow:   # comme le shader « EdS/Neige » : les faces tournées vers le haut, bord irrégulier
        g, s, n, r = (t.nodes.new(k) for k in ("ShaderNodeNewGeometry", "ShaderNodeSeparateXYZ", "ShaderNodeTexNoise", "ShaderNodeMapRange"))
        n.inputs["Scale"].default_value = 3
        t.links.new(g.outputs["Normal"], s.inputs[0])
        add = t.nodes.new("ShaderNodeMath")
        add.operation = "MULTIPLY_ADD"
        add.inputs[1].default_value = 0.2
        t.links.new(n.outputs[0], add.inputs[0])
        t.links.new(s.outputs[2], add.inputs[2])
        r.inputs["From Min"].default_value, r.inputs["From Max"].default_value = 0.55, 0.85
        t.links.new(add.outputs[0], r.inputs["Value"])
        w = t.nodes.new("ShaderNodeMixRGB")
        w.inputs[2].default_value = (0.78, 0.82, 0.88, 1)
        t.links.new(r.outputs[0], w.inputs[0])
        t.links.new(color, w.inputs[1])
        color = w.outputs[0]
    t.links.new(color, b.inputs["Base Color"])
    if glow:
        t.links.new(color, b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = glow
    if guard:
        g, e, x = t.nodes.new("ShaderNodeNewGeometry"), t.nodes.new("ShaderNodeBsdfTransparent"), t.nodes.new("ShaderNodeMixShader")
        t.links.new(g.outputs["Backfacing"], x.inputs[0])
        t.links.new(b.outputs[0], x.inputs[1])
        t.links.new(e.outputs[0], x.inputs[2])
        t.links.new(x.outputs[0], out.inputs["Surface"])
    return m


def mesh(name, data, mat, parent):
    """Repère de Unity (x, y en haut, z) vers celui de Blender (x, z, y) : l'image est la même, le sens des triangles s'inverse."""
    if not data["t"]:
        return
    p, n, uv, t = data["p"], data["n"], data["uv"], data["t"]
    me = bpy.data.meshes.new(name)
    # Une toile a ses deux faces au même endroit (Unity ne montre que celle qui regarde la caméra) : écartées d'un demi-millimètre ici.
    e = 0.0005
    me.from_pydata([(p[i] + e * n[i], p[i + 2] + e * n[i + 2], p[i + 1] + e * n[i + 1]) for i in range(0, len(p), 3)], [], [(t[i], t[i + 2], t[i + 1]) for i in range(0, len(t), 3)])
    layer = me.uv_layers.new()
    for loop in me.loops:
        layer.data[loop.index].uv = (uv[2 * loop.vertex_index], uv[2 * loop.vertex_index + 1])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.normals_split_custom_set_from_vertices([(n[i], n[i + 2], n[i + 1]) for i in range(0, len(n), 3)])
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    o.parent = parent


def model(code):
    """Modèle du lot C : un maillage dans le repère où Unity le voit (x et z opposés à ceux de l'export)."""
    if code not in CACHE:
        folder = next(r for r, _, _ in os.walk(LOTC) if os.path.basename(r) == code)
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(folder, code + ".fbx"))
        new = [o for o in bpy.data.objects if o not in before]
        bpy.context.view_layer.update()
        parts = [(o.data, Matrix.Rotation(math.pi, 4, "Z") @ o.matrix_world) for o in new if o.type == "MESH"]
        for o in new:
            bpy.data.objects.remove(o)
        CACHE[code] = (parts, os.path.join(folder, code + "_couleur.jpg"))
    return CACHE[code]


MATERIALS = {}


def place(p, parent):
    parts, image = model(p["code"])
    turn = LYING if p["lying"] else Matrix.Identity(4)
    points = [turn @ w @ v.co for d, w in parts for v in d.vertices]
    size = max(max(v[k] for v in points) - min(v[k] for v in points) for k in (0, 1))
    m = Matrix.Rotation(-math.radians(p["yaw"]), 4, "Z") @ Matrix.Scale(p["width"] / size, 4) @ turn
    points = [m @ w @ v.co for d, w in parts for v in d.vertices]
    lo, hi = [min(v[k] for v in points) for k in range(3)], [max(v[k] for v in points) for k in range(3)]
    x, y, z = p["at"]
    m = Matrix.Translation(Vector((x - (lo[0] + hi[0]) / 2, z - (lo[1] + hi[1]) / 2, y - lo[2]))) @ m
    key = (p["code"], tuple(p["tint"]))
    if key not in MATERIALS:
        MATERIALS[key] = material(p["code"], image, tuple(p["tint"]), guard=False)
    for d, w in parts:
        o = bpy.data.objects.new(p["code"], d)
        bpy.context.scene.collection.objects.link(o)
        if not d.materials:
            d.materials.append(None)
        o.material_slots[0].link = "OBJECT"
        o.material_slots[0].material = MATERIALS[key]
        o.parent = parent
        o.matrix_local = m @ w


def measure(scenes):
    """mesures.json : boîte de chaque modèle posé comme dans le jeu (x, z, y en haut), son plus grand côté au sol valant 1."""
    sizes = {}
    for p in (p for s in scenes if s["name"] in ("garni", "piece") for p in s["models"]):
        parts, _ = model(p["code"])
        turn = LYING if p["lying"] else Matrix.Identity(4)
        quarter = Matrix.Rotation(-math.radians(p["model_yaw"]), 4, "Z")
        points = [quarter @ turn @ w @ v.co for d, w in parts for v in d.vertices]
        box = [max(v[k] for v in points) - min(v[k] for v in points) for k in range(3)]
        sizes[p["code"]] = [round(b / max(box[0], box[1]), 3) for b in box]
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "mesures.json"), "w", encoding="utf-8", newline="\n") as f:
        f.write("{\n" + ",\n".join('  "%s": %s' % (c, json.dumps(sizes[c])) for c in sorted(sizes)) + "\n}\n")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    CACHE.clear()
    MATERIALS.clear()


def stall(scene, x, y, yaw=0.0, snow=False, night=False):
    root = bpy.data.objects.new(scene["stall"], None)
    bpy.context.scene.collection.objects.link(root)
    root.location, root.rotation_euler = (x, y, 0), (0, 0, yaw)
    for name, data in scene["meshes"].items():
        white = snow and name in ("bache", "dehors")
        key = ("etals", white, name == "vitres" and night)
        if key not in MATERIALS:
            MATERIALS[key] = material("etals", ATLAS, snow=white, glow=6.0 if key[2] else 0.0)
        mesh(name, data, MATERIALS[key], root)
    for p in scene["models"]:
        place(p, root)
    if night:
        l = bpy.data.lights.new("lanterne", "POINT")
        l.color, l.energy, l.shadow_soft_size = (1, 0.62, 0.30), 45, 0.08
        o = bpy.data.objects.new("lanterne", l)
        o.location = (-0.98, 0.9, 1.9)
        o.parent = root
        bpy.context.scene.collection.objects.link(o)


def shoot(path, target, distance, azimuth, elevation, lens, size, night=False, snow=False, ortho=None):
    s = bpy.context.scene
    ground = bpy.data.meshes.new("sol")
    ground.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("sol", ground)
    s.collection.objects.link(g)
    gm = bpy.data.materials.new("sol")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.72, 0.76, 0.82, 1) if snow else (0.30, 0.31, 0.22, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    ground.materials.append(gm)
    sun = bpy.data.lights.new("soleil", "SUN")
    sun.energy, sun.angle, sun.color = (0.12, 0.02, (0.6, 0.7, 1)) if night else (3.2, 0.02, (1, 0.95, 0.86))
    so = bpy.data.objects.new("soleil", sun)
    so.rotation_euler = (math.radians(-48), math.radians(14), math.radians(28))
    s.collection.objects.link(so)
    w = bpy.data.worlds.new("ciel")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.03, 0.045, 0.09, 1) if night else (0.52, 0.64, 0.82, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.0 if night else 0.75
    cam = bpy.data.cameras.new("camera")
    co = bpy.data.objects.new("camera", cam)
    s.collection.objects.link(co)
    s.camera = co
    a, e = math.radians(azimuth), math.radians(elevation)
    # azimut 0 : devant l'étal, à la place des clients (+z de Unity, +y ici).
    co.location = Vector(target) + distance * Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))
    co.rotation_euler = (Vector(target) - co.location).to_track_quat("-Z", "Y").to_euler()
    cam.lens = lens
    if ortho:
        cam.type, cam.ortho_scale = "ORTHO", ortho
    r = s.render
    r.engine = "CYCLES"
    s.cycles.samples = int(os.environ.get("SAMPLES", "32"))
    s.cycles.use_denoising = False
    s.view_settings.view_transform = "Standard"
    r.resolution_x, r.resolution_y = size
    r.image_settings.file_format = "JPEG"
    r.image_settings.quality = 90
    r.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    scenes = json.load(open(sys.argv[1], encoding="utf-8"))["scenes"]
    out, wanted = sys.argv[2], sys.argv[3:] or ["garnis", "etats", "pieces", "hiver", "nuit"]
    full = [s for s in scenes if s["name"] == "garni"]
    state = {s["name"]: s for s in scenes}
    os.makedirs(out, exist_ok=True)
    for what in wanted:
        reset()
        path = os.path.join(out, what + ".jpg")
        if what == "mesures":
            measure(scenes)
            continue
        # Vu de +y, le côté des x positifs est à gauche de l'image.
        if what in ("garnis", "hiver", "nuit"):
            for i, s in enumerate(full):
                row = 0 if i < 4 else 1
                x = (1.5 - i) * 4.9 if row == 0 else (5 - i) * 4.9
                stall(s, x, row * 5.6 - 5.6, snow=what == "hiver", night=what == "nuit")
            shoot(path, (0, -1.6, 1.55), 21, 0, 27, 42, (2400, 880), night=what == "nuit", snow=what == "hiver")
        elif what == "etats":
            for i, n in enumerate(("a_louer", "vide", "entame", "maitre")):
                stall(state[n], (1.5 - i) * 4.5, 0)
            shoot(path, (0, 0, 1.35), 20, 0, 12, 38, (2400, 640))
        elif what == "pieces":
            goods = [s for s in scenes if s["name"] == "piece"]
            for i, s in enumerate(goods):
                x, y = (5.5 - i % 12) * 0.44, -(5 - i // 12) * 0.95
                shape = dict(s, models=[])
                stall(shape, x, y)
                if s["models"]:
                    stall(dict(s, meshes={}), x, y + 0.40)
            shoot(path, (0, -2.3, 0), 12, 0, 48, 40, (2400, 1800), ortho=5.5)
        else:   # un étal de près : « pres:<échoppe>[:état[:azimut]] »
            parts = what.split(":")
            s = next(k for k in scenes if k["stall"] == parts[1] and k["name"] == (parts[2] if len(parts) > 2 else "garni"))
            stall(s, 0, 0)
            path = os.path.join(out, "_".join(parts) + ".jpg")
            shoot(path, (-0.25, 0, 1.25), 5.6, float(parts[3]) if len(parts) > 3 else 22, 16, 38, (1400, 1000))
        print(path, flush=True)


if __name__ == "__main__":
    main()
