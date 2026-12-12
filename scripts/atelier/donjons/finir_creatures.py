# Atelier Éclats du Seuil — créatures des donjons (V3.18) : finition dans Blender d'une créature de Tripo avec son squelette et ses animations.
#   python -I finir_creatures.py <bruts> <sortie> <rendus> <code>
#   bruts : <bruts>/<code>/<nom>_<prise>.glb (tripo_creatures.py, une animation par fichier, même squelette) ;
#   sortie : <nom>.fbx (maillage, squelette, une prise par animation), <nom>_couleur.jpg, <nom>_normale.png, à poser dans
#   unity/Assets/EdS/Modeles/Resources/Donjons/Creatures ; rendus : une planche de poses par prise, et la fiche de mesures (mesures.json).
# Finition : les prises de la fiche (« garder » : fenêtre gardée en secondes ; « sur_place » : le déplacement du bassin est retiré pour une
# marche qui boucle sans glisser), ramenées à 30 images par seconde et à l'image 0 ; la créature regarde vers −Y (+Z dans Unity), pieds au sol,
# à la hauteur de la fiche ; textures de 1 024 px (couleur JPEG, relief PNG) ; export FBX « Forward −Z, Up Y », toutes les prises.
# Aucun secret, aucun réseau.
import bpy, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = int(os.environ.get("TEXTURE", "1024"))
FPS = 30


def curves(action):
    """Courbes d'une action (Blender 4.4 et suivants : calques et emplacements ; avant : action.fcurves)."""
    if hasattr(action, "fcurves"):
        return list(action.fcurves)
    found = []
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                found.extend(bag.fcurves)
    return found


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


def bring(path):
    """Importe un fichier de Tripo ; rend (squelette, maillage, action), sans la boule qui dessine les os."""
    before = set(bpy.data.objects)
    actions = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    skins = [o for o in new if o.type == "MESH" and o.find_armature() == arm]
    for o in new:
        if o != arm and o not in skins:
            bpy.data.objects.remove(o)
    for pb in arm.pose.bones:
        pb.custom_shape = None
    action = next(a for a in bpy.data.actions if a not in actions)
    return arm, skins, action


def retime(action, keep, in_place):
    """30 images par seconde, fenêtre gardée, départ à l'image 0 ; « sur place » : la dérive des positions est retirée."""
    k = FPS / bpy.context.scene.render.fps
    start, end = action.frame_range[0] * k, action.frame_range[1] * k
    a = start + (keep[0] * FPS if keep else 0)
    b = min(end, start + keep[1] * FPS) if keep else end
    drift = {}
    for fc in curves(action):
        for kp in fc.keyframe_points:
            for p in (kp.co, kp.handle_left, kp.handle_right):
                p.x = p.x * k
        gone = [kp for kp in fc.keyframe_points if kp.co.x < a - 0.01 or kp.co.x > b + 0.01]
        for kp in reversed(gone):
            fc.keyframe_points.remove(kp)
        for kp in fc.keyframe_points:
            for p in (kp.co, kp.handle_left, kp.handle_right):
                p.x = round(p.x - a, 3)
        if in_place and fc.data_path.endswith(".location") and len(fc.keyframe_points) > 1:
            first, last = fc.keyframe_points[0].co, fc.keyframe_points[-1].co
            slope = (last.y - first.y) / max(1e-6, last.x - first.x)
            if abs(last.y - first.y) > 1e-4:
                drift[fc.data_path + "[%d]" % fc.array_index] = round(last.y - first.y, 4)
            for kp in fc.keyframe_points:
                dy = slope * (kp.co.x - first.x)
                kp.co.y -= dy; kp.handle_left.y -= dy; kp.handle_right.y -= dy
        fc.update()
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, round(b - a)
    return round(b - a), drift


def use(arm, action):
    arm.animation_data.action = action
    if hasattr(arm.animation_data, "action_slot") and getattr(action, "slots", None):
        arm.animation_data.action_slot = action.slots[0]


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


