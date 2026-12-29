"""V3.26.3 : masques des façades de l'atelier (étape 2 ; numpy, Pillow, scipy : ni Blender, ni service, ni téléchargement).

    python3 masques.py <unity/Assets/EdS/Modeles/Batiments> <dossier de travail> <unity/Assets/EdS/Modeles/Resources/Facades> [contrôle]

Pour chaque bâtiment, tirés de sa couleur cuite (2 048 px) et de son maillage (maillages.py) :

<modèle>_masque.png (1 024 px, lu en linéaire, avec réductions) :
  R  lueur d'une fenêtre : 1 en son cœur, 0,5 au bord de sa vitre, puis 0 à 45 cm autour (lumière qui déborde sur le cadre et le mur) ;
  G  distance signée au bord des vitres (0,5 : le bord ; 1 : 8 px de la couleur cuite à l'intérieur) ;
  B  petits bois et plombs trop fins pour un bord (1 : bois, 0 : verre) ;
  A  distance signée au bord des reliefs (bois, moellons, tuiles au-dessus de 0,5 ; enduit, mortier, pierre de taille, vitre au-dessous), même échelle.

<modèle>_matieres.png (512 × 1 024, un canal, sans réduction ni filtre ; moitié basse, puis moitié haute de l'image vue par Unity) :
  bas   matière du relief (0 bois, 1 moellon, 2 tuile, 3 lisse) + 4 × matière du creux (0 enduit, 1 mortier, 2 pierre de taille, 3 lisse)
        + 16 × sens du fil du bois (0 à 15, par pas de 11,25° depuis l'horizontale de la façade, dans le repère d'Unity) ;
  haut  rang de la fenêtre la plus proche (0 à 255) : elle est allumée quand la part des fenêtres allumées dépasse son rang.

Le rang suit l'empreinte FNV-1a de « <modèle>/<numéro> » (la même que StyleRules.Variant) : stable d'un lancement à l'autre.
V3.26.4 : les vitrines ouvertes de la mercerie (ajouts.CASES) : R plein et G nul, une étoffe et non une vitre ; le shader les éclaire comme une pièce.
fenetres.json : le nombre de fenêtres de chaque bâtiment (relu par les tests).
"""
import glob
import json
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ajouts import APPUI, BAIES, CASE, CASES, LINTEAU, VITRINE  # noqa: E402

T = 2048            # côté de la couleur cuite
PORTEE = 8.0        # px : distance où les distances signées saturent
HALO = 0.45         # m : lumière débordant autour d'une vitre
BOIS, MOELLON, TUILE, LISSE = 0, 1, 2, 3
ENDUIT, MORTIER, TAILLE = 0, 1, 2
# Flamme de la lanterne portée par le modèle (repère d'Unity) : les nombres de TownModels.OwnLantern.
LANTERNES = {"boulangerie_firmin": (-1.3, 1.94, 5.9), "auberge_vallons": (0.0, 3.25, 4.55), "epicerie_vallons": (-1.35, 1.99, 5.0),
             "herboristerie_sauge": (-1.05, 1.925, 2.82), "mercerie_vallons": (-0.8, 1.925, 3.12)}


def tracer(p, uv, n):
    """Les triangles dans l'image : indice du triangle, position et normale de chaque pixel (bas de l'image : v = 0)."""
    tri = np.full((T, T), -1, np.int32)
    pos = np.zeros((T, T, 3), np.float32)
    q = uv * T
    for i, (a, b, c) in enumerate(q):
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int)
        x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, T), min(y1, T)
        aire = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if x1 <= x0 or y1 <= y0 or abs(aire) < 1e-9:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        wb = ((X - a[0]) * (c[1] - a[1]) - (Y - a[1]) * (c[0] - a[0])) / aire
        wc = ((b[0] - a[0]) * (Y - a[1]) - (b[1] - a[1]) * (X - a[0])) / aire
        dedans = (wb >= -1e-4) & (wc >= -1e-4) & (wb + wc <= 1.0001)
        if not dedans.any():
            continue
        yy, xx = np.nonzero(dedans)
        wb, wc = wb[dedans][:, None], wc[dedans][:, None]
        tri[yy + y0, xx + x0] = i
        pos[yy + y0, xx + x0] = p[i, 0] * (1 - wb - wc) + p[i, 1] * wb + p[i, 2] * wc
    return tri, pos


