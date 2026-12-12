# Atelier Éclats du Seuil — créatures et chefs des donjons (V3.18, V3.18.1) : finition dans Blender d'un modèle de Tripo, squelette et animations.
#   python -I finir_creatures.py <bruts> <sortie> <rendus> <code>
#   bruts : <bruts>/<code>/<nom>_<prise>.glb (tripo_creatures.py, une animation par fichier, même squelette), ou <nom>.glb sans squelette ;
#   sortie : <nom>.fbx (maillage, squelette, une prise par animation), <nom>_couleur.jpg, <nom>_normale.png, à poser dans
#   unity/Assets/EdS/Modeles/Resources/Donjons/Creatures (les chefs, fiches « chef » : sous-dossier Chefs) ; rendus : une planche de poses
#   par prise, et la fiche de mesures (mesures.json).
# Finition : les prises de la fiche (« garder » : fenêtre gardée en secondes, sinon celle du préréglage, GARDER ; « sur_place » : le
# déplacement du bassin est retiré pour une marche qui boucle sans glisser), ramenées à 30 images par seconde et à l'image 0 ; la créature
# regarde vers −Y (+Z dans Unity), pieds au sol, à la hauteur de la fiche ; textures de 1 024 px (couleur JPEG, relief PNG) ; export FBX
# « Forward −Z, Up Y », toutes les prises.
# V3.18.1 : Tripo ne donne qu'une marche aux squelettes à quatre ou six pattes, et rien aux ailes ni aux cristaux. La fiche dit alors
# « procedural » : { « genre » : « pattes » (attente, attaque et mort écrites ici sur le squelette de Tripo), « ailes » (squelette de trois
# os posé ici, quatre prises en vol) ou « flottant » (un os, quatre prises) ; « mort » : « flanc », « dos » ou « affaissement » ; « vol » :
# hauteur de vol en mètres }. « lacet » (degrés) corrige à la main un modèle venu de travers.
# Aucun secret, aucun réseau.
import bpy, json, math, os, sys
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = int(os.environ.get("TEXTURE", "1024"))
FPS = 30
# Fenêtre gardée (secondes) d'un préréglage de Tripo quand la fiche ne dit rien : celles du gisant relevé (V3.18), et le tir.
GARDER = {"preset:idle": [0, 8], "preset:slash": [1.1, 3.3], "preset:fall": [0, 2.4], "preset:shoot": [2.2, 5.2],
          "preset:biped:pitch_baseball": [0.4, 3.0], "preset:biped:cast_a_spell": [0.8, 3.8]}
# Le tir de Tripo commence par un bond de côté (2 s) puis tire sur place : la fenêtre gardée est ramenée à l'aplomb du départ (« ancre »).
ANCRER = ("preset:shoot",)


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
    arm = next((o for o in new if o.type == "ARMATURE"), None)
    if arm is None:   # modèle sans squelette (chauve-souris, éclat vivant) : un seul maillage, le squelette est posé plus bas
        return None, [o for o in new if o.type == "MESH"], None
    skins = [o for o in new if o.type == "MESH" and o.find_armature() == arm]
    for o in new:
        if o != arm and o not in skins:
            bpy.data.objects.remove(o)
    for pb in arm.pose.bones:
        pb.custom_shape = None
    action = next(a for a in bpy.data.actions if a not in actions)
    return arm, skins, action


def retime(action, keep, in_place, anchor=None):
    """30 images par seconde, fenêtre gardée, départ à l'image 0 ; « sur place » : la dérive des positions est retirée ; « anchor » (le
    squelette) : le déplacement horizontal pris avant la fenêtre est retiré (la hauteur est gardée)."""
    k = FPS / bpy.context.scene.render.fps
    start, end = action.frame_range[0] * k, action.frame_range[1] * k
    if anchor is not None and keep:
        moved = {}
        for fc in curves(action):
            if fc.data_path.endswith(".location"):
                moved.setdefault(fc.data_path, {})[fc.array_index] = fc
        for path, axes in moved.items():
            if len(axes) < 3:
                continue
            bone = anchor.data.bones[path.split('"')[1]]
            frame = (start + keep[0] * FPS) / k
            d = Vector([axes[i].evaluate(frame) - axes[i].evaluate(action.frame_range[0]) for i in range(3)])
            turn = anchor.matrix_world.to_3x3() @ bone.matrix_local.to_3x3()
            world = turn @ d
            world.z = 0
            back = turn.inverted() @ world
            for i in range(3):
                for kp in axes[i].keyframe_points:
                    kp.co.y -= back[i]; kp.handle_left.y -= back[i]; kp.handle_right.y -= back[i]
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


