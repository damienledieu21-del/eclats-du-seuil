# Atelier Éclats du Seuil — V3.29.0 : le profil de hauteur des deux pans de falaise du kit, pour CragLooks.Profile.
#   python -I profil_falaises.py <dossier des modèles finis>   (unity/Assets/EdS/Modeles/Resources/Vallee ; module bpy ; aucun réseau, rien d'écrit)
# Le modèle, ramené à 1 dans ses trois tailles, est vu de dessus en douze colonnes le long de x et quatre rangs le long de z, dans le repère de Unity (le
# modèle de Blender tourné d'un demi-tour). Dans chaque case : la plus petite des deux hauteurs de ses deux demi-colonnes, au centième inférieur.
import math
import os
import sys

import bpy

COLUMNS, ROWS, FINE = 12, 4, 10


def profile(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    triangles = []
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        points = [tuple(o.matrix_world @ v.co) for v in o.data.vertices]
        o.data.calc_loop_triangles()
        triangles += [[points[i] for i in t.vertices] for t in o.data.loop_triangles]
    low = [min(p[k] for t in triangles for p in t) for k in range(3)]
    size = [max(p[k] for t in triangles for p in t) - low[k] for k in range(3)]
    grid = [[0.0] * ROWS for _ in range(2 * COLUMNS)]
    for t in triangles:
        for i in range(FINE + 1):
            for j in range(FINE + 1 - i):
                a, b = i / FINE, j / FINE
                x, y, z = ((t[0][k] * (1 - a - b) + t[1][k] * a + t[2][k] * b - low[k]) / size[k] for k in range(3))
                column, row = min(2 * COLUMNS - 1, int((1 - x) * 2 * COLUMNS)), min(ROWS - 1, int((1 - y) * ROWS))   # demi-tour : le repère de Unity
                grid[column][row] = max(grid[column][row], z)
    return [[math.floor(100 * min(grid[2 * c][r], grid[2 * c + 1][r])) / 100 for r in range(ROWS)] for c in range(COLUMNS)]


for name in ("falaise_vallee", "falaise_eboulis_vallee"):
    print(name)
    for column in profile(os.path.join(sys.argv[1], name + ".fbx")):
        print("  { " + ", ".join("%.2f" % v for v in column) + " },")
