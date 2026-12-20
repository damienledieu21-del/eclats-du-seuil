# Atelier Éclats du Seuil — kit des villageois (V3.24) : finition dans Blender d'un villageois de Tripo (modèle et squelette humanoïde).
#   python -I finir_villageois.py <bruts> <sortie> <rendus> <code> [<code>…]      (ou « tous »)
#   bruts : <bruts>/<code>/<nom>_rig.glb (tripo_villageois.py : squelette aux noms de Mixamo) ; pour la fiche qui en a une, la marche
#   d'essai <nom>_Walk.glb ;
#   sortie : villageois_<nom>.fbx (maillage et squelette, sans animation : Unity en fait un avatar Humanoid et le jeu lui donne ses animations
#   humaines), villageois_<nom>_couleur.jpg, villageois_<nom>_normale.png, à poser dans unity/Assets/EdS/Modeles/Resources/Villageois
#   (le préfixe évite qu'une matière préparée, nommée d'après le fichier, prenne le nom d'une autre : « paysan ») ;
#   rendus : la planche de contrôle <nom>.png (face et profil au repos ; bras le long du corps, pas de marche, salut, assis : poses posées ici
#   sur les os de Mixamo, pour juger la peau avant Unity ; la marche de Tripo pour la fiche d'essai) et la fiche de mesures (mesures.json).
# Finition : l'avant (les orteils) tourné vers −Y (+Z dans Unity), pieds au sol, centre de l'emprise à l'origine, hauteur de la fiche,
# rotation et échelle appliquées au squelette et au maillage (aucune transformation sur les objets exportés), un seul maillage, une seule
# matière du nom du modèle, textures de 1 024 px (couleur JPEG, relief PNG) ; export FBX « Forward −Z, Up Y », sans os de bout.
# Les fichiers de Tripo sont des données : seulement importés (glTF), jamais exécutés. Aucun secret, aucun réseau.
import bpy, json, math, os, sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = int(os.environ.get("TEXTURE", "1024"))
P = "mixamorig:"


