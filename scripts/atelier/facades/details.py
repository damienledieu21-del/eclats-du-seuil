"""V3.26.3 : l'image de détail des façades (numpy et Pillow seulement : tout est dessiné par le calcul, rien n'est téléchargé ni généré par un service).

    python3 details.py <unity/Assets/EdS/Modeles/Resources/Facades> [planche.jpg]

facade_detail.png, 512 × 512, répétable, lue en linéaire ; un relief par canal, neutre (moyenne 0,5) : vue de loin, elle ne change rien.
  R  bois : fil le long de u (2,4 m), fentes et nœuds ; v couvre 0,6 m ;
  G  enduit et mortier : taloche, piqûres, faïençage ; 1,5 m ;
  B  pierre : taille à la broche, éclats, grain ; 1 m ;
  A  tuiles plates : 16 rangs de 10 cm, 10 tuiles de 16 cm, décalées d'une demi-tuile ; 1,6 m.
"""
import os
import sys

import numpy as np
from PIL import Image

N = 512


def bruit(graine, bas, haut, etire=(1.0, 1.0), pente=1.0):
    """Bruit répétable : hasard filtré par bande de fréquences (cycles par image) ; `etire` : étirement en u et en v."""
    hasard = np.random.default_rng(graine)
    f = np.fft.fft2(hasard.standard_normal((N, N)))
    fy, fx = np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N
    r = np.hypot(fx[None, :] * etire[0], fy[:, None] * etire[1])
    filtre = np.where(r > 0, np.exp(-(r / haut) ** 2) * (1 - np.exp(-(r / bas) ** 2)) / np.maximum(r, 1) ** pente, 0)
    a = np.fft.ifft2(f * filtre).real
    return (a - a.mean()) / a.std()


def doux(a, x0, x1):
    t = np.clip((a - x0) / (x1 - x0), 0, 1)
    return t * t * (3 - 2 * t)


def neutre(a, ecart):
    """Moyenne 0,5 et écart type voulu, sans écraser plus de quelques pixels."""
    a = (a - a.mean()) / a.std()
    a = np.clip(a, -3.2, 3.2)
    a = (a - a.mean()) / a.std() * ecart + 0.5
    for _ in range(4):
        a = np.clip(a, 0, 1)
        a += 0.5 - a.mean()
    return np.clip(a, 0, 1)


def bois():
    v, u = np.mgrid[0:N, 0:N] / N
    onde = bruit(1, 1, 5, (1.0, 1.0), 1.0) * 0.010                 # le fil ondule un peu
    fibres = np.zeros((N, N))
    for graine, bas, haut, force in ((2, 6, 40, 0.8), (3, 30, 120, 0.7), (4, 90, 240, 0.45)):
        f = bruit(graine, bas, haut, (22.0, 1.0), 0.3)
        ligne = (np.arange(N)[:, None] + np.round(onde * N).astype(int)) % N
        fibres += force * f[ligne, np.arange(N)[None, :]]
    # Fentes de séchage : longues, fines, sombres.
    fentes = np.zeros((N, N))
    hasard = np.random.default_rng(7)
    for _ in range(26):
        y0, x0, long_, prof = hasard.uniform(0, 1), hasard.uniform(0, 1), hasard.uniform(0.12, 0.45), hasard.uniform(0.5, 1)
        du = (u - x0 + 0.5) % 1 - 0.5
        dv = (v - y0 - onde * 1.2 + 0.5) % 1 - 0.5
        large = 0.0035 * np.clip(1 - (du / (long_ / 2)) ** 2, 0, 1)
        fentes = np.maximum(fentes, prof * np.exp(-(dv / np.maximum(large, 1e-4)) ** 2) * (np.abs(du) < long_ / 2))
    noeuds = np.zeros((N, N))
    for _ in range(4):
        y0, x0 = hasard.uniform(0, 1), hasard.uniform(0, 1)
        r = np.hypot(((u - x0 + 0.5) % 1 - 0.5) * 4 / 1.7, (v - y0 + 0.5) % 1 - 0.5) / 0.045
        noeuds -= np.exp(-r ** 2) * 1.6 + 0.8 * np.sin(np.clip(r, 0, 4) * 6) * np.exp(-(r / 1.8) ** 2)
    return neutre(fibres - 2.6 * fentes + noeuds, 0.17)


