"""V3.26.3 : passes de géométrie et de lumière d'une vue d'un bâtiment (dans Blender, d'après le .fbx du jeu), pour apercu.py.

    <blender python> -I apercu_passes.py <unity/Assets/EdS/Modeles/Batiments> <dossier de travail> <vue> [<vue> ...]

Une vue : nom=<modèle>;<x,y,z de l'œil>;<x,y,z visé>;<champ en degrés> (mètres, repère de Blender : haut z, façade vers -y).
Écrit <nom>.npz : u v, position, normale (un échantillon au centre du pixel, sans filtre), soleil et ciel (lumière reçue par un mur blanc, ombres comprises).
"""
import glob
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

LARGEUR, HAUTEUR = 1600, 900
SOLEIL = Vector((-0.55, -0.62, 0.62)).normalized()      # vers le soleil


def emission(nom, sorte):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    arbre = m.node_tree
    arbre.nodes.clear()
    sortie, feu = arbre.nodes.new("ShaderNodeOutputMaterial"), arbre.nodes.new("ShaderNodeEmission")
    arbre.links.new(feu.outputs[0], sortie.inputs[0])
    source = arbre.nodes.new("ShaderNodeTexCoord") if sorte == "uv" else arbre.nodes.new("ShaderNodeNewGeometry")
    arbre.links.new(source.outputs[{"uv": "UV", "position": "Position", "normale": "Normal"}[sorte]], feu.inputs[0])
    return m


def blanc():
    m = bpy.data.materials.new("blanc")
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.5, 0.5, 0.5, 1)
    b.inputs["Roughness"].default_value = 1
    b.inputs["Specular IOR Level"].default_value = 0
    return m


def rendre(scene, chemin, echantillons):
    scene.cycles.samples = echantillons
    scene.render.filepath = chemin
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(chemin)
    pixels = np.empty(LARGEUR * HAUTEUR * 4, np.float32)
    image.pixels.foreach_get(pixels)
    bpy.data.images.remove(image)
    os.remove(chemin)
    return pixels.reshape(HAUTEUR, LARGEUR, 4)[::-1]


def main():
    arguments = sys.argv[-(len(sys.argv) - sys.argv.index(next(a for a in sys.argv if a.endswith("Batiments")))):]
    source, travail, vues = arguments[0], arguments[1], arguments[2:]
    for vue in vues:
        nom, reste = vue.split("=")
        modele, oeil, cible, champ = reste.split(";")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=glob.glob(os.path.join(source, "*", modele + ".fbx"))[0])
        maison = [o for o in bpy.data.objects if o.type == "MESH"]
        bpy.ops.mesh.primitive_plane_add(size=200)
        sol = bpy.context.object
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.pixel_filter_type = "BOX"
        scene.cycles.filter_width = 0.01
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 3
        scene.render.resolution_x, scene.render.resolution_y = LARGEUR, HAUTEUR
        scene.render.image_settings.file_format = "OPEN_EXR"
        scene.render.image_settings.color_depth = "32"
        scene.render.film_transparent = True
        scene.view_settings.view_transform = "Raw"
        camera = bpy.data.objects.new("oeil", bpy.data.cameras.new("oeil"))
        scene.collection.objects.link(camera)
        camera.location = Vector([float(c) for c in oeil.split(",")])
        camera.rotation_euler = (Vector([float(c) for c in cible.split(",")]) - camera.location).to_track_quat("-Z", "Y").to_euler()
        camera.data.sensor_fit = "VERTICAL"
        camera.data.angle = math.radians(float(champ))
        scene.camera = camera
        monde = bpy.data.worlds.new("ciel")
        monde.use_nodes = True
        scene.world = monde
        fond = next(n for n in monde.node_tree.nodes if n.type == "BACKGROUND")
        lampe = bpy.data.objects.new("soleil", bpy.data.lights.new("soleil", "SUN"))
        lampe.data.energy = 2 * math.pi       # un mur face au soleil, blanc à 0,5 : 1
        lampe.data.angle = math.radians(1.0)
        lampe.rotation_euler = SOLEIL.to_track_quat("Z", "Y").to_euler()
        scene.collection.objects.link(lampe)
        passes = {}
        fichier = os.path.join(travail, nom + "_passe.exr")

        def matiere(m):
            for o in maison + [sol]:
                o.data.materials.clear()
                o.data.materials.append(m)

        for sorte in ("uv", "position", "normale"):
            matiere(emission(sorte, sorte))
            passes[sorte] = rendre(scene, fichier, 1)
        matiere(blanc())
        scene.cycles.filter_width = 1.0
        scene.cycles.use_denoising = True
        fond.inputs[1].default_value = 0
        passes["soleil"] = rendre(scene, fichier, 24)[..., :3]
        lampe.hide_render = True
        fond.inputs[0].default_value = (1, 1, 1, 1)
        fond.inputs[1].default_value = 2.0      # ciel plein sur un mur blanc à 0,5 : 1
        passes["ciel"] = rendre(scene, fichier, 48)[..., :3]
        np.savez_compressed(os.path.join(travail, nom + ".npz"), uv=passes["uv"][..., :2], position=passes["position"][..., :3], normale=passes["normale"][..., :3],
                            vu=passes["uv"][..., 3] > 0.5, soleil=passes["soleil"][..., 0], ciel=passes["ciel"][..., 0], oeil=np.array(camera.location),
                            modele=modele, vers=np.array(SOLEIL))
        print("vue", nom, flush=True)


main()
