"""V3.26.5 : aperçu hors de Unity du sol de la place du Bourg, avec les formules mêmes des shaders (Sol.hlsl, SolTeinte.hlsl, NeigeLumiere.hlsl, lus tels quels).

    dotnet run --project src/EdS.Cli -c Release -- apercu-sol <scène>
    python3 -I scripts/atelier/sol/apercu.py <scène> <sortie> [vues, séparées par des virgules] [largeur]

OpenGL logiciel (moderngl, Mesa), numpy, Pillow. Le plan, les images, les hauteurs, le mélange des couches et les touffes sont ceux que le jeu calcule. Ce qui
n'est pas du jeu : les photos d'herbe et de terre (dessinées ici, à la place de celles du catalogue, qui ne sont pas dans le dépôt), la lumière (recopiée de
LightTable, sans occlusion d'écran ni lanternes) et, si <scène>/batiments existe (facades/maillages.py), les bâtiments (sinon des blocs). Réglages : variable SOL="herbe=1,bords=1,…".
"""
import json
import math
import os
import pathlib
import re
import sys

import moderngl
import numpy as np
from PIL import Image

RACINE = pathlib.Path(__file__).resolve().parents[3]
JEU = RACINE / "unity" / "Assets" / "EdS" / "Game"
BATIMENTS = RACINE / "unity" / "Assets" / "EdS" / "Modeles" / "Batiments"
SOLEIL_TOUR = -35.0


