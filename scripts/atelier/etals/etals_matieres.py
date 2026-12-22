#!/usr/bin/env python3
"""Matières et pancartes des étals d'artisan (essai du 22 décembre 2026), dessinées par le code : aucun service, aucune image d'ailleurs.

    python3 scripts/atelier/etals/etals_matieres.py

- unity/Assets/EdS/Interface/Resources/EdsEtals/etals.jpg : une seule image de 2048 px pour les sept étals (bois veiné, toiles rayées, nappes
  brodées, pancartes peintes, croûtes, métaux, pierres, écailles…) : un étal entier se dessine avec une seule matière ;
- scripts/atelier/etals/cases.json : la place de chaque case (px, origine en haut à gauche) et sa taille en mètres. La même table est dans
  EdS.Runtime.StallAtlas (vérifié par un test).

Toujours la même image (graines fixes). Seule police : Cinzel (OFL, déjà dans le dépôt), pour « À LOUER » et l'ardoise.
"""
import json
import math
import os
import zlib

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZE = 2048
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
RES = os.path.join(ROOT, "unity", "Assets", "EdS", "Interface", "Resources")
OUT = os.path.join(RES, "EdsEtals", "etals.jpg")
FONT = os.path.join(RES, "EdsInterface", "CinzelDecorative-Bold.ttf")

TRADES = ["cuisine", "forge", "herboristerie", "bucheronnage", "taille_de_pierre", "peche", "minage"]
# Couleur de l'étoffe de chaque métier (celle des rayures d'avant, un peu réchauffée).
DYE = {
    "cuisine": (158, 52, 40), "forge": (70, 68, 74), "herboristerie": (66, 108, 58), "bucheronnage": (184, 124, 48),
    "taille_de_pierre": (62, 84, 132), "peche": (48, 112, 134), "minage": (142, 80, 48),
}
CANVAS = (212, 197, 162)


def muted(trade, k=0.22):
    """La teinture passée au soleil : un peu tirée vers le lin brun."""
    return tuple(c * (1 - k) + d * k for c, d in zip(DYE[trade], (128, 112, 92)))

CELLS = {}


def cell(name, x, y, w, h, mu=0.0, mv=0.0):
    CELLS[name] = {"x": x, "y": y, "w": w, "h": h, "mu": mu, "mv": mv}


