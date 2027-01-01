"""V3.28.0 : aperçu hors de Unity de l'enveloppe des dessous, avec les formules mêmes du shader (Dessous.hlsl, lu tel quel).

    dotnet run --project src/EdS.Cli -c Release -- apercu-dessous <scène>
    <blender python> -I scripts/atelier/dessous/maillages.py unity/Assets/EdS/Modeles/Resources <scène>/kit     (facultatif : les objets du kit)
    python3 -I scripts/atelier/dessous/apercu.py <scène> <sortie> [zones, séparées par des virgules] [largeur] [vues : jeu,lieux,plan]

OpenGL logiciel (moderngl, Mesa), numpy, Pillow. Les maillages, la lumière cuite, les images et la place de la caméra de jeu sont ceux que le jeu calcule. Ce
qui n'est pas du jeu : les objets du kit posés à la taille de leur obstacle (sinon des blocs gris), le héros (une silhouette), la courbe d'image recopiée de
SceneTones, ni halo ni occlusion d'écran.
"""
import json
import math
import pathlib
import re
import sys

import moderngl
import numpy as np
from PIL import Image

RACINE = pathlib.Path(__file__).resolve().parents[3]
JEU = RACINE / "unity" / "Assets" / "EdS" / "Game"
KITS = RACINE / "unity" / "Assets" / "EdS" / "Modeles" / "Resources"
EXPOSITION = 0.25 + 0.6 + 0.5     # StyleCatalog (dehors, pièces) et CaveLooks.Exposure
AMBIANCE, REMPLISSAGE, TEINTE = (0.15, 0.16, 0.19), 0.9, (0.72, 0.78, 0.9)     # CaveLooks
LANTERNE, LANTERNE_FORCE, LANTERNE_PORTEE, LANTERNE_HAUT = (1.0, 0.82, 0.6), 8.0, 16.0, 2.6
DESSOUS = (1.0, 1.0, 1.0, 2.3)               # _EdsDessous (DungeonSkin)
JOUR = (0.80, 0.88, 1.0, 1.0)                # _EdsDessousJour : plein jour
CHAMP = 50                                   # CameraRig.GameFov
FOND = (0.10, 0.10, 0.45, 0.05)              # _EdsDessousFond


def lin(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


HLSL = """#version 330
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define half float
#define half2 vec2
#define half3 vec3
#define half4 vec4
#define lerp mix
#define saturate(x) clamp(x, 0.0, 1.0)
#define TEXTURE2D_PARAM(n, s) sampler2D n
#define TEXTURE2D_ARGS(n, s) n
#define SAMPLE_TEXTURE2D_GRAD(t, s, u, x, y) textureGrad(t, u, x, y)
#define ddx dFdx
#define ddy dFdy
#define UNITY_BRANCH
uniform sampler2D _Paroi, _Sol, _Bois;
uniform vec4 _ParoiCreux, _ParoiPlein, _ParoiMarque, _SolCreux, _SolPlein, _SolMarque, _BoisCreux, _BoisPlein, _BoisMarque, _Fer, _Salissure, _Lueur, _Genre;
"""


def dessous():
    t = (JEU / "Dessous.hlsl").read_text(encoding="utf-8")
    t = re.sub(r"(\d+\.\d+)h\b", r"\1", t).replace("(half)", "")
    return re.sub(r"^float4 (_EdsDessous\w*);", r"uniform vec4 \1;", t, flags=re.M)


LUMIERES = """
uniform vec3 oeil, brume, ambiance, soleil, versSoleil, lanterneOu, lanterne; uniform vec2 brumeOu; uniform float portee;
vec3 voile(vec3 c, vec3 w) { return mix(c, brume, clamp((distance(w, oeil) - brumeOu.x) / (brumeOu.y - brumeOu.x), 0.0, 1.0)); }
float chute(float d2, float r) { float e = clamp(1.0 - d2 * d2 / (r * r * r * r), 0.0, 1.0); return e * e / max(d2, 0.01); }
vec3 fondSH(vec3 n) { return ambiance * (n.y > 0.0 ? mix(0.8, 1.0, n.y) : mix(0.8, 0.45, -n.y)); }
"""


def programme(gl):
    corps = dessous()
    return gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; in vec4 t; in vec4 c; in vec4 u0; in vec4 u1; in vec4 u2;
out vec3 w; out vec3 g; out vec4 s; out vec4 k; out vec4 a; out vec4 b; out vec4 e;
void main() { w = p; g = n; s = t; k = c; a = u0; b = u1; e = u2; gl_Position = vp * vec4(p, 1.0); }""", fragment_shader=HLSL + corps + LUMIERES + """
in vec3 w; in vec3 g; in vec4 s; in vec4 k; in vec4 a; in vec4 b; in vec4 e; out vec4 o;
void main() {
  vec3 geo = normalize(g), vue = normalize(oeil - w);
  DessousPoint p = DessousCalcul(w, geo, s, a, e, b.w, distance(w, oeil));
  vec3 c = DessousCuite(p, geo, vue, k.rgb, a.z, b.xyz, DessousVacille(w), 1.0);
  c += fondSH(p.normale) * p.couleur * (k.a * p.creux * _EdsDessousFond.x);
  c += DessousDirecte(p, vue, versSoleil, soleil * (_EdsDessousFond.y * k.a));
  vec3 v = lanterneOu - w; float d2 = dot(v, v);
  c += DessousDirecte(p, vue, normalize(v), lanterne * (chute(d2, portee) * (0.5 + 0.5 * k.a)));
  c += p.lueur;
  o = vec4(voile(c, w), 1.0);
}""")


def objets(gl):
    return gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; in vec2 uv; out vec3 w; out vec3 q; out vec2 u; void main() { w = p; q = n; u = uv; gl_Position = vp * vec4(p, 1.0); }""", fragment_shader="#version 330\n" + LUMIERES + """
in vec3 w; in vec3 q; in vec2 u; out vec4 o; uniform sampler2D image; uniform vec4 uni; uniform vec4 lampes[40]; uniform vec4 couleurs[40]; uniform int combien; uniform float eclat;
void main() { vec3 n = normalize(q); if (dot(n, oeil - w) < 0.0) n = -n; vec3 c = mix(pow(texture(image, u).rgb, vec3(2.2)), uni.rgb, uni.a), l = fondSH(n) + soleil * max(dot(n, versSoleil), 0.0);
  vec3 v = lanterneOu - w; l += lanterne * chute(dot(v, v), portee) * max(dot(n, normalize(v)), 0.0);
  for (int i = 0; i < combien; i++) { v = lampes[i].xyz - w; l += couleurs[i].rgb * chute(dot(v, v), couleurs[i].a) * max(dot(n, normalize(v)) * 0.8 + 0.2, 0.0) * 0.45; }
  o = vec4(voile(c * l + uni.rgb * eclat, w), 1.0); }""")


