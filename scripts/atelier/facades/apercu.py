"""V3.26.3 : aperçu hors de Unity du shader « EdS/Facade », avant et après (numpy, Pillow).

    python3 apercu.py <unity/Assets/EdS/Modeles/Batiments> <images des façades> <dossier des vues> <image.jpg> <vue> <nuit 0|1> <réduction 0|1|2> [part allumée]

Le calcul des façades est celui de Facade.hlsl, ligne pour ligne (mêmes noms) ; la lumière, elle, est simple (soleil, ciel, ombres de Blender) : ce n'est pas
celle du jeu. `réduction` : textures cuites pleines (0), à la moitié (1) ou au quart (2, le PC de Damien). Image du haut : avant ; du bas : après.
"""
import glob
import os
import sys

import numpy as np
from PIL import Image

ECHELLE = 0.0078125
MORTIER, VERRE = np.array([0.380, 0.352, 0.306]), np.array([0.0185, 0.0222, 0.0262])


def sature(x):
    return np.clip(x, 0, 1)


def lineaire(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def ecran(x):
    x = np.maximum(x, 0)
    x = sature(x * (2.51 * x + 0.03) / (x * (2.43 * x + 0.59) + 0.14))
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - 0.055)


class Texture:
    """Une image et ses réductions, lue comme par la carte graphique (ligne 0 : v = 0)."""

    def __init__(self, image, saut=0):
        self.niveaux = [image.astype(np.float32)]
        while self.niveaux[-1].shape[0] > 1:
            a = self.niveaux[-1]
            self.niveaux.append((a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4)
        self.niveaux = self.niveaux[saut:]

    def _lire(self, n, uv):
        a = self.niveaux[n]
        c = a.shape[0]
        x, y = uv[..., 0] * c - 0.5, uv[..., 1] * c - 0.5
        x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
        fx, fy = (x - x0)[..., None], (y - y0)[..., None]
        x1, y1, x0, y0 = (x0 + 1) % c, (y0 + 1) % c, x0 % c, y0 % c
        return (a[y0, x0] * (1 - fx) + a[y0, x1] * fx) * (1 - fy) + (a[y1, x0] * (1 - fx) + a[y1, x1] * fx) * fy

    def lire(self, uv, dx=None, dy=None):
        if dx is None:
            return self._lire(0, uv)
        c = self.niveaux[0].shape[0]
        taille = np.sqrt(np.maximum((dx ** 2).sum(-1), (dy ** 2).sum(-1))) * c
        niveau = np.clip(np.log2(np.maximum(taille, 1e-9)), 0, len(self.niveaux) - 1)
        bas = np.floor(niveau).astype(int)
        sortie = np.zeros(uv.shape[:-1] + (self.niveaux[0].shape[2],), np.float32)
        for n in range(bas.max() + 1):
            ici = bas == n
            if ici.any():
                f = (niveau[ici] - n)[..., None]
                sortie[ici] = self._lire(n, uv[ici]) * (1 - f) + self._lire(min(n + 1, len(self.niveaux) - 1), uv[ici]) * f
        return sortie


def ddx(a):
    """Comme la carte graphique : une dérivée par carré de deux pixels sur deux."""
    d = np.zeros_like(a)
    e = a[:, 1::2] - a[:, 0::2]
    d[:, 0::2], d[:, 1::2] = e, e
    return d


def ddy(a):
    d = np.zeros_like(a)
    e = a[1::2] - a[0::2]
    d[0::2], d[1::2] = e, e
    return d


def norme(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)


def points(a, b):
    return (a * b).sum(-1)


def charger(source, images, modele, reduction):
    dossier = glob.glob(os.path.join(source, "*", modele + "_couleur.jpg"))[0][:-len("_couleur.jpg")]
    lire = lambda f, mode: np.asarray(Image.open(f).convert(mode))[::-1].astype(np.float32) / 255
    couleur = Texture(lineaire(lire(dossier + "_couleur.jpg", "RGB")), reduction)
    relief = Texture(lire(dossier + "_normale.png", "RGB"), reduction)
    masque = Texture(lire(os.path.join(images, modele + "_masque.png"), "RGBA"))
    matieres = np.asarray(Image.open(os.path.join(images, modele + "_matieres.png")))[::-1]
    detail = Texture(lire(os.path.join(images, "facade_detail.png"), "RGBA"))
    return couleur, relief, masque, matieres, detail


def facade(v, t, nuit, part, plancher=0.0, detail_voulu=1.0, net=1.0, debut=8.0, fin=25.0, reduction=0):
    couleur, relief, masque_t, matieres, detail_t = t
    uv = v["uv"].astype(np.float64)
    # Repère d'Unity : x opposé, y en haut, z vers la façade.
    unity = lambda a: np.stack([-a[..., 0], a[..., 2], -a[..., 1]], -1).astype(np.float64)
    lieu, normale, oeil = unity(v["position"]), norme(unity(v["normale"])), unity(v["oeil"])
    uvx, uvy = ddx(uv), ddy(uv)
    masque = masque_t.lire(uv, uvx, uvy)
    g = masque[..., 1]
    bord = np.maximum(np.abs(ddx(g)) + np.abs(ddy(g)), 0.02)
    vitre = sature((g - 0.5) / bord + 0.5) * (1 - masque[..., 2])
    loin = np.linalg.norm(lieu - oeil, axis=-1)
    pres = sature((fin - loin) / (fin - debut))
    pres = pres * pres * (3 - 2 * pres)
    force = pres * detail_voulu
    flou = 1.25 * 2 ** reduction / 2048
    lieuX, lieuY = ddx(lieu), ddy(lieu)

    # FacadeNet
    ici = masque_t.lire(uv)[..., 3]
    pas = 1 / 1024
    pente = np.stack([masque_t.lire(uv + [pas, 0])[..., 3] - ici, masque_t.lire(uv + [0, pas])[..., 3] - ici], -1)
    raide = np.linalg.norm(pente, axis=-1)
    pente = np.where((raide > 0.004)[..., None], pente / np.maximum(raide, 1e-9)[..., None], 0)
    pixel = np.maximum(np.linalg.norm(uvx, axis=-1), np.linalg.norm(uvy, axis=-1))
    d = (ici - 0.5) * ECHELLE
    passage = np.clip(d / np.maximum(pixel, 1e-6), -1, 1)
    dedans = passage * 0.5 + 0.5
    proche = sature(1 - np.abs(d) / (0.5 * ECHELLE))
    vu = sature(1.4 - pixel * 1024)
    creux = proche * proche * (1 - dedans) * vu
    arete = sature(1 - np.abs(d) * 700) * dedans * vu
    ecart = passage * flou - d
    la = (masque_t.lire(uv + pente * ecart[..., None])[..., 3] - 0.5) * np.sign(passage)
    sur = sature(la * 14) * sature((raide - 0.02) * 25) * sature(2 - 1.5 * pixel / flou)
    sur = np.where((np.abs(d) < flou) & (raide > 0.02), sur, 0) * pres * net
    uvc = uv + pente * (ecart * sur)[..., None]
    ombre_x, ombre_y = creux * force, arete * force
    xi, yi = np.clip((uv * 511.999).astype(int), 0, 511)[..., 0], np.clip((uv * 511.999).astype(int), 0, 511)[..., 1]
    code = matieres[yi, xi].astype(int)

    # FacadeRepere, FacadeDetail
    plate = norme(np.cross(lieuY, lieuX))
    plate = np.where((points(plate, normale) < 0)[..., None], -plate, plate)
    haut = np.where((np.abs(plate[..., 1]) > 0.95)[..., None], [0, 0, 1.0], [0, 1.0, 0])
    droite = norme(np.cross(haut, plate))
    montant = np.cross(plate, droite)
    m_relief, m_creux, a = code & 3, (code >> 2) & 3, (code >> 4) * 0.19634954
    dessus = dedans > 0.5
    un = np.ones_like(a)
    m = np.zeros(a.shape + (4,))
    canal = np.zeros(a.shape + (4,))
    f = np.zeros(a.shape + (2,))

    def cas(ou, mm, k, ff):
        for i in range(4):
            m[..., i] = np.where(ou, mm[i] * un, m[..., i])
        canal[ou, k] = 1
        f[ou] = ff
    cas(dessus & (m_relief == 0), (np.cos(a) / 2.4, np.sin(a) / 2.4, -np.sin(a) / 0.6, np.cos(a) / 0.6), 0, (0.95, 0.0032))
    cas(dessus & (m_relief == 1), (1, 0, 0, 1), 2, (0.70, 0.0050))
    cas(dessus & (m_relief == 2), (0.625, 0, 0, 0.625), 3, (1.25, 0.0110))
    cas(~dessus & (m_creux == 0), (0.6667, 0, 0, 0.6667), 1, (0.42, 0.0030))
    cas(~dessus & (m_creux == 1), (1.3, 0, 0, 1.3), 1, (0.8, 0.0025))
    cas(~dessus & (m_creux == 2), (0.7, 0, 0, 0.7), 2, (0.45, 0.0030))
    projeter = lambda p: np.stack([m[..., 0] * points(p, droite) + m[..., 1] * points(p, montant), m[..., 2] * points(p, droite) + m[..., 3] * points(p, montant)], -1)
    h = (detail_t.lire(projeter(lieu), projeter(lieuX), projeter(lieuY)) * canal).sum(-1) - 0.5 * canal.sum(-1)
    grain = h * f[..., 0] * force * (1 - vitre)
    bosse = h * f[..., 1] * force * (1 - vitre)
    joint = np.where(m_creux == 1, (1 - dedans) * pres * sature(flou * 1024 - 0.6), 0)

    c = couleur.lire(uvc, uvx, uvy)
    albedo = c + (MORTIER - c) * joint[..., None]
    albedo = albedo * ((1 + 2 * grain) * (1 - 0.34 * ombre_x) * (1 + 0.10 * ombre_y))[..., None]
    k = (vitre * sature(pres + 0.4))[..., None]
    albedo = albedo * (1 - k) + VERRE * k

    # Relief cuit, dans un repère tiré des dérivées ; le détail le pousse (FacadeBosse).
    def cuite(pousse):
        n = relief.lire(uv, uvx, uvy) * 2 - 1
        if pousse:
            n[..., :2] -= pente * (ombre_y * 0.35)[..., None]
            n = n * (1 - vitre[..., None]) + np.array([0, 0, 1.0]) * vitre[..., None]
        det = uvx[..., 0] * uvy[..., 1] - uvx[..., 1] * uvy[..., 0]
        s = np.where(np.abs(det) < 1e-14, 1e-14, det)[..., None]
        tangente = norme((lieuX * uvy[..., 1:2] - lieuY * uvx[..., 1:2]) / s)
        bitangente = norme((lieuY * uvx[..., 0:1] - lieuX * uvy[..., 0:1]) / s)
        return norme(tangente * n[..., 0:1] + bitangente * n[..., 1:2] + normale * n[..., 2:3])

    def bosselee(n):
        hx, hy = np.clip(ddx(bosse), -0.004, 0.004)[..., None], np.clip(ddy(bosse), -0.004, 0.004)[..., None]
        r1, r2 = np.cross(lieuY, n), np.cross(n, lieuX)
        det = points(lieuX, r1)[..., None]
        return norme(np.maximum(np.abs(det), 1e-12) * n - np.sign(det) * (hx * r1 + hy * r2))

    vers = norme(unity(v["vers"]))

    def eclairer(albedo, n, verre, feu, occlusion):
        base = np.maximum(points(normale, vers), 0.05)
        s = v["soleil"] * np.clip(points(n, vers), 0, None) / base
        ciel = v["ciel"] * occlusion * (0.85 + 0.15 * n[..., 1])
        soleil_c, ciel_c = (np.array([1.5, 1.33, 1.08]), np.array([0.36, 0.43, 0.54])) if not nuit else (np.array([0.05, 0.065, 0.10]), np.array([0.028, 0.038, 0.062]))
        lumiere = s[..., None] * soleil_c + ciel[..., None] * ciel_c
        vue = norme(oeil - lieu)
        cos = sature(points(n, vue))
        r = 2 * points(n, vue)[..., None] * n - vue
        renvoi = ciel_c * (0.55 + 0.6 * sature(r[..., 1:2] + 0.2))
        f0 = np.array([0.04]) * (1 - verre[..., None]) * 0.15 + np.array([0.070, 0.078, 0.090]) * verre[..., None]
        miroir = f0 + (np.maximum(0.86 * verre[..., None], f0) - f0) * ((1 - cos) ** 4)[..., None]
        return albedo * lumiere + renvoi * miroir + feu

    avant = eclairer(couleur.lire(uv, uvx, uvy), cuite(False), np.zeros_like(vitre), 0, 1)
    feu = 0
    if nuit:
        rang = matieres[yi + 512, xi] / 255.0
        allumee = sature((max(part, plancher) - rang) * 40 + 0.5)
        teinte, forte = (rang * 7.31) % 1, (rang * 13.7) % 1
        lampe = np.array([1.0, 0.448, 0.107]) * 2.2
        feu = lampe * (np.array([1, 0.8, 0.6]) * (1 - teinte[..., None]) + np.array([1, 1.08, 1.35]) * teinte[..., None]) * (allumee * (0.65 + 0.55 * forte))[..., None]
        coeur = 0.30 + 0.95 * sature(masque[..., 0] * 2 - 1) ** 2
        vitrine = np.maximum(masque[..., 0] - 0.5, 0) * (masque[..., 1] <= 0.1) * 1.8      # FacadeVitrine
        feu = feu * ((vitre * coeur)[..., None] + ((1 - vitre) * (np.minimum(masque[..., 0], 0.5) * 0.9 + vitrine))[..., None] * albedo)
    apres = eclairer(albedo, bosselee(cuite(True)), vitre, feu, 1 - 0.35 * ombre_x)
    return avant, apres


def main():
    source, images, vues, sortie, vue, nuit, reduction = sys.argv[1:8]
    v = dict(np.load(os.path.join(vues, vue + ".npz")))
    t = charger(source, images, str(v["modele"]), int(reduction))
    nuit = nuit == "1"
    avant, apres = facade(v, t, nuit, float(sys.argv[8]) if len(sys.argv) > 8 else 0.7, reduction=int(reduction))
    ciel = np.array([0.42, 0.56, 0.78]) if not nuit else np.array([0.012, 0.018, 0.035])
    sol = ~v["vu"] | (np.abs(v["position"][..., 2]) < 1e-3)
    planche = []
    for a in (avant, apres):
        terre = np.array([0.20, 0.17, 0.12]) * ((v["soleil"][..., None] * (2.0 if not nuit else 0.05)) + v["ciel"][..., None] * (0.6 if not nuit else 0.04))
        a = np.where(sol[..., None], np.where(v["vu"][..., None], terre, ciel), a)
        planche.append(np.round(ecran(a) * 255).astype(np.uint8))
    Image.fromarray(np.concatenate(planche, 0)).save(sortie, quality=90)


if __name__ == "__main__":
    main()
