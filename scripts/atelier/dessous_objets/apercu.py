"""V3.28.1 : aperçu hors de Unity des objets des dessous, avec les formules mêmes du shader (Objet.hlsl, lu tel quel).

    dotnet run --project src/EdS.Cli -c Release -- dessous-objets <objets.json>
    <blender python> -I scripts/atelier/dessous_objets/maillages.py unity/Assets/EdS/Modeles/Resources <maillages> [modèle ...]
    python3 -I scripts/atelier/dessous_objets/apercu.py <objets.json> <maillages> <sortie> planches|kit|vue:<nom> ...

OpenGL logiciel (moderngl, Mesa), numpy, Pillow. Le sol, le mur, la brume et la courbe de l'image sont simplifiés : la planche juge les formes, la matière et la
part de lumière, pas le rendu final de Unity. « kit » montre chaque modèle deux fois : comme avant (« Lit » d'URP, image au quart, remplissage d'aplomb), puis
avec « EdS/Objet ».
"""
import json
import math
import os
import pathlib
import re
import sys

import moderngl
import numpy as np
from PIL import Image, ImageDraw

RACINE = pathlib.Path(__file__).resolve().parents[3]
JEU = RACINE / "unity" / "Assets" / "EdS"
QUART = 2   # crans de mipmaps retirés sur le PC de Damien


