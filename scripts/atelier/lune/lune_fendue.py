#!/usr/bin/env python3
"""Textures de la lune fendue (V3.24.7, correctifs du 21 décembre 2026), dessinées par le code : aucun service, aucune image d'ailleurs.

    python3 scripts/atelier/lune/lune_fendue.py                       # les trois textures du jeu
    python3 scripts/atelier/lune/lune_fendue.py --planche CAPTURE     # et la planche docs/cartes/lune_fendue.jpg

- lune_fendue.png : une pleine lune ronde et grise (mers, cratères, rayons, bord assombri), fendue de haut en bas par une fêlure fine et
  irrégulière ; les deux moitiés, à peine écartées, ont glissé l'une contre l'autre. Teintée par MoonView.
- lune_felure.png : la lumière de la fêlure (blanc, alpha), à la même échelle, posée par-dessus.
- lune_halo.png : le halo (blanc, alpha), posé derrière, HALO fois plus grand.

Toujours la même image (graine fixe). Les constantes DISC et HALO sont celles de EdS.Runtime.MoonDisc (vérifié par un test).
La planche compose les textures comme MoonView et StyleWorld (teintes de MoonLooks, en lumière linéaire) sur CAPTURE, un morceau de ciel de
nuit pris dans le jeu, lune du panorama comprise : c'est une image de synthèse, pas une capture de Unity.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

SIZE = 512          # côté des textures (px)
DISC = 0.80         # diamètre de la lune, en part du côté de la texture (le reste : marge de la fêlure et du lissage)
HALO = 4.0          # côté de l'image du halo, en diamètres de lune
OVER = 3            # suréchantillonnage
GAP = 0.020         # demi-écart entre les deux moitiés, en rayons de lune
SLIP = 0.022        # glissement des moitiés le long de la fêlure, en rayons
TILT = 13.0         # inclinaison de la fêlure (degrés)
SEED = 2112

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
OUT = os.path.join(ROOT, "unity", "Assets", "EdS", "Interface", "Resources", "EdsCiel")


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(rng, x, y, cells):
    """Bruit de valeur lissé sur une grille de cells × cells, x et y dans [-1.5, 1.5]."""
    grid = rng.random((cells + 2, cells + 2))
    u = np.clip((x + 1.5) / 3, 0, 0.9999) * cells
    v = np.clip((y + 1.5) / 3, 0, 0.9999) * cells
    i, j = u.astype(int), v.astype(int)
    fu, fv = u - i, v - j
    fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    a = grid[j, i] * (1 - fu) + grid[j, i + 1] * fu
    b = grid[j + 1, i] * (1 - fu) + grid[j + 1, i + 1] * fu
    return a * (1 - fv) + b * fv


def fractal(rng, x, y, cells, octaves):
    total, weight, amount = np.zeros_like(x), 0.0, 1.0
    for _ in range(octaves):
        total += amount * noise(rng, x, y, cells)
        weight += amount
        amount *= 0.55
        cells *= 2
    return total / weight


def surface(x, y):
    """Clarté (0 à 1) du sol de la lune en (x, y), rayon 1 : hautes terres claires, mers sombres, cratères et leurs rayons."""
    rng = np.random.default_rng(SEED)
    warp = 0.62 * (fractal(rng, x, y, 6, 5) - 0.5)
    warp2 = 0.62 * (fractal(rng, x, y, 6, 5) - 0.5)
    g = 0.86 + 0.16 * (fractal(rng, x, y, 14, 4) - 0.5)
    # Les mers : quelques grandes taches aux bords irréguliers, plutôt à gauche et en haut, comme sur une vraie pleine lune.
    seas = [(-0.38, 0.38, 0.33), (-0.02, 0.42, 0.21), (0.30, 0.26, 0.24), (0.47, 0.02, 0.19), (-0.58, 0.00, 0.28), (-0.30, -0.22, 0.23), (0.60, 0.34, 0.11)]
    sea = np.zeros_like(x)
    for cx, cy, r in seas:
        d = np.hypot(x + warp - cx, y + warp2 - cy)
        sea = np.maximum(sea, 1 - smooth(r * 0.55, r * 1.35, d))
    g -= sea * (0.25 + 0.20 * (fractal(rng, x, y, 9, 3) - 0.5))
    # Un grand cratère clair en bas et ses rayons.
    for cx, cy, r, rays in [(0.10, -0.62, 0.075, 1.0), (-0.52, 0.16, 0.045, 0.55), (0.42, -0.30, 0.04, 0.4)]:
        d, a = np.hypot(x - cx, y - cy), np.arctan2(y - cy, x - cx)
        ray = np.clip(np.sin(a * 7 + 1.3 * cx) * np.sin(a * 11 + 2.1) + 0.15, 0, 1) * np.exp(-d / (r * 6.5))
        g += rays * 0.20 * ray + rays * 0.14 * np.exp(-(d / (r * 1.7)) ** 2)
    # Des cratères de toutes tailles : fond sombre, bord éclairé en haut à gauche.
    for _ in range(190):
        r = 0.010 + 0.050 * rng.random() ** 4
        a, q = rng.random() * 2 * np.pi, np.sqrt(rng.random()) * 0.94
        cx, cy = q * np.cos(a), q * np.sin(a)
        dx, dy = (x - cx) / r, (y - cy) / r
        d = np.hypot(dx, dy)
        near = d < 2.0
        rim = np.exp(-((d - 1) / 0.22) ** 2) * (0.5 + 0.5 * (-dx + dy) / np.maximum(d, 1e-6) * 0.7)
        g = np.where(near, g - 0.06 * (1 - smooth(0.45, 1.0, d)) + 0.06 * rim, g)
    # Bord assombri : la boule se lit, sans devenir un croissant.
    limb = np.sqrt(np.clip(1 - x * x - y * y, 0, 1))
    return np.clip(g * (0.62 + 0.38 * limb ** 0.55), 0, 1)


def crack_line(y):
    """Abscisse de la fêlure à la hauteur y (rayon 1) : une ligne brisée irrégulière."""
    rng = np.random.default_rng(SEED + 7)
    line = np.zeros_like(y)
    for steps, amount in [(5, 0.085), (11, 0.05), (27, 0.024), (61, 0.010)]:
        knots = np.linspace(-1.3, 1.3, steps + 1)
        line += np.interp(y, knots, (rng.random(steps + 1) - 0.5) * 2 * amount)
    return line


def grid(n, span):
    a = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(a * span, -a * span)
    return x, y


def tilted(x, y):
    t = np.radians(TILT)
    return x * np.cos(t) + y * np.sin(t), -x * np.sin(t) + y * np.cos(t)


def untilted(x, y):
    t = np.radians(TILT)
    return x * np.cos(t) - y * np.sin(t), x * np.sin(t) + y * np.cos(t)


def branches():
    """Fissures fines qui partent de la fêlure : (hauteur de départ, sens, longueur, pente)."""
    return [(0.55, 1, 0.34, 0.5), (0.18, -1, 0.42, 0.35), (-0.22, 1, 0.46, -0.45), (-0.52, -1, 0.30, -0.6), (0.80, -1, 0.20, -0.2)]


def branch_field(x, y):
    """Lumière des fissures (0 à 1) dans le repère de la fêlure."""
    light = np.zeros_like(x)
    rng = np.random.default_rng(SEED + 13)
    for start, side, length, slope in branches():
        s = side * (x - crack_line(np.array([start]))[0])
        knots = np.linspace(0, length, 9)
        path = start + slope * knots + np.concatenate([[0], (rng.random(8) - 0.5) * 0.07])
        d = np.abs(y - np.interp(s, knots, path))
        fade = np.where((s > 0) & (s < length), 1 - np.clip(s, 0, length) / length, 0)
        light = np.maximum(light, fade * np.exp(-(d / (0.008 + 0.006 * fade)) ** 2))
    return light


def shrink(a):
    n = a.shape[0] // OVER
    return a.reshape(n, OVER, n, OVER, *a.shape[2:]).mean((1, 3))


def moon_texture():
    x, y = grid(SIZE * OVER, 1 / DISC)
    u, v = tilted(x, y)
    side = np.where(u < crack_line(v), -1.0, 1.0)
    # Chaque moitié s'écarte de GAP et glisse de SLIP : on relit la lune d'avant la cassure.
    u0, v0 = u - side * GAP, v - side * SLIP
    d = np.abs(u0 - crack_line(v0)) * np.where((u0 - crack_line(v0)) * side > 0, 1, -1)
    x0, y0 = untilted(u0, v0)
    inside = np.hypot(x0, y0) <= 1
    solid = inside & (d > 0)
    grey = surface(x0, y0)
    # La tranche des moitiés : assombrie au ras de la fêlure, et les fissures creusées.
    grey = grey * (1 - 0.45 * np.exp(-np.clip(d, 0, None) / 0.018)) * (1 - 0.55 * branch_field(u, v))
    gap = (np.hypot(x, y) < 0.985) & ~solid   # le vide entre les moitiés : opaque et noir (il cache la lune du panorama)
    alpha = (solid | gap).astype(float)
    value = np.where(solid, grey, 0.05)
    a = shrink(alpha)
    c = shrink(value * alpha) / np.maximum(a, 1e-6)
    c = np.where(a > 1e-3, c, 0.55)
    return np.dstack([c, c, c, a])


def crack_texture():
    x, y = grid(SIZE * OVER, 1 / DISC)
    u, v = tilted(x, y)
    d = np.abs(u - crack_line(v))
    r = np.hypot(x, y)
    width = GAP * (0.75 + 0.5 * noise(np.random.default_rng(SEED + 3), u, v, 9))
    core = np.exp(-(d / width) ** 2)
    glow = 0.30 * np.exp(-d / 0.055)
    light = np.maximum(core, glow) * (1 - smooth(0.90, 1.03, r))
    light = np.maximum(light, 0.62 * branch_field(u, v) * (1 - smooth(0.90, 1.0, r)))
    a = shrink(np.clip(light, 0, 1))
    return np.dstack([np.ones_like(a)] * 3 + [a])


def halo_texture():
    n = 256
    a = (np.arange(n) + 0.5) / n * 2 - 1
    x, y = np.meshgrid(a, -a)
    r = np.hypot(x, y) * HALO   # en rayons de lune : 1 au bord de la lune, HALO au bord de l'image
    light = 0.34 * np.exp(-np.clip(r - 1, 0, None) / 0.22) + 0.16 * np.exp(-np.clip(r - 1, 0, None) / 0.9)
    light *= 1 - smooth(HALO * 0.62, HALO * 0.98, r)
    light = np.where(r < 0.9, 0.5, light)
    return np.dstack([np.ones_like(light)] * 3 + [light])


def save(name, rgba):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".png")
    Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)
    print(name, os.path.getsize(path) // 1024, "Ko")


# ---- Planche ------------------------------------------------------------------------------------------------------------------------------

def to_linear(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


# Teintes de EdS.Runtime.MoonLooks (vérifiées par un test) : lune, fêlure, part de rouge, éclat.
STATES = [
    ("Nuit ordinaire (pleine lune)", (0.86, 0.90, 1.00), 0.0, 1.0),
    ("La veille de la Nuit Rouge", (1.00, 0.62, 0.58), 0.15, 1.0),
    ("La Nuit Rouge", (0.95, 0.16, 0.12), 1.0, 1.0),
]
SKY_TINT = (2.5, 0.8, 0.62)
CRACK_COLD, CRACK_RED = (0.75, 0.90, 1.0), (1.0, 0.55, 0.35)
MOON_DEGREES = 3.0   # rayon de la lune dans le ciel (MoonDisc.AngularRadius)


def scaled(rgba, size):
    pre = rgba.copy()
    pre[..., :3] *= pre[..., 3:]
    out = [np.asarray(Image.fromarray(pre[..., k].astype(np.float32), "F").resize((size, size), Image.LANCZOS)) for k in range(4)]
    a = np.clip(out[3], 0, 1)
    return np.dstack([np.clip(o / np.maximum(a, 1e-4), 0, 1) for o in out[:3]] + [a])


def lay(sky, rgba, centre, size, color, strength=1.0):
    size = int(round(size))
    s = scaled(rgba, size)
    x, y = int(round(centre[0] - size / 2)), int(round(centre[1] - size / 2))
    h, w = sky.shape[:2]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(w, x + size), min(h, y + size)
    part = s[y0 - y:y1 - y, x0 - x:x1 - x]
    a = part[..., 3:] * strength
    rgb = to_linear(part[..., :3]) * to_linear(color)
    sky[y0:y1, x0:x1] = sky[y0:y1, x0:x1] * (1 - a) + rgb * a


def compose(sky, centre, pixels_per_degree, state, textures):
    _, tint, red, glow = state
    moon, crack, halo = textures

    out = sky * (np.array(SKY_TINT) ** 2.2 * red + (1 - red))
    radius = MOON_DEGREES * pixels_per_degree
    side = 2 * radius / DISC
    lay(out, halo, centre, 2 * radius * HALO, tint, 0.8 * glow)
    lay(out, moon, centre, side, tint)
    warm = max(red, 0.4 if 0 < red < 1 else 0)
    lay(out, crack, centre, side, np.array(CRACK_COLD) * (1 - warm) + np.array(CRACK_RED) * warm, glow)
    return out


def sheet(capture, textures, path):
    image = Image.open(capture).convert("RGB")
    sky = np.asarray(image, float) / 255
    light = sky.sum(2)
    ys, xs = np.nonzero(light > light.max() * 0.97)
    centre = (xs.mean(), ys.mean())
    ppd = 8.2   # pixels par degré au milieu de la capture (411 px de haut pour un champ de 50°)
    linear = to_linear(sky)
    h, w = sky.shape[:2]
    zoom = 300
    font = ImageFont.truetype(os.path.join(ROOT, "unity", "Assets", "EdS", "Interface", "Resources", "EdsInterface", "BarlowCondensed-Bold.ttf"), 21)
    page = Image.new("RGB", (3 * w + 40, h + zoom + 74), (14, 14, 18))
    draw = ImageDraw.Draw(page)
    draw.text((10, 8), "Lune fendue : image de synthèse (textures du jeu posées sur un ciel pris dans Unity), pas une capture. "
              "En haut, à la taille du jeu ; en bas, de près.", fill=(200, 200, 205), font=font)
    for k, state in enumerate(STATES):
        x = 10 + k * (w + 10)
        out = compose(linear, centre, ppd, state, textures)
        page.paste(Image.fromarray((to_srgb(out) * 255 + 0.5).astype(np.uint8)), (x, 38))
        big = np.ones((zoom, w, 3)) * linear[: 40, : 40].mean((0, 1))
        out = compose(big, (w / 2, zoom / 2), zoom * 0.40 / MOON_DEGREES, state, textures)
        page.paste(Image.fromarray((to_srgb(out) * 255 + 0.5).astype(np.uint8)), (x, 38 + h + 10))
        draw.text((x + 8, 38 + h - 26), state[0], fill=(235, 235, 235), font=font)
        a = linear[: 60, : 120].mean((0, 1))
        b = a * (np.array(SKY_TINT) ** 2.2 * state[2] + (1 - state[2]))
        print(state[0], ": ciel dégagé", (to_srgb(a) * 255).round().astype(int), "->", (to_srgb(b) * 255).round().astype(int),
              "luminance ×%.2f" % (b @ [0.2126, 0.7152, 0.0722] / (a @ [0.2126, 0.7152, 0.0722])))
    page.save(path, quality=90)
    print(path, page.size, os.path.getsize(path) // 1024, "Ko")


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--planche", metavar="CAPTURE", help="morceau de ciel de nuit pris dans le jeu (la lune du panorama dedans)")
    args = parser.parse_args()
    textures = moon_texture(), crack_texture(), halo_texture()
    for name, rgba in zip(("lune_fendue", "lune_felure", "lune_halo"), textures):
        save(name, rgba)
    if args.planche:
        sheet(args.planche, textures, os.path.join(ROOT, "docs", "cartes", "lune_fendue.jpg"))


if __name__ == "__main__":
    main()
