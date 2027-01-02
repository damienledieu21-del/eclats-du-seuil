"""V3.28.1 : maillages des modèles du kit des dessous, pour apercu.py (étape 1, dans Blender ; lecture seule des .fbx).

    <blender python> -I maillages.py <unity/Assets/EdS/Modeles/Resources> <dossier de travail> [modèle ...]

Écrit <modèle>.npz : p (triangles, 3 coins, mètres, repère de Unity : y en haut), uv, n et t (tangente et son signe).
"""
import glob
import os
import sys

import bpy
import numpy as np

KITS = ("Grotte", "Mines", "Crypte", "Egouts", "Galeries", "Noyees")
RECOLTES = os.path.join("LotC", "08_Recoltes")   # V3.28.2 : les filons et les cristaux à récolter, demandés par leur nom (C_RE_MI_D05)
UNITY = np.array([[-1, 0, 0], [0, 0, 1], [0, -1, 0]], float)   # Blender (z en haut, main droite) vers Unity (y en haut, main gauche)


def main():
    source, sortie = sys.argv[1:3]
    voulus = set(sys.argv[3:])
    os.makedirs(sortie, exist_ok=True)
    for kit in KITS:
        for f in sorted(glob.glob(os.path.join(source, kit, "*.fbx"))) + (sorted(glob.glob(os.path.join(source, "..", RECOLTES, "C_RE_*", "*.fbx"))) if kit == KITS[0] and any(v.startswith("C_RE_") for v in voulus) else []):
            nom = os.path.splitext(os.path.basename(f))[0]
            if voulus and nom not in voulus:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=f)
            p, uv, n, t = [], [], [], []
            for o in bpy.data.objects:
                if o.type != "MESH":
                    continue
                m = o.data
                m.calc_loop_triangles()
                m.calc_tangents()
                monde = np.array(o.matrix_world)
                tour = UNITY @ monde[:3, :3]
                points = np.array([v.co for v in m.vertices]) @ tour.T + UNITY @ monde[:3, 3]
                coins = np.array([c.uv for c in m.uv_layers[0].data])
                boucles = np.array([(*l.normal, *l.tangent, l.bitangent_sign) for l in m.loops])
                for tri in m.loop_triangles:
                    l = list(tri.loops)
                    p.append(points[list(tri.vertices)])
                    uv.append(coins[l])
                    n.append(boucles[l][:, :3] @ tour.T)
                    t.append(np.concatenate([boucles[l][:, 3:6] @ tour.T, -boucles[l][:, 6:]], 1))
            np.savez_compressed(os.path.join(sortie, nom + ".npz"), p=np.array(p, np.float32), uv=np.array(uv, np.float32), n=np.array(n, np.float32), t=np.array(t, np.float32), kit=kit if not nom.startswith("C_RE_") else os.path.join("..", RECOLTES, nom))
            print("maillage", nom, len(p), "triangles", np.ptp(np.array(p).reshape(-1, 3), 0).round(2))


main()
