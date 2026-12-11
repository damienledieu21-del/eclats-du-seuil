# Atelier Éclats du Seuil — kit de la mine, du fort, des terres corrompues et des passages (V3.15.6) : rendus de contrôle dans Blender.
#   python -I apercu_fort.py <dossier des modèles finis> <scénario de la zone> <données de la zone> <dossier de sortie> [planche] [nom de lieu…]
#   modèles : unity/Assets/EdS/Modeles/Resources/FortMine ; scénario : scenarios/zones/vallons.json ; données : data/v0/world/zones/vallons.json
#   (ses routes) ; sortie : images PNG, à passer en JPEG dans docs/cartes (« kit_fort_modeles » pour la planche, « kit_fort_<lieu> » par lieu).
# Chaque lieu est posé comme dans le jeu, d'après poses.json (les pièces de FortMineLooks.Layout dans le rectangle du lieu ; le test
# V3156FortMineTests vérifie que ce fichier dit bien ce que posent les règles) : taille de la pièce d'après les bornes du modèle, lacet de
# Unity, enfoncement. Le reste du lieu vient des données : routes en beige, gorge et ravins en creux sombre, palissades en brun, autres
# obstacles en blocs gris (dans le jeu : rochers, portes, parois du catalogue). Un poteau rouge de 1,8 m donne l'échelle du héros. Sol
# plat (le relief du jeu n'est pas rendu). Workbench, texture de couleur. Aucun réseau.
import bpy, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
# Vue de chaque lieu : azimut (d'où l'on regarde : 0 du nord, 180 du sud), élévation, puis point visé (x, z) et distance de la caméra (m).
VIEWS = {"village_des_mineurs": (205, 22, 1056, 120, 62), "carreau_de_la_mine": (215, 22, 1160, 346, 70), "fort_des_bandits": (200, 38, 1200, 985, 190),
         "tour_de_guet": (215, 20, 1740, 820, 46), "cercle_des_pierres_levees": (200, 30, 1568, -625, 80), "faille_et_eclat": (165, 28, 1850, -655, 75),
         "col_des_cretes_de_fer": (235, 16, 2085, 1157, 90), "pont_des_murmures": (125, 24, -1510, 470, 62), "poste_de_peage": (200, 24, -1846, -218, 34)}