# --- Prises écrites ici (V3.18.1) -------------------------------------------------------------------------------------------

def turn(pb, axis, degrees):
    """Rotation de « degrees » autour de l'axe « axis » (repère du squelette) pour l'os « pb », dans son repère de repos."""
    rest = pb.bone.matrix_local.to_3x3()
    return (rest.inverted() @ Quaternion(axis, math.radians(degrees)).to_matrix() @ rest).to_quaternion()


def shift(pb, v):
    """Déplacement « v » (repère du squelette) pour l'os « pb », dans son repère de repos."""
    return pb.bone.matrix_local.to_3x3().inverted() @ Vector(v)


class Take:
    """Une prise écrite os par os : clés (image, os, déplacement, rotations composées), posées en une action."""

    def __init__(self, arm, skins, name, frames):
        self.arm, self.skins, self.name, self.frames, self.keys = arm, skins, name, frames, []

    def key(self, frame, bone, move=(0, 0, 0), turns=()):
        self.keys.append((frame, bone, Vector(move), list(turns)))

    def write(self, grounded=()):
        """Pose les clés ; « grounded » : images où le corps est reposé sur le sol (le bas du maillage ramené à sa hauteur de repos)."""
        arm = self.arm
        action = bpy.data.actions.new(self.name)
        action.use_fake_user = True
        if arm.animation_data is None:
            arm.animation_data_create()
        arm.animation_data.action = action
        rest_low = low(arm, self.skins, None)
        last = {}
        for frame in sorted({k[0] for k in self.keys}):
            for pb in arm.pose.bones:
                pb.rotation_mode = "QUATERNION"
            posed = [k for k in self.keys if k[0] == frame]
            for _, bone, move, turns in posed:
                pb = arm.pose.bones[bone]
                q = Quaternion()
                for axis, degrees in turns:
                    q = turn(pb, axis, degrees) @ q
                if bone in last:
                    q.make_compatible(last[bone])
                last[bone] = q.copy()
                pb.rotation_quaternion = q
                pb.location = shift(pb, move)
            if frame in grounded:
                root = arm.pose.bones[posed[0][1]]
                bpy.context.view_layer.update()
                lift = rest_low - low(arm, self.skins, None)
                root.location = root.location + shift(root, arm.matrix_world.inverted().to_3x3() @ Vector((0, 0, lift)))
            for _, bone, _, _ in posed:
                pb = arm.pose.bones[bone]
                pb.keyframe_insert("location", frame=frame)
                pb.keyframe_insert("rotation_quaternion", frame=frame)
        for fc in curves(action):
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"; kp.handle_left_type = kp.handle_right_type = "AUTO_CLAMPED"
            fc.update()
        action.use_frame_range = True
        action.frame_start, action.frame_end = 0, self.frames
        for pb in arm.pose.bones:
            pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0)
        arm.animation_data.action = None
        return action


def low(arm, skins, _):
    bpy.context.view_layer.update()
    return skin_bounds(skins)[0].z


def named(arm, part):
    return [b.name for b in arm.data.bones if part in b.name]


