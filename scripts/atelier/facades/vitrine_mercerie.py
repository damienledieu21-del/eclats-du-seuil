"""V3.26.4 : les cases de la vitrine de la mercerie, peintes dans un vide de sa couleur cuite (numpy, Pillow : ni service, ni téléchargement).

    python3 vitrine_mercerie.py <unity/Assets/EdS/Modeles/Batiments>

Le reste de l'image ne change pas à l'œil : mêmes tables de compression, écart mesuré et affiché. À lancer sur l'image livrée (chaque lancement recomprime).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ajouts import CASE, CASES, VITRINE  # noqa: E402

T, G = 2048, 6                        # côté de l'image ; finesse du dessin avant réduction
hasard = np.random.default_rng(3264)
TEINTES = [(146, 48, 44), (74, 101, 142), (196, 152, 62), (112, 134, 92), (206, 194, 164)]
BOIS = (92, 70, 50)


def planches(l, h, ton, largeur, debout):
    """Des planches au fil visible, joints sombres."""
    long, large = (h, l) if debout else (l, h)
    a = np.zeros((large, long, 3), np.float32)
    for d in range(0, large, largeur):
        n = min(largeur, large - d)
        fil = np.repeat(hasard.normal(0, 1, (n, max(long // 40, 2))), 40, 1)[:, :long]
        fil = np.pad(fil, ((0, 0), (0, long - fil.shape[1])), mode="edge")
        a[d:d + n] = np.array(ton) * (hasard.uniform(0.88, 1.12) * (1 + 0.05 * fil))[..., None]
        a[d:d + max(2, G // 2)] *= 0.45
    return Image.fromarray(np.clip(a.transpose(1, 0, 2) if debout else a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(G * 0.3))


def etoffe(l, h, ton, plis):
    """Une étoffe aux plis verticaux doux, avec un peu de trame."""
    x = np.linspace(0, plis * 2 * np.pi, l)
    ombre = 0.94 + 0.10 * np.sin(x) + 0.04 * np.sin(2.3 * x + 1)
    a = np.array(ton) * (ombre[None, :, None] * (1 + 0.02 * hasard.normal(0, 1, (h, l, 1))))
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def fond(l, h):
    """Lambris, et deux étagères chargées de piles d'étoffes pliées et de rouleaux vus par le bout."""
    image = planches(l, h, tuple(c * 0.72 for c in BOIS), l // 9, True)
    d = ImageDraw.Draw(image)
    for rang, haut in enumerate((0.06, 0.40)):
        y0, y1 = int(h * haut), int(h * (haut + 0.28))
        d.rectangle((0, y0, l, y1 + 1), fill=(34, 27, 21))
        x = int(l * 0.02)
        sorte = rang
        while x < l * 0.93:
            large = int(l * hasard.uniform(0.11, 0.15))
            ton = TEINTES[int(hasard.integers(5))]
            if sorte % 3 == 2:                                          # trois rouleaux empilés
                r = int((y1 - y0) * 0.21)
                for cx, cy in ((x + r, y1 - r), (x + 3 * r, y1 - r), (x + 2 * r, y1 - int(2.75 * r))):
                    t = TEINTES[int(hasard.integers(5))]
                    for k in range(4):
                        q = r * (1 - 0.24 * k)
                        d.ellipse((cx - q, cy - q, cx + q, cy + q), fill=tuple(int(c * (0.95 if k % 2 == 0 else 0.6)) for c in t))
                x += 4 * r + int(l * 0.015)
            else:                                                       # une pile de plis
                n = int(hasard.integers(3, 6))
                e = (y1 - y0) * 0.86 / 5
                for k in range(n):
                    t = TEINTES[int(hasard.integers(5))] if k else ton
                    b = y1 - k * e
                    d.rectangle((x, b - e, x + large, b), fill=tuple(int(c * 0.92) for c in t))
                    d.rectangle((x, b - e * 0.18, x + large, b), fill=tuple(int(c * 0.5) for c in t))
                x += large + int(l * 0.015)
            sorte += 1
        d.rectangle((0, y1, l, y1 + int(h * 0.035)), fill=tuple(int(c * 1.1) for c in BOIS))
    return image


def bout(l, h):
    image = Image.new("RGB", (l, h), tuple(int(c * 0.8) for c in TEINTES[4]))
    d = ImageDraw.Draw(image)
    c = l / 2
    points = [(c + c * 0.98 * t * np.cos(t * 5 * 2 * np.pi), c + c * 0.98 * t * np.sin(t * 5 * 2 * np.pi)) for t in np.linspace(0.12, 1, 400)]
    d.line(points, fill=(96, 84, 66), width=G)
    d.ellipse((c - c * 0.13, c - c * 0.13, c + c * 0.13, c + c * 0.13), fill=BOIS)
    return image


def main():
    chemin = os.path.join(sys.argv[1], "maison1", VITRINE + "_couleur.jpg")
    livree = Image.open(chemin)
    tables, avant = livree.quantization, np.asarray(livree.convert("RGB")).astype(int)
    assert avant.shape == (T, T, 3)
    image = Image.fromarray(avant.astype(np.uint8))

    def poser(case, dessin):
        u0, v0, u1, v1 = case
        image.paste(dessin.resize((u1 - u0, v1 - v0), Image.LANCZOS), (u0, T - v1))

    taille = lambda c: ((c[2] - c[0]) * G, (c[3] - c[1]) * G)
    poser(CASE, Image.new("RGB", taille(CASE), (48, 38, 29)))           # le tour des cases : du bois sombre, qui peut baver sans se voir
    poser(CASES["fond"], fond(*taille(CASES["fond"])))
    poser(CASES["flanc"], planches(*taille(CASES["flanc"]), tuple(c * 0.8 for c in BOIS), 12 * G, True))
    poser(CASES["plancher"], planches(*taille(CASES["plancher"]), tuple(c * 1.15 for c in BOIS), 12 * G, False))
    poser(CASES["bout"], bout(*taille(CASES["bout"])))
    poser(CASES["drap"], etoffe(*taille(CASES["drap"]), TEINTES[0], 5))
    for i, ton in enumerate(TEINTES):
        poser(CASES["tissu%d" % i], etoffe(*taille(CASES["tissu%d" % i]), ton, 3))
    image.save(chemin, "JPEG", qtables=tables, subsampling="4:2:0", optimize=True)
    ecart = np.abs(np.asarray(Image.open(chemin).convert("RGB")).astype(int) - avant).max(-1)
    dehors = np.ones((T, T), bool)
    dehors[T - CASE[3] - 16:T - CASE[1] + 16, CASE[0] - 16:CASE[2] + 16] = False
    print("vitrine peinte ; ailleurs, écart moyen %.3f, plus grand %d (sur 255)" % (ecart[dehors].mean(), ecart[dehors].max()))


if __name__ == "__main__":
    main()
