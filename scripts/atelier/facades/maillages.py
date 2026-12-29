"""V3.26.3 : maillages des bâtiments de l'atelier, pour masques.py et apercu.py (étape 1, dans Blender).

    <blender python> -I maillages.py <unity/Assets/EdS/Modeles/Batiments> <dossier de travail>

Écrit <modèle>.npz : p (triangles, 3 coins, x y z en mètres, repère de Blender : haut z, façade vers -y), uv, n (normales des coins), et livres : combien
de ces triangles viennent de l'atelier ; la suite (V3.26.4, boucher_trous.py) reprend une matière déjà dépliée, les masques n'en tiennent pas compte.
Lecture seule des .fbx : rien n'est modifié dans le projet.
"""
import glob
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ajouts import LIVRES  # noqa: E402

# Les bâtiments habités ou couverts ; ni carrière, ni étals, ni puits, ni ruines, ni palissades, ni pierres du Seuil.
BATIMENTS = ("auberge chapelle grange maison1 maison2 maison3 maison4 maison5 maison6 maison7 maison8 maison9 maison10 moulin tour").split()


def main():
    source, sortie = sys.argv[-2:]
    os.makedirs(sortie, exist_ok=True)
    for dossier in BATIMENTS:
        for f in sorted(glob.glob(os.path.join(source, dossier, "*.fbx"))):
            if f.endswith(("_eau.fbx", "_roue.fbx")):
                continue   # pièces animées du moulin : elles gardent leur matière
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=f)
            nom = os.path.splitext(os.path.basename(f))[0]
            p, uv, n, livres = [], [], [], 0
            for o in bpy.data.objects:
                if o.type != "MESH":
                    continue
                m = o.data
                m.calc_loop_triangles()
                monde = np.array(o.matrix_world)
                points = np.array([v.co for v in m.vertices]) @ monde[:3, :3].T + monde[:3, 3]
                coins = np.array([c.uv for c in m.uv_layers[0].data])
                normales = np.array([c.vector for c in m.corner_normals]) @ monde[:3, :3].T
                for t in m.loop_triangles:
                    p.append(points[list(t.vertices)])
                    uv.append(coins[list(t.loops)])
                    n.append(normales[list(t.loops)])
                    livres += t.polygon_index < LIVRES.get(nom, len(m.polygons))
            np.savez_compressed(os.path.join(sortie, nom + ".npz"), p=np.array(p, np.float32), uv=np.array(uv, np.float32),
                                n=np.array(n, np.float32), dossier=dossier, livres=livres)
            print("maillage", nom, len(p), "triangles")


main()
