# Atelier Éclats du Seuil — kit des coteaux, des hautes collines et de l'autel de l'Aube (V3.15.5) : rendus de contrôle dans Blender.
#   python -I apercu_coteaux.py <dossier des modèles finis> <scénario de la zone> <dossier de sortie> [planche] [nom de lieu…]
#   modèles : unity/Assets/EdS/Modeles/Resources/Coteaux ; scénario : scenarios/zones/vallons.json ; sortie : docs/cartes (images PNG,
#   à passer en JPEG ensuite : « kit_coteaux_modeles » pour la planche, « kit_coteaux_<lieu> » pour chaque lieu de poses.json).
# Chaque lieu est posé comme dans le jeu, d'après poses.json (les pièces de CoteauxLooks.Layout dans le rectangle du lieu, et l'autel de
# l'Aube de CoteauxLooks.AltarFor ; le test V3155CoteauxCollinesTests vérifie que ce fichier dit bien ce que posent les règles) : taille
# de la pièce d'après les bornes du modèle, lacet de Unity, enfoncement. Le reste du lieu vient du scénario : rangs de vigne et haies en
# blocs verts, autres obstacles en blocs gris (dans le jeu : maison, tour ou rocher du catalogue ; les obstacles du kit hors du
# rectangle du lieu ne sont pas dessinés) ; un poteau rouge de 1,8 m donne
# l'échelle du héros. Le lieu « envers » (l'autel) est rendu seul, sur un sol sombre. Sol plat (le relief du jeu n'est pas rendu).
# Workbench, texture de couleur. Aucun réseau.
import bpy, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
VIEWS = {"chateau": (20, 30), "domaine": (150, 40), "pressoir": (200, 26), "chai": (160, 26), "vignes": (120, 34), "enclos": (160, 36),
         "bergerie": (245, 24), "cairn": (200, 20), "autel_de_l_aube": (25, 28)}
DISTANCE = {"chateau": 1.25, "domaine": 1.05, "pressoir": 1.1, "chai": 1.1, "autel_de_l_aube": 0.75, "cairn": 1.2, "vignes": 0.95, "bergerie": 0.95}
KIT = ("maison_chateau", "tour_chateau", "grange_pressoir", "grange_chai", "grange_bergerie", "mur_enclos", "bloc_cairn")   # habillés par le kit


MESHES = {}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MESHES.clear()
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = True
    scene.display.shadow_shift = 0.2
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = 1400, 900
    world = bpy.data.worlds.new("ciel"); world.color = (0.62, 0.72, 0.82); scene.world = world
    return scene


def flat(color):
    mat = bpy.data.materials.new("uni"); mat.diffuse_color = (*color, 1.0)
    return mat


def model(folder, name):
    """Le maillage du modèle fini, avec sa texture de couleur (chargé une fois par scène)."""
    cache = MESHES
    if name not in cache:
        bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"))
        o = bpy.context.selected_objects[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        mat = bpy.data.materials.new(name); mat.use_nodes = True
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(os.path.join(folder, name + "_couleur.jpg"))
        mat.node_tree.links.new(tex.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
        o.data.materials.clear(); o.data.materials.append(mat)
        cache[name] = o.data
        bpy.data.objects.remove(o)
    return cache[name]


def place(folder, piece):
    """Une pièce posée comme par SpaceView.CoteauxPose : le jeu (x, z) devient (x, y) ; le modèle importé par Unity est celui de Blender
    tourné d'un demi-tour, et le lacet de Unity tourne dans le sens des aiguilles d'une montre vu de dessus."""
    me = model(folder, piece["modele"])
    o = bpy.data.objects.new(piece["id"], me)
    bpy.context.scene.collection.objects.link(o)
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    o.scale = (piece["long"] / (max(xs) - min(xs)), piece["travers"] / (max(ys) - min(ys)), piece["haut"] / (max(zs) - min(zs)))
    o.rotation_euler = (0, 0, math.radians(180 - piece["lacet"]))
    o.location = (piece["x"], piece["z"], -piece["enfonce"])
    return o


def prism(points, z0, z1, mat, name):
    verts = [(x, y, z0) for x, y in points] + [(x, y, z1) for x, y in points]
    n = len(points)
    faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    bpy.ops.object.select_all(action="DESELECT")
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(mat)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode="OBJECT")
    return o


def camera(scene, center, span, azimuth, elevation, distance=1.0):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.lens = 40; cam.data.clip_end = 5000
    a, e = math.radians(azimuth), math.radians(elevation)
    v = Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))   # azimut : d'où l'on regarde (0 : du nord, 180 : du sud)
    cam.location = Vector(center) + v * span * distance
    cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler()