def reperes(p, n):
    """Par triangle : normale plate, axe horizontal et axe montant de la façade, dans le repère d'Unity (x opposé, voir TownModels.OwnChimney)."""
    unity = np.stack([-p[..., 0], p[..., 2], -p[..., 1]], -1)
    normales = np.stack([-n[..., 0], n[..., 2], -n[..., 1]], -1).mean(1)
    plate = np.cross(unity[:, 1] - unity[:, 0], unity[:, 2] - unity[:, 0])
    plate /= np.maximum(np.linalg.norm(plate, axis=1, keepdims=True), 1e-12)
    plate *= np.where((plate * normales).sum(1, keepdims=True) < 0, -1, 1)
    haut = np.zeros_like(plate)
    couche = np.abs(plate[:, 1]) > 0.95
    haut[~couche, 1] = 1
    haut[couche, 2] = 1
    droite = np.cross(haut, plate)
    droite /= np.maximum(np.linalg.norm(droite, axis=1, keepdims=True), 1e-12)
    montant = np.cross(plate, droite)
    return unity, plate, droite, montant


def couleurs(image):
    """Matière de chaque pixel d'après sa couleur cuite (l'atelier peint chaque matière d'une teinte franche)."""
    doux = np.stack([nd.median_filter(image[..., k], 3) for k in range(3)], -1).astype(np.float32)
    r, g, b = doux[..., 0], doux[..., 1], doux[..., 2]
    haut, bas = doux.max(-1), doux.min(-1)
    s = (haut - bas) / np.maximum(haut, 1)
    clair = doux.mean(-1)
    vitre = (np.abs(r - 37) < 8) & (np.abs(g - 41) < 7) & (np.abs(b - 44.5) < 8) & (b - r >= 2)
    # Vitres à losanges et vitrine à petits carreaux de la boulangerie (croisillons d'un pixel : l'image brute, sans filtre).
    ri, gi, bi = (image[..., k].astype(np.float32) for k in range(3))
    vitre |= (ri > 40) & (ri < 66) & (gi - ri > 3) & (gi - ri < 18) & (bi - ri > 1) & (bi - ri < 20)
    fer = haut < 32
    vert = (g > r + 12) & (g > b + 12)
    ardoise = (b >= r + 3) & (clair > 47) & (clair < 92) & ~vitre
    tuile = (s > 0.36) & (r - g >= 28) & ~vert | ardoise | (s > 0.5) & (g >= r - 25) & (b < 75) & (clair > 60) & ~vert
    peint = (g > r + 3.5) & (s < 0.2) & (clair > 110) & (clair < 190)
    bois = (r > b) & (s > 0.17) & (clair < 112) & ~tuile & ~fer & ~vert | (s > 0.26) & (clair < 135) & ~tuile & ~fer & ~vert | peint
    enduit = (clair > 176) & (s < 0.32) & ~peint
    objet = (s > 0.42) & ~tuile & ~bois & ~enduit & ~fer & ~vitre | vert
    mineral = ~(vitre | fer | tuile | bois | enduit | objet)
    return dict(vitre=vitre, fer=fer & ~vitre, tuile=tuile & ~vitre & ~fer, bois=bois & ~vitre, enduit=enduit, objet=objet, mineral=mineral, clair=clair, s=s, doux=doux)


def nettoyer(masque, taille):
    """Retire les grains de moins de `taille` pixels."""
    marques, combien = nd.label(masque)
    if combien == 0:
        return masque
    aires = np.bincount(marques.ravel())
    garde = aires >= taille
    garde[0] = False
    return garde[marques]


