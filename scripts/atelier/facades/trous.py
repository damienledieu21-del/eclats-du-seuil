"""V3.26.4 : cherche les trous des bâtiments de l'atelier : ce que la caméra du jeu voit à travers une face absente ou tournée vers l'intérieur.

    <blender python> -I trous.py <unity/Assets/EdS/Modeles/Batiments> <dossier de sortie> [<modèle> ...]

Unity ne dessine pas le dos d'une face : on voit à travers. Ici le dos est rendu en rouge vif, le devant avec sa couleur cuite. Pour chaque bâtiment : une
planche <modèle>_trous.jpg (à hauteur d'homme de près et de loin, d'en haut jusqu'à 8 m, puis sous les débords), et trous.json : la part de rouge de chaque
vue, et où il est (faces, mètres, repère de Blender : haut z, façade vers -y). Le sol sous la maison est rouge aussi : on ne doit pas le voir de dehors.
Lecture seule des .fbx.
"""
import glob
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

BATIMENTS = ("auberge chapelle grange maison1 maison2 maison3 maison4 maison5 maison6 maison7 maison8 maison9 maison10 moulin tour").split()
L, H = 480, 320
ETENDUE = {"boulangerie_firmin": 2.3}   # le fournil, en retrait : la maison seulement


def matiere(couleur):
    m = bpy.data.materials.new("controle")
    m.use_nodes = True
    n, liens = m.node_tree.nodes, m.node_tree.links
    n.clear()
    sortie, feu, melange, dos = (n.new("ShaderNode" + s) for s in ("OutputMaterial", "Emission", "MixRGB", "NewGeometry"))
    image = n.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(couleur)
    # Une lumière simple pour lire les volumes : normale · soleil.
    soleil, ombre, teinte = n.new("ShaderNodeVectorMath"), n.new("ShaderNodeMapRange"), n.new("ShaderNodeMixRGB")
    soleil.operation = "DOT_PRODUCT"
    soleil.inputs[1].default_value = Vector((-0.5, -0.6, 0.62)).normalized()
    ombre.inputs[1].default_value, ombre.inputs[3].default_value, ombre.inputs[4].default_value = -1, 0.35, 1.25
    teinte.blend_type, teinte.inputs[0].default_value = "MULTIPLY", 1
    liens.new(dos.outputs["Normal"], soleil.inputs[0])
    liens.new(soleil.outputs["Value"], ombre.inputs[0])
    liens.new(image.outputs[0], teinte.inputs[1])
    liens.new(ombre.outputs[0], teinte.inputs[2])
    liens.new(dos.outputs["Backfacing"], melange.inputs[0])
    liens.new(teinte.outputs[0], melange.inputs[1])
    melange.inputs[2].default_value = (1, 0, 0.02, 1)
    liens.new(melange.outputs[0], feu.inputs[0])
    liens.new(feu.outputs[0], sortie.inputs[0])
    return m