def scene_of(folder, scenario, out, sheet):
    scene = reset()
    x0, z0, x1, z1 = sheet["rect"]
    dark = sheet.get("envers", False)
    grass, rock, leaf, red = flat((0.16, 0.13, 0.2) if dark else (0.36, 0.44, 0.24)), flat((0.5, 0.5, 0.48)), flat((0.22, 0.36, 0.16)), flat((0.8, 0.15, 0.1))
    if dark:
        scene.world.color = (0.1, 0.08, 0.14)
    m = 60
    prism([(x0 - m, z0 - m), (x1 + m, z0 - m), (x1 + m, z1 + m), (x0 - m, z1 + m)], -0.32, 0.0, grass, "sol")
    dressed = {p["id"].split("/")[0] for p in sheet["pieces"]}
    for o in ([] if dark else scenario["data"]["space"]["obstacles"]):
        pts = [(p[0], p[1]) for p in o["points"]]
        if max(p[0] for p in pts) < x0 - m or min(p[0] for p in pts) > x1 + m or max(p[1] for p in pts) < z0 - m or min(p[1] for p in pts) > z1 + m:
            continue
        oid = o["id"]
        if oid in dressed or oid.startswith(KIT) or oid.startswith("riviere") or oid.startswith("falaise") or oid.startswith("bois") or oid.startswith("foret"):
            continue
        if oid.startswith("haie_vigne"):
            prism(pts, 0.0, 1.5, leaf, oid)   # un rang de vigne (dans le jeu : VineLook)
        elif oid.startswith("haie"):
            prism(pts, 0.0, 1.1, rock, oid)   # un muret de pierres sèches
        else:
            prism(pts, 0.0, 5.0 if oid.startswith("maison") or oid.startswith("grange") else 1.4, rock, oid)
    for piece in sheet["pieces"]:
        place(folder, piece)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    hero = sheet.get("heros", [cx, z0 + (z1 - z0) * 0.3] if not dark else [cx + 2.2, cz + 1.0])
    prism([(hero[0] + 0.22 * math.cos(k * math.pi / 4), hero[1] + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
    az, el = VIEWS.get(sheet["nom"], (200, 32))
    camera(scene, (cx, cz, 2.0), max(x1 - x0, z1 - z0), az, el, DISTANCE.get(sheet["nom"], 1.0))
    scene.render.filepath = os.path.join(out, "kit_coteaux_" + sheet["nom"] + ".png")
    bpy.ops.render.render(write_still=True)


def board(folder, out):
    """La planche des douze modèles, à la taille de leur fiche, en deux rangs, un poteau de 1,8 m près de chacun."""
    scene = reset()
    measures = json.load(open(os.path.join(HERE, "mesures.json")))
    red, floor = flat((0.8, 0.15, 0.1)), flat((0.42, 0.44, 0.42))
    rows = [["chateau_viticole_coteaux", "tour_chateau_coteaux", "pressoir_coteaux", "chai_coteaux", "bergerie_collines"],
            ["cuve_coteaux", "charrette_vendange_coteaux", "enclos_pierre_collines", "cairn_collines", "mouton_collines", "chevre_collines", "autel_aube"]]
    width = 0.0
    for r, row in enumerate(rows):
        x = 0.0
        for name in row:
            lx, ly, lz = measures[name]["taille"]
            # De trois quarts : l'avant (la porte, le soleil de l'autel) vers la caméra.
            place(folder, {"id": name, "modele": name, "x": x + lx / 2, "z": -r * 22.0, "long": lx, "travers": ly, "haut": lz, "lacet": 205, "enfonce": 0})
            px, pz = x + lx + 0.9, -r * 22.0 - ly / 2 - 0.3
            prism([(px + 0.22 * math.cos(k * math.pi / 4), pz + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
            x += lx + (3.6 if r == 0 else 6.5)
        width = max(width, x)
    prism([(-8, -46), (width + 8, -46), (width + 8, 16), (-8, 16)], -0.5, 0.0, floor, "sol")
    scene.render.resolution_x, scene.render.resolution_y = 1800, 1000
    camera(scene, (width / 2, -11.0, 5.0), width, 180, 28, 1.35)
    scene.camera.data.type = "ORTHO"; scene.camera.data.ortho_scale = width + 8
    scene.render.filepath = os.path.join(out, "kit_coteaux_modeles.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    folder, scenario_path, out, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    os.makedirs(out, exist_ok=True)
    scenario = json.load(open(scenario_path))
    sheets = json.load(open(os.path.join(HERE, "poses.json")))["scenes"]
    if not wanted or "planche" in wanted:
        board(folder, out)
    for sheet in sheets:
        if not wanted or sheet["nom"] in wanted:
            scene_of(folder, scenario, out, sheet)