def bring(path):
    """Importe un fichier de Tripo ; rend (squelette, maillages), sans la boule qui dessine les os."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    skins = [o for o in new if o.type == "MESH" and o.find_armature() == arm]
    for o in new:
        if o != arm and o not in skins:
            bpy.data.objects.remove(o)
    for pb in arm.pose.bones:
        pb.custom_shape = None
    return arm, skins


def skin_bounds(skins):
    dg = bpy.context.evaluated_depsgraph_get()
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for m in skins:
        e = m.evaluated_get(dg)
        me = e.to_mesh()
        for v in me.vertices:
            p = e.matrix_world @ v.co
            for i in range(3):
                lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
        e.to_mesh_clear()
    return lo, hi


def rest(arm):
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def head(arm, name):
    return arm.matrix_world @ arm.data.bones[P + name].head_local


def settle(arm, skins, height):
    """Avant vers −Y, hauteur de la fiche, pieds au sol, centre de l'emprise à l'origine ; puis transformations appliquées."""
    rest(arm)
    front = Vector((0, 0, 0))
    for side in ("Left", "Right"):
        front += head(arm, side + "ToeBase") - head(arm, side + "Foot")
    front.z = 0
    front.normalize()
    arm.rotation_mode = "XYZ"
    arm.rotation_euler = (0, 0, -math.pi / 2 - math.atan2(front.y, front.x))
    bpy.context.view_layer.update()
    lo, hi = skin_bounds(skins)
    k = height / (hi.z - lo.z)
    arm.scale = (k, k, k)
    bpy.context.view_layer.update()
    lo, hi = skin_bounds(skins)
    arm.location = arm.location + Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    bpy.context.view_layer.update()
    # Maillages détachés (forme gardée), transformations appliquées à chacun et au squelette, puis rattachés : tout à l'identité.
    for m in skins:
        world = m.matrix_world.copy()
        m.parent = None
        m.matrix_world = world
    bpy.ops.object.select_all(action="DESELECT")
    for o in [arm] + skins:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for m in skins:
        m.parent = arm
        m.matrix_parent_inverse = Matrix.Identity(4)
    bpy.context.view_layer.update()


def tpose(arm, skins):
    """
    Pose en T exacte prise pour pose de repos : le squelette reçu de Tripo a les bras de 5 à 56° hors de l'horizontale (vers l'avant ou
    vers le bas ; 55,7° pour le boulanger) et les genoux pliés jusqu'à 34° (le fermier) : mesures « bras_avant_reprise » et
    « genoux_avant_reprise » de mesures.json. Unity fait l'avatar Humanoid d'après la pose de repos, qui doit être un T (bras à
    l'horizontale, droit sur le côté, jambes tendues). Bras,
    avant-bras et mains sont alignés sur ±X, les genoux tendus, la peau suit (modificateur appliqué), puis la pose devient la pose de
    repos et le modificateur est remis.
    """
    rest(arm)
    for side, sign in (("Left", 1), ("Right", -1)):
        for bone in ("Arm", "ForeArm", "Hand"):
            aim(arm, side + bone, (sign, 0, 0))
        # Genoux tendus (le fermier reçu a les genoux pliés de 30° : l'avatar les garderait pliés dans toutes les animations) : cuisse et
        # jambe sur la ligne de la hanche à la cheville, sans changer l'inclinaison de cette ligne ; le pied garde son orientation.
        hip, ankle = arm.pose.bones[P + side + "UpLeg"].head.copy(), arm.pose.bones[P + side + "Leg"].tail.copy()
        foot = arm.pose.bones[P + side + "Foot"]
        turn = foot.matrix.to_3x3().copy()
        for bone in ("UpLeg", "Leg"):
            aim(arm, side + bone, ankle - hip)
        foot.matrix = Matrix.Translation(foot.matrix.translation) @ turn.to_4x4()
        bpy.context.view_layer.update()
    for m in skins:
        for md in [md for md in m.modifiers if md.type == "ARMATURE"]:
            with bpy.context.temp_override(object=m, active_object=m, selected_objects=[m]):
                bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for m in skins:
        md = m.modifiers.new("Armature", "ARMATURE")
        md.object = arm
    rest(arm)


def image_of(mat, socket):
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


# --- Poses de contrôle, posées sur les os de Mixamo (repère du monde : avant −Y, gauche du personnage +X, haut +Z) ---------------------

def swing(arm, name, axis, degrees):
    """Tourne l'os « name » (et ce qui pend de lui) de « degrees » autour de l'axe du monde « axis » passant par sa tête."""
    pb = arm.pose.bones[P + name]
    pivot = pb.head.copy()
    turn = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(degrees), 4, Vector(axis)) @ Matrix.Translation(-pivot)
    pb.matrix = turn @ pb.matrix
    bpy.context.view_layer.update()


def aim(arm, name, want):
    """Tourne l'os « name » pour qu'il pointe vers « want » (repère du monde), par le plus court chemin."""
    pb = arm.pose.bones[P + name]
    now, want = (pb.tail - pb.head).normalized(), Vector(want).normalized()
    axis = now.cross(want)
    if axis.length < 1e-6:
        return
    swing(arm, name, axis.normalized(), math.degrees(now.angle(want)))


def arms_down(arm, elbows=12):
    """Bras le long du corps, 10° à l'écart du flanc ; l'avant-bras dans le prolongement, plié de « elbows » degrés vers l'avant."""
    for side, sign in (("Left", 1), ("Right", -1)):
        down = Vector((sign * math.sin(math.radians(10)), 0, -math.cos(math.radians(10))))
        aim(arm, side + "Arm", down)
        bent = Matrix.Rotation(math.radians(-elbows), 3, Vector((1, 0, 0))) @ down
        aim(arm, side + "ForeArm", bent)   # coude plié vers l'avant (−Y)


def pose(arm, kind):
    rest(arm)
    if kind == "attente":
        arms_down(arm)
    elif kind == "pas":
        arms_down(arm, 5)
        # Axe +X : un angle négatif porte vers l'avant (−Y), un angle positif vers l'arrière (genou plié).
        swing(arm, "LeftUpLeg", (1, 0, 0), -28); swing(arm, "LeftLeg", (1, 0, 0), 15)
        swing(arm, "RightUpLeg", (1, 0, 0), 18); swing(arm, "RightLeg", (1, 0, 0), 30)
        swing(arm, "LeftArm", (1, 0, 0), 20); swing(arm, "RightArm", (1, 0, 0), -20)
    elif kind == "salut":
        arms_down(arm)
        swing(arm, "RightArm", (0, 1, 0), 150); swing(arm, "RightForeArm", (0, 1, 0), 35)
    elif kind == "assis":
        arms_down(arm, 30)
        for side in ("Left", "Right"):
            swing(arm, side + "UpLeg", (1, 0, 0), -85); swing(arm, side + "Leg", (1, 0, 0), 85)


def shoot(scene, arm, skins, path, view, span, mid, at=(0, 0)):
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = False
    scene.render.resolution_x, scene.render.resolution_y = 300, 420
    if scene.world is None:
        scene.world = bpy.data.worlds.new("fond"); scene.world.color = (0.3, 0.32, 0.35)
    cam = scene.camera
    if cam is None:
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
        cam.data.type = "ORTHO"
    cam.data.ortho_scale = span
    v = Vector(view).normalized()
    cam.location = Vector((at[0], at[1], mid)) + v * 20
    cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def walk_frames(scene, arm, skins, name, shots, height, walk):
    """La marche de Tripo (quatre images, la caméra suit le bassin), sur le squelette tel que Tripo l'a posé."""
    tiles = []
    arm.animation_data_create()
    arm.animation_data.action = walk
    if getattr(walk, "slots", None):   # Blender 4.4 et suivants : l'action porte des emplacements, celui du squelette importé
        arm.animation_data.action_slot = walk.slots[0]
    a, b = walk.frame_range
    for i in range(4):
        scene.frame_set(round(a + (b - a) * i / 4))
        hips = arm.matrix_world @ arm.pose.bones[P + "Hips"].head
        path = os.path.join(shots, "_%s_marche_%d.png" % (name, i))
        shoot(scene, arm, skins, path, (1, -0.4, 0.15), height * 1.25, height / 2, (hips.x, hips.y))
        tiles.append(("marche de Tripo %d/4" % (i + 1), path))
    arm.animation_data.action = None
    rest(arm)
    return tiles


def board(scene, arm, skins, name, shots, height):
    """Planche : face, profil, trois quarts au repos (pose en T) ; attente, pas, salut, assis."""
    span = height * 1.25
    lo, hi = skin_bounds(skins)
    wide = max(span, (hi.x - lo.x) * 1.08 * 420 / 300)   # pose en T : l'envergure entière dans l'image
    tiles = []
    for label, kind, view in (("repos face", None, (0, -1, 0)), ("repos profil", None, (1, 0, 0)), ("repos 3/4", None, (0.8, -1, 0.25)),
                              ("attente", "attente", (0.8, -1, 0.25)), ("pas", "pas", (1, -0.25, 0.1)), ("salut", "salut", (0.3, -1, 0.15)),
                              ("assis", "assis", (1, -0.6, 0.2))):
        if kind:
            pose(arm, kind)
        else:
            rest(arm)
        path = os.path.join(shots, "_%s_%d.png" % (name, len(tiles)))
        shoot(scene, arm, skins, path, view, wide if kind is None and view[0] < 1 else span, height / 2)
        tiles.append((label, path))
    rest(arm)
    return tiles


def arm_slope(arm):
    """Écart des bras de la pose en T (degrés, le plus grand des deux) : vers le bas ou le haut, et vers l'avant ou l'arrière."""
    worst = [0.0, 0.0]
    for side, sign in (("Left", 1), ("Right", -1)):
        b = arm.data.bones[P + side + "Arm"]
        d = (arm.matrix_world.to_3x3() @ (b.tail_local - b.head_local)).normalized()
        worst[0] = max(worst[0], abs(math.degrees(math.asin(max(-1, min(1, d.z))))))
        worst[1] = max(worst[1], abs(math.degrees(math.atan2(d.y, sign * d.x))))
    return [round(worst[0], 1), round(worst[1], 1)]


def knee_bend(arm):
    """Pli des genoux au repos (degrés, le plus grand des deux) : angle entre la cuisse et la jambe."""
    worst = 0.0
    for side in ("Left", "Right"):
        up, low = arm.data.bones[P + side + "UpLeg"], arm.data.bones[P + side + "Leg"]
        worst = max(worst, math.degrees((up.tail_local - up.head_local).angle(low.tail_local - low.head_local)))
    return round(worst, 1)


def finish(sheet, raw, out, shots):
    name = sheet["nom"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    arm, skins = bring(os.path.join(raw, sheet["code"], name + "_rig.glb"))
    walk = None
    walk_path = os.path.join(raw, sheet["code"], name + "_Walk.glb")
    if os.path.exists(walk_path):
        actions = set(bpy.data.actions)
        a2, s2 = bring(walk_path)
        walk = next((a for a in bpy.data.actions if a not in actions), None)
        if walk is not None:
            walk.use_fake_user = True
        for o in [a2] + s2:
            bpy.data.objects.remove(o)
    names = {b.name for b in arm.data.bones}
    wanted = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"] + [s + p for s in ("Left", "Right") for p in
                                                                       ("Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase")]
    missing = [w for w in wanted if P + w not in names]
    if missing:
        raise SystemExit(name + " : os de Mixamo absents : " + ", ".join(missing))
    settle(arm, skins, sheet["hauteur"])
    os.makedirs(out, exist_ok=True); os.makedirs(shots, exist_ok=True)
    walked = walk_frames(scene, arm, skins, name, shots, sheet["hauteur"], walk) if walk is not None else []
    slope0, knees0 = arm_slope(arm), knee_bend(arm)
    tpose(arm, skins)
    settle(arm, skins, sheet["hauteur"])   # genoux tendus : la taille a un peu changé ; pieds remis au sol, taille de la fiche
    # Un seul maillage, une seule matière du nom du modèle.
    if len(skins) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for m in skins:
            m.select_set(True)
        bpy.context.view_layer.objects.active = skins[0]
        bpy.ops.object.join()
        skins = [skins[0]]
    body = skins[0]
    stem = "villageois_" + name   # nom des fichiers, de la matière et des objets exportés
    body.name = stem + "_corps"
    for p in body.data.polygons:
        p.use_smooth = True
    mat = body.data.materials[0]
    mat.name = stem
    arm.name = stem
    arm.data.name = stem + "_squelette"
    color, normal = image_of(mat, "Base Color"), image_of(mat, "Normal")
    save(color, os.path.join(out, stem + "_couleur.jpg"), "JPEG")
    if normal is not None:
        save(normal, os.path.join(out, stem + "_normale.png"), "PNG")
    lo, hi = skin_bounds(skins)
    tiles = board(scene, arm, skins, name, shots, sheet["hauteur"]) + walked
    if walk is not None:
        bpy.data.actions.remove(walk)
    rest(arm)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, stem + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y", path_mode="STRIP",
                             embed_textures=False, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, mesh_smooth_type="FACE", use_tspace=True,
                             bake_anim=False, use_armature_deform_only=False, primary_bone_axis="Y", secondary_bone_axis="X")
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    measure = {"code": sheet["code"], "nom": name, "fichier": stem, "id": "habitant" + name.replace("_", ""), "hauteur": sheet["hauteur"],
               "taille": [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)], "triangles": tris,
               "os": len(arm.data.bones), "relief": normal is not None, "bras_avant_reprise": slope0, "bras_repos": arm_slope(arm),
               "genoux_avant_reprise": knees0, "genoux_repos": knee_bend(arm),
               "bornes": [[round(v, 3) for v in lo], [round(v, 3) for v in hi]]}
    print("FINI", json.dumps(measure, ensure_ascii=False), flush=True)
    return measure, tiles


if __name__ == "__main__":
    raw, out, shots, codes = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    sheets = json.load(open(os.path.join(HERE, "modeles.json"), encoding="utf-8"))
    chosen = [s for s in sheets["modeles"] if "tous" in codes or s["code"] in codes]
    path = os.path.join(HERE, "mesures.json")
    measures = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    boards = {}
    for sheet in chosen:
        measures[sheet["nom"]], boards[sheet["nom"]] = finish(sheet, raw, out, shots)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({k: measures[k] for k in sorted(measures, key=lambda n: measures[n]["code"])}, f, ensure_ascii=False, indent=1)
        f.write("\n")
    with open(os.path.join(shots, "planches.json"), "w", encoding="utf-8") as f:
        json.dump(boards, f, ensure_ascii=False, indent=1)