def lin(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def teinte(c):
    c = lin(c)
    return c / (c @ [0.2126, 0.7152, 0.0722])


# Quelques lignes de LightTable (couleurs d'écran, comme là-bas) : soleil, force, hauteur, ambiance (haut, côté, sol, sol enneigé), brume, début, fin, neige, brillance.
JOUR = dict(sol=(1.0, .91, .76), force=2.7, haut=45, up=(.6, .69, .86), side=(.61, .64, .7), down=(.46, .44, .41), sdown=(.8, .8, .82), brume=(.8, .87, .96), de=45, a=620,
            nsol=(1, .985, .95), nombre=(.8, .9, 1.08), wrap=.15, brille=.12, zenith=(.2, .41, .76), sat=2)
SOIR = dict(sol=(1.0, .63, .37), force=2.6, haut=12, up=(.52, .48, .66), side=(.58, .5, .58), down=(.42, .35, .36), sdown=(.68, .57, .6), brume=(.88, .63, .57), de=35, a=500,
            nsol=(1, .74, .72), nombre=(.86, .84, 1.04), wrap=.35, brille=.6, zenith=(.3, .38, .63), sat=6)
NUIT = dict(sol=(.62, .74, 1), force=.36, haut=50, up=(.25, .32, .51), side=(.23, .28, .42), down=(.17, .19, .27), sdown=(.26, .3, .43), brume=(.13, .17, .28), de=45, a=560,
            nsol=(.84, .94, 1.12), nombre=(.72, .88, 1.2), wrap=.15, brille=.3, zenith=(.045, .065, .15), sat=2, lune=True)
PLUIE = dict(JOUR, force=2.7 * float(lin(.42)), up=(.48, .53, .60), side=(.47, .49, .52), down=(.36, .35, .33), brume=(.50, .54, .58), de=25, a=260, brille=.9, zenith=(.36, .40, .45), sat=-4)
CAMERAS = {   # LightViews : place, hauteur, cible, hauteur, champ
    "ouest": (-1100, -35.5, 2.6, -1084, -35, 2.2, 60), "est": (-1079, -34.5, 2.6, -1096, -37, 2.2, 60), "sentier": (-1090.5, -47, 3, -1089, -33, 2, 60),
    "hauteur": (-1081, -41, 7.5, -1096, -34, 1, 65), "pres": (-1094, -39.5, 1.55, -1091.5, -42.6, .0, 55), "bord": (-1084.5, -31.5, 1.7, -1081.5, -27.6, .2, 55),
    "dessus": (-1090, -47, 24, -1090, -36, 0, 62), "loin": (-1072, -38, 9, -1130, -30, 0, 60), "jeu": (-1088, -48, 7, -1090, -36, .5, 50), "mur": (-1100.5, -33, 1.7, -1104, -28.6, .3, 58),
}
AMBIANCES = {"ete": (JOUR, 0, 0), "soir": (SOIR, 0, 0), "nuit": (NUIT, 0, 0), "pluie": (PLUIE, 0, 1), "hiver": (JOUR, .65, 0), "hiversoir": (SOIR, .65, 0), "peu": (JOUR, .25, 0),
             "hivernuit": (NUIT, .65, 0)}


def source(nom, deja=None):
    deja = set() if deja is None else deja
    if nom in deja:
        return ""
    deja.add(nom)
    texte = (JEU / nom).read_text(encoding="utf-8")
    texte = re.sub(r'^#include "([^"]+)".*$', lambda m: source(m.group(1), deja), texte, flags=re.M)
    return re.sub(r"(\d+\.\d+)h\b", r"\1", texte)


HLSL = """#version 330
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define half float
#define half2 vec2
#define half3 vec3
#define half4 vec4
#define lerp mix
#define frac fract
#define saturate(x) clamp(x, 0.0, 1.0)
#define TEXTURE2D(n) uniform sampler2D n
#define SAMPLER(n)
#define SAMPLE_TEXTURE2D(t, s, u) texture(t, u)
#define SAMPLE_TEXTURE2D_LOD(t, s, u, l) textureLod(t, u, l)
#define SAMPLE_TEXTURE2D_GRAD(t, s, u, x, y) textureGrad(t, u, x, y)
#define UNITY_BRANCH
#define ddx dFdx
#define ddy dFdy
"""
COMMUN = """
uniform vec3 oeil, vers, soleilCouleur, haut, cote, bas, brume; uniform vec2 brumeOu; uniform mat4 ombreVP; uniform sampler2D ombreCarte; uniform float neigeSol; uniform vec3 zenith;
float ombre(vec3 w) { vec4 q = ombreVP * vec4(w + vers * 0.06, 1.0); vec3 k = q.xyz * 0.5 + 0.5; float s = 0.0;
  for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) s += step(k.z - 0.0008, texture(ombreCarte, k.xy + vec2(i, j) / 4096.0).r); return s / 9.0; }
vec3 ambiance(vec3 n) { return n.y > 0.0 ? mix(cote, haut, n.y) : mix(cote, bas, -n.y); }
vec3 voile(vec3 c, vec3 w) { return mix(c, brume, clamp((distance(w, oeil) - brumeOu.x) / (brumeOu.y - brumeOu.x), 0.0, 1.0)); }
"""
GLOBALES = "uniform vec4 _EdsSeasonTint, _PlanPlace;\n"


def programme_sol(gl):
    corps = source("Sol.hlsl")
    for nom in ("_EdsSolHerbe", "_EdsSolForces", "_EdsSolNeige", "_EdsSolEau", "_EdsSnowSun", "_EdsSnowShade", "_EdsGroundShine"):
        corps = re.sub(r"^(half4|float4) " + nom + ";", "uniform vec4 " + nom + ";", corps, flags=re.M)
    return gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; out vec3 w; out vec3 g; void main() { w = p; g = n; gl_Position = vp * vec4(p, 1.0); }""",
        fragment_shader=HLSL + GLOBALES + corps + COMMUN + """
in vec3 w; in vec3 g; out vec4 o; uniform sampler2D melange, photoPre, photoTerre; uniform vec4 fenetre; uniform vec2 planCoin;
void main() {
  vec2 lieu = w.xz - fenetre.xy;
  vec4 couches = texture(melange, lieu / fenetre.z);
  vec3 pre = texture(photoPre, lieu / 5.0).rgb / textureLod(photoPre, vec2(0.5), 20.0).rgb;
  vec3 terre = texture(photoTerre, lieu / 5.0).rgb, chemin = texture(photoTerre, lieu / 4.0 + 0.3).rgb * vec3(1.15, 1.1, 1.0);
  SolPoint s = SolCalcul(w.xz, w.xz - planCoin, couches, 0.0, terre, vec3(0.2), pre, chemin, terre, vec2(0.0), distance(w, oeil), neigeSol, 1.0);
  vec3 geo = normalize(g), n = normalize(geo + vec3(-s.pente.x, 0.0, -s.pente.y)), v = normalize(oeil - w);
  if (s.eau > 0.0) { vec2 r = SolRides(w.xz - planCoin, distance(w, oeil)) * s.eau; n = normalize(n + vec3(r.x, 0.0, r.y)); }
  vec3 r = reflect(-v, n); r.y = abs(r.y);
  vec3 reflet = SolReflet(w.xz, w.xz - planCoin, normalize(r), _EdsGroundShine.rgb, zenith);
  o = vec4(voile(SolEclaire(s, n, v, vers, soleilCouleur * ombre(w), ambiance(n), reflet, 1.0), w), 1.0);
}""")


def programme_herbe(gl):
    corps = source("SolTeinte.hlsl")
    for nom in ("_EdsSolHerbe",):
        corps = re.sub(r"^half4 " + nom + ";", "uniform vec4 " + nom + ";", corps, flags=re.M)
    return gl.program(vertex_shader=HLSL + corps + """
uniform vec4 _EdsSeasonTint; uniform mat4 vp; in vec3 p; in vec3 n; in vec2 uv; in vec4 ou; in vec2 genre; out vec3 w; out vec3 k; out vec3 q; out float h; out float caillou; uniform float neige;
float hash(vec2 a) { return fract(sin(dot(a, vec2(127.1, 311.7))) * 43758.5453); }
void main() {
  float a = radians(ou.w), c = cos(a), s = sin(a); h = min(uv.y, 1.0); caillou = genre.y;
  w = vec3(ou.x, ou.y, ou.z) + vec3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z) * genre.x;
  q = vec3(c * n.x + s * n.z, n.y, -s * n.x + c * n.z);
  vec4 g = textureLod(_EdsSolBruit, ou.xz / SOL_GRAND, 0.0), m = textureLod(_EdsSolBruit, ou.xz / SOL_MOYEN, 0.0);
  float t = hash(ou.xz + uv.x * 17.0), u = hash(ou.xz);
  vec3 herbe = SolHerbe(g, m, 0.0); herbe = mix(herbe, herbe * _EdsSeasonTint.rgb * 2.0, _EdsSeasonTint.a);
  k = herbe * mix(0.80, 1.45, h) * (0.88 + 0.24 * u);
  k = mix(k, dot(k, vec3(0.3, 0.59, 0.11)) * vec3(1.55, 1.25, 0.62) * mix(0.8, 1.25, h), step(0.86, t));
  if (caillou > 1.5) k = vec3(0.19, 0.17, 0.145) * (0.6 + 0.8 * hash(ou.xz + floor(uv.x * 8.0)));
  gl_Position = vp * vec4(w, 1.0); }""", fragment_shader=HLSL + source("NeigeLumiere.hlsl").replace("half4 _Eds", "uniform vec4 _Eds") + COMMUN + """
