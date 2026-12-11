# Atelier Éclats du Seuil — kit de la mine, du fort, des terres corrompues et des passages (V3.15.6) : finition dans Blender des bruts de Tripo.
#   python -I finir_fort.py <dossier des bruts> <dossier de sortie> <dossier des rendus> <code|tous> [code…]
#   bruts : <bruts>/<code>/<nom>.glb (tripo_fort.py) ; sortie : <nom>.fbx, <nom>_couleur.jpg, <nom>_normale.png à plat
#   (unity/Assets/EdS/Modeles/Resources/FortMine) ; rendus : <nom>.png, planche de contrôle (face, côté, dessus, oblique, poteau de 1,8 m).
# Finition : un seul maillage, le long côté au sol sur X, puis « tourner » de la fiche (l'avant d'une maison, d'une tente, du donjon ou de
# la chapelle vers −Y de Blender, +Z de Unity ; le bout rompu du pont vers −X de Blender, +X de Unity), mis à l'échelle sans étirement (le
# long côté prend la longueur de la fiche, ou la hauteur avec echelle « hauteur » ; Tripo respecte mal les proportions, les autres mesures
# sont donc celles du modèle reçu), ALLÉGÉ au nombre de triangles de la fiche, PUIS SOUDÉ (le .glb sépare les sommets à chaque couture
# d'UV : soudé d'abord, l'allègement ferait glisser les coutures ; soudé ensuite, le lissage des normales est continu), PUIS EXPORTÉ :
# pivot au sol au centre de l'emprise, textures de 1 024 px au plus (couleur JPEG, relief PNG en espace tangent OpenGL), FBX « Forward −Z,
# Up Y ». Les mesures du modèle fini (axe x, axe y de Blender = axe z de Unity, hauteur) sont écrites dans mesures.json (à côté de ce
# script), que reprend FortMineLooks.SizeOf ; pour le pont, « tablier » est la hauteur du dessus de la chaussée (le pont est posé avec sa
# chaussée au niveau de la rive). Aucun secret, aucun réseau.
import bpy, bmesh, json, math, os, sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = int(os.environ.get("TEXTURE", "1024"))
WELD = 0.0004   # soudure des sommets (m, après la mise à l'échelle)


def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])


def image_of(mat, socket):
    """Image branchée (directement ou par un nœud de relief) sur l'entrée <socket> du Principled."""
    for n in mat.node_tree.nodes:
        if n.type != "BSDF_PRINCIPLED":
            continue
        seen, todo = set(), [n.inputs[socket]]
        while todo:
            s = todo.pop()
            for l in s.links:
                if l.from_node.type == "TEX_IMAGE" and l.from_node.image:
                    return l.from_node.image
                if l.from_node.name not in seen:
                    seen.add(l.from_node.name)
                    todo.extend(l.from_node.inputs)
    return None


def save(image, path, fmt):
    copy = image.copy()
    side = min(TEX, max(image.size[0], image.size[1]))
    copy.scale(side, side)
    scene = bpy.context.scene
    scene.render.image_settings.file_format = fmt
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.quality = 90
    scene.view_settings.view_transform = "Standard"
    copy.save_render(path, scene=scene)
    bpy.data.images.remove(copy)


def load(raw, sheet):
    """Le brut de la fiche, en un seul maillage, transformations appliquées."""
    bpy.ops.import_scene.gltf(filepath=os.path.join(raw, sheet["code"], sheet["nom"] + ".glb"))
    meshes = [o for o in bpy.context.selected_objects if o.type == "MESH"] or [o for o in bpy.data.objects if o.type == "MESH" and not o.get("fini")]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for other in [x for x in bpy.data.objects if x != o and not x.get("fini")]:
        bpy.data.objects.remove(other)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o


def deck_height(o):
    """Hauteur du dessus de la chaussée du pont : la tranche de 10 cm qui porte le plus de surface tournée vers le haut, au cœur de l'emprise."""
    lo, hi = bounds(o)
    slices = {}
    for p in o.data.polygons:
        c = p.center
        if p.normal.z > 0.85 and abs(c.x) < (hi.x - lo.x) * 0.3 and abs(c.y) < (hi.y - lo.y) * 0.3:
            slices[round(c.z, 1)] = slices.get(round(c.z, 1), 0.0) + p.area
    return max(slices, key=slices.get) if slices else 0.0


