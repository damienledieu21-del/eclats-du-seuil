"""Kit du héros (V3.15.3) : rendus de contrôle dans Blender (Cycles, processeur), d'après les fichiers finis (FBX et textures).

Usage :  python -I apercu_heros.py <dossier du kit fini> <dossier des images>
- kit_heros_planche.jpg : les huit modèles, de face et de dos (trois quarts) ;
- kit_heros_equipe.jpg : un mannequin de formes simples (1,80 m ; ce n'est pas le héros du jeu, dont le modèle n'est pas dans le dépôt)
  portant la cape au col, un bouclier à l'avant-bras gauche (rondache, écu, pavois) et une arme dans la main droite (masse, hache,
  marteau, épée), de face et de dos ;
- kit_heros_leger.jpg : les versions légères (téléphone).
Mêmes conventions que la pose dans Unity (HeroKit) : l'avant vers -Y de Blender, pivot de l'arme à la prise, de la cape au col, de la
rondache au centre de son dos.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = [a for a in sys.argv[1:] if not a.startswith("-")]
KIT, SHOTS = args[0], args[1]
COLLAR, CLOAK_BACK = 1.5, 0.0   # HeroKit.CollarHeight, HeroKit.CloakBack
APART = {"rondache_heros": 0.05, "ecu_heros": 0.08, "pavois_heros": 0.09}   # HeroKit.ShieldApartOf


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = int(os.environ.get("SAMPLES", "48"))
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("ciel")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.68, 0.76, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    sun = bpy.data.objects.new("soleil", bpy.data.lights.new("soleil", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-35))
    scene.collection.objects.link(sun)
    return scene


def material(name, base):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out, bsdf = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(KIT, base + "_couleur.jpg"))
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    path = os.path.join(KIT, base + "_normale.png")
    if os.path.exists(path):
        ntex, nmap = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeNormalMap")
        ntex.image = bpy.data.images.load(path)
        ntex.image.colorspace_settings.name = "Non-Color"
        links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    path = os.path.join(KIT, base + "_metal.png")
    if os.path.exists(path):   # métal dans le rouge, lissé dans l'alpha
        mtex, inv = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeMath")
        mtex.image = bpy.data.images.load(path)
        mtex.image.colorspace_settings.name = "Non-Color"
        mtex.image.alpha_mode = "CHANNEL_PACKED"
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        links.new(mtex.outputs["Alpha"], inv.inputs[1])
        links.new(mtex.outputs["Color"], bsdf.inputs["Metallic"])
        links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    return mat


LOADED = {}


def model(name, matrix):
    """Une copie du modèle fini <name> (« _leger » compris), posée par <matrix>."""
    if name not in LOADED:
        bpy.ops.import_scene.fbx(filepath=os.path.join(KIT, name + ".fbx"))
        obj = bpy.context.selected_objects[0]
        obj.data.transform(obj.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
        obj.data.materials.clear()
        obj.data.materials.append(material(name, name.replace("_leger", "")))
        bpy.context.scene.collection.objects.unlink(obj) if obj.name in bpy.context.scene.collection.objects else [c.objects.unlink(obj) for c in obj.users_collection]
        LOADED[name] = obj
    copy = LOADED[name].copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.matrix_world = matrix
    return copy


def plain(colour):
    mat = bpy.data.materials.new("uni")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*colour, 1)
    mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    return mat


def limb(a, b, radius, mat, at):
    a, b = Vector(a), Vector(b)
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=(b - a).length, vertices=20)
    obj = bpy.context.active_object
    obj.matrix_world = Matrix.Translation(Vector(at) + (a + b) / 2) @ (b - a).to_track_quat("Z", "Y").to_matrix().to_4x4()
    obj.data.materials.append(mat)
    for end in (a, b):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, location=Vector(at) + end, segments=16, ring_count=8)
        bpy.context.active_object.data.materials.append(mat)


def mannequin(at, weapon, shield, light=False):
    """Mannequin de 1,80 m tourné vers -Y ; sa droite est vers -X (le +X d'Unity)."""
    suffix = "_leger" if light else ""
    at = Vector(at)
    skin = plain((0.42, 0.45, 0.5))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.11, location=at + Vector((0, 0, 1.67)))
    bpy.context.active_object.data.materials.append(skin)
    limb((0, 0, 1.5), (0, 0, 1.58), 0.05, skin, at)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.5, depth=1, vertices=32, location=at + Vector((0, 0, 1.2)))
    torso = bpy.context.active_object
    torso.scale = (0.36, 0.2, 0.56)   # un torse ovale : 36 cm de large, 20 cm d'épaisseur
    torso.data.materials.append(skin)
    limb((-0.17, 0, 1.44), (0.17, 0, 1.44), 0.06, skin, at)
    for side in (-1, 1):
        limb((side * 0.1, 0, 0.92), (side * 0.11, 0, 0.5), 0.075, skin, at)
        limb((side * 0.11, 0, 0.5), (side * 0.11, 0.02, 0.06), 0.06, skin, at)
        limb((side * 0.24, 0, 1.42), (side * 0.27, 0.02, 1.13), 0.05, skin, at)
    right, left = Vector((-0.27, -0.27, 1.08)), Vector((0.27, -0.26, 1.16))
    limb((-0.27, 0.02, 1.13), right, 0.045, skin, at)
    limb((0.27, 0.02, 1.13), left, 0.045, skin, at)
    model("cape_heros" + suffix, Matrix.Translation(at + Vector((0, CLOAK_BACK, COLLAR))))   # le col au cou, un peu en arrière (HeroKit)
    model(weapon + suffix, Matrix.Translation(at + right))
    middle = (Vector((0.27, 0.02, 1.13)) + left) / 2
    # Le bouclier : son dos contre l'avant-bras, la face vers l'extérieur (la gauche du mannequin, +X).
    model(shield + suffix, Matrix.Translation(at + middle + Vector((APART[shield], 0, 0))) @ Matrix.Rotation(math.radians(90), 4, "Z"))


