"""V3.26.4 : bouche les trous des bâtiments de l'atelier trouvés par trous.py (Python de Blender : numpy et son lecteur de .fbx).

    <blender python> -I boucher_trous.py <unity/Assets/EdS/Modeles/Batiments>

Le .fbx est relu et réécrit élément par élément : seuls les tableaux du maillage s'allongent (sommets, faces, normales, tangentes, dépliage). Tout le reste
(nom, matériau, pivot, échelle, axes, identifiants, et chaque face livrée) est repris octet pour octet ; le script le vérifie, puis l'affiche. Relancer donne
le même fichier : ce qui suit les faces livrées (ajouts.LIVRES) est refait.
"""
import array
import glob
import math
import os
import sys
import types

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ajouts import APPUI, BAIES, BOIS, CASES, DERRIERE, DEVANT, LINTEAU, LIVRES, VITRINE  # noqa: E402

T = 2048.0


def lecteur():
    """Le lecteur et l'écrivain de .fbx de Blender, sans son interface."""
    import bpy
    dossier = os.path.join(bpy.utils.system_resource("SCRIPTS"), "addons_core", "io_scene_fbx")
    paquet = types.ModuleType("fbx_blender")
    paquet.__path__ = [dossier]
    sys.modules["fbx_blender"] = paquet
    from fbx_blender import encode_bin, parse_fbx
    return parse_fbx, encode_bin


AJOUTER = {ord(k): v for k, v in dict(B="add_bool", C="add_char", Y="add_int16", I="add_int32", L="add_int64", F="add_float32", D="add_float64", R="add_bytes",
                                      S="add_string", i="add_int32_array", l="add_int64_array", f="add_float32_array", d="add_float64_array",
                                      b="add_bool_array", c="add_byte_array").items()}


def copie(x, encode_bin):
    y = encode_bin.FBXElem(x.id)
    for sorte, valeur in zip(x.props_type, x.props):
        getattr(y, AJOUTER[sorte])(valeur)
    y.elems = [copie(c, encode_bin) for c in x.elems]
    return y


def enfant(x, *noms):
    for nom in noms:
        x = next(e for e in x.elems if e.id == nom)
    return x


# --- Les faces ajoutées : (points en mètres, repère de Blender ; coins de texture en px ; normale voulue ou normales par coin) ---------------------------