def carreaux(vitre):
    """Un carreau presque rectangulaire le devient tout à fait (la compression en rongeait les coins) ; une baie en ogive garde sa forme."""
    marques, _ = nd.label(vitre)
    net = np.zeros_like(vitre)
    for i, zone in enumerate(nd.find_objects(marques), 1):
        ici = marques[zone] == i
        h, l = ici.shape
        # Bords du rectangle : là où au moins la moitié de la ligne est de la vitre.
        lignes, colonnes = np.nonzero(ici.mean(1) > 0.5)[0], np.nonzero(ici.mean(0) > 0.5)[0]
        if len(lignes) and len(colonnes):
            y0, y1, x0, x1 = lignes[0], lignes[-1] + 1, colonnes[0], colonnes[-1] + 1
            commun = ici[y0:y1, x0:x1].sum()
            if commun > 0.9 * ((y1 - y0) * (x1 - x0) + ici.sum() - commun):
                net[zone][y0:y1, x0:x1] = True
                continue
        net[zone] |= ici
    return net


def fil_du_bois(bois, pieces, tri, uv_axes, clair):
    """Sens du fil (0 à 15) : le long de la pièce de bois, mesurée dans la façade."""
    pas = 4                                   # une valeur tous les 4 px (512 px)
    ys, xs = np.nonzero(bois[pas // 2::pas, pas // 2::pas])
    code = np.zeros((T // pas, T // pas), np.uint8)
    if len(ys) == 0:
        return code
    cy, cx = ys * pas + pas // 2, xs * pas + pas // 2
    t = tri[cy, cx]
    du, dv = uv_axes[0][t], uv_axes[1][t]     # px de l'image par mètre, le long de l'horizontale et du montant
    cordes = []
    for k in range(16):
        a = k * np.pi / 16
        d = np.cos(a) * du + np.sin(a) * dv   # px par mètre dans cette direction
        longueur = np.zeros(len(t))
        for sens in (1, -1):
            vivant = np.ones(len(t), bool)
            for m in np.arange(0.025, 1.0, 0.025):
                x = np.clip(np.round(cx + sens * d[:, 0] * m).astype(int), 0, T - 1)
                y = np.clip(np.round(cy + sens * d[:, 1] * m).astype(int), 0, T - 1)
                vivant &= pieces[y, x]
                longueur += vivant * 0.025
                if not vivant.any():
                    break
        cordes.append(longueur)
    cordes = np.array(cordes)
    # Le fil suit la plus longue corde (moyenne des sens presque aussi longs, en angle double) ; une grande surface (planches d'une porte, dessous
    # d'un toit) : fil montant.
    poids = np.clip(cordes / np.maximum(cordes.max(0), 0.02), 0, 1) ** 8
    angles = 2 * np.arange(16)[:, None] * np.pi / 16
    sens = np.round(np.arctan2((poids * np.sin(angles)).sum(0), (poids * np.cos(angles)).sum(0)) / 2 / np.pi * 16).astype(int) % 16
    # Une grande surface (porte, volet plein, dessous d'un toit) : le fil déjà peint dans la couleur cuite, celui où la clarté change le moins.
    varie = []
    for axe in uv_axes:
        change = np.zeros((T // pas, T // pas), np.float32)
        x = np.clip(np.round(cx + axe[t][:, 0] * 0.04).astype(int), 0, T - 1)
        y = np.clip(np.round(cy + axe[t][:, 1] * 0.04).astype(int), 0, T - 1)
        change[ys, xs] = np.abs(clair[y, x] - clair[cy, cx]).clip(0, 40)
        varie.append(nd.uniform_filter(change, 21)[ys, xs])
    grand = np.sort(cordes, 0)[:3].mean(0) > 0.5
    sens = np.where(grand, np.where(varie[0] < varie[1], 0, 8), sens)
    code[ys, xs] = sens
    # Vote des voisins (de proche en proche, sans moyenne d'angles).
    votes = np.stack([nd.uniform_filter(((code == k) & bois[pas // 2::pas, pas // 2::pas]).astype(np.float32), 9) for k in range(16)])
    vote = votes.argmax(0).astype(np.uint8)
    code = np.where(bois[pas // 2::pas, pas // 2::pas], vote, 0).astype(np.uint8)
    return code


def signee(dedans):
    d = nd.distance_transform_edt(dedans) - nd.distance_transform_edt(~dedans)
    d = np.where(d > 0, d - 0.5, d + 0.5)
    return nd.gaussian_filter(d.astype(np.float32), 0.9)   # les marches d'escalier des poutres obliques s'effacent


def reduire(a, pas):
    h = a.shape[0] // pas
    return a.reshape(h, pas, h, pas, *a.shape[2:]).mean((1, 3))


def empreinte(texte):
    h = 2166136261
    for c in texte:
        h = ((h ^ ord(c)) * 16777619) & 0xFFFFFFFF
    return h % 0x7FFFFFFF   # StyleRules.Variant(…, int.MaxValue), FacadeLooks.RankOf


def batiment(nom, donnees, couleur):
    livres = int(donnees["livres"])                                    # les faces ajoutées après coup (V3.26.4) reprennent une matière déjà dépliée
    donnees = {cle: donnees[cle][:livres] for cle in ("p", "uv", "n")}
    p, uv = donnees["p"], donnees["uv"]
    image = np.asarray(Image.open(couleur).convert("RGB"))[::-1]       # ligne 0 : v = 0
    assert image.shape[0] == T, nom
    tri, pos = tracer(p, uv, donnees["n"])
    unity, plate, droite, montant = reperes(p, donnees["n"])
    # Axes de la façade dans l'image (px par mètre) : inverse de la dérivée de la position par (u, v).
    e1, e2 = unity[:, 1] - unity[:, 0], unity[:, 2] - unity[:, 0]
    f1, f2 = (uv[:, 1] - uv[:, 0]) * T, (uv[:, 2] - uv[:, 0]) * T
    local = np.stack([np.stack([(e1 * droite).sum(1), (e2 * droite).sum(1)], -1), np.stack([(e1 * montant).sum(1), (e2 * montant).sum(1)], -1)], 1)  # [axe][arête]
    det = local[:, 0, 0] * local[:, 1, 1] - local[:, 0, 1] * local[:, 1, 0]
    det = np.where(np.abs(det) < 1e-9, 1e-9, det)
    inverse = np.stack([np.stack([local[:, 1, 1], -local[:, 0, 1]], -1), np.stack([-local[:, 1, 0], local[:, 0, 0]], -1)], 1) / det[:, None, None]    # [arête][axe]
    axe_u = f1 * inverse[:, 0, 0:1] + f2 * inverse[:, 1, 0:1]
    axe_v = f1 * inverse[:, 0, 1:2] + f2 * inverse[:, 1, 1:2]

    etendue = tri >= 0
    c = couleurs(image)
    vitre = c["vitre"] & etendue
    # Plombs et petits bois trop fins pour un bord (la boulangerie, aux vitres plus claires) : la vitre passe dessous, un canal à part les dessine.
    clarte = image.astype(np.float32).mean(-1)
    claires = (vitre & (clarte >= 48)).sum() > (vitre & (clarte < 48)).sum()
    entiere = nd.binary_closing(vitre, np.ones((3, 3)), iterations=2 if claires else 1) & etendue
    if claires:
        entiere |= ~nettoyer(~entiere, 90) & etendue               # les croisements des petits bois
    vitre = carreaux(nettoyer(nd.binary_opening(entiere, np.ones((3, 3))), 60)) & etendue
    fins = np.where(vitre, np.clip((np.abs(clarte - (60 if claires else 41)) - 7) / 14, 0, 1), 0)
    mineral = c["mineral"] & etendue
    # Moellons : ce qui s'écarte du mortier (gris clair, régulier) ; pierre de taille : du « mortier » trop large pour un joint.
    # Une pierre est plus sombre ou plus colorée que le mortier, jamais plus claire (plus clair : du crépi).
    clair, s = nd.uniform_filter(c["clair"], 3), nd.uniform_filter(c["s"], 3)
    crepi = mineral & (nd.uniform_filter(c["clair"], 7) > 171)
    moellon = nettoyer(nd.binary_opening(mineral & ~crepi & ((clair < 154) | (s > 0.17)), np.ones((3, 3))), 20)
    joint = mineral & ~moellon & ~crepi
    # Du « mortier » large de plus d'un demi-mètre, sans une pierre : un mur crépi.
    crepi |= joint & nd.binary_dilation(nd.binary_erosion(joint, np.ones((3, 3)), iterations=22), np.ones((3, 3)), iterations=24)
    joint &= ~crepi
    large = nd.binary_dilation(nd.binary_erosion(joint, np.ones((3, 3)), iterations=5), np.ones((3, 3)), iterations=5)
    taille = joint & large
    bois = nettoyer(c["bois"] & etendue, 24)
    tuile = c["tuile"] & etendue
    # Une pièce de bois isolée dans un toit (tuile sombre), une tuile isolée dans du bois : la matière qui l'entoure.
    part_tuile = nd.uniform_filter(tuile.astype(np.float32), 41) / np.maximum(nd.uniform_filter((tuile | bois).astype(np.float32), 41), 1e-3)
    tuile, bois = (tuile | bois) & (part_tuile > 0.45), (tuile | bois) & (part_tuile <= 0.45)
    # Une toiture monte et porte presque partout de la tuile ; un store rayé, une enseigne, une ardoise de boutique sont de simples objets.
    morceaux, nombre = nd.label(etendue)
    aire = np.maximum(np.bincount(morceaux.ravel(), minlength=nombre + 1), 1)
    toit = (np.bincount(morceaux.ravel(), tuile.ravel(), nombre + 1) > 0.6 * aire)[morceaux] & (np.abs(plate[tri][..., 1]) > 0.2)
    accessoire = tuile & ~toit
    tuile &= toit
    objet = (c["objet"] | accessoire) & etendue & ~tuile & ~bois & ~vitre
    fer = c["fer"] & etendue
    enduit = (c["enduit"] | crepi) & etendue & ~bois & ~tuile
    mineral &= ~enduit
    # Le pied d'un mur d'enduit est sali (plus sombre) : dans un morceau surtout enduit, tout le minéral est de l'enduit.
    aire_enduit = np.bincount(morceaux.ravel(), enduit.ravel(), nombre + 1)
    aire_mineral = np.bincount(morceaux.ravel(), mineral.ravel(), nombre + 1)
    aire_bois = np.bincount(morceaux.ravel(), bois.ravel(), nombre + 1)
    part = aire_enduit / np.maximum(aire_enduit + aire_mineral, 1)
    pans, combien_pans = nd.label(etendue & ~bois)
    petit = (np.bincount(pans.ravel()) < 40000)[pans]            # un panneau entre deux poutres, pas un mur de pierre
    sali = mineral & ((part > 0.45)[morceaux] | ((part > 0.12) & (aire_bois > 0.25 * aire))[morceaux] & petit)
    enduit |= sali
    moellon, taille, joint, mineral = moellon & ~sali, taille & ~sali, joint & ~sali, mineral & ~sali
    relief = np.where(bois, BOIS, np.where(moellon, MOELLON, np.where(tuile, TUILE, LISSE))).astype(np.uint8)
    leve = (bois | moellon | tuile | objet) & ~vitre
    # Ni grain ni trou d'épingle : un bord net ne sert qu'aux vraies pièces.
    leve = nettoyer(leve, 24)
    leve = (leve | ~nettoyer(~leve | ~etendue, 160)) & etendue & ~vitre   # une ferrure, une lettre peinte restent dans la planche
    # Une toile blanche (store, nappe) n'est pas de l'enduit : le détail n'est posé que sur un morceau de mur.
    toile = (np.bincount(morceaux.ravel(), accessoire.ravel(), nombre + 1) > 0.25 * aire)[morceaux]
    enduit &= ~toile
    creux = np.where(enduit, ENDUIT, np.where(taille, TAILLE, np.where(mineral, MORTIER, LISSE))).astype(np.uint8)
    # Hors des morceaux dépliés : le morceau le plus proche déborde (pas de faux bord aux coutures).
    voisin = nd.distance_transform_edt(~etendue, return_distances=False, return_indices=True)
    leve_plein = leve[tuple(voisin)]
    d_relief = signee(leve_plein)

    # Fenêtres : carreaux séparés par leurs croisillons réunis ; un même jour vu dans deux morceaux (mur, châssis en saillie) n'en fait qu'un.
    marques, combien = nd.label(nd.binary_dilation(vitre, np.ones((3, 3)), iterations=6))
    marques = np.where(vitre, marques, 0)
    fenetres = []
    for i in range(1, combien + 1):
        yy, xx = np.nonzero(marques == i)
        if len(yy) == 0:
            continue
        t = np.bincount(tri[yy, xx]).argmax()
        points = np.stack([-pos[yy, xx, 0], pos[yy, xx, 2], -pos[yy, xx, 1]], -1)
        u, v = points @ droite[t], points @ montant[t]
        fenetres.append(dict(marque=i, centre=points.mean(0), normale=plate[t], u=(u.min(), u.max()), v=(v.min(), v.max()), t=t, px=len(yy)))
    # La lanterne du modèle (TownModels.OwnLantern) : ses verres s'allument les premiers et s'éteignent les derniers. Tout autre petit morceau
    # sombre (l'ombre d'une poutre) n'est pas une vitre.
    lampe = LANTERNES.get(nom)
    for f in fenetres:
        f["lanterne"] = lampe is not None and np.linalg.norm(f["centre"] - np.array(lampe)) < 0.45
    fenetres = [f for f in fenetres if f["lanterne"] or min(f["u"][1] - f["u"][0], f["v"][1] - f["v"][0]) > 0.22]
    vitre &= np.isin(marques, [f["marque"] for f in fenetres])
    vitre_pleine = vitre[tuple(voisin)]
    d_vitre = signee(vitre_pleine)
    lanternes, fenetres = [f for f in fenetres if f["lanterne"]], [f for f in fenetres if not f["lanterne"]]
    groupes = []
    for f in sorted(fenetres, key=lambda f: (-f["px"], f["marque"])):
        for g in groupes:
            if np.linalg.norm(f["centre"] - g[0]["centre"]) < 0.75 and (f["normale"] * g[0]["normale"]).sum() > 0.7:
                g.append(f)
                break
        else:
            groupes.append([f])
    if nom == VITRINE:                                                 # les deux vitrines : une seule boutique, une seule « fenêtre », au milieu
        groupes.append([dict(vitrine=True, centre=np.array((0.0, (APPUI + LINTEAU) / 2, 2.9)))])
    # Rang stable : les groupes dans l'ordre de leur empreinte, étalés de 0 à 255.
    groupes.sort(key=lambda g: tuple(np.round(g[0]["centre"], 2)))
    ordre = sorted(range(len(groupes)), key=lambda i: (empreinte(nom + "/" + str(i)), i))
    rang = {}
    for place, i in enumerate(ordre):
        rang[i] = int(round((place + 0.5) / len(groupes) * 255))
    carte = np.zeros((T, T), np.uint8)
    semis = np.zeros((T, T), bool)
    lueur = np.zeros((T, T), np.float32)
    rang[len(groupes)] = 0
    for i, g in enumerate(groupes + ([lanternes] if lanternes else [])):
        for f in g:
            if "vitrine" in f:
                vitrine(pos, plate[tri], etendue, rang[i], carte, semis, lueur)
                continue
            ici = marques == f["marque"]
            carte[ici] = rang[i]
            semis |= ici
            yy, xx = np.nonzero(ici)
            marge = int(HALO * max(np.linalg.norm(axe_u[f["t"]]), np.linalg.norm(axe_v[f["t"]]))) + 8
            y0, y1, x0, x1 = max(yy.min() - marge, 0), min(yy.max() + marge, T), max(xx.min() - marge, 0), min(xx.max() + marge, T)
            zone = (slice(y0, y1), slice(x0, x1))
            points = np.stack([-pos[zone][..., 0], pos[zone][..., 2], -pos[zone][..., 1]], -1)
            u, v = points @ droite[f["t"]], points @ montant[f["t"]]
            (u0, u1), (v0, v1) = f["u"], f["v"]
            ru, rv = (u - (u0 + u1) / 2) / ((u1 - u0) / 2), (v - (v0 * 0.6 + v1 * 0.4)) / ((v1 - v0) / 2)
            coeur = 1 - 0.5 * np.clip((ru ** 2 + (rv * 0.85) ** 2) / 1.6, 0, 1)
            dehors = np.hypot(np.maximum(np.maximum(u0 - u, u - u1), 0), np.maximum(np.maximum(v0 - v, v - v1), 0))
            autour = 0.5 * np.clip(1 - dehors / HALO, 0, 1) ** 2
            champ = np.where(dehors > 0, autour, np.maximum(coeur, 0.5))
            meme = (morceaux[zone] == np.bincount(morceaux[yy, xx]).argmax()) & ((plate[tri[zone]] * f["normale"]).sum(-1) > 0.6)
            lueur[zone] = np.where(meme, np.maximum(lueur[zone], champ), lueur[zone])
    if semis.any():
        proche = nd.distance_transform_edt(~semis, return_distances=False, return_indices=True)
        carte = carte[tuple(proche)]
    lueur = lueur[tuple(voisin)]

    relief_plein = relief.copy()
    proche = nd.distance_transform_edt(~leve, return_distances=False, return_indices=True)
    relief_plein = relief[tuple(proche)]
    bas = etendue & ~leve & (enduit | mineral | fer | vitre)              # un grain retiré prend la matière qui l'entoure
    proche_bas = nd.distance_transform_edt(~bas, return_distances=False, return_indices=True)
    creux_plein = np.where(vitre_pleine, LISSE, creux[tuple(proche_bas)])
    # Les ferrures noires et les traits d'un volet ne coupent pas ses planches.
    fil = fil_du_bois(bois, nd.binary_closing(bois | fer, np.ones((3, 3)), iterations=3) & etendue, tri, (axe_u, axe_v), image.astype(np.float32).mean(-1))
    bois4 = bois[2::4, 2::4]
    if bois4.any():
        proche = nd.distance_transform_edt(~bois4, return_distances=False, return_indices=True)
        fil = fil[tuple(proche)]
    code = relief_plein[2::4, 2::4] + 4 * creux_plein[2::4, 2::4] + 16 * fil

    ecrire = lambda d: np.clip(0.5 + reduire(d, 2) / (2 * PORTEE), 0, 1)
    masque = np.stack([reduire(lueur, 2), ecrire(d_vitre), reduire(np.where(vitre_pleine, fins, 0), 2), ecrire(d_relief)], -1)
    masque = np.round(masque * 255).astype(np.uint8)
    # Une traverse ou une ogive loin de tout verre garde la lueur d'un mur : au-dessus de 0,5 sans vitre, c'est la marque de la vitrine (FacadeVitrine).
    masque[..., 0] = np.where(masque[..., 1] <= 26, np.minimum(masque[..., 0], 127), masque[..., 0])
    if nom == VITRINE:
        cases(masque, code)
    matieres = np.concatenate([code, carte[2::4, 2::4]], 0).astype(np.uint8)          # ligne 0 : v = 0
    return masque, matieres, len(groupes), dict(tri=tri, bois=bois, moellon=moellon, tuile=tuile, enduit=enduit, taille=taille, vitre=vitre, lanterne=len(lanternes),
                                               objet=objet, fer=fer, joint=joint, fil=fil, etendue=etendue, image=image)


def vitrine(pos, normale, etendue, rang, carte, semis, lueur):
    """La lumière qui déborde des deux baies sur leur cadre et leur mur (comme autour d'une vitre), et le rang de leurs cases."""
    for x0, x1 in BAIES:
        dehors = np.hypot(np.maximum(np.maximum(x0 - pos[..., 0], pos[..., 0] - x1), 0), np.maximum(np.maximum(APPUI - pos[..., 2], pos[..., 2] - LINTEAU), 0))
        autour = etendue & (dehors < HALO) & (pos[..., 1] < -2.6) & (normale[..., 2] > -0.5)
        lueur[autour] = np.maximum(lueur, 0.5 * np.clip(1 - dehors / HALO, 0, 1) ** 2)[autour]
        carte[autour] = rang
        semis |= autour
    u0, v0, u1, v1 = CASE
    carte[v0:v1, u0:u1] = rang
    semis[v0:v1, u0:u1] = True


def cases(masque, code):
    """Les cases de la vitrine : ni bord, ni vitre, ni détail ; éclairées, moins contre les murs de côté et au plancher."""
    for cle, force in [(None, 0.5)] + [(cle, {"flanc": 0.75, "plancher": 0.75}.get(cle, 1.0)) for cle in CASES]:
        u0, v0, u1, v1 = CASE if cle is None else CASES[cle]
        masque[v0 // 2:-(-v1 // 2), u0 // 2:-(-u1 // 2)] = (round(255 * force), 0, 0, 0)
    u0, v0, u1, v1 = (c // 4 for c in CASE)
    code[v0:v1, u0:u1] = LISSE + 4 * LISSE


def controle(chemin, nom, vus, masque, matieres):
    """Planche : couleur, matières en fausses couleurs, distance des reliefs, lueur."""
    teinte = np.zeros((T, T, 3), np.uint8)
    for cle, rvb in (("joint", (150, 150, 160)), ("taille", (110, 160, 220)), ("enduit", (245, 240, 200)), ("moellon", (70, 90, 150)), ("tuile", (220, 90, 50)),
                     ("bois", (130, 80, 30)), ("objet", (60, 200, 60)), ("fer", (255, 0, 255)), ("vitre", (255, 230, 0))):
        teinte[vus[cle]] = rvb
    cases = [vus["image"], teinte, np.repeat(np.repeat(masque[..., 3:4], 2, 0), 2, 1).repeat(3, -1), np.repeat(np.repeat(masque[..., 0:1], 2, 0), 2, 1).repeat(3, -1)]
    planche = Image.new("RGB", (2048, 2048))
    for i, a in enumerate(cases):
        planche.paste(Image.fromarray(a[::-1]).resize((1024, 1024), Image.LANCZOS), ((i % 2) * 1024, (i // 2) * 1024))
    planche.save(os.path.join(chemin, "controle_" + nom + ".jpg"), quality=86)


def main():
    source, travail, sortie = sys.argv[1:4]
    planches = sys.argv[4] if len(sys.argv) > 4 else None
    os.makedirs(sortie, exist_ok=True)
    comptes = {}
    for f in sorted(glob.glob(os.path.join(travail, "*.npz"))):
        nom = os.path.splitext(os.path.basename(f))[0]
        donnees = np.load(f)
        couleur = os.path.join(source, str(donnees["dossier"]), nom + "_couleur.jpg")
        masque, matieres, fenetres, vus = batiment(nom, donnees, couleur)
        comptes[nom] = fenetres
        Image.fromarray(masque[::-1], "RGBA").save(os.path.join(sortie, nom + "_masque.png"), optimize=True)
        Image.fromarray(matieres[::-1], "L").save(os.path.join(sortie, nom + "_matieres.png"), optimize=True)
        if planches:
            os.makedirs(planches, exist_ok=True)
            controle(planches, nom, vus, masque, matieres)
        print(nom, fenetres, "fenêtres, lanterne" if vus["lanterne"] else "fenêtres", {k: round(float(v[vus["etendue"]].mean()), 3) for k, v in vus.items() if k in ("bois", "moellon", "tuile", "enduit", "taille", "objet", "fer", "vitre")}, flush=True)
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "fenetres.json"), "w", encoding="utf-8") as sortie_json:
        json.dump(comptes, sortie_json, ensure_ascii=False, indent=1, sort_keys=True)
        sortie_json.write("\n")


if __name__ == "__main__":
    main()