in vec3 w; in vec3 k; in vec3 q; in float h; in float caillou; out vec4 o;
void main() {
  vec3 n = normalize(gl_FrontFacing ? q : -q); if (caillou < 1.5) n = normalize(mix(n, vec3(0, 1, 0), 0.72)); else if (n.y < 0.0) n = -n;
  float givre = clamp(neigeSol * 1.3, 0.0, 1.0); vec3 c = k; float l = dot(c, vec3(0.3, 0.59, 0.11));
  c = mix(c, vec3(l) * vec3(0.64, 0.7, 0.78) + 0.16, clamp(neigeSol * 0.85, 0.0, 1.0));
  c = mix(c, vec3(0.78, 0.8, 0.82), clamp(neigeSol * clamp(n.y * mix(h, 1.0, step(1.5, caillou)) * 1.5 - 0.3, 0.0, 1.0), 0.0, 1.0));
  vec3 s = soleilCouleur * ombre(w), v = normalize(oeil - w);
  float dos = pow(clamp(dot(-v, vers), 0.0, 1.0), 3.0) * 0.5 * h;
  vec3 lum = mix(s, EdsNeigeSoleil(s), givre) * (clamp(dot(n, vers), 0.0, 1.0) * (caillou > 1.5 ? 1.0 : 0.85) + 0.1 + dos) + mix(ambiance(n), EdsNeigeOmbre(ambiance(n)), givre);
  o = vec4(voile(c * lum * (caillou > 1.5 ? 1.0 : mix(0.62, 1.0, h)), w), 1.0);
}""")


def bruit(n, cases, graine):
    r = np.random.default_rng(graine)
    somme = np.zeros((n, n))
    force = 1.0
    while cases < n:
        g = r.random((cases, cases))
        x = np.arange(n) * cases / n
        i = np.floor(x).astype(int)
        f = x - i
        f = f * f * (3 - 2 * f)
        a, b = g[i % cases][:, i % cases], g[i % cases][:, (i + 1) % cases]
        c, d = g[(i + 1) % cases][:, i % cases], g[(i + 1) % cases][:, (i + 1) % cases]
        somme += force * ((a * (1 - f) + b * f) * (1 - f)[:, None] + (c * (1 - f) + d * f) * f[:, None])
        cases *= 2
        force *= 0.72
    return (somme - somme.mean()) / somme.std()


def vue_de(oeil, cible, champ, aspect):
    f = np.array(cible, float) - oeil
    f /= np.linalg.norm(f)
    s = np.cross([0, 1, 0], f)
    s /= np.linalg.norm(s)
    u = np.cross(f, s)
    v = np.eye(4)
    v[:3, :3] = [s, u, f]
    v[:3, 3] = -v[:3, :3] @ oeil
    n, l, k = 0.1, 900.0, 1 / math.tan(math.radians(champ) / 2)
    p = np.zeros((4, 4))
    p[0, 0], p[1, 1], p[2, 2], p[2, 3], p[3, 2] = k / aspect, k, (l + n) / (l - n), -2 * l * n / (l - n), 1
    return p @ v


def tons(x):
    """SceneTones : la courbe de l'image du jeu."""
    A, B, C, D, E, F = 0.2, 0.29, 0.24, 0.272, 0.02, 0.3
    hable = lambda v: (v * (A * v + C * B) + D * E) / (v * (A * v + B) + D * F) - E / F
    blanc = 5.3 * hable(5.3)
    x = np.clip(x, 0, blanc)
    gris = x.mean(-1, keepdims=True)
    x = x + (gris - x) * 0.18
    mid = 0.18 ** (1 / 2.2)
    pente = mid * math.log(2) * 1.08 / 2.2

    def plie(v, fin, borne, p):
        v = np.minimum(v, fin)
        k = ((fin / borne) ** p - 1) / fin ** p
        return v / (1 + k * v ** p) ** (1 / p)
    d = np.log2(np.maximum(x, 1e-9) / 0.18)
    y = np.where(d >= 0, mid + plie(pente * np.maximum(d, 0), pente * math.log2(blanc / 0.18), 1 - mid, 3), mid - plie(-pente * np.minimum(d, 0), pente * 10, mid, 1.5))
    gris = y.mean(-1, keepdims=True)
    return np.clip(gris + (y - gris) / 0.85, 0, 1)