def shoot(scene, path, target, direction, scale, size):
    cam_data = bpy.data.cameras.new("vue")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = scale
    cam = bpy.data.objects.new("vue", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    direction = Vector(direction).normalized()
    cam.location = Vector(target) + direction * 12
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = 88
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)


def ground(scene):
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0))
    bpy.context.active_object.data.materials.append(plain((0.5, 0.52, 0.5)))


def board(light=False):
    scene = reset()
    LOADED.clear()
    suffix = "_leger" if light else ""
    # Rang de devant : vus de face ; rang de derrière : les mêmes, retournés (dos de la cape et de la rondache).
    spots = {"cape_heros": (-2.6, 1.22), "masse_heros": (-1.9, 0.2), "hache_heros": (-1.45, 0.2), "marteau_heros": (-0.95, 0.2), "epee_heros": (-0.45, 0.15),
             "rondache_heros": (0.3, 0.4), "ecu_heros": (1.2, 0.45), "pavois_heros": (2.1, 0.6)}
    for row, turn in ((0, 0.0), (1, 180.0)):
        for name, (x, z) in spots.items():
            model(name + suffix, Matrix.Translation((x, 0, z + row * 1.45)) @ Matrix.Rotation(math.radians(turn + 25), 4, "Z"))
    os.makedirs(SHOTS, exist_ok=True)
    shoot(scene, os.path.join(SHOTS, "kit_heros_leger.jpg" if light else "kit_heros_planche.jpg"), (-0.2, 0, 1.45), (0, -1, 0.12), 5.9, (2200, 1150))


def worn():
    scene = reset()
    LOADED.clear()
    ground(scene)
    sets = (("masse_heros", "rondache_heros"), ("hache_heros", "ecu_heros"), ("marteau_heros", "pavois_heros"), ("epee_heros", "ecu_heros"))
    for i, (weapon, shield) in enumerate(sets):
        mannequin(((i - 1.5) * 1.3, 0, 0), weapon, shield)
    for name, direction in (("kit_heros_equipe", (-0.45, -1, 0.3)), ("kit_heros_equipe_dos", (0.5, 1, 0.3))):
        shoot(scene, os.path.join(SHOTS, name + ".jpg"), (0, 0, 0.95), direction, 5.2, (2200, 1100))


if os.environ.get("VUES", "tout") == "tout":
    board()
    board(light=True)
worn()
