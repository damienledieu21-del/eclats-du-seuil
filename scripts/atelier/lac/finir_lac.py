"""Kit du lac (V3.15.2) : finition Blender des modèles de Tripo, comme les kits de novembre.

Usage :  python -I finir_lac.py <dossier de travail> <dossier de sortie> [nom ...]
Entrée : <dossier de travail>/<nom>/<nom>.glb (voir tripo_lac.py) et les fiches de modeles.json.
Pour chaque modèle : un seul maillage nommé <nom>, grand côté horizontal sur X, échelle de la fiche (longueur), puis « tourner » de la fiche,
pivot au sol au centre, allégé à 50 %, textures de 1 024 px (<nom>_couleur.jpg, <nom>_normale.png), export FBX « Forward -Z, Up Y » sans
texture incluse. Quatre rendus Workbench de contrôle (face, côté, dessus, oblique) dans <dossier de travail>/<nom>/rendus/, et les mesures
(taille, triangles, hauteur du plus grand plat : le tablier d'un ponton) dans <dossier de travail>/mesures.json.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
RATIO = float(os.environ.get("LAC_RATIO", "0.5"))   # part des triangles gardée
TEXTURE = 1024
WELD = 0.0004   # soudure des sommets (m, après mise à l'échelle)


def bounds(obj):
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def apply(obj, matrix):
    obj.data.transform(matrix)
    obj.data.update()


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def flat_height(obj):
    """Hauteur (m) du plus grand plat tourné vers le haut (par tranches de 2 cm), et sa surface (m²)."""
    slices = {}
    for p in obj.data.polygons:
        if p.normal.z > 0.92:
            k = round(p.center.z / 0.02)
            slices[k] = slices.get(k, 0.0) + p.area
    if not slices:
        return 0.0, 0.0
    # trois tranches voisines comptent ensemble (planches un peu inégales)
    best = max(slices, key=lambda k: slices.get(k - 1, 0) + slices[k] + slices.get(k + 1, 0))
    return best * 0.02, slices.get(best - 1, 0) + slices[best] + slices.get(best + 1, 0)


def images(obj):
    """(couleur, normale) : les images du matériau de Tripo."""
    colour = normal = None
    for slot in obj.material_slots:
        tree = slot.material.node_tree if slot.material else None
        if tree is None:
            continue
        for node in tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                link = node.inputs["Base Color"].links
                if link and link[0].from_node.type == "TEX_IMAGE":
                    colour = link[0].from_node.image
                link = node.inputs["Normal"].links
                if link and link[0].from_node.type == "NORMAL_MAP":
                    inner = link[0].from_node.inputs["Color"].links
                    if inner and inner[0].from_node.type == "TEX_IMAGE":
                        normal = inner[0].from_node.image
    return colour, normal


def net(image):
    """Retouche « filet » (séchoir) : Tripo rend le filet en drap clair et uni ; les zones claires et sans couleur de la texture prennent
    la teinte du chanvre et un maillage en losanges (dessiné dans l'espace des UV : il se lit comme une maille, sans suivre le drapé)."""
    import numpy as np
    w, h = image.size
    px = np.array(image.pixels[:], dtype=np.float32).reshape(h, w, 4)
    rgb = px[:, :, :3]
    hi, lo = rgb.max(axis=2), rgb.min(axis=2)
    pale = np.clip((hi - 0.42) / 0.12, 0, 1) * np.clip((0.2 - (hi - lo) / np.maximum(hi, 1e-4)) / 0.08, 0, 1)
    v, u = np.mgrid[0:h, 0:w].astype(np.float32)
    cells = 14.0
    line = np.minimum(np.abs(((u + v) / cells) % 1.0 - 0.5), np.abs(((u - v) / cells) % 1.0 - 0.5)) < 0.09
    shade = (hi / np.maximum(hi.mean(), 1e-4)).clip(0.6, 1.25)[:, :, None]
    hemp = np.where(line[:, :, None], np.array([0.33, 0.23, 0.12], np.float32), np.array([0.12, 0.085, 0.05], np.float32)) * shade
    px[:, :, :3] = rgb * (1 - pale[:, :, None]) + hemp * pale[:, :, None]
    image.pixels[:] = px.ravel()


def save(image, path, fmt, retouch=None):
    copy = image.copy()
    copy.scale(TEXTURE, TEXTURE)
    if retouch:
        retouch(copy)
    copy.filepath_raw = path
    copy.file_format = fmt
    copy.save(filepath=path, quality=90)
    bpy.data.images.remove(copy)


def render(obj, folder):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = scene.render.resolution_y = 720
    scene.render.film_transparent = False
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_shadows = False
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 1.2   # l'éclairage de contrôle de Workbench est sombre : rendus éclaircis (les textures ne changent pas)
    world = bpy.data.worlds.new("fond")
    world.color = (0.55, 0.6, 0.66)
    scene.world = world
    lo, hi = bounds(obj)
    centre = (lo + hi) / 2
    size = max(hi - lo)
    cam_data = bpy.data.cameras.new("controle")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = size * 1.25
    cam = bpy.data.objects.new("controle", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    views = {"face": Vector((0, -1, 0.0)), "cote": Vector((1, 0, 0.0)), "dessus": Vector((0, -0.001, 1)), "oblique": Vector((0.8, -1, 0.7))}
    for name, direction in views.items():
        direction = direction.normalized()
        cam.location = centre + direction * size * 4
        cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)


def finish(sheet, work, out):
    name = sheet["nom"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(work, name, name + ".glb"))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in meshes:
        apply(o, o.matrix_world.copy())
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    for other in [o for o in bpy.context.scene.objects if o != obj]:
        bpy.data.objects.remove(other)
    obj.name = obj.data.name = name
    before = triangles(obj)
    # grand côté horizontal sur X, puis le tour de la fiche
    lo, hi = bounds(obj)
    if (hi.y - lo.y) > (hi.x - lo.x) * 1.02:
        apply(obj, Matrix.Rotation(math.radians(90.0), 4, "Z"))
    lo, hi = bounds(obj)
    apply(obj, Matrix.Scale(sheet["taille"][0] / (hi.x - lo.x), 4))
    if sheet.get("tourner"):   # l'avant vers -Y de Blender (+Z dans Unity) : la longueur passe alors sur Y
        apply(obj, Matrix.Rotation(math.radians(float(sheet["tourner"])), 4, "Z"))
    lo, hi = bounds(obj)
    apply(obj, Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
    # Le .glb sépare les sommets à chaque couture d'UV : soudés d'abord (les UV restent par coin de face), l'allègement ne déchire
    # plus les bords des îlots (chaume, planches) et ne bave plus d'un îlot sur l'autre.
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=WELD)
    bpy.ops.object.mode_set(mode="OBJECT")
    modifier = obj.modifiers.new("allegement", "DECIMATE")
    modifier.ratio = RATIO
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    lo, hi = bounds(obj)
    apply(obj, Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))   # l'allègement peut bouger les bornes
    for p in obj.data.polygons:
        p.use_smooth = True
    os.makedirs(out, exist_ok=True)
    colour, normal = images(obj)
    if colour:
        save(colour, os.path.join(out, name + "_couleur.jpg"), "JPEG", net if sheet.get("filet") else None)
        if sheet.get("filet"):   # le rendu de contrôle montre la texture retouchée
            net(colour)
    if normal:
        save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    render(obj, os.path.join(work, name, "rendus"))
    # FBX sans texture incluse ni liée (les matières sont posées dans Unity d'après les noms de fichiers)
    for slot in obj.material_slots:
        if slot.material:
            slot.material.name = name
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE")
    lo, hi = bounds(obj)
    flat, area = flat_height(obj)
    return {"nom": name, "taille": [round(hi.x - lo.x, 3), round(hi.y - lo.y, 3), round(hi.z - lo.z, 3)], "triangles_avant": before,
            "triangles": triangles(obj), "plat": round(flat, 3), "plat_m2": round(area, 2), "couleur": bool(colour), "normale": bool(normal)}


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("-")]
    work, out, wanted = args[0], args[1], args[2:]
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)["modeles"]
    path = os.path.join(work, "mesures.json")
    measures = json.load(open(path)) if os.path.exists(path) else {}
    for sheet in sheets:
        if wanted and sheet["nom"] not in wanted:
            continue
        if not os.path.exists(os.path.join(work, sheet["nom"], sheet["nom"] + ".glb")):
            continue
        measures[sheet["nom"]] = finish(sheet, work, out)
        print(json.dumps(measures[sheet["nom"]]), flush=True)
    with open(path, "w") as f:
        json.dump(measures, f, indent=1, sort_keys=True)


if __name__ == "__main__":
    main()
