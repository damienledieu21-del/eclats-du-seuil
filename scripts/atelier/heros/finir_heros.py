"""Kit du héros (V3.15.3) : finition Blender des modèles de Tripo (cape, masse, hache, marteau, épée, rondache, écu, pavois).

Usage :  python -I finir_heros.py <dossier de travail> <dossier de sortie> [nom ...]
Entrée : <dossier de travail>/<nom>/<nom>.glb (voir tripo_heros.py) et les fiches de modeles.json.
Pour chaque modèle : un seul maillage nommé <nom>, axes et pivot de son genre (voir plus bas), échelle de la fiche (« hauteur »), sommets
allégés (RATIO, 50 %) puis soudés, textures de 1 024 px (<nom>_couleur.jpg, <nom>_normale.png) et, sauf pour la cape, masque de 512 px
<nom>_metal.png (métal dans le rouge, lissé dans l'alpha, pour l'acier), export FBX « Forward -Z, Up Y » sans texture incluse, et une
version légère <nom>_leger.fbx (LEGER, 40 % de la première : téléphone), qui prend les mêmes textures. Les mesures vont dans
<dossier de travail>/mesures.json.

Genres (repère de Blender : +Z en haut, l'avant du héros vers -Y, soit +Z dans Unity) :
- arme : manche sur Z, tête en haut (« tete » : « bas » pour l'épée : pointe en haut, la garde, plus large, en bas), le côté lourd de
  la tête (fer de la hache, table du marteau) vers -Y ; pivot sur l'axe du manche, à la part « prise » de la hauteur depuis le pommeau ;
- cape : un pan de drap pendu à son col (Tripo le rend à plat, en volume fermé : pas d'envers à doubler) ; son beau côté vers l'arrière
  (+Y), resserré en largeur de « serrer », puis écarté du dos par un profil (« profil » : écart de l'envers à l'axe du cou selon la
  profondeur sous le col, en mètres) : le pan passe derrière les omoplates et s'éloigne des jambes vers l'ourlet ; pivot en haut du
  col, sur l'axe du cou ;
- bouclier : planche debout, la face vers -Y ; « rond » : sangles ramenées dans le disque ; avec « epaisseur », le corps (Tripo a rendu
  la rondache en tambour) y est ramené, l'umbo gardant son relief ; sinon le bouclier garde son galbe ; pivot au centre du dos.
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
    wide_low = np.ptp(low[:, :2], axis=0).max() > np.ptp(high[:, :2], axis=0).max()
    if wide_low != (sheet.get("tete") == "bas"):   # le large du mauvais côté (tête en bas, ou pointe de l'épée en bas) : retournée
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


def profile(points, depth):
    """Écart voulu (m) à la profondeur <depth> sous le col : interpolation entre les points [profondeur, écart] de la fiche."""
    if depth <= points[0][0]:
        return points[0][1]
    for (d0, y0), (d1, y1) in zip(points, points[1:]):
        if depth <= d1:
            t = (depth - d0) / (d1 - d0)
            t = t * t * (3 - 2 * t)   # raccords doux
            return y0 + (y1 - y0) * t
    return points[-1][1]


def cloak(obj, sheet):
    """Le pan pendu à son col, beau côté vers l'arrière, écarté du dos par le profil de la fiche ; rend le pivot (haut du col, axe du cou)."""
    apply(obj, Matrix.Rotation(math.radians(90.0), 4, "Z"))   # Tripo : le beau côté vers +X ; il va vers l'arrière (+Y)
    pts = np.array([v.co[:] for v in obj.data.vertices])
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    cx = (pts[:, 0].min() + pts[:, 0].max()) / 2
    scale = sheet["hauteur"] / (z1 - z0)
    apply(obj, Matrix.Translation((-cx * scale * sheet.get("serrer", 1.0), 0, 0)) @ Matrix.Diagonal((scale * sheet.get("serrer", 1.0), scale, scale, 1)))
    top = z1 * scale
    inner = min(v.co.y for v in obj.data.vertices)   # l'envers du pan (il pend droit : un plan, aux plis près)
    for v in obj.data.vertices:
        v.co.y += profile(sheet["profil"], top - v.co.z) - inner
    obj.data.update()
    return Vector((0.0, 0.0, top))