def finish(sheet, raw, out, shots):
    name, length = sheet["nom"], sheet["taille"][0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    o = load(raw, sheet)
    me = o.data
    lo, hi = bounds(o)
    if (hi.y - lo.y) > (hi.x - lo.x):   # long côté au sol sur X
        me.transform(Matrix.Rotation(math.radians(90), 4, "Z"))
    if sheet.get("tourner"):
        me.transform(Matrix.Rotation(math.radians(sheet["tourner"]), 4, "Z"))
    lo, hi = bounds(o)
    k = length / max(hi.x - lo.x, hi.y - lo.y)   # échelle uniforme : jamais d'étirement
    if sheet.get("echelle") == "hauteur":   # une pierre levée : c'est sa hauteur qui compte
        k = sheet["taille"][2] / (hi.z - lo.z)
    me.transform(Matrix.Scale(k, 4))
    before = sum(len(p.vertices) - 2 for p in me.polygons)
    target = int(sheet.get("alleger", 5000))
    if before > target:
        mod = o.modifiers.new("Alleger", "DECIMATE")
        mod.ratio = target / before
        bpy.ops.object.modifier_apply(modifier=mod.name)
    # Allégé d'abord, soudé ensuite (jamais l'inverse), puis exporté.
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=WELD)
    bm.to_mesh(me); bm.free()
    lo, hi = bounds(o)
    me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))   # pivot au sol, au centre de l'emprise
    for p in me.polygons:
        p.use_smooth = True
    o.name = name; me.name = name
    mat = me.materials[0]
    color, normal = image_of(mat, "Base Color"), image_of(mat, "Normal")
    os.makedirs(out, exist_ok=True)
    save(color, os.path.join(out, name + "_couleur.jpg"), "JPEG")
    if normal is not None:
        save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE", use_tspace=True)
    lo, hi = bounds(o)
    tris = len(me.polygons)
    measure = {"code": sheet["code"], "nom": name, "taille": [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)], "triangles": tris,
               "relief": normal is not None}
    if sheet.get("tablier"):
        measure["tablier"] = round(deck_height(o), 2)
    print("FINI", json.dumps(measure, ensure_ascii=False), "(brut : %d triangles)" % before, flush=True)
    render(o, os.path.join(shots, name + ".png"), max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z), (hi.z - lo.z) / 2)
    return measure


def render(o, path, span, mid):
    """Planche de contrôle : face (depuis −Y), côté (+X), dessus, oblique ; Workbench, texture de couleur, un poteau de 1,8 m (le héros)."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = False
    scene.render.resolution_x = scene.render.resolution_y = 520
    world = bpy.data.worlds.new("fond"); world.color = (0.32, 0.34, 0.36); scene.world = world
    bpy.ops.mesh.primitive_cylinder_add(radius=0.2, depth=1.8, location=(o.dimensions.x / 2 + 0.6, -o.dimensions.y / 2 - 0.6, 0.9))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = span * 1.12 + 1.8
    views = {"face": (0, -1, 0.0), "cote": (1, 0, 0.0), "dessus": (0, -0.001, 1), "oblique": (0.75, -1, 0.6)}
    tiles = []
    for key, d in views.items():
        v = Vector(d).normalized()
        cam.location = Vector((0, 0, mid)) + v * (span * 3 + 10)
        cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = path[:-4] + "_" + key + ".png"
        bpy.ops.render.render(write_still=True)
        tiles.append(scene.render.filepath)
    n = 520
    sheet = bpy.data.images.new("planche", n * 2, n * 2)
    px = [0.0] * (n * 2 * n * 2 * 4)
    for k, t in enumerate(tiles):
        img = bpy.data.images.load(t); src = list(img.pixels)
        ox, oy = (k % 2) * n, (1 - k // 2) * n
        for y in range(n):
            a = ((oy + y) * n * 2 + ox) * 4
            px[a:a + n * 4] = src[y * n * 4:(y + 1) * n * 4]
        bpy.data.images.remove(img); os.remove(t)
    sheet.pixels = px
    sheet.filepath_raw = path; sheet.file_format = "PNG"; sheet.save()


if __name__ == "__main__":
    raw, out, shots, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    os.makedirs(shots, exist_ok=True)
    sheets = json.load(open(os.path.join(HERE, "modeles.json")))
    path = os.path.join(HERE, "mesures.json")
    measures = json.load(open(path)) if os.path.exists(path) else {}
    for sheet in sheets["modeles"]:
        if "tous" in wanted or sheet["code"] in wanted:
            measures[sheet["nom"]] = finish(sheet, raw, out, shots)
    order = [m["nom"] for m in sheets["modeles"]]
    with open(path, "w") as f:
        json.dump({n: measures[n] for n in order if n in measures}, f, ensure_ascii=False, indent=1)
        f.write("\n")