# Place du poteau rouge de 1,8 m (le héros) dans chaque lieu.
HEROES = {"village_des_mineurs": [1052, 106], "carreau_de_la_mine": [1168, 349], "fort_des_bandits": [1200, 960], "tour_de_guet": [1736, 814],
          "cercle_des_pierres_levees": [1566, -628], "faille_et_eclat": [1850, -660], "col_des_cretes_de_fer": [2092, 1150], "pont_des_murmures": [-1491, 470],
          "poste_de_peage": [-1846, -220]}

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
    """Une pièce posée comme par SpaceView.FortMinePose : le jeu (x, z) devient (x, y) ; le modèle importé par Unity est celui de Blender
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


def strip(points, width, z, mat, name):
    """Une route : un ruban plat le long de sa ligne brisée."""
    for i in range(len(points) - 1):
        (x0, y0), (x1, y1) = points[i], points[i + 1]
        l = math.hypot(x1 - x0, y1 - y0)
        if l < 1e-6:
            continue
        nx, ny = -(y1 - y0) / l * width / 2, (x1 - x0) / l * width / 2
        prism([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)], 0.0, z, mat, name + str(i))


def scene_of(folder, scenario, zone, out, sheet):
    scene = reset()
    x0, z0, x1, z1 = sheet["rect"]
    grass, rock, wood, red = flat((0.36, 0.42, 0.25)), flat((0.5, 0.5, 0.48)), flat((0.34, 0.25, 0.16)), flat((0.8, 0.15, 0.1))
    dark, earth, ash = flat((0.1, 0.09, 0.1)), flat((0.58, 0.5, 0.36)), flat((0.3, 0.29, 0.31))
    m = 70
    corrupted = sheet["nom"] in ("cercle_des_pierres_levees", "faille_et_eclat")
    prism([(x0 - m, z0 - m), (x1 + m, z0 - m), (x1 + m, z1 + m), (x0 - m, z1 + m)], -0.4, 0.0, ash if corrupted else grass, "sol")
    for road in zone["data"]["roads"]:
        pts = [(p[0], p[1]) for p in road["points"]]
        if max(p[0] for p in pts) < x0 - m or min(p[0] for p in pts) > x1 + m or max(p[1] for p in pts) < z0 - m or min(p[1] for p in pts) > z1 + m:
            continue
        strip(pts, road["width"], 0.02, earth, road["id"])
    # Obstacles que le kit remplace : ceux d'une pièce posée avec son obstacle, et les piliers de l'arche.
    dressed = {p["id"] for p in sheet["pieces"]}
    if any(p["id"].endswith("/arche") for p in sheet["pieces"]):
        dressed |= {"bloc_arche_col_passage_1", "bloc_arche_col_passage_2"}
    for o in scenario["data"]["space"]["obstacles"]:
        pts = [(p[0], p[1]) for p in o["points"]]
        if max(p[0] for p in pts) < x0 - m or min(p[0] for p in pts) > x1 + m or max(p[1] for p in pts) < z0 - m or min(p[1] for p in pts) > z1 + m:
            continue
        oid = o["id"]
        if oid in dressed or oid.startswith("bois") or oid.startswith("foret"):
            continue
        if oid.startswith("gorge") or oid.startswith("ravin"):
            prism(pts, 0.0, 0.05, dark, oid)   # creux sombre (dans le jeu : un prisme bas ; la gorge est creusée par le relief)
        elif oid.startswith("palissade") or oid.startswith("porte"):
            prism(pts, 0.0, 3.4, wood, oid)
        elif oid.startswith("arbre"):
            cx, cy = sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)
            prism([(cx + 0.4 * math.cos(k * math.pi / 4), cy + 0.4 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 6.0, wood, oid)
        elif oid.startswith("front_de_taille") or oid.startswith("eboulement"):
            prism(pts, 0.0, 4.0, rock, oid)
        else:
            prism(pts, 0.0, 1.4, rock, oid)
    for piece in sheet["pieces"]:
        place(folder, piece)   # le pont : sa chaussée au niveau du sol plat, ses piles dessous (dans le jeu, elles descendent dans la gorge)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    hero = HEROES.get(sheet["nom"], [cx, z0 + (z1 - z0) * 0.22])
    prism([(hero[0] + 0.22 * math.cos(k * math.pi / 4), hero[1] + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
    az, el, vx, vz, dist = VIEWS[sheet["nom"]]
    camera(scene, (vx, vz, 3.0), dist, az, el)
    scene.render.filepath = os.path.join(out, "kit_fort_" + sheet["nom"] + ".png")
    bpy.ops.render.render(write_still=True)


def board(folder, out):
    """La planche des dix-neuf modèles, à la taille de leurs mesures, en trois rangs, un poteau de 1,8 m près de chacun."""
    scene = reset()
    measures = json.load(open(os.path.join(HERE, "mesures.json")))
    red, floor = flat((0.8, 0.15, 0.1)), flat((0.42, 0.44, 0.42))
    rows = [["donjon_fort", "tour_angle_fort", "tour_guet_fort", "arche_col_passage", "pont_murmures_passage"],
            ["treuil_mine", "chapelle_mineurs_mine", "maison_mineur_mine", "maison_mineur_bois_mine", "refuge_col_passage", "poste_peage_passage", "tente_fort", "cage_fort"],
            ["pierre_levee_corrompue", "pierre_levee_fendue_corrompue", "eclat_corrompu", "faille_corrompue", "rails_mine", "wagonnet_mine"]]
    width, depth = 0.0, 0.0
    for r, row in enumerate(rows):
        x = 0.0
        for name in row:
            lx, ly, lz = measures[name]["taille"]
            # De trois quarts : l'avant (la porte) vers la caméra.
            place(folder, {"id": name, "modele": name, "x": x + lx / 2, "z": -depth, "long": lx, "travers": ly, "haut": lz, "lacet": 205, "enfonce": 0})
            px, pz = x + lx + 1.0, -depth - ly / 2 - 0.3
            prism([(px + 0.22 * math.cos(k * math.pi / 4), pz + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
            x += lx + (6.0 if r == 0 else 4.5)
        width = max(width, x)
        depth += 22.0 if r == 0 else 15.0
    prism([(-14, -depth - 6), (width + 14, -depth - 6), (width + 14, 40), (-14, 40)], -0.5, 0.0, floor, "sol")
    scene.render.resolution_x, scene.render.resolution_y = 2000, 1250
    camera(scene, (width / 2, -depth / 2 + 12.0, 9.0), width, 180, 30, 1.35)
    scene.camera.data.type = "ORTHO"; scene.camera.data.ortho_scale = width + 8
    scene.render.filepath = os.path.join(out, "kit_fort_modeles.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    folder, scenario_path, zone_path, out, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5:]
    os.makedirs(out, exist_ok=True)
    scenario = json.load(open(scenario_path))
    zone = json.load(open(zone_path))
    sheets = json.load(open(os.path.join(HERE, "poses.json")))["scenes"]
    if not wanted or "planche" in wanted:
        board(folder, out)
    for sheet in sheets:
        if not wanted or sheet["nom"] in wanted:
            scene_of(folder, scenario, zone, out, sheet)
