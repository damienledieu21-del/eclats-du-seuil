"""Kit du héros (V3.15.3) : finition Blender des modèles de Tripo (cape, masse, hache, marteau, rondache).

Usage :  python -I finir_heros.py <dossier de travail> <dossier de sortie> [nom ...]
Entrée : <dossier de travail>/<nom>/<nom>.glb (voir tripo_heros.py) et les fiches de modeles.json.
Pour chaque modèle : un seul maillage nommé <nom>, axes et pivot de son genre (voir plus bas), échelle de la fiche (« hauteur »), sommets
soudés puis allégés (RATIO, 50 %), textures de 1 024 px (<nom>_couleur.jpg, <nom>_normale.png) et, sauf pour la cape, masque de 512 px <nom>_metal.png (métal dans
le rouge, lissé dans l'alpha, pour l'acier), export FBX « Forward -Z, Up Y » sans texture incluse, et une version légère <nom>_leger.fbx (LEGER,
40 % de la première : téléphone), qui prend les mêmes textures. Les mesures vont dans <dossier de travail>/mesures.json.

Genres (repère de Blender : +Z en haut, l'avant du héros vers -Y, soit +Z dans Unity) :
- arme : manche sur Z, tête en haut, le côté lourd de la tête (fer de la hache, table du marteau) vers -Y ; pivot sur l'axe du manche, à
  la part « prise » de la hauteur depuis le pommeau (la main) ;
- cape : Tripo rend un manteau fermé ; il est coupé au plan des épaules (axe du col) et seul le dos est gardé, resserré en largeur
  (« serrer »), ses « manches » ôtées (demi-largeurs « epaule » en haut et « ourlet » en bas), puis doublé d'un envers (faces retournées, 2 mm en dedans, d'une teinte unie « doublure » peinte dans un coin libre de
  la texture) : aucune matière à deux faces ; pivot en haut du col, sur l'axe du corps ;
- bouclier : disque debout, la face vers -Y ; le corps (Tripo rend un tambour) est ramené à « epaisseur », l'umbo et les sangles gardent
  leur relief ; pivot au centre du dos.
"""
import json
import math
import os
import sys

import bpy
import bmesh   # après bpy : le module vient avec lui
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
RATIO = float(os.environ.get("HEROS_RATIO", "0.5"))   # part des triangles gardée
LEGER = float(os.environ.get("HEROS_LEGER", "0.4"))   # part de la version finie gardée par la version légère
TEXTURE = 1024
METAL = 512   # masque de métal et de lissé
WELD = 0.0004   # soudure des sommets (m)


def bounds(obj):
    pts = np.array([v.co[:] for v in obj.data.vertices])
    return Vector(pts.min(axis=0)), Vector(pts.max(axis=0))


def apply(obj, matrix):
    obj.data.transform(matrix)
    obj.data.update()


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def images(obj):
    """(couleur, normale, métal et rugosité) : les images du matériau de Tripo."""
    colour = normal = metal = None
    for slot in obj.material_slots:
        tree = slot.material.node_tree if slot.material else None
        if tree is None:
            continue
        for node in tree.nodes:
            if node.type != "BSDF_PRINCIPLED":
                continue
            link = node.inputs["Base Color"].links
            if link and link[0].from_node.type == "TEX_IMAGE":
                colour = link[0].from_node.image
            link = node.inputs["Normal"].links
            if link and link[0].from_node.type == "NORMAL_MAP":
                inner = link[0].from_node.inputs["Color"].links
                if inner and inner[0].from_node.type == "TEX_IMAGE":
                    normal = inner[0].from_node.image
            for socket in ("Metallic", "Roughness"):   # glTF : une image, rugosité dans le vert, métal dans le bleu
                link = node.inputs[socket].links
                source = link[0].from_node if link else None
                while source is not None and source.type != "TEX_IMAGE":
                    inner = [l for i in source.inputs for l in i.links]
                    source = inner[0].from_node if inner else None
                if source is not None:
                    metal = source.image
    return colour, normal, metal