class Pieces:
    def __init__(self):
        self.faces = []

    def poly(self, points, uv, vers, normales=None):
        """Un polygone convexe tourné du côté de `vers`."""
        p = np.array(points, float)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        uv, normales = [tuple(c) for c in uv], None if normales is None else [np.array(c, float) for c in normales]
        if n @ np.array(vers, float) < 0:
            p, uv, n = p[::-1], uv[::-1], -n
            normales = None if normales is None else normales[::-1]
        n = n / np.linalg.norm(n)
        for i in range(1, len(p) - 1):
            coins = (0, i, i + 1)
            self.faces.append((p[list(coins)], np.array([uv[c] for c in coins], float), np.array([n if normales is None else normales[c] for c in coins])))

    def quad(self, origine, a, b, vers, case, tourne=False):
        """Un parallélogramme : `a` suit u (ou v si `tourne`), `b` suit v (ou u)."""
        o, a, b = (np.array(k, float) for k in (origine, a, b))
        u0, v0, u1, v1 = case
        coins = [(u0, v0), (u0, v1), (u1, v1), (u1, v0)] if tourne else [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        self.poly([o, o + a, o + a + b, o + b], coins, vers)

    def bande(self, origine, long, large, vers, bois):
        """Une bande de bois : `long` suit le faîte, `large` la pente ; la matière se répète à sa taille, sans s'étirer."""
        (u0, v0, u1, v1), (m_long, m_large), axe = bois
        origine, long, large = (np.array(k, float) for k in (origine, long, large))
        l, h = np.linalg.norm(long), np.linalg.norm(large)
        nl, nh = max(1, math.ceil(l / m_long - 0.05)), max(1, math.ceil(h / m_large - 0.05))
        for i in range(nl):
            for j in range(nh):
                a, b = min(l / nl / m_long, 1), min(h / nh / m_large, 1)
                case = (u0, v0, u0 + (u1 - u0) * a, v0 + (v1 - v0) * b) if axe == "u" else (u0, v0, u0 + (u1 - u0) * b, v0 + (v1 - v0) * a)
                self.quad(origine + long * i / nl + large * j / nh, long / nl, large / nh, vers, case, axe != "u")


def sous_toit(k, bois, x0, x1, bas, faite, epaisseur, mur, pignon0, pignon1, axe="x"):
    """
    Le dessous d'une pente, au ras du bas de sa planche de rive : seulement ce qui dépasse des murs (l'égout, et une bande à chaque pignon).
    `bas`, `faite` : (écart au faîte, hauteur) de la pente vue de côté ; `mur` : écart du mur ; `pignon0`, `pignon1` : les murs des pignons.
    """
    (d0, z0), (d1, z1) = bas, faite
    sens = 1 if d0 > d1 else -1
    point = lambda le, d, z: np.array((le, d, z) if axe == "x" else (d, le, z), float)
    pente = np.array((d1 - d0, z1 - z0), float)
    pente /= np.linalg.norm(pente)
    dedans = np.array((-sens * abs(pente[1]), -abs(pente[0])))        # vers le bas et vers la maison
    d0, z0, d1, z1 = d0 + dedans[0] * epaisseur, z0 + dedans[1] * epaisseur, d1, z1 - epaisseur / abs(pente[0])
    vers = point(0, dedans[0], dedans[1])
    part = (abs(d0 - mur) + 0.12) / abs(d0 - d1)                       # entre un peu dans le mur
    dm, zm = d0 + (d1 - d0) * part, z0 + (z1 - z0) * part
    k.bande(point(x0, d0, z0), point(x1, d0, z0) - point(x0, d0, z0), point(x0, dm, zm) - point(x0, d0, z0), vers, bois)
    for a, b in ((x0, pignon0 + 0.06), (pignon1 - 0.06, x1)):
        k.bande(point(a, dm, zm), point(b, dm, zm) - point(a, dm, zm), point(a, d1, z1) - point(a, dm, zm), vers, bois)


def deux_pentes(k, bois, x0, x1, bas0, faite, bas1, mur0, mur1, pignon0, pignon1, axe="x"):
    for bas, mur in ((bas0, mur0), (bas1, mur1)):
        sous_toit(k, bois, x0, x1, bas, faite, 0.16, mur, pignon0, pignon1, axe)


def rouleau(k, base, axe, rayon, tissu, bout=None, cotes=8):
    """Un rouleau d'étoffe, de `base` à `base + axe` ; le bout du côté de la rue."""
    base, axe = np.array(base, float), np.array(axe, float)
    d = axe / np.linalg.norm(axe)
    a = np.cross(d, (1, 0, 0) if abs(d[0]) < 0.9 else (0, 0, 1))
    a /= np.linalg.norm(a)
    b = np.cross(d, a)
    tour = [a * math.cos(t) + b * math.sin(t) for t in np.linspace(0, 2 * math.pi, cotes + 1)]
    u0, v0, u1, v1 = tissu
    u0, u1, v0, v1 = u0 + 5, u1 - 5, v0 + 4, v1 - 4
    for i in range(cotes):
        n0, n1 = tour[i], tour[i + 1]
        if (n0 + n1)[1] > 1.2:
            continue                                                    # le dos, contre le fond
        p, q = base + n0 * rayon, base + n1 * rayon
        g, h = u0 + (u1 - u0) * i / cotes, u0 + (u1 - u0) * (i + 1) / cotes
        k.poly([p, q, q + axe, p + axe], [(g, v0), (h, v0), (h, v1), (g, v1)], n0 + n1, [n0, n1, n1, n0])
    for cote, vers in ((base, -d), (base + axe, d)):
        if vers[1] < -0.5 or vers[2] > 0.5:
            c = bout or (u0, v0, u1, v1)
            m, r = np.array(((c[0] + c[2]) / 2, (c[1] + c[3]) / 2)), np.array((c[2] - c[0], c[3] - c[1])) / 2 * 0.92
            k.poly([cote + n * rayon for n in tour[:-1]], [m + r * (n @ a, n @ b) for n in tour[:-1]], vers)


def pile(k, x0, x1, y0, y1, z, plis):
    for tissu, haut in plis:
        u0, v0, u1, v1 = tissu
        c = (u0 + 5, v0 + 5, u1 - 5, v1 - 5)
        k.quad((x0, y0, z), (x1 - x0, 0, 0), (0, 0, haut), (0, -1, 0), c, True)
        k.quad((x0, y0, z), (0, y1 - y0, 0), (0, 0, haut), (-1, 0, 0), c, True)
        k.quad((x1, y0, z), (0, y1 - y0, 0), (0, 0, haut), (1, 0, 0), c, True)
        z += haut
    k.quad((x0, y0, z), (x1 - x0, 0, 0), (0, y1 - y0, 0), (0, 0, 1), c)


def vitrine(k, x0, x1, miroir):
    """Le dedans d'une vitrine : une petite pièce fermée (plus large que la baie), un comptoir et des étoffes ; `miroir` : l'autre fenêtre, à l'envers."""
    g, d, z0, z1 = x0 - 0.30, x1 + 0.30, APPUI - 0.02, LINTEAU + 0.14
    f = CASES["fond"]
    k.quad((g, DERRIERE, z0), (d - g, 0, 0), (0, 0, z1 - z0), (0, -1, 0), (f[2], f[1], f[0], f[3]) if miroir else f)
    for x, vers in ((g, 1), (d, -1)):
        k.quad((x, DEVANT, z0), (0, DERRIERE - DEVANT, 0), (0, 0, z1 - z0), (vers, 0, 0), CASES["flanc"])
    k.quad((g, DEVANT, z0), (d - g, 0, 0), (0, DERRIERE - DEVANT, 0), (0, 0, 1), CASES["plancher"])
    k.quad((g, DEVANT, z1), (d - g, 0, 0), (0, DERRIERE - DEVANT, 0), (0, 0, -1), CASES["plancher"])
    t = [CASES["tissu%d" % i] for i in range(5)]
    milieu, s = (x0 + x1) / 2, -1 if miroir else 1
    place = lambda a, b: tuple(sorted((milieu + s * a, milieu + s * b)))
    # Trois rouleaux debout, appuyés au fond.
    for i, (a, haut, ton) in enumerate(((-0.62, 0.92, 1), (-0.40, 0.80, 4), (-0.19, 0.98, 3)) if not miroir else ((-0.62, 0.86, 2), (-0.40, 0.98, 0), (-0.19, 0.78, 1))):
        rouleau(k, (milieu + s * a, -2.12 + 0.02 * i, z0), (0, 0.16, haut), 0.088, t[ton])
    # Une pile de plis, et trois rouleaux couchés, le bout vers la rue.
    a, b = place(0.02, 0.32)
    pile(k, a, b, -2.52, -2.20, z0, [(t[c], 0.055) for c in ((0, 4, 1, 2) if not miroir else (3, 1, 4, 0, 2))])
    for x, z, ton in ((0.44, 0.095, 2 if miroir else 0), (0.632, 0.095, 3), (0.536, 0.26, 4 if miroir else 1)):
        rouleau(k, (milieu + s * x, -2.55, z0 + z), (0, 0.55, 0), 0.094, t[ton], CASES["bout"])
    # Une étoffe pendue à la tringle, en plis.
    a, b = (0.12, 0.60) if not miroir else (0.16, 0.56)
    c = CASES["drap"] if not miroir else t[1]
    n = 6
    bord = [(milieu + s * (a + (b - a) * i / n), -2.02 - (0.05 if i % 2 else 0)) for i in range(n + 1)]
    for i in range(n):
        (xa, ya), (xb, yb) = bord[i], bord[i + 1]
        u = lambda j: c[0] + 3 + (c[2] - c[0] - 6) * j / n
        k.poly([(xa, ya, 1.50), (xb, yb, 1.50), (xb, yb, z1), (xa, ya, z1)], [(u(i), c[1] + 3), (u(i + 1), c[1] + 3), (u(i + 1), c[3] - 3), (u(i), c[3] - 3)], (0, -1, 0))


def ajouts(nom):
    k, bois = Pieces(), BOIS[nom]
    if nom == "auberge_vallons":
        deux_pentes(k, bois, -6.0, 3.5, (-4.65, 8.5), (-0.25, 12.9), (4.3, 8.35), -4.5, 4.0, -5.75, 3.25)
        # Les deux encorbellements : l'étage dépasse de 25 cm, son dessous manquait.
        for y, z in ((-4.25, 2.85), (-4.5, 5.75)):
            k.bande((-5.75, y, z), (9.0, 0, 0), (0, 0.27, 0), (0, 0, -1), bois)
    elif nom == "grange_vallons":
        deux_pentes(k, bois, -6.0, 6.0, (-3.972, 3.028), (0, 7.0), (3.972, 3.028), -3.7, 3.7, -5.7, 5.7)
    elif nom == "maison3_vallons":
        deux_pentes(k, bois, -5.0, 5.0, (-4.472, 5.728), (0, 10.2), (4.472, 5.728), -4.2, 4.2, -4.7, 4.7)
    elif nom == "epicerie_vallons":
        deux_pentes(k, bois, -5.7, 5.7, (-5.0, 5.75), (0, 10.75), (5.0, 5.75), -4.7, 4.7, -5.4, 5.4)
        # La poutre qui ceinture la maison dépasse de 2 cm : ni dessous ni dessus.
        for z, vers in ((2.85, -1), (3.1, 1)):
            for sens in (-1, 1):
                k.bande((-5.42, sens * 4.72, z), (10.84, 0, 0), (0, -sens * 0.04, 0), (0, 0, vers), bois)
                k.bande((sens * 5.42, -4.72, z), (0, 9.44, 0), (-sens * 0.04, 0, 0), (0, 0, vers), bois)
    elif nom == "moulin_vallons":
        deux_pentes(k, bois, -3.0, 3.0, (-2.472, 2.728), (0, 5.2), (2.472, 2.728), -2.2, 2.2, -2.7, 2.7, "y")
    elif nom == "boulangerie_firmin":
        # L'étage dépasse de 18 cm au-dessus du store : son dessous, et son bout du côté du fournil.
        k.bande((-7.25, -5.68, 3.05), (9.5, 0, 0), (0, 0.2, 0), (0, 0, -1), bois)
        k.bande((2.25, -5.68, 3.05), (0, 0, 2.8), (0, 0.2, 0), (1, 0, 0), bois)
        # Le bout du toit du fournil, devant le mur de la maison.
        k.poly([(2.752, -5.955, 3.1), (2.752, -5.885, 2.98), (2.752, -5.45, 3.231), (2.752, -5.45, 3.392)], [(u, v) for u, v in ((950, 70), (964, 70), (964, 120), (950, 120))], (-1, 0, 0))
    elif nom == VITRINE:
        for i, (x0, x1) in enumerate(BAIES):
            vitrine(k, x0, x1, i == 1)
        # Entre les pierres d'angle, le mur de côté s'arrêtait 22 cm avant la façade : de la pierre de taille, prise dans l'épaisseur du mur.
        for x, sens in ((-3.2, -1), (3.2, 1)):
            k.quad((x, -2.9, 0.0), (0, 0.24, 0), (0, 0, 2.952), (sens, 0, 0), (709, 1310, 729, 1597))
        # Les ciseaux de l'enseigne : le bas de chaque lame n'avait que son dos.
        k.poly([(0.05, -3.23, 2.64), (0.075, -3.23, 2.3), (0.02, -3.23, 2.69)], [(224, 1937), (212, 1969), (223, 1931)], (0, -1, 0))
        k.poly([(-0.02, -3.23, 2.69), (-0.075, -3.23, 2.3), (-0.05, -3.23, 2.64)], [(1963, 951), (1974, 988), (1962, 957)], (0, -1, 0))
    elif nom == "guilde_vallons":
        # Le soubassement dépasse de 3 cm, sans dessus.
        for sens in (-1, 1):
            k.bande((-6.63, sens * 5.03, 0.6), (13.26, 0, 0), (0, -sens * 0.05, 0), (0, 0, 1), bois)
            k.bande((sens * 6.63, -5.03, 0.6), (0, 10.06, 0), (-sens * 0.05, 0, 0), (0, 0, 1), bois)
    return k.faces


# --- Le maillage -----------------------------------------------------------------------------------------------------------------------------------------

def nombre(geometrie):
    """Faces de l'élément `Geometry`."""
    return int((np.array(enfant(geometrie, b"PolygonVertexIndex").props[0]) < 0).sum())


def allonger(geometrie, faces, livrees):
    """Remplace dans l'élément `Geometry` tout ce qui suit les faces livrées par `faces`."""
    def tableau(*noms):
        return enfant(geometrie, *noms).props[0]

    def poser(valeurs, *noms):
        e = enfant(geometrie, *noms)
        e.props[0] = array.array(e.props[0].typecode, valeurs)

    polygones = np.array(tableau(b"PolygonVertexIndex"))
    fins = np.nonzero(polygones < 0)[0]
    coins = int(fins[livrees - 1]) + 1
    polygones = polygones[:coins]
    sommets_livres = int(np.where(polygones < 0, ~polygones, polygones).max()) + 1
    sommets = np.array(tableau(b"Vertices"))[:3 * sommets_livres]
    aretes = np.array(tableau(b"Edges"))
    aretes = aretes[aretes < coins]
    lisse = np.array(tableau(b"LayerElementSmoothing", b"Smoothing"))[:livrees]
    n_index = np.array(tableau(b"LayerElementNormal", b"NormalsIndex"))[:coins]
    n_livrees = np.array(tableau(b"LayerElementNormal", b"Normals"))[:3 * (int(n_index.max()) + 1)]
    uv_index = np.array(tableau(b"LayerElementUV", b"UVIndex"))[:coins]
    uv_livres = np.array(tableau(b"LayerElementUV", b"UV"))[:2 * (int(uv_index.max()) + 1)]
    avec_tangentes = any(e.id == b"LayerElementTangent" for e in geometrie.elems)       # pas dans le moulin : Unity les calcule

    p = np.array([f[0] for f in faces], float).reshape(-1, 3)
    uv = np.array([f[1] for f in faces], float).reshape(-1, 2) / T
    n = np.array([f[2] for f in faces], float).reshape(-1, 3)
    tangentes, binormales = [], []
    for points, coin, normales in faces:
        e1, e2, (a1, b1), (a2, b2) = points[1] - points[0], points[2] - points[0], coin[1] - coin[0], coin[2] - coin[0]
        det = a1 * b2 - a2 * b1
        t, b = (e1 * b2 - e2 * b1) / det, (e2 * a1 - e1 * a2) / det
        for m in normales:
            tt = t - m * (t @ m)
            tt /= np.linalg.norm(tt)
            bb = np.cross(m, tt)
            tangentes.append(tt)
            binormales.append(bb if bb @ b > 0 else -bb)
    vers_fbx = lambda v: np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1)   # Blender (haut z) vers le fichier (haut y)
    nombre = len(p)
    numeros = np.arange(nombre) + sommets_livres
    numeros[2::3] = ~numeros[2::3]
    poser(np.concatenate([sommets, vers_fbx(p).ravel()]), b"Vertices")
    poser(np.concatenate([polygones, numeros]), b"PolygonVertexIndex")
    poser(np.concatenate([aretes, np.arange(nombre) + coins]), b"Edges")
    poser(np.concatenate([lisse, np.zeros(len(faces), int)]), b"LayerElementSmoothing", b"Smoothing")
    poser(np.concatenate([n_livrees, vers_fbx(n).ravel()]), b"LayerElementNormal", b"Normals")
    poser(np.concatenate([n_index, np.arange(nombre) + len(n_livrees) // 3]), b"LayerElementNormal", b"NormalsIndex")
    if avec_tangentes:
        for noms, valeurs in (((b"LayerElementBinormal", b"Binormals"), binormales), ((b"LayerElementTangent", b"Tangents"), tangentes)):
            poser(np.concatenate([np.array(tableau(*noms))[:3 * coins], vers_fbx(np.array(valeurs, float).reshape(-1, 3)).ravel()]), *noms)
    poser(np.concatenate([uv_livres, uv.ravel()]), b"LayerElementUV", b"UV")
    poser(np.concatenate([uv_index, np.arange(nombre) + len(uv_livres) // 2]), b"LayerElementUV", b"UVIndex")


def pareil(a, b, chemin=()):
    """Les éléments qui diffèrent entre deux lectures ; pour un tableau : faux si le début n'est plus celui livré."""
    trouve = {}
    if a.id != b.id or a.props_type != b.props_type or len(a.elems) != len(b.elems):
        return {chemin + (a.id,): False}
    for x, y in zip(a.props, b.props):
        if isinstance(x, array.array):
            if x != y:
                trouve[chemin + (a.id,)] = y[:len(x)] == x
        elif x != y and a.id not in (b"FileId", b"CreationTime"):
            trouve[chemin + (a.id,)] = False
    for x, y in zip(a.elems, b.elems):
        trouve.update(pareil(x, y, chemin + (a.id,)))
    return trouve


def main():
    source = sys.argv[-1]
    parse_fbx, encode_bin = lecteur()
    for nom, livrees in LIVRES.items():
        chemin = glob.glob(os.path.join(source, "*", nom + ".fbx"))[0]
        livre, version = parse_fbx.parse(chemin)
        faces = ajouts(nom)
        # Un modèle refait par l'atelier n'a plus ce compte : couper à LIVRES perdrait ses faces.
        compte = nombre(enfant(livre, b"Objects", b"Geometry"))
        assert compte in (livrees, livrees + len(faces)), (nom, "a", compte, "faces ; attendu", livrees, "ou", livrees + len(faces), ": mettre LIVRES à jour")
        allonger(enfant(livre, b"Objects", b"Geometry"), [], livrees)      # sans les ajouts d'un lancement d'avant
        fichier, _ = parse_fbx.parse(chemin)
        allonger(enfant(fichier, b"Objects", b"Geometry"), faces, livrees)
        encode_bin.write(chemin, copie(fichier, encode_bin), version)
        change = pareil(livre, parse_fbx.parse(chemin)[0])
        assert all(change.values()), (nom, [k for k, v in change.items() if not v])
        print("bouché", nom, ":", len(faces), "triangles ajoutés à", livrees, "faces livrées, toutes gardées telles quelles ; éléments allongés :", len(change), flush=True)


if __name__ == "__main__":
    main()