def contour(points):
    """L'enveloppe convexe de points du sol."""
    points = sorted(set(points))
    moities = []
    for suite in (points, points[::-1]):
        h = []
        for c in suite:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (c[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (c[0] - h[-2][0]) <= 1e-6:
                h.pop()
            h.append(c)
        moities += h[:-1]
    return moities


def sol(maison, points, scene):
    """Le sol entre les murs (grandes faces droites posées par terre), rouge : le voir, c'est voir dans la maison."""
    murs = [[points[v] for v in p.vertices] for p in maison.data.polygons if p.area > 4 and min(points[v].z for v in p.vertices) < 0.7 and abs((maison.matrix_world.to_3x3() @ p.normal).z) < 0.1]
    pied = contour([(round(c.x, 2), round(c.y, 2)) for m in murs for c in m if c.x < ETENDUE.get(maison.name, 99)])
    x, y = sum(c[0] for c in pied) / len(pied), sum(c[1] for c in pied) / len(pied)
    maillage = bpy.data.meshes.new("sol")
    maillage.from_pydata([(x + (a - x) * 0.985, y + (b - y) * 0.985, 0.01) for a, b in pied], [], [tuple(range(len(pied)))])
    m = bpy.data.materials.new("sol")
    m.use_nodes = True
    n = m.node_tree.nodes
    n.clear()
    sortie, feu = n.new("ShaderNodeOutputMaterial"), n.new("ShaderNodeEmission")
    feu.inputs[0].default_value = (1, 0, 0.02, 1)
    m.node_tree.links.new(feu.outputs[0], sortie.inputs[0])
    maillage.materials.append(m)
    scene.collection.objects.link(bpy.data.objects.new("sol", maillage))


def vues(bas, haut):
    """(nom, œil, cible, champ) : tout autour, puis sous les débords."""
    centre = (bas + haut) / 2
    rayon = max(haut.x - bas.x, haut.y - bas.y) / 2
    for i in range(8):
        a = math.radians(-90 + 45 * i)
        d = Vector((math.cos(a), math.sin(a), 0))
        # Distance du mur dans cette direction (boîte), pour rester à 4 m de lui.
        mur = min(abs((haut.x - bas.x) / 2 / d.x) if abs(d.x) > 1e-3 else 99, abs((haut.y - bas.y) / 2 / d.y) if abs(d.y) > 1e-3 else 99)
        pied = Vector((centre.x, centre.y, 0))
        yield "homme %d" % (45 * i), pied + d * (mur + 4) + Vector((0, 0, 1.7)), pied + d * mur * 0.5 + Vector((0, 0, 2.6)), 75
        yield "haut %d" % (45 * i), pied + d * (mur + 7) + Vector((0, 0, 8)), pied + Vector((0, 0, 2.0)), 65
        yield "sous %d" % (45 * i), pied + d * (mur + 1.6) + Vector((0, 0, 0.9)), pied + d * (mur - 0.6) + Vector((0, 0, min(haut.z, 4.6))), 80


def rendre(scene, camera, chemin, oeil, cible, champ):
    camera.location = oeil
    camera.rotation_euler = (cible - oeil).to_track_quat("-Z", "Y").to_euler()
    camera.data.angle = math.radians(champ)
    scene.render.filepath = chemin
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(chemin)
    pixels = np.empty(L * H * 4, np.float32)
    image.pixels.foreach_get(pixels)
    bpy.data.images.remove(image)
    os.remove(chemin)
    return pixels.reshape(H, L, 4)[::-1, :, :3]


def ou(arbre, maillage, camera, rouge):
    """Les faces vues de dos : {numéro : pixels}, par un rayon tous les 3 px rouges."""
    repere = camera.matrix_world
    coins = [repere @ c for c in camera.data.view_frame(scene=bpy.context.scene)]      # haut droite, bas droite, bas gauche, haut gauche
    trouve = {}
    ys, xs = np.nonzero(rouge)
    for y, x in list(zip(ys, xs))[::3]:
        u, v = (x + 0.5) / L, (y + 0.5) / H
        point = coins[3].lerp(coins[0], u).lerp(coins[2].lerp(coins[1], u), v)
        touche = arbre.ray_cast(camera.location, (point - camera.location).normalized())
        if touche[2] is not None:
            trouve[touche[2]] = trouve.get(touche[2], 0) + 3
    return trouve


def main():
    ici = next(i for i, a in enumerate(sys.argv) if a.rstrip("/").endswith("Batiments"))
    source, sortie, choisis = sys.argv[ici], sys.argv[ici + 1], sys.argv[ici + 2:]
    os.makedirs(sortie, exist_ok=True)
    bilan = {}
    for dossier in BATIMENTS:
        for f in sorted(glob.glob(os.path.join(source, dossier, "*.fbx"))):
            nom = os.path.splitext(os.path.basename(f))[0]
            if f.endswith(("_eau.fbx", "_roue.fbx")) or choisis and nom not in choisis:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=f)
            maison = next(o for o in bpy.data.objects if o.type == "MESH")
            maison.data.materials.clear()
            maison.data.materials.append(matiere(f[:-4] + "_couleur.jpg"))
            scene = bpy.context.scene
            scene.render.engine = "CYCLES"
            scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.max_bounces = "CPU", 4, False, 0
            scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = L, H, 100
            scene.render.image_settings.file_format = "PNG"
            scene.view_settings.view_transform = "Standard"
            scene.render.use_persistent_data = True
            monde = scene.world = bpy.data.worlds.new("ciel")
            monde.use_nodes = True
            next(n for n in monde.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.25, 0.5, 0.95, 1)
            camera = scene.camera = bpy.data.objects.new("oeil", bpy.data.cameras.new("oeil"))
            camera.data.sensor_fit = "HORIZONTAL"
            scene.collection.objects.link(camera)
            points = [maison.matrix_world @ v.co for v in maison.data.vertices]
            bas, haut = (Vector([g(p[k] for p in points) for k in range(3)]) for g in (min, max))
            sol(maison, points, scene)
            arbre = BVHTree.FromPolygons(points, [tuple(p.vertices) for p in maison.data.polygons])
            planche = np.zeros((6 * H, 4 * L, 3), np.float32)
            parts, faces = {}, {}
            rang = {"homme": 0, "haut": 2, "sous": 4}
            for vue, oeil, cible, champ in vues(bas, haut):
                image = rendre(scene, camera, os.path.join(sortie, "_vue.png"), oeil, cible, champ)
                bpy.context.view_layer.update()
                rouge = (image[..., 0] > 0.75) & (image[..., 1] < 0.3) & (image[..., 2] < 0.35)
                sorte, angle = vue.split()
                n = int(angle) // 45
                y, x = (rang[sorte] + n // 4) * H, n % 4 * L
                planche[y:y + H, x:x + L] = image
                if rouge.sum() > 8:
                    parts[vue] = round(float(rouge.mean()) * 100, 2)
                    for i, px in ou(arbre, maison, camera, rouge).items():
                        faces[i] = faces.get(i, 0) + px
            image = bpy.data.images.new("planche", 4 * L, 6 * H)
            image.pixels.foreach_set(np.concatenate([planche[::-1], np.ones((6 * H, 4 * L, 1), np.float32)], -1).ravel())
            image.filepath_raw, image.file_format = os.path.join(sortie, nom + "_trous.jpg"), "JPEG"
            image.save(quality=80)
            liste = []
            for i, px in sorted(faces.items(), key=lambda t: -t[1])[:60]:
                p = maison.data.polygons[i]
                c = [points[v] for v in p.vertices]
                liste.append(dict(face=i, px=px, normale=[round(a, 2) for a in (maison.matrix_world.to_3x3() @ p.normal)],
                                  de=[round(min(q[k] for q in c), 2) for k in range(3)], a=[round(max(q[k] for q in c), 2) for k in range(3)]))
            bilan[nom] = dict(boite=[[round(a, 2) for a in bas], [round(a, 2) for a in haut]], vues=parts, faces=liste)
            print("trous", nom, "total %.2f" % sum(parts.values()), parts, flush=True)
    chemin = os.path.join(sortie, "trous.json")
    if choisis and os.path.exists(chemin):
        with open(chemin, encoding="utf-8") as lu:
            bilan = {**json.load(lu), **bilan}
    with open(chemin, "w", encoding="utf-8") as ecrit:
        json.dump(bilan, ecrit, ensure_ascii=False, indent=1)


main()