def pixels(image, size=TEXTURE):
    copy = image.copy()
    copy.scale(size, size)
    px = np.array(copy.pixels[:], dtype=np.float32).reshape(size, size, 4)
    bpy.data.images.remove(copy)
    return px


def write(px, path, fmt, alpha=False):
    size = px.shape[0]
    image = bpy.data.images.new("sortie", size, size, alpha=alpha)
    image.pixels[:] = px.ravel()
    image.filepath_raw = path
    image.file_format = fmt
    scene = bpy.context.scene
    scene.render.image_settings.color_mode = "RGBA" if alpha else "RGB"
    scene.render.image_settings.quality = 90
    image.save_render(path, scene=scene) if alpha else image.save(filepath=path, quality=90)
    bpy.data.images.remove(image)


def weld(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=WELD)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def decimate(obj, ratio):
    bpy.context.view_layer.objects.active = obj
    modifier = obj.modifiers.new("allegement", "DECIMATE")
    modifier.ratio = ratio
    bpy.ops.object.modifier_apply(modifier=modifier.name)


def weapon(obj, sheet):
    """Manche debout, tête en haut, côté lourd de la tête vers -Y ; rend le pivot (axe du manche, hauteur de la prise)."""
    lo, hi = bounds(obj)
    if (hi.x - lo.x) > (hi.y - lo.y) * 1.02:   # le plat du fer dans le plan avant-arrière
        apply(obj, Matrix.Rotation(math.radians(90.0), 4, "Z"))
    pts = np.array([v.co[:] for v in obj.data.vertices])
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    low, high = pts[pts[:, 2] < z0 + 0.25 * (z1 - z0)], pts[pts[:, 2] > z1 - 0.25 * (z1 - z0)]
    if np.ptp(low[:, :2], axis=0).max() > np.ptp(high[:, :2], axis=0).max():   # la tête en bas : retournée
        apply(obj, Matrix.Rotation(math.radians(180.0), 4, "X"))
        pts = np.array([v.co[:] for v in obj.data.vertices])
        z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    grip = pts[(pts[:, 2] > z0 + 0.12 * (z1 - z0)) & (pts[:, 2] < z0 + 0.45 * (z1 - z0))]
    axis = (grip[:, :2].min(axis=0) + grip[:, :2].max(axis=0)) / 2   # l'axe du manche
    # Côté lourd de la tête : centre des surfaces du tiers haut, par rapport à l'axe du manche.
    area = shift = 0.0
    for p in obj.data.polygons:
        if p.center.z > z1 - 0.33 * (z1 - z0):
            area += p.area
            shift += p.area * (p.center.y - axis[1])
    turned = area > 0 and shift > 0
    if turned:
        apply(obj, Matrix.Rotation(math.radians(180.0), 4, "Z"))
        axis = -axis
    scale = sheet["hauteur"] / (z1 - z0)
    apply(obj, Matrix.Scale(scale, 4))
    return Vector((axis[0] * scale, axis[1] * scale, z0 * scale + sheet["prise"] * sheet["hauteur"]))


