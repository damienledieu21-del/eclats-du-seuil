"""V3.28.1 : contour intérieur des bassins du kit, pour que l'eau suive leur margelle (nombres recopiés dans src/EdS.Runtime/DungeonWaters.cs).

    python3 -I bassins.py <maillages> [bassin ...]

Pour 32 directions depuis le centre : la part du demi-côté où la pierre dépasse le niveau de l'eau (part de la hauteur du modèle).
"""
import math
import sys

import numpy as np

NIVEAUX = {"bassin_grotte": 0.45, "bassin_egout": 0.56, "bassin_noyee": 0.58, "canal_egout": 0.66}
N = 96


def hauteurs(p):
    bas, haut = p.reshape(-1, 3).min(0), p.reshape(-1, 3).max(0)
    q = (p - bas) / (haut - bas)
    aires = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1)
    hasard = np.random.default_rng(1)
    i = hasard.choice(len(p), 900000, p=aires / aires.sum())
    u, v = hasard.random((2, len(i)))
    u, v = np.where(u + v > 1, 1 - u, u), np.where(u + v > 1, 1 - v, v)
    points = q[i, 0] + (q[i, 1] - q[i, 0]) * u[:, None] + (q[i, 2] - q[i, 0]) * v[:, None]
    h = np.full((N, N), -1.0)
    x, z = (np.minimum((points[:, k] * N).astype(int), N - 1) for k in (0, 2))
    np.maximum.at(h, (z, x), points[:, 1])
    return h


for nom in sys.argv[2:] or NIVEAUX:
    h, niveau, rayons = hauteurs(np.load(f"{sys.argv[1]}/{nom}.npz")["p"]), NIVEAUX[nom], []
    for k in range(32):
        a, r = k * math.pi / 16, 0.05
        while r < 1.42:
            x, z = 0.5 + 0.5 * r * math.sin(a), 0.5 + 0.5 * r * math.cos(a)
            if not (0 <= x < 1 and 0 <= z < 1):
                break
            c = h[max(0, int(z * N) - 1):int(z * N) + 2, max(0, int(x * N) - 1):int(x * N) + 2]
            if np.median(c) > niveau:
                break
            r += 0.01
        rayons.append(r)
    r = np.array(rayons)
    r = np.minimum(r, np.median([np.roll(r, d) for d in (-1, 0, 1)], 0) + 0.04) + 0.035   # un éclat de pierre isolé ne perce pas l'eau ; elle entre un peu sous la margelle
    print(nom, niveau, ", ".join("%.2f" % x for x in r))