def forward(arm):
    """L'avant dans le repère du squelette (horizontal) : des pieds vers les orteils, sinon de la racine vers la tête, sinon des dernières
    pattes vers les premières."""
    bones = arm.data.bones
    feet, toes = [b for b in bones if "foot" in b.name.lower()], [b for b in bones if "toe" in b.name.lower()]
    heads = [b for b in bones if "Head_0" in b.name]
    first, lastl = [b for b in bones if "::0_" in b.name and b.name.endswith("Limb_0")], None
    ranks = sorted({b.name.split("::")[1].split("_")[0] for b in bones if "_Limb_0" in b.name and "::" in b.name})
    if feet and toes:
        v = sum((b.head_local for b in toes), Vector()) / len(toes) - sum((b.head_local for b in feet), Vector()) / len(feet)
    elif heads and (heads[0].head_local - bones[0].head_local).to_2d().length > 1e-3:
        v = heads[0].head_local - bones[0].head_local
    elif len(ranks) > 1:
        lastl = [b for b in bones if "::" + ranks[-1] + "_" in b.name and b.name.endswith("Limb_0")]
        v = sum((b.head_local for b in first), Vector()) / len(first) - sum((b.head_local for b in lastl), Vector()) / len(lastl)
    else:
        v = Vector((0, -1, 0))
    v.z = 0
    return v.normalized()


def legged(arm, skins, sheet, size):
    """Attente, attaque et mort d'une bête à pattes sur le squelette de Tripo (qui n'a que la marche) : la racine porte le corps, la tête
    et les premières pattes accompagnent."""
    root = arm.data.bones[0].name
    f = forward(arm); up = Vector((0, 0, 1)); side = up.cross(f)
    heads = named(arm, "Head_0"); spine = named(arm, "Spine_1") or named(arm, "Spine_0")
    front = [b for b in named(arm, "::0_") if b.endswith("Limb_0")]
    h = size
    made = []
    # Attente (3 s, boucle) : le souffle, la tête qui regarde d'un côté puis de l'autre.
    t = Take(arm, skins, "Idle", 90)
    for i in range(0, 91, 6):
        w = 2 * math.pi * i / 90
        t.key(i, root, up * (-0.012 * h * (0.5 - 0.5 * math.cos(2 * w))), [(side, 1.2 * math.sin(2 * w))])
        for b in heads:
            t.key(i, b, turns=[(up, 9 * math.sin(w)), (side, 3 * math.sin(2 * w))])
        for b in spine:
            if b != root:
                t.key(i, b, turns=[(up, 2.5 * math.sin(w))])
    made.append(("Idle", t.write()))
    # Attaque (0,9 s) : recul, détente vers l'avant tête basse, retour.
    t = Take(arm, skins, "Attack", 27)
    for i, back, drop, pitch, head, paw in ((0, 0, 0, 0, 0, 0), (7, -0.10, -0.05, -7, -14, 0), (11, 0.30, -0.03, 9, 22, -28), (15, 0.26, -0.04, 7, 16, -20), (27, 0, 0, 0, 0, 0)):
        t.key(i, root, f * (back * h) + up * (drop * h), [(side, pitch)])
        for b in heads:
            t.key(i, b, turns=[(side, head)])
        for b in front:
            t.key(i, b, turns=[(side, paw)])
    made.append(("Attack", t.write()))
    # Mort (1,4 s) : sur le flanc, sur le dos, ou affaissée sur place ; le corps est reposé sur le sol à chaque clé.
    kind = sheet["procedural"].get("mort", "flanc")
    t = Take(arm, skins, "Death", 42)
    if kind == "affaissement":
        belly = max(0.0, min((arm.data.bones[b].head_local.z for b in (named(arm, "Spine_0") or [root])), default=0.0) - arm.data.bones[root].head_local.z)
        steps = ((0, 0, 0, 0), (6, -0.15, -6, 4), (16, -0.75, 10, 22), (22, -0.68, 8, 18), (28, -0.75, 10, 22), (42, -0.75, 10, 22))
        for i, down, roll, head in steps:
            t.key(i, root, up * (down * belly), [(f, roll)])
            for b in heads:
                t.key(i, b, turns=[(side, head)])
            for b in [x for x in named(arm, "Limb_0")]:
                sign = 1 if "Left" in b else -1
                t.key(i, b, turns=[(f, -sign * 2.2 * abs(roll))])
        made.append(("Death", t.write()))
    else:
        full = 176 if kind == "dos" else 84
        steps = ((0, 0, 0), (6, -0.07, 3), (14, 0.45, 10), (21, 1.0, 22), (25, 0.94, 18), (30, 1.0, 24), (42, 1.0, 24))
        for i, part, head in steps:
            t.key(i, root, turns=[(f, full * part)])
            for b in heads:
                t.key(i, b, turns=[(side, head)])
        made.append(("Death", t.write(grounded=[s[0] for s in steps if s[0] >= 14])))
    return made