for i, t in enumerate(TRADES + ["a_louer"]):
    cell("enseigne_" + t, 512 * (i % 2), 256 * (i // 2), 512, 256)
for i, t in enumerate(TRADES + ["nue"]):
    cell("toile_" + t, 1024 + 256 * (i % 2), 256 * (i // 2), 256, 256)
for i, t in enumerate(TRADES):
    cell("nappe_" + t, 1536 + 256 * (i % 2), 256 * (i // 2), 256, 256)
cell("ardoise", 1792, 768, 256, 128)
cell("ruban", 1792, 896, 256, 128)
cell("planches", 0, 1024, 512, 512, 1.2, 1.2)
cell("poutre", 512, 1024, 1024, 128, 2.6, 0.33)
cell("bois_sombre", 512, 1152, 1024, 128, 2.6, 0.33)
cell("bois_clair", 512, 1280, 512, 256, 1.0, 0.5)
cell("osier", 1024, 1280, 256, 256)
cell("moellon", 1280, 1280, 256, 256, 0.8, 0.8)
cell("dalle", 1536, 1024, 256, 256)
cell("boule", 1792, 1024, 256, 256)
cell("galette", 1536, 1280, 256, 256)
cell("tarte", 1792, 1280, 256, 256)

SMALL = {
    # nom : (couleur, bruit, genre)
    "croute": ((186, 122, 62), 0.30, "grain"), "seigle": ((112, 76, 48), 0.35, "farine"), "doree": ((214, 142, 54), 0.22, "grain"),
    "feuillete": ((222, 160, 78), 0.25, "feuilles"), "creme": ((244, 232, 204), 0.08, "grain"), "pomme": ((214, 122, 44), 0.25, "grain"),
    "cerise": ((156, 30, 34), 0.15, "grain"), "sucre": ((250, 246, 238), 0.05, "grain"),
    "fer": ((104, 108, 114), 0.28, "metal"), "fer_clair": ((168, 172, 178), 0.20, "metal"), "suie": ((52, 50, 52), 0.30, "metal"),
    "cuivre": ((190, 108, 68), 0.22, "metal"), "argent": ((206, 210, 216), 0.16, "metal"), "or": ((222, 176, 74), 0.18, "metal"),
    "laiton": ((184, 150, 76), 0.20, "metal"), "charbon": ((38, 36, 38), 0.45, "grain"),
    "pierre": ((168, 164, 154), 0.22, "grain"), "pierre_sombre": ((112, 110, 108), 0.25, "grain"), "cristal": ((176, 212, 232), 0.20, "facettes"),
    "eclat": ((120, 200, 214), 0.30, "facettes"), "minerai_fer": ((122, 98, 86), 0.40, "veines:166,84,48"), "minerai_cuivre": ((112, 106, 98), 0.35, "veines:70,150,120"),
    "minerai_argent": ((104, 104, 110), 0.35, "veines:214,218,226"), "minerai_or": ((110, 100, 90), 0.35, "veines:220,176,80"),
    "verre_rouge": ((176, 40, 44), 0.15, "verre"), "verre_vert": ((78, 134, 74), 0.15, "verre"), "verre_bleu": ((74, 112, 176), 0.15, "verre"),
    "verre_ambre": ((206, 122, 36), 0.15, "verre"), "verre_or": ((230, 190, 84), 0.15, "verre"), "verre_gris": ((170, 184, 182), 0.12, "verre"),
    "liege": ((150, 108, 70), 0.35, "grain"), "parchemin": ((226, 208, 164), 0.15, "grain"),
    "feuille": ((82, 124, 56), 0.35, "feuilles"), "sauge": ((132, 150, 116), 0.28, "feuilles"), "fleur": ((142, 104, 178), 0.30, "grain"),
    "herbe_seche": ((150, 140, 84), 0.35, "feuilles"), "corde": ((176, 148, 100), 0.30, "corde"), "cuir": ((112, 68, 42), 0.25, "grain"),
    "lin": ((206, 194, 166), 0.12, "toile"), "torchon": ((232, 226, 212), 0.10, "toile"),
    "glace": ((206, 226, 236), 0.12, "facettes"), "gardon": ((150, 164, 170), 0, "poisson:gardon"), "perche": ((126, 134, 74), 0, "poisson:perche"),
    "truite": ((140, 120, 82), 0, "poisson:truite"), "brochet": ((96, 116, 70), 0, "poisson:brochet"), "lotte": ((112, 90, 58), 0, "poisson:lotte"),
    "omble": ((92, 104, 112), 0, "poisson:omble"), "carpe": ((206, 146, 44), 0, "poisson:carpe"),
    "fume": ((150, 86, 40), 0, "poisson:fume"), "terre_cuite": ((172, 100, 66), 0.20, "grain"), "velours": ((60, 44, 92), 0.18, "toile"),
    "laine": ((158, 52, 40), 0.18, "toile"), "lanterne": ((255, 206, 122), 0.10, "verre"), "bois_bout": ((156, 112, 70), 0.20, "cernes"),
    "os": ((228, 218, 194), 0.12, "grain"), "rune": ((142, 144, 150), 0.20, "rune"), "noir": ((24, 22, 22), 0.10, "grain"),
    "farine": ((236, 226, 204), 0.10, "toile"), "peinture": ((236, 224, 192), 0.08, "grain"),
}
for i, n in enumerate(SMALL):
    cell(n, 128 * (i % 16), 1536 + 128 * (i // 16), 128, 128)


def rng(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def noise(r, w, h, cx, cy, octaves=4, gain=0.55):
    """Bruit de valeur lissé, w × h px, cx × cy mailles, entre 0 et 1."""
    total, weight, amount = np.zeros((h, w)), 0.0, 1.0
    for _ in range(octaves):
        g = r.random((int(cy) + 2, int(cx) + 2))
        u, v = np.linspace(0, cx - 1e-6, w), np.linspace(0, cy - 1e-6, h)
        i, j = u.astype(int), v.astype(int)
        fu, fv = u - i, v - j
        fu, fv = fu * fu * (3 - 2 * fu), (fv * fv * (3 - 2 * fv))[:, None]
        a = g[np.ix_(j, i)] * (1 - fu) + g[np.ix_(j, i + 1)] * fu
        b = g[np.ix_(j + 1, i)] * (1 - fu) + g[np.ix_(j + 1, i + 1)] * fu
        total += amount * (a * (1 - fv) + b * fv)
        weight += amount
        amount *= gain
        cx, cy = min(cx * 2, w), min(cy * 2, h)
    return total / weight


def tint(color, k):
    """Couleur × clarté k (tableau), avec les ombres un peu plus chaudes."""
    c = np.array(color, float)
    k = np.clip(k, 0, 2)[..., None]
    out = c * k
    out += (np.array([255, 244, 220]) - out) * np.clip(k - 1, 0, 1) * 0.35
    return np.clip(out, 0, 255)


def wood(name, w, h, color, planks=0, knots=3):
    """Bois veiné dans le sens de la largeur : fibres étirées, veines, nœuds ; planks > 0 : autant de planches jointes et clouées."""
    r = rng(name)
    x, y = np.meshgrid(np.arange(w) / w, np.arange(h) / h)
    warp = noise(r, w, h, 5, 4, 3) - 0.5
    rows = np.zeros((h, w))
    shade = np.ones((h, w))
    n = max(1, planks)
    for p in range(n):
        band = (y >= p / n) & (y < (p + 1) / n)
        yy = y * n - p
        ph = r.random() * 9
        veins = 0.5 + 0.5 * np.sin((yy + warp * 0.55) * (16 if planks else 22) + ph + 2.2 * np.sin(x * 3.1 + ph))
        for _ in range(knots if not planks else r.integers(0, 2)):
            kx, ky, kr = r.random(), 0.2 + 0.6 * r.random(), 0.05 + 0.05 * r.random()
            d = np.hypot((x - kx) * w / h * (1 if planks == 0 else n), (yy - ky)) / (kr * 3)
            veins = veins * (1 - np.exp(-d * d)) + (0.5 + 0.5 * np.sin(d * 14)) * np.exp(-d * d)
            veins -= 0.8 * np.exp(-(d * 2.4) ** 2)
        tone = 0.9 + 0.2 * r.random() if planks else 1.0
        rows[band], shade[band] = veins[band], tone
        if planks:
            edge = np.minimum(yy, 1 - yy)
            shade[band] *= (0.35 + 0.65 * np.clip(edge / 0.035, 0, 1))[band]
    fibre = noise(r, w, h, 10, h // 3, 2)
    stain = noise(r, w, h, 4, 3, 3)
    k = shade * (0.72 + 0.20 * rows + 0.26 * (fibre - 0.5) + 0.30 * (stain - 0.5) + 0.14)
    img = tint(color, k)
    if planks:
        im = Image.fromarray(img.astype(np.uint8))
        d = ImageDraw.Draw(im)
        for p in range(n):
            for nx in (0.04, 0.96):
                for q in (0.25, 0.75):
                    cx, cy = nx * w, (p + q) / n * h
                    d.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=(58, 50, 46))
                    d.ellipse([cx - 3, cy - 3, cx + 1, cy + 1], fill=(112, 104, 98))
        img = np.asarray(im).astype(float)
    return img


def weave(name, w, h, period=4):
    """Trame d'une toile : clarté autour de 1."""
    r = rng(name + "trame")
    x, y = np.meshgrid(np.arange(w), np.arange(h))
    thread = 0.05 * np.sin(2 * np.pi * x / period) * np.sin(2 * np.pi * y / period)
    return 1 + thread + 0.20 * (noise(r, w, h, 5, 5, 4) - 0.5) + 0.10 * (r.random((h, w)) - 0.5)


def awning(trade):
    """Toile de l'auvent : rayures de la couleur du métier sur toile écrue, coutures ; toile nue (rapiécée) pour un étal à louer."""
    w = h = 256
    img = np.tile(np.array(CANVAS, float), (h, w, 1))
    x = np.arange(w)
    if trade != "nue":
        stripes = ((x / w * 9).astype(int) % 2 == 0)
        img[:, stripes] = np.array(muted(trade), float)
        seam = np.abs((x / w * 9) - np.round(x / w * 9)) < 0.035
        img[:, seam] *= 0.80
    else:
        img *= 0.92
        img[60:130, 40:110] *= np.array([0.90, 0.88, 0.80])
        img[60:130, 40:42] *= 0.6; img[60:130, 108:110] *= 0.6; img[60:62, 40:110] *= 0.6; img[128:130, 40:110] *= 0.6
    k = weave("toile" + trade, w, h, 4)
    # La toile a pris la pluie : le bas (l'ourlet, en bas de la case) est un peu plus sombre.
    k *= (1.03 - 0.16 * np.linspace(0, 1, h) ** 3)[:, None]
    return np.clip(img * k[..., None], 0, 255)


def tablecloth(trade):
    """Nappe : étoffe du métier, bord brodé en bas de la case (le devant de l'étal)."""
    w = h = 256
    base = np.array(muted(trade), float) * 0.92 + 8
    im = Image.fromarray(np.tile(base, (h, w, 1)).astype(np.uint8))
    d = ImageDraw.Draw(im)
    cream, gold = (232, 216, 176), (206, 164, 84)
    d.rectangle([0, 232, w, 236], fill=gold)
    d.rectangle([0, 186, w, 189], fill=gold)
    for i in range(8):
        cx, cy = i * 32 + 16, 211
        d.polygon([(cx, cy - 15), (cx + 11, cy), (cx, cy + 15), (cx - 11, cy)], fill=cream)
        d.polygon([(cx, cy - 8), (cx + 6, cy), (cx, cy + 8), (cx - 6, cy)], fill=tuple(int(v) for v in base))
        d.ellipse([cx + 14, cy - 2, cx + 18, cy + 2], fill=gold)
    k = weave("nappe" + trade, w, h, 3)
    fold = 1 + 0.05 * np.sin(np.linspace(0, 14 * np.pi, w))[None, :]
    return np.clip(np.asarray(im).astype(float) * (k * fold)[..., None], 0, 255)


# --- Les pancartes -----------------------------------------------------------------------------------------------------------------------

OVER = 4
INK, SOFT = (44, 32, 26), (92, 70, 54)


def rot(points, a, cx=0.0, cy=0.0, dx=0.0, dy=0.0, k=1.0):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return [((x - cx) * k * c - (y - cy) * k * s + cx + dx, (x - cx) * k * s + (y - cy) * k * c + cy + dy) for x, y in points]


def arc(cx, cy, rx, ry, a0, a1, n=40):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def pictogram(d, trade):
    """Pictogramme du métier, en unités de la case (512 × 256), gros et simple : il se lit de loin. d : dessin déjà mis à l'échelle OVER."""
    def poly(pts, fill): d.polygon([(x * OVER, y * OVER) for x, y in pts], fill=fill)
    def line(pts, fill, width): d.line([(x * OVER, y * OVER) for x, y in pts], fill=fill, width=int(width * OVER), joint="curve")
    def dot(x, y, r, fill): d.ellipse([(x - r) * OVER, (y - r) * OVER, (x + r) * OVER, (y + r) * OVER], fill=fill)
    if trade == "cuisine":   # une miche fendue entre deux épis
        poly(arc(256, 146, 104, 66, 180, 360) + arc(256, 146, 104, 40, 0, 180), INK)
        poly(arc(256, 145, 96, 58, 180, 360) + arc(256, 145, 96, 33, 0, 180), (190, 112, 46))
        for k in (-52, 0, 52):
            poly(arc(256 + k, 126, 13, 34, 0, 360), INK)
            poly(arc(256 + k, 126, 9, 29, 0, 360), (244, 214, 150))
        for side in (-1, 1):
            x0 = 256 + side * 158
            line([(x0 - side * 26, 208), (x0, 150), (x0 + side * 4, 56)], INK, 7)
            for j in range(5):
                y = 64 + j * 22
                for s in (-1, 1):
                    poly(rot(arc(x0 + s * 13, y, 7, 15, 0, 360), s * 28, x0 + s * 13, y), (198, 142, 34))
                    line(rot(arc(x0 + s * 13, y, 7, 15, 0, 360), s * 28, x0 + s * 13, y), INK, 2)
    elif trade == "forge":   # l'enclume et le marteau
        poly([(140, 116), (352, 116), (352, 140), (312, 152), (300, 182), (330, 200), (330, 218), (182, 218), (182, 200), (212, 182), (204, 156), (164, 146), (112, 122), (112, 116)], INK)
        poly([(150, 122), (346, 122), (346, 132), (180, 132)], (138, 142, 150))
        h = rot([(190, 88), (384, 88), (384, 100), (190, 100)], -24, 286, 94)
        poly(h, (150, 92, 44)); line(h + h[:1], INK, 3)
        m = rot([(152, 66), (206, 66), (206, 122), (152, 122)], -24, 286, 94)
        poly(m, INK); poly(rot([(158, 72), (174, 72), (174, 116), (158, 116)], -24, 286, 94), (138, 142, 150))
        for a in (200, 235, 160):
            x, y = 256 + 0 + 96 * math.cos(math.radians(a)) - 60, 104 + 40 * math.sin(math.radians(a))
            dot(x, y, 5, (214, 104, 30))
    elif trade == "herboristerie":   # le mortier, son pilon et une feuille
        line([(300, 116), (352, 34)], INK, 24); line([(302, 112), (350, 38)], (196, 176, 140), 13); dot(353, 33, 14, INK); dot(353, 33, 8, (196, 176, 140))
        poly([(166, 112), (346, 112), (330, 184), (300, 204), (212, 204), (182, 184)], INK)
        poly([(178, 124), (334, 124), (321, 178), (296, 194), (216, 194), (191, 178)], (146, 146, 140))
        poly([(156, 100), (356, 100), (356, 122), (156, 122)], INK); poly([(204, 202), (308, 202), (322, 222), (190, 222)], INK)
        for a, k in ((-38, 1.0), (8, 0.86)):
            leaf = rot([(0, 0), (20, -30), (22, -62), (0, -98), (-22, -62), (-20, -30)], a, 0, 0, 226, 104, k)
            poly(leaf, INK)
            poly(rot([(0, -4), (13, -31), (15, -60), (0, -88), (-15, -60), (-13, -31)], a, 0, 0, 226, 104, k), (84, 138, 58))
            line(rot([(0, 0), (0, -84)], a, 0, 0, 226, 104, k), INK, 3)
    elif trade == "bucheronnage":   # la scie et le maillet croisés
        a = 24
        blade = [(120, 104), (392, 118), (392, 150), (120, 168)]
        poly(rot(blade, a, 256, 136), INK)
        poly(rot([(130, 112), (386, 125), (386, 140), (130, 158)], a, 256, 136), (176, 180, 186))
        for i in range(12):
            x = 140 + i * 20
            y = 167 - (x - 120) * 18 / 272
            poly(rot([(x, y - 2), (x + 20, y - 3), (x + 10, y + 13)], a, 256, 136), INK)
        poly(rot([(66, 92), (132, 92), (132, 180), (84, 180)], a, 256, 136), INK)
        poly(rot([(76, 101), (123, 101), (123, 171), (91, 171)], a, 256, 136), (186, 116, 52))
        poly(rot([(94, 118), (110, 118), (110, 154), (99, 154)], a, 256, 136), (236, 224, 192))
        h = rot([(150, 128), (350, 128), (350, 146), (150, 146)], -34, 256, 136)
        poly(h, (186, 116, 52)); line(h + h[:1], INK, 5)
        m = rot([(338, 92), (404, 84), (404, 190), (338, 182)], -34, 256, 136)
        poly(m, INK); poly(rot([(346, 101), (396, 94), (396, 180), (346, 173)], -34, 256, 136), (150, 92, 44))
    elif trade == "taille_de_pierre":   # la pierre taillée à facettes, et ses éclats
        out = [(166, 102), (206, 50), (306, 50), (346, 102), (256, 218)]
        poly(rot(out, 0, 256, 128, k=1.08), INK)
        f = [((176, 98), (209, 58), (226, 98)), ((209, 58), (256, 58), (226, 98)), ((256, 58), (286, 98), (226, 98)), ((256, 58), (303, 58), (286, 98)),
             ((303, 58), (336, 98), (286, 98)), ((176, 105), (226, 105), (252, 204)), ((229, 105), (283, 105), (256, 206)), ((286, 105), (336, 105), (260, 204))]
        for t, c in zip(f, [(112, 156, 206), (164, 202, 232), (212, 234, 246), (152, 192, 226), (88, 132, 188), (84, 128, 184), (150, 192, 228), (66, 104, 160)]):
            poly(t, c)
        for x, y, r in ((116, 84, 16), (398, 88, 18), (130, 172, 12), (384, 176, 12)):
            poly([(x, y - r * 1.7), (x + r * 0.45, y - r * 0.45), (x + r * 1.7, y), (x + r * 0.45, y + r * 0.45), (x, y + r * 1.7), (x - r * 0.45, y + r * 0.45),
                  (x - r * 1.7, y), (x - r * 0.45, y - r * 0.45)], INK)
    elif trade == "peche":   # le poisson
        poly(arc(240, 132, 122, 62, 0, 360) + [], INK)
        poly([(338, 132), (420, 70), (404, 132), (420, 196)], INK)
        poly([(196, 78), (262, 40), (292, 86)], INK)
        poly(arc(240, 132, 112, 52, 0, 360), (84, 146, 172)); poly(arc(240, 146, 104, 36, 0, 180), (214, 226, 224))
        poly([(346, 132), (406, 88), (394, 132), (406, 178)], (84, 146, 172)); poly([(214, 78), (258, 54), (278, 84)], (84, 146, 172))
        line(arc(182, 132, 26, 48, -70, 70), INK, 6)
        for cx in (226, 262, 298):
            for cy in (112, 138):
                line(arc(cx, cy, 13, 15, -75, 75), INK, 4)
        dot(156, 116, 12, INK); dot(156, 116, 8, (244, 236, 212)); dot(154, 116, 4.5, INK)
    elif trade == "minage":   # le pic du mineur et son minerai
        a = 38
        h = rot([(246, 44), (268, 44), (268, 232), (246, 232)], a, 256, 132, -26, 0)
        poly(h, (164, 100, 48)); line(h + h[:1], INK, 6)
        head = arc(257, 150, 150, 104, 214, 326) + arc(257, 176, 138, 92, 322, 218)
        poly(rot(head, a, 256, 132, -26, 0), INK)
        inner = arc(257, 150, 141, 96, 219, 321) + arc(257, 172, 134, 92, 317, 223)
        poly(rot(inner, a, 256, 132, -26, 0), (158, 162, 170))
        poly(rot([(236, 42), (278, 42), (278, 90), (236, 90)], a, 256, 132, -26, 0), INK)
        poly([(276, 222), (292, 172), (330, 146), (376, 156), (408, 188), (420, 222)], INK)
        poly([(287, 214), (300, 178), (332, 156), (372, 165), (400, 193), (408, 214)], (138, 112, 98))
        for x, y in ((318, 194), (350, 176), (378, 200)):
            poly([(x - 14, y), (x, y - 12), (x + 14, y), (x, y + 12)], INK)
            poly([(x - 9, y), (x, y - 8), (x + 9, y), (x, y + 8)], (226, 176, 74))


def sign(trade):
    """Pancarte : planche peinte en crème, cadre de la couleur du métier, pictogramme ; peinture un peu usée, le bois paraît aux bords."""
    w, h = 512, 256
    big = Image.new("RGB", (w * OVER, h * OVER), (236, 222, 184))
    d = ImageDraw.Draw(big)
    dye = DYE.get(trade, (112, 84, 56))
    for a, b, c in ((0, 0, tuple(int(v * 0.55) for v in dye)), (8, 8, dye), (24, 24, (206, 170, 96)), (29, 29, (240, 228, 194))):
        d.rounded_rectangle([a * OVER, b * OVER, (w - a) * OVER, (h - b) * OVER], radius=int(18 * OVER), fill=c)
    if trade == "a_louer":
        f = ImageFont.truetype(FONT, 84 * OVER)
        d.text((w / 2 * OVER, h / 2 * OVER), "À LOUER", font=f, fill=INK, anchor="mm")
        for y in (62, 196):
            d.line([(150 * OVER, y * OVER), (362 * OVER, y * OVER)], fill=SOFT, width=3 * OVER)
            d.polygon([(256 * OVER, (y - 8) * OVER), (268 * OVER, y * OVER), (256 * OVER, (y + 8) * OVER), (244 * OVER, y * OVER)], fill=SOFT)
    else:
        pictogram(d, trade)
    img = np.asarray(big.resize((w, h), Image.LANCZOS)).astype(float)
    r = rng("enseigne" + trade)
    board = wood("planche" + trade, w, h, (150, 104, 62), 3, 0)
    x, y = np.meshgrid(np.arange(w), np.arange(h))
    edge = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y))
    worn = noise(r, w, h, 40, 14, 3) + 0.30 * np.exp(-edge / 9.0)
    gone = np.clip((worn - 0.80) / 0.08, 0, 1)[..., None] * 0.85
    k = 1 + 0.12 * (noise(r, w, h, 6, 4, 4) - 0.5) + 0.05 * (noise(r, w, h, 4, 120, 1) - 0.5)
    for q in (1 / 3, 2 / 3):   # les joints des trois planches se devinent sous la peinture
        k *= 1 - 0.18 * np.exp(-((y / h - q) * h / 1.3) ** 2)
    return np.clip(img * k[..., None] * (1 - gone) + board * gone, 0, 255)


def slate():
    w, h = 256, 128
    big = Image.new("RGB", (w * OVER, h * OVER), (118, 82, 50))
    d = ImageDraw.Draw(big)
    d.rectangle([9 * OVER, 9 * OVER, (w - 9) * OVER, (h - 9) * OVER], fill=(54, 58, 62))
    for text, y, s in (("Rien", 42, 40), ("à vendre", 84, 38)):
        d.text((w / 2 * OVER, y * OVER), text, font=ImageFont.truetype(FONT, s * OVER), fill=(232, 232, 224), anchor="mm")
    img = np.asarray(big.resize((w, h), Image.LANCZOS)).astype(float)
    r = rng("ardoise")
    return np.clip(img * (1 + 0.22 * (noise(r, w, h, 10, 6, 4) - 0.5))[..., None] + 10 * (noise(r, w, h, 5, 4, 3) - 0.4)[..., None], 0, 255)


def ribbon():
    """Ruban du maître artisan : rouge profond bordé d'or."""
    w, h = 256, 128
    img = np.tile(np.array((150, 34, 40), float), (h, w, 1))
    y = np.arange(h)
    img[(y < 18) | (y >= h - 18)] = (218, 172, 76)
    return np.clip(img * (weave("ruban", w, h, 3) * (1 + 0.08 * np.sin(np.linspace(0, 10 * np.pi, w)))[None, :])[..., None], 0, 255)


# --- Les petites matières -----------------------------------------------------------------------------------------------------------------

def fish(kind, color):
    """Poisson : u de la tête (0) à la queue (1), v du ventre (bas de la case) au dos (haut). Œil, ouïe, écailles et dessin de l'espèce."""
    n = 128
    r = rng("poisson" + kind)
    x, y = np.meshgrid(np.arange(n) / n, 1 - np.arange(n) / n)   # y = 1 au dos
    c = np.array(color, float)
    belly = {"perche": (232, 220, 168), "truite": (236, 214, 170), "brochet": (226, 222, 178), "lotte": (206, 186, 142), "omble": (222, 122, 70),
             "carpe": (246, 214, 132), "fume": (196, 128, 62)}.get(kind, (236, 238, 236))
    t = np.clip((y - 0.10) / 0.46, 0, 1)[..., None]
    img = np.array(belly, float) * 0.84 * (1 - t) + c * 0.92 * t
    img *= (1.08 - 0.42 * np.clip((y - 0.62) / 0.38, 0, 1))[..., None]
    scale = 0.5 + 0.5 * np.cos(2 * np.pi * (x * 26 + 0.5 * (np.floor(y * 22) % 2))) * np.cos(2 * np.pi * y * 11)
    img *= (0.94 + (0.14 if kind not in ("lotte", "fume") else 0.03) * scale)[..., None]
    if kind == "perche":
        for q in (0.30, 0.42, 0.54, 0.66, 0.78):
            img *= (1 - 0.55 * np.exp(-((x - q) / 0.022) ** 2) * np.clip((y - 0.30) / 0.25, 0, 1))[..., None]
    if kind in ("truite", "omble", "brochet"):
        spot = {"truite": (56, 38, 32), "omble": (232, 220, 206), "brochet": (206, 206, 138)}[kind]
        for _ in range(46):
            px, py, pr = 0.24 + 0.7 * r.random(), 0.42 + 0.5 * r.random(), 0.012 + 0.012 * r.random()
            m = np.exp(-(((x - px) ** 2 / (2.2 if kind == "brochet" else 1) + (y - py) ** 2) / pr ** 2))[..., None]
            img = img * (1 - m) + np.array(spot, float) * m
            if kind == "truite" and r.random() < 0.25:
                img = img * (1 - m) + np.array((196, 60, 40), float) * m
    if kind == "lotte":
        img *= (0.72 + 0.5 * noise(r, n, n, 9, 7, 3))[..., None]
    if kind == "fume":
        img *= (0.72 + 0.35 * (0.5 + 0.5 * np.sin(x * 60 + 3 * noise(r, n, n, 6, 6, 2))) + 0.15 * noise(r, n, n, 12, 12, 3))[..., None]
    gill = np.exp(-((np.hypot((x - 0.10) / 0.115, (y - 0.5) / 0.42) - 1) / 0.07) ** 2) * (x > 0.12)
    img *= (1 - 0.5 * gill)[..., None]
    e = np.hypot(x - 0.09, (y - 0.63) * 0.62)
    img[e < 0.034] = (226, 206, 130) if kind != "fume" else (90, 54, 30)
    img[e < 0.020] = (18, 16, 16)
    return np.clip(img, 0, 255)


def small(name):
    color, amount, kind = SMALL[name]
    n = 128
    if kind.startswith("poisson:"):
        return fish(kind.split(":")[1], color)
    r = rng(name)
    x, y = np.meshgrid(np.arange(n) / n, np.arange(n) / n)
    k = 1 + amount * 1.6 * (noise(r, n, n, 5, 5, 5) - 0.5)
    img = None
    if kind == "metal":
        k = 1 + amount * (noise(r, n, n, 3, 40, 2) - 0.5) + amount * (noise(r, n, n, 6, 6, 4) - 0.5) + 0.14 * np.sin(np.pi * y) - 0.05
    elif kind == "feuilles":
        k = 1 + amount * (np.sin((x + 0.3 * noise(r, n, n, 4, 4, 2)) * 60 + y * 8) * 0.35 + 1.4 * (noise(r, n, n, 8, 8, 3) - 0.5))
    elif kind == "facettes":
        pts = r.random((22, 2))
        dist = np.stack([np.hypot(x - a, y - b) for a, b in pts])
        order = np.sort(dist, axis=0)
        tone = r.random(22)[np.argmin(dist, axis=0)]
        k = 0.86 + amount * 1.6 * tone + 0.22 * np.exp(-((order[1] - order[0]) / 0.012) ** 2)
    elif kind == "verre":
        k = 0.82 + 0.35 * y + 0.55 * np.exp(-((x - 0.28) / 0.05) ** 2) * (y < 0.75) + 0.25 * np.exp(-((x - 0.72) / 0.03) ** 2) + amount * (noise(r, n, n, 5, 5, 3) - 0.5)
    elif kind == "corde":
        k = 0.95 + 0.30 * np.sin((x * 8 + y * 8) * 2 * np.pi) + amount * (noise(r, n, n, 30, 30, 2) - 0.5)
    elif kind == "toile":
        k = weave(name, n, n, 4)
    elif kind == "farine":
        k = 1 + amount * (noise(r, n, n, 8, 8, 4) - 0.5)
        flour = np.clip((noise(r, n, n, 7, 7, 3) - 0.48) / 0.08, 0, 1)[..., None]
        img = tint(color, k) * (1 - 0.7 * flour) + np.array((222, 206, 178), float) * 0.7 * flour
    elif kind == "cernes":
        d = np.hypot(x - 0.47, y - 0.52)
        k = 0.95 + 0.20 * np.sin(d * 90 + 2 * noise(r, n, n, 4, 4, 2)) + amount * (noise(r, n, n, 12, 12, 3) - 0.5)
    elif kind.startswith("veines:"):
        vein = np.array([int(v) for v in kind.split(":")[1].split(",")], float)
        a = noise(r, n, n, 5, 5, 3)
        m = np.exp(-((a - 0.5) / 0.045) ** 2)[..., None]
        img = tint(color, k) * (1 - 0.9 * m) + vein * 0.9 * m
    elif kind == "rune":
        im = Image.fromarray(tint(color, k).astype(np.uint8))
        d = ImageDraw.Draw(im)
        for off, c in ((2, (206, 208, 214)), (0, (52, 96, 128))):
            for seg in ([(64, 26), (64, 102)], [(64, 40), (92, 58)], [(64, 62), (92, 80)], [(64, 84), (40, 66)]):
                d.line([(px + off, py + off) for px, py in seg], fill=c, width=8)
        img = np.asarray(im).astype(float)
    return np.clip(img if img is not None else tint(color, k), 0, 255)


def wicker():
    n = 256
    x, y = np.meshgrid(np.arange(n), np.arange(n))
    row = y // 16
    k = 0.70 + 0.34 * np.sin(np.pi * (y % 16) / 16) * (0.72 + 0.42 * np.cos(2 * np.pi * (x + 16 * (row % 2)) / 32))
    k += 0.22 * (noise(rng("osier"), n, n, 40, 16, 2) - 0.5)
    k[(x % 32 < 4) & (((x // 32) + row) % 2 == 0)] *= 0.72
    return tint((184, 132, 76), k + 0.06)


def rubble():
    n = 256
    r = rng("moellon")
    k = 1 + 0.35 * (noise(r, n, n, 8, 8, 5) - 0.5)
    y0 = 0
    for h in (60, 70, 58, 68):
        x0 = -int(r.integers(0, 40))
        while x0 < n:
            w = int(r.integers(64, 112))
            k[y0:y0 + h, max(0, x0):max(0, x0 + w)] *= 0.86 + 0.26 * r.random()
            k[y0:y0 + h, max(0, x0):max(0, x0 + 4)] *= 0.62
            x0 += w
        k[y0:y0 + 4] *= 0.62
        y0 += h
    return tint((172, 164, 148), k)


def slab():
    """Dalle gravée : un soleil levant dans un cercle, en creux."""
    n = 256
    r = rng("dalle")
    im = Image.fromarray(tint((166, 162, 152), 1 + 0.30 * (noise(r, n, n, 9, 9, 5) - 0.5)).astype(np.uint8))
    d = ImageDraw.Draw(im)
    for off, c in ((3, (208, 204, 194)), (0, (82, 78, 74))):
        d.rectangle([18 + off, 18 + off, 238 + off, 238 + off], outline=c, width=6)
        d.ellipse([52 + off, 52 + off, 204 + off, 204 + off], outline=c, width=6)
        d.arc([92 + off, 112 + off, 164 + off, 184 + off], 180, 360, fill=c, width=7)
        d.line([(62 + off, 148 + off), (194 + off, 148 + off)], fill=c, width=6)
        for a in range(200, 341, 28):
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            d.line([(128 + 46 * ca + off, 148 + 46 * sa + off), (128 + 66 * ca + off, 148 + 66 * sa + off)], fill=c, width=6)
        for q in (164, 178):
            d.line([(84 + off, q + off), (172 + off, q + off)], fill=c, width=4)
    return np.asarray(im).astype(float)


def bread_top():
    """Dessus d'une miche vue d'en haut : grigne en croix, farine."""
    n = 256
    r = rng("boule")
    x, y = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, n))
    d = np.hypot(x, y)
    img = tint((186, 116, 56), 1.08 - 0.32 * d ** 3 + 0.45 * (noise(r, n, n, 10, 10, 4) - 0.5))
    flour = np.clip((noise(r, n, n, 9, 9, 3) - 0.46) / 0.1, 0, 1) * (d < 0.8)
    img = img * (1 - 0.55 * flour[..., None]) + np.array((236, 218, 184), float) * 0.55 * flour[..., None]
    for a, b in ((x, y), (y, x)):
        cut = np.exp(-((a + 0.05 * np.sin(b * 5)) / 0.075) ** 2) * (np.abs(b) < 0.66)
        img = img * (1 - cut[..., None]) + np.array((240, 204, 138), float) * cut[..., None]
        lip = np.exp(-((np.abs(a) - 0.12) / 0.03) ** 2) * (np.abs(b) < 0.62)
        img *= (1 - 0.35 * lip)[..., None]
    return np.clip(img, 0, 255)


def pie_top(kind):
    """Dessus d'une galette (lanterne tracée au couteau) ou d'une tarte (quartiers de pommes caramélisées)."""
    n = 256
    r = rng(kind)
    x, y = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, n))
    d, a = np.hypot(x, y), np.arctan2(y, x)
    if kind == "galette":
        img = tint((218, 152, 62), 1.10 - 0.25 * d ** 4 + 0.35 * (noise(r, n, n, 9, 9, 4) - 0.5))
        rays = np.exp(-((np.abs(np.sin(a * 8 + 2.2 * d)) - 0.0) / 0.10) ** 2) * (d > 0.40) * (d < 0.90)
        img *= (1 - 0.40 * rays)[..., None]
        lantern = ((np.abs(x) < 0.17 + 0.03 * np.cos(y * 9)) & (np.abs(y) < 0.24)) | ((np.abs(x) < 0.07) & (y > -0.36) & (y < 0.30))
        rim = np.exp(-((d - 0.40) / 0.02) ** 2)
        img *= (1 - 0.45 * rim)[..., None]
        img[lantern] = img[lantern] * 0.35 + np.array((252, 224, 140)) * 0.65
    else:
        sector = np.cos(a * 11 + 3.0 * np.where(d < 0.5, -d, d))
        img = tint((216, 126, 40), 1.02 + 0.30 * sector - 0.25 * np.exp(-((d - 0.5) / 0.04) ** 2) + 0.25 * (noise(r, n, n, 8, 8, 4) - 0.5))
        crust = np.clip((d - 0.86) / 0.04, 0, 1)[..., None]
        img = img * (1 - crust) + tint((204, 140, 70), 1 + 0.2 * np.sin(a * 40)) * crust
    return np.clip(img, 0, 255)


def draw(name):
    c = CELLS[name]
    if name.startswith("enseigne_"): return sign(name[9:])
    if name.startswith("toile_"): return awning(name[6:])
    if name.startswith("nappe_"): return tablecloth(name[6:])
    if name == "ardoise": return slate()
    if name == "ruban": return ribbon()
    if name == "planches": return wood(name, c["w"], c["h"], (152, 114, 80), 5, 0)
    if name == "poutre": return wood(name, c["w"], c["h"], (122, 90, 62), 0, 4)
    if name == "bois_sombre": return wood(name, c["w"], c["h"], (92, 64, 44), 0, 4)
    if name == "bois_clair": return wood(name, c["w"], c["h"], (206, 164, 108), 0, 3)
    if name == "osier": return wicker()
    if name == "moellon": return rubble()
    if name == "dalle": return slab()
    if name == "boule": return bread_top()
    if name in ("galette", "tarte"): return pie_top(name)
    return small(name)


def main():
    atlas = np.zeros((SIZE, SIZE, 3), np.uint8)
    used = np.zeros((SIZE, SIZE), np.uint8)
    for name, c in CELLS.items():
        img = draw(name)
        assert img.shape == (c["h"], c["w"], 3), name
        s = np.s_[c["y"]:c["y"] + c["h"], c["x"]:c["x"] + c["w"]]
        assert not used[s].any(), name + " recouvre une autre case"
        used[s] = 1
        atlas[s] = img.astype(np.uint8)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    Image.fromarray(atlas).save(OUT, quality=93, subsampling=0, optimize=True)
    with open(os.path.join(HERE, "cases.json"), "w", encoding="utf-8", newline="\n") as f:
        f.write('{\n  "taille": %d,\n  "cases": {\n' % SIZE)
        f.write(",\n".join("    %s: %s" % (json.dumps(n), json.dumps([c["x"], c["y"], c["w"], c["h"], c["mu"], c["mv"]])) for n, c in CELLS.items()))
        f.write("\n  }\n}\n")
    print(OUT, os.path.getsize(OUT) // 1024, "Ko,", len(CELLS), "cases")


if __name__ == "__main__":
    main()