def lin(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def source(nom, deja=None):
    deja = set() if deja is None else deja
    if nom in deja:
        return ""
    deja.add(nom)
    texte = (JEU / "Game" / nom).read_text(encoding="utf-8")
    texte = re.sub(r'^#include "([^"]+)".*$', lambda m: source(m.group(1), deja), texte, flags=re.M)
    texte = re.sub(r"(\d+\.\d+)h\b", r"\1", texte)
    texte = re.sub(r"\((?:half|float)[23]?\)(?=[\w(])", "", texte)   # GLSL n'a pas ces conversions, sans effet ici
    # Les nombres posés par le jeu deviennent des uniformes.
    return re.sub(r"^(half4|float4|float) (_Eds\w+(\[\w+\])?);", r"uniform \1 \2;", texte, flags=re.M)


HLSL = """#version 330
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define float3x3 mat3
#define half float
#define half2 vec2
#define half3 vec3
#define half4 vec4
#define lerp mix
#define frac fract
#define saturate(x) clamp(x, 0.0, 1.0)
#define TEXTURE2D(n) uniform sampler2D n
#define SAMPLER(n)
#define TEXTURE2D_PARAM(t, s) sampler2D t
#define TEXTURE2D_ARGS(t, s) t
#define SAMPLE_TEXTURE2D(t, s, u) texture(t, u)
#define SAMPLE_TEXTURE2D_LOD(t, s, u, l) textureLod(t, u, l)
#define SAMPLE_TEXTURE2D_GRAD(t, s, u, x, y) textureGrad(t, u, x, y)
#define UNITY_BRANCH
#define ddx dFdx
#define ddy dFdy
"""

SOMMET = """
uniform mat4 vp; uniform mat4 pose; in vec3 p; in vec3 n; in vec4 t; in vec2 uv; in vec4 m; out vec3 w; out vec3 g; out vec4 tg; out vec2 q; out vec3 lieu; out vec3 lum; out vec3 ven; out vec4 mat;
void main() { w = (pose * vec4(p, 1.0)).xyz; g = normalize(mat3(pose) * n); tg = dot(t.xyz, t.xyz) > 0.01 ? vec4(normalize(mat3(pose) * t.xyz), t.w) : vec4(normalize(cross(g, vec3(0.31, 0.17, 0.93))), 1.0);
  q = uv; lieu = mat3(pose) * p; ObjetLampes(w, g, lum, ven); mat = m; gl_Position = vp * vec4(w, 1.0); }"""

LUMIERE = """
uniform vec3 oeil, fondCouleur, fondVers, haut, cote, bas, brume, base; uniform vec4 lanterne; uniform vec3 lanterneTeinte; uniform float avant;
vec3 ambiance(vec3 n) { return n.y > 0.0 ? mix(cote, haut, n.y) : mix(cote, bas, -n.y); }
vec3 fresnel(vec3 f0, float x) { return f0 + (1.0 - f0) * pow(1.0 - x, 5.0); }
float eclatD(vec3 n, vec3 v, vec3 l, float lisse) { vec3 h = normalize(v + l); float r = max((1.0 - lisse) * (1.0 - lisse), 0.002), r2 = r * r, nh = clamp(dot(n, h), 0.0, 1.0), lh = clamp(dot(l, h), 0.0, 1.0);
  float d = nh * nh * (r2 - 1.0) + 1.00001; return r2 / (d * d * max(0.1, lh * lh) * (r * 4.0 + 2.0)); }
vec3 image(vec3 c, vec3 w) { return mix(c, brume, clamp((distance(w, oeil) - 10.0) / 30.0, 0.0, 1.0)); }
"""

PIXEL = LUMIERE + """
uniform sampler2D _BaseMap, _BumpMap, _Detail; uniform vec4 reglage; uniform vec3 lueur, etat; uniform float temps, code, vif;
in vec3 w; in vec3 g; in vec4 tg; in vec2 q; in vec3 lieu; in vec3 lum; in vec3 ven; in vec4 mat; out vec4 o;
void main() {
  vec3 geo = normalize(g), t = normalize(tg.xyz), v = normalize(oeil - w);
  vec3 nt = texture(_BumpMap, q).xyz * 2.0 - 1.0; nt.xy *= avant > 0.5 ? 1.0 : 1.25 - 0.6 * reglage.y; nt = normalize(vec3(nt.xy, sqrt(max(0.0, 1.0 - dot(nt.xy, nt.xy)))));
  vec3 n = normalize(mat3(t, tg.w * cross(geo, t), geo) * nt);
  vec3 cuite = texture(_BaseMap, q).rgb; if (avant < 0.5) cuite = mix(vec3(dot(cuite, vec3(0.3, 0.59, 0.11))), cuite, vif) * base;
  vec3 vl = lanterne.xyz - w; float d2 = max(dot(vl, vl), 0.01), bd = clamp(1.0 - d2 * d2 * lanterne.w * lanterne.w, 0.0, 1.0); vec3 l = vl / sqrt(d2), lc = lanterneTeinte * bd * bd / d2;
  if (avant > 0.5) {   // « Lit » d'URP : remplissage d'aplomb, ambiance, lumières ponctuelles
    vec3 c = cuite * 0.96 * (ambiance(n) + fondCouleur * clamp(dot(n, fondVers), 0.0, 1.0) + lc * clamp(dot(n, l), 0.0, 1.0));
    c += 0.04 * (fondCouleur * clamp(dot(n, fondVers), 0.0, 1.0) * eclatD(n, v, fondVers, 0.15) + lc * clamp(dot(n, l), 0.0, 1.0) * eclatD(n, v, l, 0.15));
    for (int i = 0; i < int(_EdsLampesNombre); i++) { vec3 x = _EdsLampes[i].xyz - w; float e2 = dot(x, x), b = clamp(1.0 - e2 * e2 * _EdsLampes[i].w * _EdsLampes[i].w, 0.0, 1.0); c += cuite * 0.96 * _EdsLampesTeinte[i].rgb * b * b / e2 * clamp(dot(n, normalize(x)), 0.0, 1.0); }
    o = vec4(image(c, w), 1.0); return;
  }
  ObjetPoint s = ObjetCalcul(_Detail, cuite, mat, code, reglage, lieu, w.y, geo, n, v, distance(w, oeil), lueur, temps);
  vec3 diffus = s.couleur * 0.96 * (1.0 - s.metal), f0 = mix(vec3(0.04), s.couleur, s.metal);
  vec3 douce = (ObjetFond(s.normale, fondCouleur, 1.0) + ambiance(s.normale) + ObjetLampesFin(lum, ven, geo, s.normale)) * s.creux;
  vec3 c = douce * diffus;
  float lg = max(length(ven), 1e-4), ec = pow(clamp(dot(s.normale, normalize(ven / lg + v)), 0.0, 1.0), exp2(s.lisse * 7.0 + 1.5)) * (0.5 + 6.0 * s.lisse * s.lisse);
  c += f0 * (douce * 0.35 + lum * ec * s.creux);
  c += lc * clamp(dot(s.normale, l), 0.0, 1.0) * (diffus + f0 * eclatD(s.normale, v, l, s.lisse)) * s.creux;
  c += s.lueur + etat * (0.75 + 0.5 * clamp(dot(s.normale, v), 0.0, 1.0));
  o = vec4(image(c, w), 1.0);
}"""

EAU = LUMIERE + """
uniform sampler2D _Detail; uniform vec3 bord, large; uniform vec4 ecume; uniform vec2 courant; uniform float temps;
in vec3 w; in vec3 g; in vec4 tg; in vec2 q; in vec3 lieu; in vec3 lum; in vec3 ven; in vec4 mat; out vec4 o;
void main() { vec3 v = normalize(oeil - w); vec4 c = EauCalcul(_Detail, w, mat.r, v, ObjetFond(vec3(0, 1, 0), fondCouleur, 1.0) + ambiance(vec3(0, 1, 0)), bord, large, ecume, courant, temps);
  vec2 k = EauPente(w.xz, courant, temps, 1.0); vec3 n = normalize(vec3(-k.x, 1.0, -k.y)), vl = lanterne.xyz - w; float d2 = dot(vl, vl), bd = clamp(1.0 - d2 * d2 * lanterne.w * lanterne.w, 0.0, 1.0); vec3 l = vl / sqrt(d2), f = lanterneTeinte * bd * bd / d2;
  c.rgb += f * (mix(bord, large, mat.r) * clamp(l.y, 0.0, 1.0) + pow(clamp(dot(n, normalize(l + v)), 0.0, 1.0), 300.0) * 3.0); o = vec4(image(c.rgb, w), c.a); }"""

LUEUR_SOMMET = """
uniform mat4 vp; uniform vec3 oeil, droite, haut3; uniform float temps; in vec3 p; in vec4 coin; in vec3 taille; in vec3 axe; in vec3 teinte; out vec4 k; out vec3 c;
void main() { float force; vec3 w = LueurPlace(p, coin.xy, coin.z, coin.w, vec4(taille, 0.0), axe, oeil, droite, haut3, temps, force); k = coin; c = teinte * (force * _EdsLueurs.w * (1.0 - smoothstep(16.0, 48.0, distance(p, oeil)))); gl_Position = vp * vec4(w, 1.0); }"""
LUEUR_PIXEL = """
uniform float temps; in vec4 k; in vec3 c; out vec4 o;
void main() { o = vec4(LueurForme(k.xy, k.z, k.w, c, temps), 0.0); }"""

# L'exposition et la courbe de l'image, à la fin, sur la lumière linéaire (comme le jeu).
FIN = """#version 330
uniform sampler2D scene; in vec2 q; out vec4 o;
void main() { vec3 c = texture(scene, q).rgb * 2.0; c = c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14); o = vec4(pow(clamp(c, 0.0, 1.0), vec3(1.0 / 2.2)), 1.0); }"""

DECOR = LUMIERE + """
uniform sampler2D _Detail; in vec3 w; in vec3 g; in vec4 tg; in vec2 q; in vec3 lieu; in vec3 lum; in vec3 ven; in vec4 mat; out vec4 o;
void main() { vec3 n = normalize(g); vec2 u = n.y > 0.5 ? w.xz : vec2(w.x + w.z, w.y); vec2 k = u / vec2(0.62, 0.41); k.x += 0.5 * mod(floor(k.y), 2.0); vec2 f = abs(fract(k) - 0.5);
  float joint = max(smoothstep(0.455, 0.49, f.x), smoothstep(0.44, 0.485, f.y)), a = texture(_Detail, u * 0.9).b, b = texture(_Detail, u * 0.21).g, h = fract(sin(dot(floor(k), vec2(12.9, 78.2))) * 43758.5);
  vec3 c = base * (0.75 + 0.5 * h) * (0.5 + a) * (0.6 + 0.8 * b) * (1.0 - 0.6 * joint);
  vec3 vl = lanterne.xyz - w; float d2 = dot(vl, vl), bd = clamp(1.0 - d2 * d2 * lanterne.w * lanterne.w, 0.0, 1.0);
  c *= ambiance(n) + fondCouleur * (avant > 0.5 ? clamp(dot(n, fondVers), 0.0, 1.0) : 0.35) + lum + lanterneTeinte * bd * bd / d2 * clamp(dot(n, normalize(vl)), 0.0, 1.0); o = vec4(image(c, w), 1.0); }"""


def regarde(oeil, cible, champ, rapport, pres=0.05, loin=80.0):
    z = np.asarray(cible, float) - oeil
    z /= np.linalg.norm(z)
    x = np.cross([0, 1, 0], z)
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    vue = np.eye(4)
    vue[0, :3], vue[1, :3], vue[2, :3] = x, y, z
    vue[:3, 3] = -vue[:3, :3] @ oeil
    f = 1 / math.tan(math.radians(champ) / 2)
    proj = np.array([[f / rapport, 0, 0, 0], [0, f, 0, 0], [0, 0, (loin + pres) / (loin - pres), -2 * loin * pres / (loin - pres)], [0, 0, 1, 0]])
    return proj @ vue


def tour(axe, degres):
    a, c, s = math.radians(degres), math.cos(math.radians(degres)), math.sin(math.radians(degres))
    del a
    m = np.eye(4)
    if axe == "x":
        m[1:3, 1:3] = [[c, -s], [s, c]]
    elif axe == "y":
        m[0, 0], m[0, 2], m[2, 0], m[2, 2] = c, s, -s, c
    else:
        m[:2, :2] = [[c, -s], [s, c]]
    return m


def place(x, y, z):
    m = np.eye(4)
    m[:3, 3] = x, y, z
    return m


class Atelier:
    def __init__(self, largeur=520, hauteur=420):
        self.gl = moderngl.create_standalone_context(backend="egl")
        self.taille = largeur, hauteur
        self.ms = self.gl.framebuffer([self.gl.renderbuffer(self.taille, 4, samples=4, dtype="f2")], self.gl.depth_renderbuffer(self.taille, samples=4))
        self.lumiere = self.gl.texture(self.taille, 4, dtype="f2")
        self.brut, self.net = self.gl.framebuffer([self.lumiere]), self.gl.framebuffer([self.gl.texture(self.taille, 4)])
        self.fin = self.gl.program(vertex_shader="#version 330\nin vec2 p; out vec2 q; void main() { q = p * 0.5 + 0.5; gl_Position = vec4(p, 0.0, 1.0); }", fragment_shader=FIN)
        self.plein = self.gl.vertex_array(self.fin, [(self.gl.buffer(np.array([-1, -1, 3, -1, -1, 3], np.float32).tobytes()), "2f", "p")])
        corps = source("Objet.hlsl")
        self.objet = self.gl.program(vertex_shader=HLSL + self.sans_derivees(corps) + SOMMET, fragment_shader=HLSL + corps + PIXEL)
        self.decor = self.gl.program(vertex_shader=HLSL + self.sans_derivees(corps) + SOMMET, fragment_shader=HLSL + DECOR)
        eau = corps + source("EauDessous.hlsl", {"Objet.hlsl"})
        self.eau = self.gl.program(vertex_shader=HLSL + self.sans_derivees(corps) + SOMMET, fragment_shader=HLSL + eau + EAU)
        self.lueur = self.gl.program(vertex_shader=HLSL + source("Lueurs.hlsl") + LUEUR_SOMMET, fragment_shader=HLSL + source("Lueurs.hlsl") + LUEUR_PIXEL)
        self.detail = self.image(JEU / "Modeles" / "Resources" / "Facades" / "facade_detail.png", False)
        self.atlas = self.image(JEU / "Interface" / "Resources" / "EdsEtals" / "etals.jpg", True, 1)   # réduite avec les autres : la moitié au moins
        self.plat = self.gl.texture((1, 1), 4, bytes([128, 128, 255, 255]))
        self.sol = self.tampon(*self.boite())
        self.images = {}

    @staticmethod
    def sans_derivees(corps):
        """Le sommet ne prend que la lumière des lampes : le reste (dérivées d'écran) n'existe qu'au pixel."""
        a = corps.index("// La lumière des lampes reprise au pixel")
        return corps[:a] + "\n#endif\n"

    @staticmethod
    def boite():
        p = np.array([[-8, 0, -8], [-8, 0, 8], [8, 0, 8], [-8, 0, -8], [8, 0, 8], [8, 0, -8], [-8, 0, 1.6], [-8, 6, 1.6], [8, 6, 1.6], [-8, 0, 1.6], [8, 6, 1.6], [8, 0, 1.6]], np.float32)
        n = np.array([[0, 1, 0]] * 6 + [[0, 0, -1]] * 6, np.float32)
        return p, n, np.zeros((12, 4), np.float32), np.zeros((12, 2), np.float32), np.zeros((12, 4), np.float32)

    def image(self, chemin, couleur, saut=0):
        im = Image.open(chemin).convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM)
        for _ in range(saut):
            im = im.resize((im.width // 2, im.height // 2), Image.BOX)
        a = np.asarray(im).astype(np.float32) / 255
        if couleur:
            a = np.concatenate([lin(a[..., :3]), a[..., 3:]], -1).astype(np.float32)
        t = self.gl.texture(im.size, 4, a.tobytes(), dtype="f4")
        t.build_mipmaps()
        t.filter = moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR
        t.anisotropy = 4
        return t

    def tampon(self, p, n, t, uv, m):
        return self.gl.buffer(np.concatenate([p, n, t, uv, m], 1).astype(np.float32).tobytes())

    def regle(self, prog, **valeurs):
        for k, v in valeurs.items():
            if k in prog:
                prog[k].value = tuple(np.asarray(v, float).reshape(-1)) if np.size(v) > 1 else float(v)

    def rendre(self, dessins, oeil, cible, champ=34, avant=False, sale=(0.52, 0.44, 0.36, 0.35), lampes=None, sol=(0.085, 0.078, 0.07), lanterne=((-1.6, 2.6, -3.2), 8.0, 16.0), temps=2.0, eaux=(), lueurs=None):
        self.ms.use()
        self.ms.clear(*lin((0.05, 0.056, 0.075)), 1)
        self.gl.enable(moderngl.DEPTH_TEST)
        self.gl.disable(moderngl.CULL_FACE)
        vp = regarde(np.asarray(oeil, float), cible, champ, self.taille[0] / self.taille[1])
        lampes = lampes if lampes is not None else [((1.9, 2.2, 1.45), (1.0, 0.62, 0.30), 7.0, 11.0)]
        ou, teinte = np.zeros((40, 4)), np.zeros((40, 4))
        for i, (l, c, force, portee) in enumerate(lampes):
            ou[i] = (*l, 1 / portee ** 2)
            teinte[i, :3] = lin(c) * force
        communs = dict(oeil=oeil, fondCouleur=lin((0.72, 0.78, 0.9)) * 0.9, fondVers=(-0.196, 0.9397, -0.28), haut=lin((0.15, 0.16, 0.19)), cote=lin((0.12, 0.128, 0.152)), bas=lin((0.0675, 0.072, 0.0855)),
                       brume=lin((0.05, 0.056, 0.075)), lanterne=(*lanterne[0], 1 / lanterne[2] ** 2), lanterneTeinte=lin((1.0, 0.88, 0.72)) * lanterne[1], avant=1.0 if avant else 0.0, temps=temps,
                       _EdsObjet=(1.0, 9.0, 18.0, 1.0), _EdsObjetSale=sale, _EdsObjetFond=(0.16, 0.42, 0.35, 1.0), _EdsLampesNombre=float(len(lampes)))
        for prog in (self.objet, self.decor, self.eau):
            self.regle(prog, **communs)
            for nom, a in (("_EdsLampes", ou), ("_EdsLampesTeinte", teinte)):
                if nom in prog:
                    prog[nom].write(a[:prog[nom].array_length].astype(np.float32).tobytes())
            prog["vp"].write(vp.T.astype(np.float32).tobytes())
            if "_Detail" in prog:
                prog["_Detail"].value = 2
        self.detail.use(2)
        self.decor["pose"].write(np.eye(4, dtype=np.float32).tobytes())
        self.regle(self.decor, base=sol, code=0.0)
        self.tableau(self.decor, self.sol).render()
        for d in dessins:
            (d["couleur"] if "couleur" in d else self.atlas).use(0)
            (d.get("relief") or self.plat).use(1)
            self.objet["_BaseMap"].value, self.objet["_BumpMap"].value = 0, 1
            self.objet["pose"].write(d["pose"].T.astype(np.float32).tobytes())
            r = d.get("reglage", (0.45, 0.0, 0.2, 0.0))
            self.regle(self.objet, reglage=r, base=d.get("base", (0.56, 0.55, 0.55)), lueur=d.get("lueur", (0, 0, 0)), etat=d.get("etat", (0, 0, 0)), code=0.0 if "couleur" in d else 1.0, vif=1.0 if "couleur" in d else 0.72)
            self.tableau(self.objet, d["tampon"]).render()
        self.gl.enable(moderngl.BLEND)
        self.ms.depth_mask = False
        self.gl.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
        for e in eaux:
            self.eau["pose"].write(np.eye(4, dtype=np.float32).tobytes())
            self.regle(self.eau, **{k: v for k, v in e.items() if k != "tampon"})
            self.tableau(self.eau, e["tampon"]).render()
        if lueurs is not None:
            self.gl.blend_func = moderngl.ONE, moderngl.ONE
            vers = np.asarray(cible, float) - oeil
            droite = np.cross([0, 1, 0], vers)
            droite /= np.linalg.norm(droite)
            haut3 = np.cross(vers, droite)
            self.regle(self.lueur, oeil=oeil, droite=droite, haut3=haut3 / np.linalg.norm(haut3), temps=temps, _EdsLueurs=(1, 1, 1, 1))
            self.lueur["vp"].write(vp.T.astype(np.float32).tobytes())
            self.gl.vertex_array(self.lueur, [(lueurs, "3f 4f 3f 3f 3f", "p", "coin", "taille", "axe", "teinte")]).render()
        self.ms.depth_mask = True
        self.gl.disable(moderngl.BLEND)
        self.gl.copy_framebuffer(self.brut, self.ms)
        self.gl.disable(moderngl.DEPTH_TEST)
        self.net.use()
        self.lumiere.use(0)
        self.plein.render()
        return Image.frombytes("RGB", self.taille, self.net.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM)

    def tableau(self, prog, tampon):
        noms, forme = [], []
        for nom, f in (("p", 3), ("n", 3), ("t", 4), ("uv", 2), ("m", 4)):
            forme.append(f"{f}f" if nom in prog else f"{f * 4}x")
            if nom in prog:
                noms.append(nom)
        return self.gl.vertex_array(prog, [(tampon, " ".join(forme), *noms)])


def forme(atelier, q):
    """Un maillage du jeu, coins dépliés."""
    t = np.array(q["t"], int)
    f = [np.array(q[nom], np.float32).reshape(-1, k)[t] for nom, k in (("p", 3), ("n", 3), ("uv", 2), ("m", 4))]
    return f[0], atelier.tampon(f[0], f[1], np.zeros((len(t), 4), np.float32), f[2], f[3])


def objets(atelier, chemin):
    """Les objets dessinés par le code, prêts à poser."""
    sortie = {}
    for o in json.load(open(chemin, encoding="utf-8"))["objets"]:
        pieces = []
        for q in o["pieces"]:
            t = np.array(q["forme"]["t"], int)
            if not len(t):
                continue
            p, tampon = forme(atelier, q["forme"])
            pieces.append(dict(tampon=tampon, mouvement=q["mouvement"], pivot=q["pivot"], luit=q["luit"], bornes=(p.min(0), p.max(0)), triangles=len(t) // 3))
        sortie[o["nom"]] = pieces, lin(o["lueur"])
    return sortie


def poser(pieces, lueur, base=np.eye(4), pose=0.0):
    dessins = []
    for q in pieces:
        m = place(*q["pivot"])
        if q["mouvement"] == "Lever":
            m = m @ tour("x", 25 - 50 * pose)
        elif q["mouvement"] == "Blades":
            m = m @ tour("y", 20)
        elif q["mouvement"] == "Float":
            m = m @ tour("y", 15)
        elif q["mouvement"] == "Sink":
            m = m @ place(0, -0.02, 0)
        dessins.append(dict(tampon=q["tampon"], pose=base @ m, etat=lueur * 1.1 if q["luit"] else (0, 0, 0), base=np.maximum(lueur * 0.35, 0.02) if q["luit"] else (0.56, 0.55, 0.55)))
    return dessins


def cadre(bornes, taille, lacet=28, hauteur=24, champ=34):
    bas, haut = bornes
    centre = (bas + haut) / 2
    rayon = max(0.16, float(np.linalg.norm(haut - bas)) / 2)
    loin = rayon / math.sin(math.radians(champ / 2)) * 1.02
    a, b = math.radians(lacet), math.radians(hauteur)
    return centre + loin * np.array([math.sin(a) * math.cos(b), math.sin(b), -math.cos(a) * math.cos(b)]), centre


def planche(images, colonnes, chemin):
    l, h = images[0][1].size
    lignes = math.ceil(len(images) / colonnes)
    feuille = Image.new("RGB", (colonnes * (l + 4), lignes * (h + 4)), (28, 28, 30))
    for i, (nom, im) in enumerate(images):
        im = im.copy()
        ImageDraw.Draw(im).text((6, 4), nom, fill=(235, 225, 200))
        feuille.paste(im, (i % colonnes * (l + 4), i // colonnes * (h + 4)))
    feuille.save(chemin, quality=88)
    print(chemin)


def kit(atelier, chemin):
    """Un modèle du kit, son image au quart et son réglage (DungeonMatter.cs, lu tel quel)."""
    d = np.load(chemin)
    nom = pathlib.Path(chemin).stem
    texte = (RACINE / "src" / "EdS.Runtime" / "DungeonMatter.cs").read_text(encoding="utf-8")
    noms = dict(Plain=(1, 1, 1), Dark=(0, 0, 0), Seuil=(1.15, 0.62, 2.1), Ice=(0.5, 1.15, 1.9))
    trouve = re.search(r'\["' + nom + r'"\] = new KitMatter\((.*)\),\n', texte)
    nuance, cristal, lisse, humide, base, lueur = eval("(" + trouve.group(1) + ")", noms) if trouve else (0.7, 0, 0.2, 0, (1, 1, 1), (0, 0, 0))
    base_image = JEU / "Modeles" / "Resources" / str(d["kit"]) / nom
    p = d["p"].reshape(-1, 3).copy()
    p -= [(p[:, 0].min() + p[:, 0].max()) / 2, p[:, 1].min(), (p[:, 2].min() + p[:, 2].max()) / 2]
    k = 1.7 / max(np.ptp(p, 0))
    p = p * k
    return dict(tampon=atelier.tampon(p, d["n"].reshape(-1, 3), d["t"].reshape(-1, 4), d["uv"].reshape(-1, 2), np.zeros((len(p), 4), np.float32)), pose=np.eye(4), couleur=atelier.image(str(base_image) + "_couleur.jpg", True, QUART),
                relief=atelier.image(str(base_image) + "_normale.png", False, QUART), reglage=(nuance, cristal, lisse, humide), base=base, lueur=lueur, bornes=(p.min(0), p.max(0)))


def lieu(atelier, chemin, maillages):
    """Un dessous posé par « eds dessous-objets <json> <zone> » : murs droits à la place de l'enveloppe, le reste comme dans le jeu."""
    d = json.load(open(chemin, encoding="utf-8"))
    x0, z0, x1, z1 = d["aire"]
    faces, normales = [], []

    def quad(a, b, c, e, n):
        faces.extend([a, b, c, a, c, e])
        normales.extend([n] * 6)
    quad((x0, 0, z0), (x0, 0, z1), (x1, 0, z1), (x1, 0, z0), (0, 1, 0))
    for (a, b, c, e, dedans) in [(x0, z0, x1, z1, True)] + [(*m, False) for m in d["murs"]]:
        s = 1 if dedans else -1
        for p, q, n in (((a, b), (c, b), (0, 0, s)), ((a, e), (c, e), (0, 0, -s)), ((a, b), (a, e), (s, 0, 0)), ((c, b), (c, e), (-s, 0, 0))):
            quad((p[0], 0, p[1]), (p[0], 5, p[1]), (q[0], 5, q[1]), (q[0], 0, q[1]), n)
    zero = lambda n, k: np.zeros((n, k), np.float32)
    atelier.sol = atelier.tampon(np.array(faces, np.float32), np.array(normales, np.float32), zero(len(faces), 4), zero(len(faces), 2), zero(len(faces), 4))
    dessins = [dict(tampon=forme(atelier, m)[1], pose=np.eye(4)) for m in d["details"]]
    poses = {}
    for k in d["kit"]:
        f = pathlib.Path(maillages) / (k["modele"] + ".npz")
        if not f.exists():
            continue
        m = kit(atelier, f)
        a, b, c, e = k["boite"]
        bas, haut = m["bornes"]
        t = haut - bas
        tourne = (t[0] > t[2]) != (c - a > e - b) and abs(t[0] - t[2]) > 0.05 * max(t)
        sx, sz = ((e - b) / t[0], (c - a) / t[2]) if tourne else ((c - a) / t[0], (e - b) / t[2])
        sx, sz = min(sx, sz * 1.35), min(sz, sx * 1.35)
        m["pose"] = place((a + c) / 2, 0, (b + e) / 2) @ (tour("y", 90) if tourne else np.eye(4)) @ np.diag([sx, (sx + sz) / 2, sz, 1.0])
        dessins.append(m)
        poses[k["modele"], tuple(k["boite"])] = m["pose"], bas, haut
    eaux = []
    for e in d["eaux"]:
        p = np.array(e["p"], np.float32).reshape(-1, 4)
        if e["modele"]:
            trouve = poses.get((e["modele"], tuple(e["boite"])))
            if trouve is None:
                continue
            pose, bas, haut = trouve
            milieu, demi = (bas + haut) / 2, (haut - bas) / 2
            q = np.stack([milieu[0] + p[:, 0] * demi[0], p[:, 1] * haut[1], milieu[2] + p[:, 2] * demi[2], np.ones(len(p))], 1) @ pose.T
            p = np.concatenate([q[:, :3], p[:, 3:]], 1).astype(np.float32)
        p = p[np.array(e["t"], int)]
        n = len(p)
        haut = np.tile(np.array([0, 1, 0], np.float32), (n, 1))
        eaux.append(dict(tampon=atelier.tampon(p[:, :3], haut, zero(n, 4), zero(n, 2), np.concatenate([p[:, 3:], zero(n, 3)], 1)), bord=d["eau"]["bord"], large=d["eau"]["large"], ecume=d["eau"]["ecume"], courant=(d["eau"]["courant"], 0.0)))
    sommets = []
    for q in d["lueurs"]:
        for x, y in ((-1, -1), (1, 1), (1, -1), (-1, -1), (-1, 1), (1, 1)):
            sommets.append([q[1], q[2], q[3], x, y, q[0], q[4], q[5], q[6], q[7], *q[8:14]])
    lampes = [(l["ou"], l["couleur"], l["force"], l["portee"]) for l in d["lampes"]]
    return d, dessins, atelier.gl.buffer(np.array(sommets, np.float32).tobytes()), lampes, eaux


def main():
    fichier, maillages, sortie = sys.argv[1:4]
    os.makedirs(sortie, exist_ok=True)
    atelier = Atelier()
    prets = objets(atelier, fichier)
    for demande in sys.argv[4:] or ["planches", "kit"]:
        if demande == "planches":
            for titre, debut in (("mecanismes", ("levier", "mecanisme", "sceau", "heroique", "piege", "indice")), ("enigmes_tresors", ("enigme", "tresor")), ("details", ("detail",))):
                images = []
                for nom, (pieces, lueur) in prets.items():
                    if not nom.startswith(debut) or nom.startswith("detail") and nom.endswith("_b"):
                        continue
                    bornes = np.min([q["bornes"][0] + q["pivot"] for q in pieces], 0), np.max([q["bornes"][1] + q["pivot"] for q in pieces], 0)
                    oeil, cible = cadre(bornes, atelier.taille, 28)
                    base = np.eye(4) if not nom.startswith("detail") else tour("y", 180)
                    if nom.startswith("detail"):
                        base = place(0, 0, 0.35) @ base
                        cible = cible * [-1, 1, -1] + [0, 0, 0.35]
                        oeil = cible + np.array([0.62, 0.52, -1.0]) / 1.29 * np.linalg.norm(oeil - (bornes[0] + bornes[1]) / 2)
                    images.append((f"{nom}  {sum(q['triangles'] for q in pieces)} tri", atelier.rendre(poser(pieces, lueur, base), oeil, cible)))
                planche(images, 4, os.path.join(sortie, titre + ".jpg"))
        elif demande == "kit":
            images = []
            for chemin in sorted(pathlib.Path(maillages).glob("*.npz")):
                d = kit(atelier, chemin)
                oeil, cible = cadre(d["bornes"], atelier.taille, 30, 22)
                images.append((chemin.stem + " : avant", atelier.rendre([d], oeil, cible, avant=True)))
                images.append((chemin.stem + " : après", atelier.rendre([d], oeil, cible)))
            for i in range(0, len(images), 16):
                planche(images[i:i + 16], 4, os.path.join(sortie, f"kit_{i // 16 + 1}.jpg"))
        elif demande.startswith("lieu:"):   # lieu:<json>:<x>,<z>,<lacet>[,<hauteur>] ... : ce que voit un joueur
            _, chemin, *vues = demande.split(":")
            grand = Atelier(1120, 630)
            d, dessins, lueurs, lampes, eaux = lieu(grand, chemin, maillages)
            sale = {"Mine": (0.50, 0.41, 0.33, 0.12), "Crypt": (0.50, 0.48, 0.44, 0.15), "Sewer": (0.34, 0.38, 0.24, 0.65), "Gallery": (0.44, 0.40, 0.50, 0.1), "Drowned": (0.32, 0.42, 0.36, 0.85)}.get(d["theme"], (0.48, 0.45, 0.40, 0.5))
            for i, v in enumerate(vues):
                x, z, lacet, *h = (float(n) for n in v.split(","))
                oeil = np.array([x, h[0] if h else 2.4, z])
                a = math.radians(lacet)
                cible = oeil + [math.sin(a), -0.14 if not h else -0.3, math.cos(a)]
                grand.rendre(dessins, oeil, cible, champ=60, sale=sale, lampes=lampes, lueurs=lueurs, eaux=eaux, lanterne=((x, 2.6, z), 8.0, 16.0), temps=7.3).save(os.path.join(sortie, pathlib.Path(chemin).stem + f"_{i + 1}.jpg"), quality=90)
        elif demande.startswith("vue:"):
            nom = demande[4:]
            pieces, lueur = prets[nom]
            bornes = np.min([q["bornes"][0] + q["pivot"] for q in pieces], 0), np.max([q["bornes"][1] + q["pivot"] for q in pieces], 0)
            oeil, cible = cadre(bornes, atelier.taille)
            atelier.rendre(poser(pieces, lueur), oeil, cible).save(os.path.join(sortie, nom + ".jpg"), quality=92)


main()