def shield(obj, sheet):
    """Planche debout, face vers -Y ; rend le pivot (centre du dos)."""
    apply(obj, Matrix.Rotation(math.radians(-90.0), 4, "Z"))   # Tripo : la face vers +X
    pts = np.array([v.co[:] for v in obj.data.vertices])
    z0, z1 = pts[:, 2].min(), pts[:, 2].max()
    cz = (z0 + z1) / 2
    scale = sheet["hauteur"] / (z1 - z0)
    if sheet.get("epaisseur"):
        # La rondache, rendue en tambour. Le cercle : d'après les sommets du pourtour (les sangles dépassent sur les côtés, pas la jante).
        cx = (pts[:, 0].min() + pts[:, 0].max()) / 2
        radius = (z1 - z0) / 2
        far = pts[np.hypot(pts[:, 0] - cx, pts[:, 2] - cz) > 0.9 * radius]
        front, back = np.percentile(far[:, 1], 1), np.percentile(far[:, 1], 99)   # les deux flasques du tambour (face : -Y)
        thick = sheet["epaisseur"] / scale   # épaisseur voulue, avant la mise à l'échelle
        for v in obj.data.vertices:
            y = v.co.y
            if y < front:
                v.co.y = -thick + (y - front)             # devant la face : l'umbo garde son relief
            elif y > back:
                v.co.y = (y - back) * 0.35                # derrière le dos : poignée et sangle, aplaties
            else:
                v.co.y = -thick * (back - y) / (back - front)
            if sheet.get("rond"):   # les sangles qui pendent hors du cercle sont ramenées dans le disque
                r = math.hypot(v.co.x - cx, v.co.z - cz)
                if r > radius:
                    v.co.x, v.co.z = cx + (v.co.x - cx) * radius / r, cz + (v.co.z - cz) * radius / r
        obj.data.update()
        apply(obj, Matrix.Scale(scale, 4))
        return Vector((cx * scale, 0.0, cz * scale))
    # L'écu et le pavois gardent leur galbe. La planche : d'après les faces tournées vers l'avant (les sangles sont derrière) ; le dos
    # de la planche au centre : la plus proche des faces tournées vers l'arrière, au milieu.
    board = np.array([p.center[:] for p in obj.data.polygons if p.normal.y < -0.5])
    cx = (board[:, 0].min() + board[:, 0].max()) / 2
    half_x, half_z = (board[:, 0].max() - board[:, 0].min()) / 2, (z1 - z0) / 2
    middle = [p.center.y for p in obj.data.polygons
              if p.normal.y > 0.7 and abs(p.center.x - cx) < 0.2 * half_x and abs(p.center.z - cz) < 0.25 * half_z]
    back = float(np.percentile(middle, 10)) if middle else float(pts[:, 1].max())
    apply(obj, Matrix.Scale(scale, 4))
    return Vector((cx * scale, back * scale, cz * scale))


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
    pivot = {"arme": weapon, "cape": cloak, "bouclier": shield}[sheet["genre"]](obj, sheet)
    apply(obj, Matrix.Translation(-pivot))
    # Le .glb sépare les sommets à chaque couture d'UV. Allégé d'abord, soudé ensuite : soudé d'abord, l'allègement fait glisser la
    # texture d'un îlot d'UV sur l'autre (le chevron de l'écu partait en éclats) ; dans cet ordre, les coutures restent des bords, que
    # l'allègement garde, et la soudure ne sert plus qu'au lissage des normales.
    decimate(obj, RATIO)
    for p in obj.data.polygons:
        p.use_smooth = True
    os.makedirs(out, exist_ok=True)
    colour, normal, metal = images(obj)
    colour_px = pixels(colour)
    normal_px = pixels(normal) if normal else None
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
    # Revue Codex de la PR #354 : la version pleine est soudée avant son export (exportée d'abord, elle gardait ses coutures
    # dédoublées, donc des frontières de lissage sur PC). La copie légère est prise avant la soudure : elle s'allège encore, puis se soude.
    weld(obj)
    export(obj, os.path.join(out, name + ".fbx"))
    decimate(light, LEGER)
    weld(light)
    light.name = light.data.name = name + "_leger"
    export(light, os.path.join(out, name + "_leger.fbx"))
    lo, hi = bounds(obj)
    r = lambda x: round(float(x), 3)
    return {"nom": name, "genre": sheet["genre"], "taille": [r(hi.x - lo.x), r(hi.y - lo.y), r(hi.z - lo.z)], "bas": [r(lo.x), r(lo.y), r(lo.z)],
            "haut": [r(hi.x), r(hi.y), r(hi.z)], "triangles_avant": before, "triangles": triangles(obj), "triangles_leger": triangles(light),
            "couleur": True, "normale": normal is not None, "metal": wants_metal}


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