class Scene:
    def __init__(self, dossier, taille):
        self.d, self.taille = pathlib.Path(dossier), taille
        self.s = json.loads((self.d / "scene.json").read_text())
        gl = self.gl = moderngl.create_context(standalone=True, backend="egl")
        gl.enable(moderngl.DEPTH_TEST)
        self.plein = gl.framebuffer(gl.renderbuffer(taille, 4, samples=4, dtype="f2"), gl.depth_renderbuffer(taille, samples=4))
        self.plat = gl.framebuffer(gl.renderbuffer(taille, 4, dtype="f2"))
        self.carte = gl.depth_texture((4096, 4096))
        self.carte.compare_func = ""
        self.ombre = gl.framebuffer(depth_attachment=self.carte)
        self.p_ombre = gl.program(vertex_shader="#version 330\nuniform mat4 vp; in vec3 p; void main() { gl_Position = vp * vec4(p, 1.0); }", fragment_shader="#version 330\nvoid main() {}")
        self.p_sol, self.p_herbe = programme_sol(gl), programme_herbe(gl)
        self.p_decor = gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; in vec2 uv; out vec3 w; out vec3 q; out vec2 u; void main() { w = p; q = n; u = uv; gl_Position = vp * vec4(p, 1.0); }""",
            fragment_shader=HLSL + source("NeigeLumiere.hlsl").replace("half4 _Eds", "uniform vec4 _Eds") + COMMUN + """
