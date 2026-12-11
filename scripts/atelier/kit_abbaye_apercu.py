# Atelier Éclats du Seuil — kit de l'abbaye en ruine (V3.15.1) : aperçu d'ensemble dans Blender, pour contrôler la pose avant Unity.
# python -I kit_abbaye_apercu.py <modules.json> <dossier du kit fini> <dossier des images>
#   modules.json : la liste des modules d'AbbeyLooks.Modules pour les obstacles de l'abbaye (identifiant, modèle, rang, rectangle au sol
#   MinX, MinZ, MaxX, MaxZ en mètres du monde, hauteur, lacet), un modèle vide pour les murets du jardin (dessinés en boîtes).
# Chaque module remplit son rectangle comme dans Unity (SpaceView.PoseModel, pose « tuile ») : long côté le long du rectangle, hauteur
# du module, demi-tour pour un lacet de 180. Le Z du monde est le Y de Blender. Images : ensemble (oblique), dessus, nef, cloître, porterie.
import bpy, json, math, os, sys
from mathutils import Vector

modules = json.load(open(sys.argv[1]))
kit, shots = sys.argv[2], sys.argv[3]
os.makedirs(shots, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
meshes = {}


def mesh_of(name):
    if name not in meshes:
        bpy.ops.import_scene.fbx(filepath=os.path.join(kit, name + ".fbx"))
        o = bpy.context.selected_objects[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        mat = o.data.materials[0]
        mat.use_nodes = True
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()
        out = nodes.new("ShaderNodeOutputMaterial"); bsdf = nodes.new("ShaderNodeBsdfPrincipled"); tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(os.path.join(kit, name + "_couleur.jpg"))
        bsdf.inputs["Roughness"].default_value = 0.9
        links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        meshes[name] = (o.data, o.dimensions.copy())
        bpy.data.objects.remove(o)
    return meshes[name]


def plain(name, color):
    mat = bpy.data.materials.new(name); mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*color, 1)
    mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    mat.diffuse_color = (*color, 1)
    return mat


for m in modules:
    w, d = m["MaxX"] - m["MinX"], m["MaxZ"] - m["MinZ"]
    cx, cy = (m["MinX"] + m["MaxX"]) / 2, (m["MinZ"] + m["MaxZ"]) / 2
    if not m["Model"]:   # muret du jardin : il garde son muret de pierres sèches
        bpy.ops.mesh.primitive_cube_add(size=1, location=(cx, cy, m["Height"] / 2))
        bpy.context.object.scale = (w, d, m["Height"])
        bpy.context.object.data.materials.append(bpy.data.materials.get("muret") or plain("muret", (0.42, 0.4, 0.36)))
        continue
    data, size = mesh_of(m["Model"])
    o = bpy.data.objects.new("%s (module %d)" % (m["id"], m["Index"] + 1), data)
    scene.collection.objects.link(o)
    turn = (size.x > size.y and d > w) or (size.y > size.x and w > d)
    o.scale = ((d if turn else w) / size.x, (w if turn else d) / size.y, m["Height"] / size.z)
    o.rotation_euler = (0, 0, math.radians((90 if turn else 0) + m["Yaw"]))
    o.location = (cx, cy, 0)

x0, x1 = min(m["MinX"] for m in modules), max(m["MaxX"] for m in modules)
y0, y1 = min(m["MinZ"] for m in modules), max(m["MaxZ"] for m in modules)
center = Vector(((x0 + x1) / 2, (y0 + y1) / 2, 0))
bpy.ops.mesh.primitive_plane_add(size=1, location=center)
bpy.context.object.scale = ((x1 - x0) + 400, (y1 - y0) + 400, 1)
bpy.context.object.data.materials.append(plain("herbe", (0.33, 0.42, 0.2)))
bpy.ops.mesh.primitive_cylinder_add(radius=0.3, depth=1.8, location=(1735, 146, 0.9))   # le héros (1,8 m), au milieu de la nef
bpy.context.object.data.materials.append(plain("heros", (0.7, 0.1, 0.1)))
bpy.ops.mesh.primitive_cylinder_add(radius=0.3, depth=1.8, location=(1735, 110, 0.9))   # et au milieu du cloître
bpy.context.object.data.materials.append(bpy.data.materials["heros"])

# Workbench (quelques secondes par image, sans carte graphique) : texture de couleur, ombres, creux marqués.
scene.render.engine = "BLENDER_WORKBENCH"
shading = scene.display.shading
shading.light = "STUDIO"; shading.color_type = "TEXTURE"; shading.show_shadows = True; shading.shadow_intensity = 0.45
shading.show_cavity = True; shading.cavity_type = "BOTH"
scene.display.light_direction = (0.45, 0.35, 0.82)
world = bpy.data.worlds.new("ciel"); world.color = (0.5, 0.62, 0.78); scene.world = world
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = 1500, 940
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
cam.data.clip_end = 2000


def shot(name, eye, target, lens=35, ortho=0):
    cam.data.type = "ORTHO" if ortho else "PERSP"
    cam.data.ortho_scale = ortho or 1
    cam.data.lens = lens
    cam.location = eye
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(shots, name + ".png")
    bpy.ops.render.render(write_still=True)


shot("abbaye_ensemble", (1640, -40, 120), (1722, 140, 0), 32)
shot("abbaye_dessus", (center.x, center.y - 0.01, 300), center, ortho=(x1 - x0) * 1.08)
shot("abbaye_nef", (1690, 118, 26), (1740, 148, 4), 30)
shot("abbaye_cloitre", (1700, 84, 16), (1738, 112, 1), 30)
shot("abbaye_porterie", (1712, 52, 9), (1712, 100, 3), 30)