def poses(arm, skins, action, frames, path, span, mid):
    """Planche de contrôle : six poses de la prise, vue de trois quarts ; Workbench, texture de couleur."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = False
    w, h = 300, 360
    scene.render.resolution_x, scene.render.resolution_y = w, h
    if scene.world is None:
        scene.world = bpy.data.worlds.new("fond"); scene.world.color = (0.3, 0.32, 0.35)
    cam = scene.camera
    if cam is None:
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
        cam.data.type = "ORTHO"
    cam.data.ortho_scale = span * 1.9
    v = Vector((0.9, -1, 0.3)).normalized()
    cam.location = Vector((0, 0, mid)) + v * 20
    cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler()
    use(arm, action)
    tiles = []
    for k in range(6):
        scene.frame_set(round(frames * k / 5))
        scene.render.filepath = path[:-4] + "_%d.png" % k
        bpy.ops.render.render(write_still=True)
        tiles.append(scene.render.filepath)
    sheet = bpy.data.images.new("planche", w * 6, h)
    px = [0.0] * (w * 6 * h * 4)
    for k, t in enumerate(tiles):
        img = bpy.data.images.load(t); src = list(img.pixels)
        for y in range(h):
            a = (y * w * 6 + k * w) * 4
            px[a:a + w * 4] = src[y * w * 4:(y + 1) * w * 4]
        bpy.data.images.remove(img); os.remove(t)
    sheet.pixels = px
    sheet.filepath_raw = path; sheet.file_format = "PNG"; sheet.save()
    bpy.data.images.remove(sheet)


def finish(sheet, raw, out, shots):
    name = sheet["nom"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    takes = [t for t in sheet["prises"] if not t.get("ecartee")]
    arm = skins = None
    actions = []
    for take in takes:
        a, s, action = bring(os.path.join(raw, sheet["code"], name + "_" + take["nom"] + ".glb"))
        if arm is None:
            arm, skins = a, s
        else:
            for o in [a] + s:
                bpy.data.objects.remove(o)
        action.name = take["nom"]
        action.use_fake_user = True
        actions.append((take, action))
    report = {}
    for take, action in actions:
        frames, drift = retime(action, take.get("garder"), take.get("sur_place", False))
        report[take["nom"]] = {"images": frames, "secondes": round(frames / FPS, 2)}
        if drift:
            report[take["nom"]]["derive_retiree"] = drift
    scene.render.fps = FPS
    # Pose de repos : pieds au sol, centre de l'emprise à l'origine, hauteur de la fiche ; la créature est tournée vers −Y plus bas.
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
    # L'avant est donné par les pieds (du pied vers les orteils) : tourné vers −Y.
    feet = [b for b in arm.data.bones if "foot" in b.name.lower()]
    toes = [b for b in arm.data.bones if "toe" in b.name.lower()]
    if feet and toes:
        front = sum((b.head_local for b in toes), Vector()) / len(toes) - sum((b.head_local for b in feet), Vector()) / len(feet)
        arm.rotation_mode = "XYZ"
        arm.rotation_euler = (0, 0, -math.pi / 2 - math.atan2(front.y, front.x))
    bpy.context.view_layer.update()
    lo, hi = skin_bounds(skins)
    k = sheet["hauteur"] / (hi.z - lo.z)
    arm.scale = (k, k, k)
    arm.location = (-(lo.x + hi.x) / 2 * k, -(lo.y + hi.y) / 2 * k, -lo.z * k)
    arm.name = name
    for i, m in enumerate(skins):
        m.name = name + ("_corps" if i == 0 else "_corps%d" % i)
        for p in m.data.polygons:
            p.use_smooth = True
    bpy.context.view_layer.update()
    lo, hi = skin_bounds(skins)
    mat = skins[0].data.materials[0]
    mat.name = name
    color, normal = image_of(mat, "Base Color"), image_of(mat, "Normal")
    os.makedirs(out, exist_ok=True); os.makedirs(shots, exist_ok=True)
    save(color, os.path.join(out, name + "_couleur.jpg"), "JPEG")
    if normal is not None:
        save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    for take, action in actions:
        poses(arm, skins, action, report[take["nom"]]["images"], os.path.join(shots, name + "_" + take["nom"] + ".png"), sheet["hauteur"], sheet["hauteur"] / 2)
    use(arm, actions[0][1])
    scene.frame_set(0)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m in skins:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y", path_mode="STRIP",
                             embed_textures=False, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, mesh_smooth_type="FACE", use_tspace=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, use_armature_deform_only=True)
    tris = sum(len(p.vertices) - 2 for m in skins for p in m.data.polygons)
    measure = {"code": sheet["code"], "nom": name, "taille": [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)], "triangles": tris,
               "os": len(arm.data.bones), "relief": normal is not None, "prises": report}
    print("FINI", json.dumps(measure, ensure_ascii=False), flush=True)
    return measure


if __name__ == "__main__":
    raw, out, shots, code = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
    sheets = json.load(open(os.path.join(HERE, "modeles.json"), encoding="utf-8"))
    sheet = next(s for s in sheets["modeles"] if s["code"] == code)
    path = os.path.join(HERE, "mesures.json")
    measures = json.load(open(path)) if os.path.exists(path) else {}
    measures[sheet["nom"]] = finish(sheet, raw, out, shots)
    with open(path, "w") as f:
        json.dump(measures, f, ensure_ascii=False, indent=1)
        f.write("\n")
