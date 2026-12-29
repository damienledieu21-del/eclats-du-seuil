"""V3.28.0 : modèles des kits des dessous, pour apercu.py (étape 1, dans Blender ; lecture seule des .fbx).

    <blender python> -I maillages.py <unity/Assets/EdS/Modeles/Resources> <dossier de travail>

Écrit <kit>_<modèle>.npz : p (triangles, 3 coins, x y z en mètres au repère d'Unity : haut y), n, uv.
"""
import glob
import os
import sys

import bpy
import numpy as np

KITS = "Grotte Mines Crypte Egouts Galeries Noyees".split()


def main():
    source, sortie = sys.argv[-2:]
    os.makedirs(sortie, exist_ok=True)
    for kit in KITS:
        for f in sorted(glob.glob(os.path.join(source, kit, "*.fbx"))):
            nom = os.path.splitext(os.path.basename(f))[0]
            if nom.startswith(("paroi_", "mur_", "pilier_")):
                continue   # dessinés par l'enveloppe
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=f)
            p, n, uv = [], [], []
            for o in bpy.context.scene.objects:
                if o.type != "MESH":
                    continue
                m = o.data
                m.calc_loop_triangles()
                tri = np.empty(len(m.loop_triangles) * 3, np.int32)
                m.loop_triangles.foreach_get("loops", tri)
                sommet = np.empty(len(m.loops), np.int32)
                m.loops.foreach_get("vertex_index", sommet)
                co = np.empty(len(m.vertices) * 3, np.float32)
                m.vertices.foreach_get("co", co)
                normales = np.empty(len(m.loops) * 3, np.float32)
                m.loops.foreach_get("normal", normales)
                w = np.array(o.matrix_world, np.float32)
                a = co.reshape(-1, 3) @ w[:3, :3].T + w[:3, 3]
                b = normales.reshape(-1, 3) @ np.linalg.inv(w[:3, :3])
                b /= np.linalg.norm(b, axis=1, keepdims=True) + 1e-9
                u = np.zeros(len(m.loops) * 2, np.float32)
                if m.uv_layers:
                    m.uv_layers[0].data.foreach_get("uv", u)
                p.append(a[sommet[tri]])
                n.append(b[tri])
                uv.append(u.reshape(-1, 2)[tri])
            if p:
                p, n = np.concatenate(p), np.concatenate(n)
                np.savez_compressed(os.path.join(sortie, f"{kit}_{nom}.npz"), p=p[:, [0, 2, 1]], n=n[:, [0, 2, 1]], uv=np.concatenate(uv))


if __name__ == "__main__":
    main()
