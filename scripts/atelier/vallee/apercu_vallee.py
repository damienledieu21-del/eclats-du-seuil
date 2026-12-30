# Atelier Éclats du Seuil — kit de la vallée, de la cascade et de la forêt (V3.15.4) : rendus de contrôle dans Blender.
#   python -I apercu_vallee.py <dossier des modèles finis> <scénario de la zone> <dossier de sortie> [planche] [nom de lieu…]
#   modèles : unity/Assets/EdS/Modeles/Resources/Vallee ; scénario : scenarios/zones/vallons.json ; sortie : docs/cartes (images PNG,
#   à passer en JPEG ensuite : « kit_vallee_modeles » pour la planche, « kit_vallee_<lieu> » pour chaque lieu de poses.json).
# Chaque lieu est posé comme dans le jeu, d'après poses.json (les pièces de ValleyLooks.Layout et du pont ouvert dans le rectangle du lieu ;
# le test V3154ValleeForetTests vérifie que ce fichier dit bien ce que posent les règles) : taille de la pièce d'après les bornes du modèle,
# lacet de Unity, enfoncement. Le reste du lieu vient du scénario : eau en bleu, nappe de la chute d'eau en blanc (sans sa texture ni sa brume), autres obstacles en blocs gris (dans le jeu : des rochers du catalogue), arbres en fûts. Un poteau
# rouge de 1,8 m donne l'échelle du héros. Sol plat (le relief du jeu n'est pas rendu), lits des rivières creusés. Workbench, texture de couleur. Aucun réseau.
import bpy, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
VIEWS = {"cascade": (200, 32), "cabane_du_pecheur": (215, 30), "pont_suspendu": (250, 34), "taniere_de_la_meute": (190, 38),
         "cabane_du_bucheron": (35, 32), "cercle_des_druides": (160, 40), "falaise_des_collines": (195, 28)}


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
    """Une pièce posée comme par SpaceView.ValleyPose : le jeu (x, z) devient (x, y) ; le modèle importé par Unity est celui de Blender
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
    grass, water, rock, bark, red = flat((0.33, 0.42, 0.22)), flat((0.2, 0.42, 0.62)), flat((0.5, 0.5, 0.48)), flat((0.3, 0.22, 0.15)), flat((0.8, 0.15, 0.1))
    m = 60
    # Le sol, et sous lui une nappe d'eau : chaque rivière y creuse son lit (comme dans le jeu, où l'eau coule sous le niveau des berges).
    land = prism([(x0 - m, z0 - m), (x1 + m, z0 - m), (x1 + m, z1 + m), (x0 - m, z1 + m)], -0.32, 0.0, grass, "sol")
    prism([(x0 - m, z0 - m), (x1 + m, z0 - m), (x1 + m, z1 + m), (x0 - m, z1 + m)], -0.6, -0.3, water, "eau")
    dressed = {p["id"].split("/")[0] for p in sheet["pieces"]}
    for o in scenario["data"]["space"]["obstacles"]:
        pts = [(p[0], p[1]) for p in o["points"]]
        if max(p[0] for p in pts) < x0 - m or min(p[0] for p in pts) > x1 + m or max(p[1] for p in pts) < z0 - m or min(p[1] for p in pts) > z1 + m:
            continue
        oid = o["id"]
        if oid.startswith("riviere"):
            cutter = prism(pts, -1.0, 1.0, water, oid)   # le lit, creusé aussi sous le pont ouvert
            cut = land.modifiers.new(oid, "BOOLEAN"); cut.operation = "DIFFERENCE"; cut.object = cutter; cut.solver = "EXACT"
            bpy.context.view_layer.objects.active = land
            bpy.ops.object.modifier_apply(modifier=cut.name)
            bpy.data.objects.remove(cutter)
        elif oid in dressed or oid.startswith("falaise") or oid.startswith("bois") or oid.startswith("foret"):
            continue
        elif oid.startswith("arbre"):
            cx, cy = sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)
            r = max(0.4, (max(p[0] for p in pts) - min(p[0] for p in pts)) / 2)
            prism([(cx + r * math.cos(k * math.pi / 4), cy + r * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 9.0 + 5.0 * (r > 2), bark, oid)
        else:
            prism(pts, 0.0, 0.6 if oid.startswith("bloc_ancrage") else 1.4, rock, oid)
    for piece in sheet["pieces"]:
        place(folder, piece)
    if "nappe" in sheet:   # la chute d'eau : la nappe de WaterfallLooks.Sheet (trois sommets par rang), et l'écume à son pied
        rows = sheet["nappe"]
        verts = [(x, z, y) for x, y, z in rows]
        faces = []
        for i in range(len(rows) // 3 - 1):
            for c in range(2):
                a = 3 * i + c
                faces.append((a, a + 3, a + 4, a + 1))
        me = bpy.data.meshes.new("nappe"); me.from_pydata(verts, [], faces); me.update()
        o = bpy.data.objects.new("chute d'eau", me); bpy.context.scene.collection.objects.link(o)
        o.data.materials.append(flat((0.86, 0.94, 0.98)))
        fx = sum(v[0] for v in verts[-3:]) / 3; fy = sum(v[1] for v in verts[-3:]) / 3
        prism([(fx + 3.2 * math.cos(k * math.pi / 8), fy + 2.0 * math.sin(k * math.pi / 8)) for k in range(16)], -0.3, -0.24, flat((0.95, 0.97, 0.98)), "écume")
    if "eboulis" in sheet:   # V3.29.0 : les rochers de CragLooks dans les trouées et au pied (ici des boules cabossées ; dans le jeu, StoneShapes.Boulder)
        import random
        stone = flat((0.24, 0.23, 0.21))
        for k, (x, z, rx, rz, high, yaw, sink) in enumerate(sheet["eboulis"]):
            dice = random.Random(k)
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0)
            o = bpy.context.object
            for v in o.data.vertices:
                v.co *= dice.uniform(0.86, 1.06)
            o.scale = (rx, rz, (high + sink) / 1.6); o.rotation_euler = (0, 0, math.radians(180 - yaw)); o.location = (x, z, high - (high + sink) / 1.6)
            o.data.materials.append(stone)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    hero = sheet.get("heros", [cx, z0 + (z1 - z0) * 0.22])
    prism([(hero[0] + 0.22 * math.cos(k * math.pi / 4), hero[1] + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
    az, el = VIEWS.get(sheet["nom"], (200, 32))
    camera(scene, (cx, cz, 2.0), max(x1 - x0, z1 - z0), az, el)
    scene.render.filepath = os.path.join(out, "kit_vallee_" + sheet["nom"] + ".png")
    bpy.ops.render.render(write_still=True)


def board(folder, out):
    """La planche des onze modèles, à la taille de leur fiche, en deux rangs, un poteau de 1,8 m près de chacun."""
    scene = reset()
    measures = json.load(open(os.path.join(HERE, "mesures.json")))
    red, floor = flat((0.8, 0.15, 0.1)), flat((0.42, 0.44, 0.42))
    rows = [["falaise_vallee", "falaise_eboulis_vallee", "taniere_foret", "rocher_taniere_foret", "pierre_druide_foret", "pierre_druide_couchee_foret"],
            ["cabane_pecheur_vallee", "cabane_bucheron_foret", "pont_suspendu_vallee", "tronc_couche_foret", "souche_foret"]]
    width = 0.0
    for r, row in enumerate(rows):
        x = 0.0
        for name in row:
            lx, ly, lz = measures[name]["taille"]
            # De trois quarts : l'avant (la porte, la gueule) vers la caméra.
            place(folder, {"id": name, "modele": name, "x": x + lx / 2, "z": -r * 17.0, "long": lx, "travers": ly, "haut": lz, "lacet": 205, "enfonce": 0})
            px, pz = x + lx + 0.9, -r * 17.0 - ly / 2 - 0.3
            prism([(px + 0.22 * math.cos(k * math.pi / 4), pz + 0.22 * math.sin(k * math.pi / 4)) for k in range(8)], 0.0, 1.8, red, "héros")
            x += lx + 3.6
        width = max(width, x)
    prism([(-8, -40), (width + 8, -40), (width + 8, 14), (-8, 14)], -0.5, 0.0, floor, "sol")
    scene.render.resolution_x, scene.render.resolution_y = 1800, 1000
    camera(scene, (width / 2, -9.0, 4.0), width, 180, 28, 1.35)
    scene.camera.data.type = "ORTHO"; scene.camera.data.ortho_scale = width + 6
    scene.render.filepath = os.path.join(out, "kit_vallee_modeles.png")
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