def cloak(obj, sheet):
    """Le dos du manteau seulement, resserré ; rend le pivot (haut du col, axe du corps)."""
    apply(obj, Matrix.Rotation(math.radians(-90.0), 4, "Z"))   # Tripo : l'avant vers +X
    pts = np.array([v.co[:] for v in obj.data.vertices])
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    collar = pts[pts[:, 2] > z1 - 0.06 * (z1 - z0)]
    cx, cy = (collar[:, :2].min(axis=0) + collar[:, :2].max(axis=0)) / 2   # l'axe du col
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, cy, 0), plane_no=(0, -1, 0), clear_outer=True)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    scale = sheet["hauteur"] / (z1 - z0)
    apply(obj, Matrix.Translation((-cx * scale * sheet.get("serrer", 1.0), 0, 0)) @ Matrix.Diagonal((scale * sheet.get("serrer", 1.0), scale, scale, 1)))
    # Les « manches » du manteau (pans raides sur les bras) sont ôtées : deux plans, de la demi-largeur « epaule » en haut à « ourlet » en bas.
    top, hem = z1 * scale, z0 * scale
    if sheet.get("epaule"):
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        slope = (sheet["ourlet"] - sheet["epaule"]) / (top - hem)
        for side in (1.0, -1.0):
            normal = Vector((side, 0.0, side * slope * side)).normalized()   # vers l'extérieur, un peu vers le haut
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(side * sheet["epaule"], 0, top), plane_no=normal, clear_outer=True)
        # Les lambeaux de manche restés détachés du dos sont ôtés : seul le plus grand morceau est gardé.
        left, pieces = set(bm.faces), []
        while left:
            stack, piece = [left.pop()], []
            while stack:
                f = stack.pop()
                piece.append(f)
                for e in f.edges:
                    for g in e.link_faces:
                        if g in left:
                            left.remove(g)
                            stack.append(g)
            pieces.append(piece)
        pieces.sort(key=lambda piece: -sum(f.calc_area() for f in piece))
        bmesh.ops.delete(bm, geom=[f for piece in pieces[1:] for f in piece], context="FACES")
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
    return Vector((0.0, cy * scale, top))


def shield(obj, sheet):
    """Disque debout, face vers -Y, corps ramené à l'épaisseur de la fiche ; rend le pivot (centre du dos)."""
    apply(obj, Matrix.Rotation(math.radians(-90.0), 4, "Z"))   # Tripo : la face vers +X
    pts = np.array([v.co[:] for v in obj.data.vertices])
    cx, cz = (pts[:, 0].min() + pts[:, 0].max()) / 2, None
    # Le cercle : d'après les sommets du pourtour (les sangles dépassent sur les côtés du tambour, pas la jante).
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    cz = (z0 + z1) / 2
    radius = (z1 - z0) / 2
    far = pts[np.hypot(pts[:, 0] - cx, pts[:, 2] - cz) > 0.9 * radius]
    front, back = np.percentile(far[:, 1], 1), np.percentile(far[:, 1], 99)   # les deux flasques du tambour (face : -Y)
    scale = sheet["hauteur"] / (z1 - z0)
    thick = sheet["epaisseur"] / scale   # épaisseur voulue, avant la mise à l'échelle
    for v in obj.data.vertices:
        y = v.co.y
        if y < front:
            v.co.y = -thick + (y - front)             # devant la face : l'umbo garde son relief
        elif y > back:
            v.co.y = (y - back) * 0.35                # derrière le dos : poignée et sangle, aplaties
        else:
            v.co.y = -thick * (back - y) / (back - front)
        # Les sangles qui pendent hors du cercle sont ramenées dans le disque.
        r = math.hypot(v.co.x - cx, v.co.z - cz)
        if r > radius:
            v.co.x, v.co.z = cx + (v.co.x - cx) * radius / r, cz + (v.co.z - cz) * radius / r
    obj.data.update()
    apply(obj, Matrix.Scale(scale, 4))
    return Vector((cx * scale, 0.0, cz * scale))


def free_cell(obj, cells=64):
    """Une case de la texture (sur une grille de <cells> cases) qu'aucune face n'utilise, ni ses voisines : (colonne, ligne)."""
    used = np.zeros((cells, cells), dtype=bool)
    uv = obj.data.uv_layers.active.data
    for p in obj.data.polygons:
        us = [uv[i].uv[0] % 1.0 for i in p.loop_indices]
        vs = [uv[i].uv[1] % 1.0 for i in p.loop_indices]
        used[max(0, int(min(vs) * cells) - 1):min(cells, int(max(vs) * cells) + 2), max(0, int(min(us) * cells) - 1):min(cells, int(max(us) * cells) + 2)] = True
    free = np.argwhere(~used)
    if len(free) == 0:
        raise RuntimeError("aucune case libre dans la texture pour la doublure")
    row, col = free[0]
    return int(col), int(row)