in vec3 w; in vec3 q; in vec2 u; out vec4 o; uniform sampler2D image; uniform vec4 uni;
void main() { vec3 n = normalize(q), c = mix(pow(texture(image, u).rgb, vec3(2.2)), uni.rgb, uni.a), s = soleilCouleur * ombre(w); float f = clamp(neigeSol * 1.54, 0.0, 1.0) * smoothstep(0.45, 0.7, n.y);
  vec3 a = c * (ambiance(n) + s * max(dot(n, vers), 0.0)), b = vec3(0.86, 0.88, 0.91) * (EdsNeigeOmbre(ambiance(n)) + EdsNeigeSoleil(s) * EdsNeigeFace(dot(n, vers)) * 0.85);
  o = vec4(voile(mix(a, b, f), w), 1.0); }""")
        self.images()
        self.sol()
        self.batiments()
        self.touffes()

    def texture(self, a, repete=True, floue=True):
        t = self.gl.texture((a.shape[1], a.shape[0]), a.shape[2], np.ascontiguousarray(a).tobytes(), dtype="f1" if a.dtype == np.uint8 else "f4")
        t.repeat_x = t.repeat_y = repete
        if floue:
            t.build_mipmaps()
            t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
            t.anisotropy = 4.0
        return t

    def images(self):
        def lire(nom, cote):
            return np.fromfile(self.d / nom, np.uint8).reshape(cote, cote, 4)
        plan = self.texture(lire("plan.rgba", 512), False, False)
        plan.filter = (moderngl.LINEAR, moderngl.LINEAR)
        melange = self.texture(lire("melange.rgba", self.s["melange"]), False, False)
        melange.filter = (moderngl.LINEAR, moderngl.LINEAR)
        a, b, c = bruit(1024, 24, 1), bruit(1024, 90, 2), bruit(1024, 5, 3)
        pre = np.array([.075, .10, .03]) * np.clip(1 + .30 * a + .38 * b, .1, 3)[..., None] * (1 + .10 * c[..., None] * np.array([1, .3, -.5]))
        terre = np.array([.108, .083, .056]) * np.clip(1 + .13 * a + .20 * b + .10 * c, .2, 3)[..., None]
        self.t = {"_EdsSolBruit": self.texture(lire("bruit.rgba", 256)), "_EdsSolPaves": self.texture(lire("paves.rgba", 1024)), "_EdsSolTraces": self.texture(lire("traces.rgba", 512)),
                  "_Plan": plan, "melange": melange, "photoPre": self.texture(pre.astype(np.float32)), "photoTerre": self.texture(terre.astype(np.float32))}

    def objet(self, programme, colonnes, donnees, index=None, par=None):
        contenu = []
        for (noms, tableau, instance) in ([(colonnes, donnees, False)] + ([(*par, True)] if par else [])):
            tableau = np.ascontiguousarray(tableau, np.float32)
            at, forme, gardes = 0, [], []
            for nom, k in noms:
                dedans = nom in programme
                forme.append(f"{k}f" if dedans else f"{k * 4}x")
                gardes += [nom] if dedans else []
                at += k
            contenu.append((self.gl.buffer(tableau.tobytes()), " ".join(forme) + (" /i" if instance else ""), *gardes))
        return self.gl.vertex_array(programme, contenu, self.gl.buffer(np.ascontiguousarray(index, np.int32).tobytes()) if index is not None else None)

    def sol(self):
        n, (x0, z0, cote) = self.s["points"], self.s["fenetre"]
        h = self.h = np.fromfile(self.d / "hauteurs.f32", np.float32).reshape(n, n)
        pas = cote / (n - 1)
        x, z = np.meshgrid(x0 + pas * np.arange(n), z0 + pas * np.arange(n))
        gz, gx = np.gradient(h, pas)
        nn = np.dstack([-gx, np.ones_like(h), -gz])
        nn /= np.linalg.norm(nn, axis=-1, keepdims=True)
        v = np.dstack([x, h, z, nn]).reshape(-1, 6)
        i = (np.arange(n - 1)[:, None] * n + np.arange(n - 1)[None]).ravel()
        tri = np.stack([i, i + n, i + 1, i + 1, i + n, i + n + 1], 1).ravel()
        self.o_sol = self.objet(self.p_sol, [("p", 3), ("n", 3)], v, tri)
        self.o_sol_ombre = self.objet(self.p_ombre, [("p", 3), ("n", 3)], v, tri)

    def hauteur(self, x, z):
        n, (x0, z0, cote) = self.s["points"], self.s["fenetre"]
        c, r = (x - x0) / cote * (n - 1), (z - z0) / cote * (n - 1)
        i, j = int(c), int(r)
        a, b = c - i, r - j
        h = self.h
        return (h[j, i] * (1 - a) + h[j, i + 1] * a) * (1 - b) + (h[j + 1, i] * (1 - a) + h[j + 1, i + 1] * a) * b

    def batiments(self):
        self.o_decor, blanc = [], self.texture(np.full((1, 1, 3), 200, np.uint8), floue=False)
        for b in self.s["batiments"]:
            pts = np.array(b["points"])
            lo, hi, pied = pts.min(0), pts.max(0), b["pied"]
            centre = (lo + hi) / 2
            fichier = next((f for f in (self.d / "batiments" / (m.stem + ".npz") for m in (BATIMENTS / b["id"]).glob("*.fbx")) if f.exists()), None)
            if fichier:
                m = np.load(fichier)
                p, n, uv = m["p"].reshape(-1, 3), m["n"].reshape(-1, 3), m["uv"].reshape(-1, 2)
                s = 1 if centre[1] > -35 else -1
                v = np.stack([centre[0] + s * p[:, 0], pied + p[:, 2], centre[1] + s * p[:, 1], s * n[:, 0], n[:, 2], s * n[:, 1], uv[:, 0], 1 - uv[:, 1]], 1)
                image = Image.open(next((BATIMENTS / b["id"]).glob("*_couleur.jpg"))).convert("RGB").resize((1024, 1024))
                t, uni = self.texture(np.asarray(image)), (0, 0, 0, 0)
            elif b["mur"] > 0:
                (x0, z0), (x1, z1), h = lo, hi, b["mur"]
                q = []
                m = (z0 + z1) / 2
                for face, nn in [([(x0, 0, z0), (x1, 0, z0), (x1, h, z0), (x0, h, z0)], (0, 0, -1)), ([(x0, 0, z1), (x1, 0, z1), (x1, h, z1), (x0, h, z1)], (0, 0, 1)),
                                 ([(x0, 0, z0), (x0, 0, z1), (x0, h, z1), (x0, h, z0)], (-1, 0, 0)), ([(x1, 0, z0), (x1, 0, z1), (x1, h, z1), (x1, h, z0)], (1, 0, 0)),
                                 ([(x0, h, z0), (x1, h, z0), (x1, h + 3, m), (x0, h + 3, m)], (0, .7, -.7)), ([(x0, h, z1), (x1, h, z1), (x1, h + 3, m), (x0, h + 3, m)], (0, .7, .7))]:
                    for k in (0, 1, 2, 0, 2, 3):
                        q.append([face[k][0], face[k][1] + pied, face[k][2], *nn, 0, 0])
                v, t, uni = np.array(q), blanc, (.42, .36, .28, 1)
            else:
                continue
            c = [("p", 3), ("n", 3), ("uv", 2)]
            self.o_decor.append((self.objet(self.p_decor, c, v), self.objet(self.p_ombre, c, v), t, uni))

    def touffes(self):
        r = np.random.default_rng(7)
        v = []
        for b in range(16):
            a, rr = r.random() * 2 * math.pi, math.sqrt(r.random()) * .15
            lace, haut, large, penche = r.random() * 2 * math.pi, .20 + .35 * r.random(), .012 + .012 * r.random(), .05 + .22 * r.random()
            cx, cz, ux, uz = rr * math.cos(a), rr * math.sin(a), math.cos(lace), math.sin(lace)
            rang = []
            for k in range(5):
                t = k / 4
                w = large * (1 - t) ** .7
                x, y, z = cx + ux * penche * t * t, haut * t * (1 - .15 * t), cz + uz * penche * t * t
                rang.append([[x - uz * w, y, z + ux * w, ux * .8, .5, uz * .8, b / 16, t], [x + uz * w, y, z - ux * w, ux * .8, .5, uz * .8, b / 16, t]])
            for k in range(4):
                (p, q), (s, t) = rang[k], rang[k + 1]
                v += [p, q, s, s, q, t]
        pierres = []
        for b in range(6):
            a, rr, taille = r.random() * 2 * math.pi, math.sqrt(r.random()) * .28, .02 + .045 * r.random() ** 2
            cx, cz, tour, plat = rr * math.cos(a), rr * math.sin(a), r.random() * 6, .5 + .3 * r.random()
            pts = lambda th, ph: np.array([math.cos(ph) * math.cos(th + tour) * 1.25, math.sin(ph) * plat, math.cos(ph) * math.sin(th + tour)])
            for i in range(6):
                for j in range(3):
                    c = [pts(i * math.pi / 3, j * math.pi / 6), pts((i + 1) * math.pi / 3, j * math.pi / 6), pts((i + 1) * math.pi / 3, (j + 1) * math.pi / 6), pts(i * math.pi / 3, (j + 1) * math.pi / 6)]
                    for k in (0, 1, 2, 0, 2, 3):
                        q = c[k]
                        pierres.append([cx + q[0] * taille, q[1] * taille - .004, cz + q[2] * taille, *(q / np.linalg.norm(q)), b / 8, 1])
        t = np.fromfile(self.d / "touffes.f32", np.float32).reshape(-1, 6)
        t = t[(np.abs(t[:, 0] + 1090) < 50) & (np.abs(t[:, 2] + 35) < 50)]
        c = [("p", 3), ("n", 3), ("uv", 2)]
        self.o_herbe = []
        for lot, forme in ((t[t[:, 5] < 1.5], v), (t[t[:, 5] > 1.5], pierres)):
            self.o_herbe.append((self.objet(self.p_herbe, c, np.array(forme), par=([("ou", 4), ("genre", 2)], lot)), len(lot)))

    def rendre(self, camera, ambiance, reglages):
        gl, (l, neige, pluie) = self.gl, AMBIANCES[ambiance]
        x, z, h, tx, tz, th, champ = CAMERAS[camera]
        oeil, cible = np.array([x, self.hauteur(x, z) + h, z]), (tx, self.hauteur(tx, tz) + th, tz)
        vp = vue_de(oeil, cible, champ, self.taille[0] / self.taille[1])
        tour, haut = math.radians(SOLEIL_TOUR + (180 if l.get("lune") else 0)), math.radians(l["haut"])
        vers = -np.array([math.cos(haut) * math.sin(tour), -math.sin(haut), math.cos(haut) * math.cos(tour)])
        f = -vers
        s = np.cross([0, 1, 0], f)
        s /= np.linalg.norm(s)
        v = np.eye(4)
        v[:3, :3] = [s, np.cross(f, s), f]
        v[:3, 3] = -v[:3, :3] @ np.array([-1090, self.hauteur(-1090, -36), -36.])
        ov = np.diag([1 / 42, 1 / 42, 1 / 90, 1]) @ v
        mat = lambda m: m.astype(np.float32).T.tobytes()
        self.ombre.use()
        gl.viewport = (0, 0, 4096, 4096)
        self.ombre.clear(depth=1.0)
        self.p_ombre["vp"].write(mat(ov))
        for _, o, _, _ in self.o_decor:
            o.render()
        self.o_sol_ombre.render()
        bas = lin(l["down"]) + (lin(l["sdown"]) - lin(l["down"])) * neige
        brume = lin(l["brume"])
        px, pz, pc = self.s["plan"]
        g = {"vp": mat(vp), "ombreVP": mat(ov), "oeil": oeil, "vers": vers, "soleilCouleur": lin(l["sol"]) * l["force"], "haut": lin(l["up"]), "cote": lin(l["side"]), "bas": bas,
             "brume": brume, "brumeOu": (l["de"], l["a"]), "neigeSol": neige, "neige": neige, "zenith": lin(l["up"]) * (1.0 if pluie else .85), "fenetre": (*self.s["fenetre"], 0), "planCoin": (px, pz),
             "_EdsSnowSun": (*teinte(l["nsol"]), l["wrap"]), "_EdsSnowShade": (*teinte(l["nombre"]), 1), "_EdsGroundShine": (*brume, l["brille"]), "_EdsSeasonTint": (.5, .5, .5, 0),
             "_EdsSolHerbe": (1, 1, 1, reglages["herbe"]), "_PlanPlace": (px, pz, 1 / pc, 1), "_EdsSolForces": (reglages["bords"], reglages["usure"], reglages["relief"], reglages["flaques"]),
             "_EdsSolNeige": (reglages["neige"], reglages["traces"], reglages["congeres"], reglages["clarte"]), "_EdsSolEau": (pluie, pluie, 3.7, 0)}
        self.carte.use(9)
        for k, t in enumerate(self.t.values()):
            t.use(k)
        for p in (self.p_sol, self.p_herbe, self.p_decor):
            for nom, valeur in g.items():
                if nom in p:
                    p[nom].write(valeur) if isinstance(valeur, bytes) else setattr(p[nom], "value", tuple(float(a) for a in valeur) if np.ndim(valeur) else float(valeur))
            for k, nom in enumerate(self.t):
                if nom in p:
                    p[nom].value = k
            if "ombreCarte" in p:
                p["ombreCarte"].value = 9
        self.plein.use()
        gl.viewport = (0, 0, *self.taille)
        self.plein.clear(*(brume * .5 + lin(l["zenith"]) * .5), 1, depth=1.0)
        self.o_sol.render()
        self.p_decor["image"].value = 8
        for o, _, t, uni in self.o_decor:
            t.use(8)
            self.p_decor["uni"].value = uni
            o.render()
        for o, n in self.o_herbe:
            if n:
                o.render(instances=n)
        gl.copy_framebuffer(self.plat, self.plein)
        a = np.frombuffer(self.plat.read(components=3, dtype="f2"), np.float16).reshape(self.taille[1], self.taille[0], 3)[::-1].astype(np.float64)
        c = tons(a * 2 ** .35)
        gris = c @ [0.2126, 0.7152, 0.0722]
        c = np.clip(gris[..., None] + (c - gris[..., None]) * (1 + l["sat"] / 100), 0, 1)
        return Image.fromarray((c * 255 + .5).astype(np.uint8))


def main():
    dossier, sortie = sys.argv[1:3]
    vues = sys.argv[3].split(",") if len(sys.argv) > 3 else ["ete_hauteur", "ete_ouest", "ete_pres", "pluie_hauteur", "hiver_hauteur", "hiver_sentier"]
    large = int(sys.argv[4]) if len(sys.argv) > 4 else 1138
    reglages = dict.fromkeys(("herbe", "bords", "usure", "relief", "flaques", "neige", "traces", "congeres", "clarte"), 1.0)
    for mot in filter(None, os.environ.get("SOL", "").split(",")):
        nom, valeur = mot.split("=")
        reglages[nom] = float(valeur)
    os.makedirs(sortie, exist_ok=True)
    scene = Scene(dossier, (large // 2 * 2, large * 739 // 1138 // 2 * 2))
    for vue in vues:
        ambiance, camera = vue.split("_")
        scene.rendre(camera, ambiance, reglages).save(f"{sortie}/{vue}.png")


if __name__ == "__main__":
    main()