def enduit():
    taloche = bruit(11, 4, 20, (1.0, 1.0), 0.8) + 0.6 * bruit(12, 6, 40, (0.5, 1.6), 0.6)
    grain = bruit(13, 60, 220, pente=0.2)
    piqures = doux(bruit(14, 25, 70, pente=0.1), 2.1, 3.0)
    # Faïençage : lignes de passage par zéro d'un bruit lent, seulement par endroits.
    fissure = np.exp(-(bruit(15, 3, 16, pente=0.6) / 0.035) ** 2) * doux(bruit(16, 1, 4), 0.35, 1.2)
    return neutre(0.8 * taloche + 0.55 * grain - 3.2 * piqures - 2.4 * fissure, 0.13)


def pierre():
    bosses = bruit(21, 4, 22, pente=0.9)
    eclats = np.abs(bruit(22, 10, 60, pente=0.6)) * -1.0            # arêtes vives des éclats
    broche = bruit(23, 25, 90, (2.6, 0.7), 0.2)                      # coups obliques de l'outil
    broche = np.roll(broche, 0) * doux(bruit(24, 2, 7), -0.3, 0.9)
    grain = bruit(25, 90, 250, pente=0.1)
    creux = doux(bruit(26, 18, 60, pente=0.1), 1.9, 2.8)
    return neutre(0.8 * bosses + 0.9 * eclats + 0.5 * broche + 0.5 * grain - 1.3 * creux, 0.15)


def tuiles():
    y, x = np.mgrid[0:N, 0:N].astype(float)
    rang_h, large = N / 16, N / 10                                    # v monte vers le faîte : le bas de la tuile est le bord épais
    rang = np.floor(y / rang_h).astype(int)
    decale = np.where(rang % 2 == 0, 0.0, 0.5)
    colonne = np.floor(x / large + decale).astype(int) % 10
    fx, fy = (x / large + decale) % 1, (y / rang_h) % 1
    hasard = np.random.default_rng(31)
    ton, biais, saut = hasard.uniform(-1, 1, (16, 10)), hasard.uniform(-1, 1, (16, 10)), hasard.uniform(-0.05, 0.06, (16, 10))
    t = ton[rang, colonne]
    fy = fy - saut[rang, colonne] * 0.8 - 0.10 * (1 - (2 * fx - 1) ** 2) * -1 - 0.05   # bas un peu arrondi, jamais bien aligné
    ombre = 1 - doux(fy, -0.02, 0.16)                                # le trait d'ombre sous le rang du dessus... vu juste au-dessous de lui
    levre = doux(fy, 0.10, 0.18) * (1 - doux(fy, 0.18, 0.42))        # le nez de la tuile prend la lumière
    joint = np.exp(-((np.minimum(fx, 1 - fx)) / 0.035) ** 2)
    plan = biais[rang, colonne] * (fx - 0.5)
    a = 0.75 * t + 0.6 * plan - 3.0 * ombre + 1.0 * levre - 2.2 * joint + 0.35 * bruit(32, 40, 200, pente=0.2) + 0.35 * bruit(33, 6, 30)
    return neutre(a, 0.17)


def main():
    sortie = sys.argv[1]
    os.makedirs(sortie, exist_ok=True)
    canaux = [bois(), enduit(), pierre(), tuiles()]
    image = np.round(np.stack(canaux, -1) * 255).astype(np.uint8)
    Image.fromarray(image[::-1], "RGBA").save(os.path.join(sortie, "facade_detail.png"), optimize=True)   # ligne du bas : v = 0
    print("moyennes", [round(float(c.mean()), 3) for c in canaux], "écarts", [round(float(c.std()), 3) for c in canaux])
    if len(sys.argv) > 2:
        planche = Image.new("L", (2048, 1024))
        for i in range(4):
            c = Image.fromarray(image[::-1, :, i])
            planche.paste(c, (i * 512, 0))
            planche.paste(Image.fromarray(np.tile(image[::-1, :, i], (2, 2))).resize((512, 512), Image.LANCZOS), (i * 512, 512))
        planche.save(sys.argv[2], quality=90)


if __name__ == "__main__":
    main()