def lining(obj, cell, cells=64):
    """Envers de la cape : les faces doublées, retournées, 2 mm en dedans, toutes sur la case de la doublure."""
    count = len(obj.data.polygons)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    faces = bm.faces[:]
    copy = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + faces)
    new_faces = [g for g in copy["geom"] if isinstance(g, bmesh.types.BMFace)]
    new_verts = [g for g in copy["geom"] if isinstance(g, bmesh.types.BMVert)]
    bm.normal_update()
    for v in new_verts:
        v.co -= v.normal * 0.002
    bmesh.ops.reverse_faces(bm, faces=new_faces)
    layer = bm.loops.layers.uv.active
    u, v = (cell[0] + 0.5) / cells, (cell[1] + 0.5) / cells
    for f in new_faces:
        for loop in f.loops:
            loop[layer].uv = (u, v)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return len(obj.data.polygons) - count


def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE")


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
    # Le .glb sépare les sommets à chaque couture d'UV : soudés d'abord (les UV restent par coin de face).
    weld(obj)
    pivot = {"arme": weapon, "cape": cloak, "bouclier": shield}[sheet["genre"]](obj, sheet)
    apply(obj, Matrix.Translation(-pivot))
    decimate(obj, RATIO)
    for p in obj.data.polygons:
        p.use_smooth = True
    os.makedirs(out, exist_ok=True)
    colour, normal, metal = images(obj)
    colour_px = pixels(colour)
    normal_px = pixels(normal) if normal else None
    cell = None
    if sheet.get("doublure"):
        cells = 64
        cell = free_cell(obj, cells)
        step = TEXTURE // cells
        box = (slice(cell[1] * step, (cell[1] + 1) * step), slice(cell[0] * step, (cell[0] + 1) * step))
        colour_px[box[0], box[1], :3] = np.array(sheet["doublure"], np.float32)
        if normal_px is not None:
            normal_px[box[0], box[1], :3] = np.array([0.5, 0.5, 1.0], np.float32)
    write(colour_px, os.path.join(out, name + "_couleur.jpg"), "JPEG")
    if normal_px is not None:
        write(normal_px, os.path.join(out, name + "_normale.png"), "PNG")
    wants_metal = metal is not None and sheet["genre"] != "cape"   # la laine n'a pas de métal : pas de masque pour la cape
    if wants_metal:   # URP Lit : métal dans le rouge, lissé (1 - rugosité) dans l'alpha ; 512 px suffisent à un masque
        source = pixels(metal, METAL)
        mask = np.zeros_like(source)
        mask[:, :, 0] = mask[:, :, 1] = mask[:, :, 2] = source[:, :, 2]
        mask[:, :, 3] = 1.0 - source[:, :, 1]
        write(mask, os.path.join(out, name + "_metal.png"), "PNG", alpha=True)
    # Le rendu de contrôle (apercu_heros.py) relit le FBX et les textures finies. FBX sans texture incluse ni liée.
    for slot in obj.material_slots:
        if slot.material:
            slot.material.name = name
    light = obj.copy()
    light.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(light)
    lined = 0
    if cell is not None:
        lined = lining(obj, cell)
    export(obj, os.path.join(out, name + ".fbx"))
    decimate(light, LEGER)
    if cell is not None:
        lining(light, cell)
    light.name = light.data.name = name + "_leger"
    export(light, os.path.join(out, name + "_leger.fbx"))
    lo, hi = bounds(obj)
    r = lambda x: round(float(x), 3)
    return {"nom": name, "genre": sheet["genre"], "taille": [r(hi.x - lo.x), r(hi.y - lo.y), r(hi.z - lo.z)], "bas": [r(lo.x), r(lo.y), r(lo.z)],
            "haut": [r(hi.x), r(hi.y), r(hi.z)], "triangles_avant": before, "triangles": triangles(obj), "triangles_leger": triangles(light),
            "doublure": lined, "couleur": True, "normale": normal is not None, "metal": wants_metal}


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