def winged(mesh, sheet, k):
    """Squelette de trois os (corps, deux ailes de deux segments) posé sur un maillage aux ailes ouvertes, et ses quatre prises en vol."""
    lo, hi = skin_bounds([mesh])
    mid = (lo + hi) / 2
    # L'envergure : l'axe horizontal le long duquel le maillage s'étale le plus (le modèle de Tripo n'est pas toujours droit).
    pts = [(mesh.matrix_world @ v.co) - mid for v in mesh.data.vertices]
    sxx = sum(p.x * p.x for p in pts); syy = sum(p.y * p.y for p in pts); sxy = sum(p.x * p.y for p in pts)
    angle = 0.5 * math.atan2(2 * sxy, sxx - syy)
    span = Vector((math.cos(angle), math.sin(angle), 0))
    half = max(abs(p.dot(span)) for p in pts)
    def at(s, z=mid.z):
        return Vector((mid.x, mid.y, z)) + span * (s * half)
    data = bpy.data.armatures.new("squelette")
    arm = bpy.data.objects.new("squelette", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    body = data.edit_bones.new("Corps"); body.head = at(0, lo.z); body.tail = at(0, hi.z)
    for name, sign in (("Aile_G", 1), ("Aile_D", -1)):
        a = data.edit_bones.new(name + "_0"); a.head = at(sign * 0.14); a.tail = at(sign * 0.55); a.parent = body
        b = data.edit_bones.new(name + "_1"); b.head = at(sign * 0.55); b.tail = at(sign * 1.0); b.parent = a; b.use_connect = True
    bpy.ops.object.mode_set(mode="OBJECT")
    groups = {n: mesh.vertex_groups.new(name=n) for n in ("Corps", "Aile_G_0", "Aile_G_1", "Aile_D_0", "Aile_D_1")}
    world = mesh.matrix_world
    for v in mesh.data.vertices:
        s = ((world @ v.co) - mid).dot(span) / half
        side = "Aile_G" if s >= 0 else "Aile_D"
        d = abs(s)
        w1 = min(1.0, max(0.0, (d - 0.10) / 0.14))          # du corps à la première moitié de l'aile
        w2 = min(1.0, max(0.0, (d - 0.48) / 0.16))          # de la première à la seconde
        for name, w in (("Corps", 1 - w1), (side + "_0", w1 * (1 - w2)), (side + "_1", w1 * w2)):
            if w > 1e-4:
                groups[name].add([v.index], w, "REPLACE")
    mesh.parent = arm
    mesh.modifiers.new("squelette", "ARMATURE").object = arm
    bpy.context.view_layer.update()
    up = Vector((0, 0, 1)); f = span.cross(up)          # l'avant, à un demi-tour près : « lacet » : 180 si le modèle regarde derrière
    alt = sheet["procedural"].get("vol", 1.2) / k
    h = (hi.z - lo.z)
    skins = [mesh]
    made = []
    def flap(t, i, angle, bob, pitch=0, ahead=0.0, fold=1.0, height=alt, roll=0):
        t.key(i, "Corps", up * (height + bob * h) + f * (ahead * h), [(span, pitch), (f, roll)])
        for name, sign in (("Aile_G", 1), ("Aile_D", -1)):
            t.key(i, name + "_0", turns=[(f, -sign * angle)])
            t.key(i, name + "_1", turns=[(f, -sign * angle * 0.7 * fold)])
    t = Take(arm, skins, "Idle", 24)
    for i in range(0, 25, 2):
        w = 2 * math.pi * i / 12
        flap(t, i, 32 * math.sin(w), -0.18 * math.sin(w))
    made.append(("Idle", t.write()))
    t = Take(arm, skins, "Walk", 16)
    for i in range(0, 17, 2):
        w = 2 * math.pi * i / 8
        flap(t, i, 38 * math.sin(w), -0.2 * math.sin(w), pitch=14)
    made.append(("Walk", t.write()))
    t = Take(arm, skins, "Attack", 24)
    for i, angle, bob, pitch, ahead in ((0, 0, 0, 0, 0), (4, 35, 0.5, -18, -0.8), (8, 50, 0.3, 10, -0.4), (12, -30, -1.2, 32, 2.2), (15, 20, -0.9, 20, 1.8), (20, -25, 0.1, 0, 0.4), (24, 0, 0, 0, 0)):
        flap(t, i, angle, bob, pitch, ahead)
    made.append(("Attack", t.write()))
    t = Take(arm, skins, "Death", 36)
    for i, angle, part, roll in ((0, 0, 1.0, 0), (5, 55, 1.05, 20), (12, 62, 0.6, 95), (18, 66, 0.2, 150), (22, 68, 0.0, 176), (26, 60, 0.0, 176), (36, 62, 0.0, 176)):
        flap(t, i, angle, 0, 0, 0, 1.2, alt * part, roll)
    made.append(("Death", t.write(grounded=[22, 26, 36])))
    return arm, made


def floating(mesh, sheet, k):
    """Un os pour un cristal qui flotte, et ses quatre prises."""
    lo, hi = skin_bounds([mesh])
    mid = (lo + hi) / 2
    data = bpy.data.armatures.new("squelette")
    arm = bpy.data.objects.new("squelette", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    body = data.edit_bones.new("Corps"); body.head = Vector((mid.x, mid.y, lo.z)); body.tail = Vector((mid.x, mid.y, hi.z))
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh.vertex_groups.new(name="Corps").add([v.index for v in mesh.data.vertices], 1.0, "REPLACE")
    mesh.parent = arm
    mesh.modifiers.new("squelette", "ARMATURE").object = arm
    bpy.context.view_layer.update()
    up = Vector((0, 0, 1)); f = Vector((0, -1, 0)); side = up.cross(f)
    alt = sheet["procedural"].get("vol", 0.7) / k
    h = hi.z - lo.z
    skins = [mesh]
    made = []
    t = Take(arm, skins, "Idle", 120)
    for i in range(0, 121, 6):
        w = 2 * math.pi * i / 120
        t.key(i, "Corps", up * (alt + 0.07 * h * math.sin(w)), [(up, 14 * math.sin(w)), (side, 4 * math.sin(2 * w))])
    made.append(("Idle", t.write()))
    t = Take(arm, skins, "Walk", 60)
    for i in range(0, 61, 5):
        w = 2 * math.pi * i / 60
        t.key(i, "Corps", up * (alt + 0.06 * h * math.sin(2 * w)), [(side, 12 + 3 * math.sin(2 * w)), (up, 6 * math.sin(w))])
    made.append(("Walk", t.write()))
    t = Take(arm, skins, "Attack", 24)
    for i, ahead, rise, pitch in ((0, 0, 0, 0), (6, -0.35, 0.12, -16), (10, 0.7, -0.05, 30), (14, 0.55, -0.03, 24), (24, 0, 0, 0)):
        t.key(i, "Corps", up * (alt + rise * h) + f * (ahead * h), [(side, pitch)])
    made.append(("Attack", t.write()))
    t = Take(arm, skins, "Death", 36)
    for i, part, tilt in ((0, 1.0, 0), (5, 1.06, -8), (14, 0.0, 30), (19, 0.0, 78), (23, 0.0, 70), (27, 0.0, 78), (36, 0.0, 78)):
        t.key(i, "Corps", up * (alt * part), [(side, tilt)])
    made.append(("Death", t.write(grounded=[14, 19, 23, 27, 36])))
    return arm, made


def finish(sheet, raw, out, shots):
    name = sheet["nom"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    takes = [t for t in sheet["prises"] if not t.get("ecartee")]
    plan = sheet.get("procedural")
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
        frames, drift = retime(action, take.get("garder", GARDER.get(take["preset"])), take.get("sur_place", False), arm if take["preset"] in ANCRER else None)
        report[take["nom"]] = {"images": frames, "secondes": round(frames / FPS, 2)}
        if drift:
            report[take["nom"]]["derive_retiree"] = drift
    if arm is None:   # modèle sans squelette de Tripo : le squelette et les prises sont faits ici
        _, skins, _ = bring(os.path.join(raw, sheet["code"], name + ".glb"))
        bpy.ops.object.select_all(action="DESELECT")
        for m in skins:
            m.select_set(True)
        bpy.context.view_layer.objects.active = skins[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        lo, hi = skin_bounds(skins)
        k0 = sheet["hauteur"] / (hi.z - lo.z)
        arm, made = (winged if plan["genre"] == "ailes" else floating)(skins[0], sheet, k0)
    elif plan:
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.scale = (1, 1, 1)
        bpy.context.view_layer.update()
        lo, hi = skin_bounds(skins)
        made = legged(arm, skins, sheet, (arm.matrix_world.inverted().to_3x3() @ Vector((0, 0, hi.z - lo.z))).length)
    else:
        made = []
    for nom, action in made:
        actions.append(({"nom": nom, "ecrite": True}, action))
        report[nom] = {"images": int(action.frame_end), "secondes": round(action.frame_end / FPS, 2), "ecrite_ici": True}
    order = ["Idle", "Walk", "Attack", "Death"]
    actions.sort(key=lambda p: order.index(p[0]["nom"]) if p[0]["nom"] in order else 9)
    report = {p[0]["nom"]: report[p[0]["nom"]] for p in actions}
    scene.render.fps = FPS
    # Pose de repos : pieds au sol, centre de l'emprise à l'origine, hauteur de la fiche ; la créature est tournée vers −Y plus bas.
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
    # L'avant (pieds, tête ou pattes : forward) est tourné vers −Y ; « lacet » corrige à la main.
    if arm.data.bones[0].name != "Corps":
        front = forward(arm)
    elif len(arm.data.bones) > 1:   # ailes : l'avant est perpendiculaire à l'envergure
        wing = arm.data.bones["Aile_G_0"]
        front = (wing.tail_local - wing.head_local).cross(Vector((0, 0, 1))); front.z = 0; front.normalize()
    else:
        front = Vector((0, -1, 0))
    arm.rotation_mode = "XYZ"
    arm.rotation_euler = (0, 0, -math.pi / 2 - math.atan2(front.y, front.x) + math.radians(sheet.get("lacet", 0)))
    bpy.context.view_layer.update()
    lo, hi = skin_bounds(skins)
    k = sheet["hauteur"] / (hi.z - lo.z)
    arm.scale = (k, k, k)
    arm.location = arm.location + Vector((-(lo.x + hi.x) / 2 * k, -(lo.y + hi.y) / 2 * k, -lo.z * k))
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
    if sheet.get("chef"):
        out = os.path.join(out, "Chefs")
    os.makedirs(out, exist_ok=True); os.makedirs(shots, exist_ok=True)
    save(color, os.path.join(out, name + "_couleur.jpg"), "JPEG")
    if normal is not None:
        save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    # Cadre des planches : toute la créature et la place de ses gestes ; en vol, du sol à sa hauteur de vol.
    fly = plan.get("vol", 0) if plan else 0
    view = ((fly + hi.z - lo.z) * 1.25 / 1.9, (fly + hi.z - lo.z) / 2) if fly else (max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z), (hi.z - lo.z) / 2)
    for take, action in actions:
        poses(arm, skins, action, report[take["nom"]]["images"], os.path.join(shots, name + "_" + take["nom"] + ".png"), view[0], view[1])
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