def vue_de(oeil, vers, champ, aspect):
    f = np.array(vers, float)
    f /= np.linalg.norm(f)
    s = np.cross([0, 1, 0], f)
    s /= np.linalg.norm(s)
    u = np.cross(f, s)
    v = np.eye(4)
    v[:3, :3] = [s, u, f]
    v[:3, 3] = -v[:3, :3] @ np.array(oeil, float)
    n, l, k = 0.1, 250.0, 1 / math.tan(math.radians(champ) / 2)
    p = np.zeros((4, 4))
    p[0, 0], p[1, 1], p[2, 2], p[2, 3], p[3, 2] = k / aspect, k, (l + n) / (l - n), -2 * l * n / (l - n), 1
    return p @ v


def tons(x):
    """Réglages d'image d'un dessous : exposition, contraste 15, saturation 12, courbe « Neutral » d'URP."""
    x = np.maximum(x, 0) * 2 ** EXPOSITION
    x = 0.18 * (np.maximum(x, 1e-6) / 0.18) ** 1.12
    gris = (x @ [0.2126, 0.7152, 0.0722])[..., None]
    x = np.maximum(gris + (x - gris) * 1.12, 0)
    A, B, C, D, E, F = 0.2, 0.29, 0.24, 0.272, 0.02, 0.3
    hable = lambda v: (v * (A * v + C * B) + D * E) / (v * (A * v + B) + D * F) - E / F
    blanc = 1 / hable(5.3)
    y = np.clip(hable(np.minimum(x * blanc, 60)) * blanc, 0, 1)
    return np.where(y <= 0.0031308, y * 12.92, 1.055 * np.maximum(y, 1e-9) ** (1 / 2.4) - 0.055)


def boite(x0, y0, z0, x1, y1, z1):
    q = []
    for face, n in [([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1)), ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 0, 1)),
                    ([(x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0)], (-1, 0, 0)), ([(x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0)], (1, 0, 0)),
                    ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0))]:
        for k in (0, 1, 2, 0, 2, 3):
            q.append([*face[k], *n, 0, 0])
    return np.array(q, np.float32)


def tour(x, z, anneaux, cotes=10):
    q = []
    for (y0, r0), (y1, r1) in zip(anneaux, anneaux[1:]):
        for i in range(cotes):
            a, b = 2 * math.pi * i / cotes, 2 * math.pi * (i + 1) / cotes
            c = [(x + math.cos(t) * r, y, z + math.sin(t) * r, math.cos(t), .2, math.sin(t), 0, 0) for t, r, y in ((a, r0, y0), (b, r0, y0), (b, r1, y1), (a, r1, y1))]
            q += [c[k] for k in (0, 1, 2, 0, 2, 3)]
    return np.array(q, np.float32)


class Scene:
    def __init__(self, dossier, nom, taille):
        self.d, self.taille = pathlib.Path(dossier), taille
        s = self.s = json.loads((self.d / f"{nom}.json").read_text())
        gl = self.gl = moderngl.create_context(standalone=True, backend="egl")
        gl.enable(moderngl.DEPTH_TEST)
        self.plein = gl.framebuffer(gl.renderbuffer(taille, 4, samples=4, dtype="f2"), gl.depth_renderbuffer(taille, samples=4))
        self.plat = gl.framebuffer(gl.renderbuffer(taille, 4, dtype="f2"))
        self.p, self.po = programme(gl), objets(gl)
        v = np.fromfile(self.d / f"{nom}.sommets", np.float32).reshape(-1, 26)
        i = np.fromfile(self.d / f"{nom}.indices", np.int32)
        self.enveloppe = self.objet(self.p, [("p", 3), ("n", 3), ("t", 4), ("c", 4), ("u0", 4), ("u1", 4), ("u2", 4)], v, i)
        self.images = [self.image(s[k]["image"], s[k]["cote"]) for k in ("paroi", "sol", "bois")]
        self.blanc = gl.texture((1, 1), 3, b"\xff\xff\xff")
        self.decor = []
        self.poser()

    def image(self, nom, cote):
        t = self.gl.texture((cote, cote), 4, (self.d / f"{nom}.rgba").read_bytes())
        t.build_mipmaps()
        t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        t.anisotropy = 6.0
        return t

    def objet(self, programme, colonnes, donnees, index=None):
        forme = " ".join(f"{k}f" if n in programme else f"{k * 4}x" for n, k in colonnes)
        return self.gl.vertex_array(programme, [(self.gl.buffer(np.ascontiguousarray(donnees, np.float32).tobytes()), forme, *[n for n, _ in colonnes if n in programme])],
                                    self.gl.buffer(np.ascontiguousarray(index, np.int32).tobytes()) if index is not None else None)

    def ajouter(self, v, uni=(.5, .5, .5, 1), image=None, eclat=0.0):
        self.decor.append((self.objet(self.po, [("p", 3), ("n", 3), ("uv", 2)], v), uni, image or self.blanc, eclat))

    def poser(self):
        for o in self.s["objets"]:
            x0, z0, x1, z1 = o["x0"], o["z0"], o["x1"], o["z1"]
            if o["eau"]:
                self.ajouter(boite(x0, -.05, z0, x1, -.03, z1), (.012, .028, .034, 1))
            f = self.d / "kit" / f"{(o['dossier'] or '').strip('/')}_{o['modele']}.npz"
            if o["modele"] and f.exists():
                m = np.load(f)
                p, n, uv = m["p"].astype(np.float64), m["n"].astype(np.float64), m["uv"]
                image = Image.open(KITS / o["dossier"] / f"{o['modele']}_couleur.jpg").convert("RGB").resize((512, 512))
                t = self.gl.texture((512, 512), 3, np.asarray(image)[::-1].tobytes())
                t.build_mipmaps()
                cases = [(x0, z0, x1, z1)]
                if o["tuile"]:
                    long, court = o["tuile"]
                    w, d = x1 - x0, z1 - z0
                    n_ = max(1, round(max(w, d) / long))
                    cases = [(x0 + w * i / n_, z0, x0 + w * (i + 1) / n_, z1) if w >= d else (x0, z0 + d * i / n_, x1, z0 + d * (i + 1) / n_) for i in range(n_)]
                for a0, b0, a1, b1 in cases:
                    lo, hi = p.min(0), p.max(0)
                    q, r = p.copy(), n.copy()
                    if (hi[0] - lo[0] > hi[2] - lo[2]) != (a1 - a0 > b1 - b0) and abs((hi[0] - lo[0]) - (hi[2] - lo[2])) > .05:
                        q, r = q[:, [2, 1, 0]] * [1, 1, -1], r[:, [2, 1, 0]] * [1, 1, -1]
                        lo, hi = q.min(0), q.max(0)
                    e = np.array([(a1 - a0) / (hi[0] - lo[0]), 0, (b1 - b0) / (hi[2] - lo[2])])
                    e[1] = o["hauteur"] / (hi[1] - lo[1]) if o["hauteur"] > 0 and not o["eau"] else max(e[0], e[2])
                    if o["eau"]:
                        e[1] = min(e[1], .45 / (hi[1] - lo[1]))
                    if "gouffre" in o["id"]:
                        continue
                    q = (q - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]) * e + [(a0 + a1) / 2, 0, (b0 + b1) / 2]
                    r /= e
                    r /= np.linalg.norm(r, axis=1, keepdims=True) + 1e-9
                    self.ajouter(np.concatenate([q, r, uv], 1), (1, 1, 1, 0), t)
            elif not o["eau"] and "gouffre" not in o["id"]:
                self.ajouter(boite(x0, 0, z0, x1, o["hauteur"] or 1, z1), (.16, .15, .14, 1))
        for l in self.s["lampes"]:
            if l["flamme"]:
                h = .11
                self.ajouter(tour(l["x"], l["z"], [(l["y"] - .02, .015), (l["y"] + .05, .05), (l["y"] + h, .035), (l["y"] + h * 2.2, .004)], 6), (*lin(l["couleur"]), 1), None, 6.0)

    def rendre(self, oeil, vers, champ, heros, jour=1.0):
        gl, s = self.gl, self.s
        vp = vue_de(oeil, vers, champ, self.taille[0] / self.taille[1])
        brume = lin(s["brume"])
        h = math.radians(70)
        versSoleil = (-math.cos(h) * math.sin(math.radians(35)), math.sin(h), -math.cos(h) * math.cos(math.radians(35)))
        lampes = [l for l in s["lampes"] if l["genre"] != "Day"][:40]
        g = {"vp": vp.astype(np.float32).T.tobytes(), "oeil": oeil, "brume": brume, "brumeOu": (s["brumeDe"], s["brumeA"]), "ambiance": lin(AMBIANCE) + lin(TEINTE) * REMPLISSAGE * 0.15, "soleil": lin(TEINTE) * REMPLISSAGE, "versSoleil": versSoleil,
             "lanterneOu": (heros[0], LANTERNE_HAUT, heros[1]), "lanterne": lin(LANTERNE) * LANTERNE_FORCE, "portee": LANTERNE_PORTEE, "_EdsDessous": DESSOUS, "_EdsDessousJour": (*(lin(JOUR[:3]) * jour), JOUR[3]),
             "_EdsDessousFond": FOND, "_Fer": (*lin((0.20, 0.15, 0.12)), 0), "_Salissure": (*lin(s["salissure"]), 0), "_Lueur": (*(lin(s["lueur"]) * s["lueurForce"]), 0), "_Genre": (s["genre"], 0, 0, 0),
             "combien": len(lampes)}
        for nom, m in (("_Paroi", s["paroi"]), ("_Sol", s["sol"]), ("_Bois", s["bois"])):
            g[nom + "Creux"] = (*lin(m["creux"]), 1 / m["metres"])
            g[nom + "Plein"] = (*lin(m["plein"]), m["relief"])
            g[nom + "Marque"] = (*lin(m["marque"]), m["brillance"])
        for p in (self.p, self.po):
            for nom, valeur in g.items():
                if nom in p:
                    p[nom].write(valeur) if isinstance(valeur, bytes) else setattr(p[nom], "value", tuple(float(a) for a in valeur) if np.ndim(valeur) else valeur)
        ou = np.zeros((40, 4), np.float32)
        teintes = np.zeros((40, 4), np.float32)
        for i, l in enumerate(lampes):
            ou[i, :3] = l["x"], l["y"], l["z"]
            teintes[i] = [*(lin(l["couleur"]) * l["force"]), l["portee"]]
        self.po["lampes"].write(ou.tobytes())
        self.po["couleurs"].write(teintes.tobytes())
        self.plein.use()
        gl.viewport = (0, 0, *self.taille)
        self.plein.clear(1.0, 0.0, 1.0, 1, depth=1.0)     # du rose : le vide se voit tout de suite
        for k, t in enumerate(self.images):
            t.use(k)
            for p in (self.p,):
                p[("_Paroi", "_Sol", "_Bois")[k]].value = k
        gl.enable(moderngl.CULL_FACE)
        gl.front_face = "cw"     # Unity : face avant dans le sens des aiguilles
        self.enveloppe.render()
        gl.disable(moderngl.CULL_FACE)
        self.po["image"].value = 3
        for o, uni, image, eclat in self.decor:
            image.use(3)
            self.po["uni"].value = uni
            self.po["eclat"].value = eclat
            o.render()
        gl.copy_framebuffer(self.plat, self.plein)
        a = np.frombuffer(self.plat.read(components=3, dtype="f2"), np.float16).reshape(self.taille[1], self.taille[0], 3)[::-1].astype(np.float64)
        flou = np.stack([np.asarray(Image.fromarray(np.minimum(np.maximum(a[..., c] - 1.1, 0), 6).astype(np.float32)).resize((self.taille[0] // 8, self.taille[1] // 8), Image.BOX).resize(self.taille, Image.BICUBIC))
                         for c in range(3)], -1)
        x = tons(a + 0.18 * np.maximum(flou, 0))
        yy, xx = np.mgrid[0:self.taille[1], 0:self.taille[0]]
        r = ((xx / self.taille[0] - .5) ** 2 + (yy / self.taille[1] - .5) ** 2) * 2
        return Image.fromarray((np.clip(x * (1 - .28 * r[..., None]), 0, 1) * 255 + .5).astype(np.uint8))

    def heros(self, x, z):
        return [tour(x, z, [(0, .16), (.5, .17), (.95, .21), (1.35, .26), (1.5, .12), (1.56, .1), (1.66, .13), (1.78, .1), (1.84, .02)], 10)]


PLANCHES = {"mine": "mine_galeries mine_filons", "grotte": "grotte_cascade mine_cristaux", "crypte": "crypte_abbaye crypte_tombeau crypte_reliquaire crypte_chapelle",
            "egouts": "egouts_collecteur egouts_citerne", "galeries": "galeries_seuil galeries_eclats", "noyees": "grottes_noyees_bassins grottes_noyees_epaves"}


def planches(sortie):
    """Une planche par thème, avec les images déjà faites."""
    for theme, zones in PLANCHES.items():
        vues = [f for z in zones.split() for f in sorted(pathlib.Path(sortie).glob(z + "_[ab]_*.jpg"))]
        if not vues:
            continue
        colonnes, w, h = 3, 740, 416
        planche = Image.new("RGB", (colonnes * w, -(-len(vues) // colonnes) * h), (255, 255, 255))
        for i, f in enumerate(vues):
            planche.paste(Image.open(f).resize((w - 4, h - 4), Image.LANCZOS), (i % colonnes * w + 2, i // colonnes * h + 2))
        planche.save(f"{sortie}/planche_{theme}.jpg", quality=88)


def main():
    dossier, sortie = sys.argv[1:3]
    noms = sys.argv[3].split(",") if len(sys.argv) > 3 and sys.argv[3] else sorted(f.stem for f in pathlib.Path(dossier).glob("*.sommets"))
    large = int(sys.argv[4]) if len(sys.argv) > 4 else 1120
    vues = sys.argv[5].split(",") if len(sys.argv) > 5 else ["jeu", "lieux"]
    pathlib.Path(sortie).mkdir(parents=True, exist_ok=True)
    for nom in noms:
        s = Scene(dossier, nom, (large, large * 9 // 16))
        j = s.s["jeu"]
        images = []
        if "jeu" in vues:
            garde = list(s.decor)
            for v in s.heros(j["x"], j["z"]):
                s.ajouter(v, (.09, .02, .02, 1))
            vers = np.array([j["x"] - j["ox"], 1.6 - j["oy"], j["z"] - j["oz"]])
            images.append(("a_jeu", s.rendre((j["ox"], j["oy"], j["oz"]), vers, CHAMP, (j["x"], j["z"]))))
            s.decor = garde
        if "lieux" in vues:
            for l in s.s["lieux"]:
                for k, lacet in enumerate((40, 220)):
                    a, b = math.radians(lacet), math.radians(8)
                    images.append((f"b_{l['id']}_{k}", s.rendre((l["vuX"], 2.4, l["vuZ"]), (math.sin(a) * math.cos(b), -math.sin(b), math.cos(a) * math.cos(b)), CHAMP, (j["x"], j["z"]))))
        for mot in vues:
            if mot.startswith("vue:"):        # vue:x:y:z:lacet:inclinaison
                x, y, z, a, b = (float(t) for t in mot[4:].split(":"))
                a, b = math.radians(a), math.radians(b)
                images.append((mot.replace(":", "_"), s.rendre((x, y, z), (math.sin(a) * math.cos(b), -math.sin(b), math.cos(a) * math.cos(b)), CHAMP, (j["x"], j["z"]))))
        for n, i in images:
            i.save(f"{sortie}/{nom}_{n}.jpg", quality=90)
            print(nom, n)
    planches(sortie)


if __name__ == "__main__":
    main()
