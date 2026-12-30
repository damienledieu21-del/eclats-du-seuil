"""V3.29.2 : aperçu hors de Unity de la rase campagne, avec les formules mêmes des shaders (Campagne.hlsl, FeuilleLumiere.hlsl, CampagneSol.hlsl, Sol.hlsl, lus tels quels).

    dotnet run --project src/EdS.Cli -c Release -- apercu-campagne <scène> --lieu min 1016 150 …
    python3 -I scripts/atelier/campagne/apercu.py <scène> <sortie> [vues, séparées par des virgules] [ambiances] [largeur]

OpenGL logiciel (moderngl, Mesa), numpy, Pillow. Places, maillages, images, teinte et hauteurs sont ceux que le jeu calcule. Ce qui n'est pas du jeu : les photos d'herbe et
de terre (dessinées ici, à la place de celles du catalogue), les bâtiments (de simples blocs), les herbes hautes, le ciel (un dégradé et la brume). CAMPAGNE=0 : sans la
campagne, pour comparer ; RELAIS=<m> : distance du relais entre les deux finesses. Une vue sans lieu à son nom prend le lieu le plus proche.
"""
import importlib.util
import json
import math
import os
import pathlib
import re
import sys

import moderngl
import numpy as np
from PIL import Image, ImageDraw

ICI = pathlib.Path(__file__).resolve().parent
_s = importlib.util.spec_from_file_location("sol_apercu", ICI.parent / "sol" / "apercu.py")
sol = importlib.util.module_from_spec(_s)
_s.loader.exec_module(sol)
lin = sol.lin

# Les photos de contrôle de Damien : oeil (x, z, hauteur au-dessus du sol), cible (x, z, hauteur).
VUES = {
    "min_nord": (1016, 150, 2.4, 1000, 230, 6), "min_ouest": (1010, 134, 2.4, 920, 140, 5), "min_haut": (1040, 110, 30, 980, 220, 4), "car_haut": (60, -60, 26, 110, 10, 0),
    "car_sud": (78, -40, 2.4, 80, -110, 4), "lac_nord": (0, -850, 2.4, 0, -760, 4), "ber_est": (-124, 1078, 2.4, -40, 1100, 4), "vil_haut": (60, 40, 34, 0, -20, 0),
    "val_haut": (370, 610, 26, 300, 560, 0), "vil_pont": (14, 6, 3, 2, -14, 0), "val_aval": (344, 642, 3, 300, 560, 0), "car_est": (78, -36, 2.4, 140, -30, 4),
    "fer_ouest": (-76, -44, 2.6, -160, -70, 4), "ber_haut": (-90, 1040, 26, -160, 1140, 4), "ouest": (-330, -26, 5, -430, 30, 2), "ouest_haut": (-330, -40, 40, -480, 60, 0),
    "lande": (1180, -400, 4, 1100, -330, 4), "fort": (1108, 700, 5, 1130, 800, 6), "arbre": (0, 0, 0, 0, 0, 0), "foret": (-300, 420, 6, -380, 520, 4),
}
CONSTANTES = "uniform vec4 _EdsSeasonTint, _PlanPlace, _EdsCampagnePlace; uniform float _EdsCampagneForce;\n"
GLOBALES = ("_EdsSolHerbe", "_EdsSolForces", "_EdsSolNeige", "_EdsSolEau", "_EdsSnowSun", "_EdsSnowShade", "_EdsGroundShine", "_EdsCampagneOeil", "_EdsCampagneHeros")
SAISONS = {"printemps": 0, "ete": 1, "automne": 2, "hiver": 3}
TEINTES = {1: (0.5, 0.5, 0.5, 0.0), 0: (0.49, 0.53, 0.44, 0.35), 2: (0.60, 0.50, 0.38, 0.55), 3: (0.55, 0.52, 0.45, 0.5)}


def source(nom):
    corps = sol.source(nom)
    for g in GLOBALES:
        corps = re.sub(r"^(half4|float4) " + g + ";", "uniform vec4 " + g + ";", corps, flags=re.M)
    corps = re.sub(r"^float4? _EdsCampagne(Place|Force);.*$", "", corps, flags=re.M)
    return re.sub(r"^float4 _EdsCampagneEssences\[13\];", "uniform vec4 _EdsCampagneEssences[13];", corps, flags=re.M)


HLSL = sol.HLSL + "#define fmod mod\n"
# Hors de la carte d'ombres (60 m) : au soleil, comme dans le jeu au-delà de la distance des ombres.
sol.COMMUN = sol.COMMUN.replace("return s / 9.0;", "vec3 z = abs(k - 0.5); return max(z.x, max(z.y, z.z)) > 0.495 ? 1.0 : s / 9.0;")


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
        self.textures()
        self.programmes()

    def octets(self, nom, *forme):
        return np.fromfile(self.d / nom, np.uint8).reshape(*forme)

    def image(self, a, repete=True, reductions=True):
        t = self.gl.texture((a.shape[1], a.shape[0]), a.shape[2] if a.ndim > 2 else 1, np.ascontiguousarray(a).tobytes(), dtype="f1" if a.dtype == np.uint8 else "f4")
        t.repeat_x = t.repeat_y = repete
        t.filter = (moderngl.LINEAR, moderngl.LINEAR)
        if reductions:
            t.build_mipmaps()
            t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
            t.anisotropy = 4.0
        return t

    def textures(self):
        cote, _, niveaux = self.s["feuilles"]
        f = self.gl.texture((cote, cote), 4, self.octets("feuilles0.rgba", cote, cote, 4).tobytes())
        f.build_mipmaps(0, niveaux - 1)
        for n in range(1, niveaux):
            f.write(self.octets(f"feuilles{n}.rgba", cote >> n, cote >> n, 4).tobytes(), level=n)
        f.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        f.repeat_x = f.repeat_y = False
        w, h = self.s["teinte"]
        a, b, c = sol.bruit(1024, 24, 1), sol.bruit(1024, 90, 2), sol.bruit(1024, 5, 3)
        pre = np.array([.075, .10, .03]) * np.clip(1 + .22 * a + .28 * b, .1, 3)[..., None]
        terre = np.array([.108, .083, .056]) * np.clip(1 + .13 * a + .20 * b + .10 * c, .2, 3)[..., None]
        x0, z0, W, H = self.s["region"]
        routes = Image.new("L", (W, H))
        d = ImageDraw.Draw(routes)
        for r in self.s["routes"]:
            d.line([(x - x0, z - z0) for x, z in r["points"]], fill=255, width=max(2, round(r["large"])), joint="curve")
        eau = Image.new("L", (W, H))
        d = ImageDraw.Draw(eau)
        for o in self.s["obstacles"]:
            if o["id"].startswith("riviere"):
                d.polygon([(x - x0, z - z0) for x, z in o["points"]], fill=255)
        mel = np.dstack([np.asarray(routes), np.asarray(eau)])
        self.t = {"_EdsCampagneFeuilles": f, "_EdsCampagneTeinte": self.image(self.octets("teinte.rgba", h, w, 4), False, False), "_EdsSolBruit": self.image(self.octets("bruit.rgba", 256, 256, 4)),
                  "_EdsSolPaves": self.image(self.octets("paves.rgba", 1024, 1024, 4)), "photoPre": self.image(pre.astype(np.float32)), "photoTerre": self.image(terre.astype(np.float32)),
                  "chemins": self.image(np.ascontiguousarray(mel), False, True)}

    def programmes(self):
        gl = self.gl
        self.p_sol = gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; out vec3 w; out vec3 g; void main() { w = p; g = n; gl_Position = vp * vec4(p, 1.0); }""", fragment_shader=HLSL + CONSTANTES + source("Sol.hlsl") + sol.COMMUN + """
in vec3 w; in vec3 g; out vec4 o; uniform sampler2D chemins, photoPre, photoTerre; uniform vec4 region;
void main() {
  vec2 lieu = w.xz - region.xy, ch = texture(chemins, lieu / region.zw).rg; float loin = distance(w, oeil);
  vec4 couches = vec4(0.0, 0.0, 1.0 - ch.r, ch.r);
  vec3 pre = texture(photoPre, lieu / 5.0).rgb / textureLod(photoPre, vec2(0.5), 20.0).rgb;
  vec3 terre = texture(photoTerre, lieu / 5.0).rgb, chemin = texture(photoTerre, lieu / 4.0 + 0.3).rgb * vec3(1.15, 1.1, 1.0);
  SolPoint s = SolCalcul(w.xz, lieu, couches, 0.0, terre, vec3(0.2), pre, chemin, terre, vec2(0.0), loin, neigeSol, 1.0);
  vec3 geo = normalize(g), n = normalize(geo + vec3(-s.pente.x, 0.0, -s.pente.y)), v = normalize(oeil - w);
  vec3 c = SolEclaire(s, n, v, vers, soleilCouleur * ombre(w), ambiance(n), vec3(0.0), 1.0);
  c = mix(c, vec3(0.035, 0.085, 0.13) + 0.25 * zenith, step(0.5, ch.g) * 0.85);
  o = vec4(voile(c, w), 1.0);
}""")
        commun = HLSL + source("Campagne.hlsl")
        sommet = commun + """
uniform mat4 vp; uniform float loinPart, coupe, temps; uniform vec3 coin;
in vec3 p; in vec4 n; in vec4 c; in vec4 q; in vec4 e;
out vec3 w; out vec3 k; out vec4 t; out vec4 f; out vec2 m;
void main() {
  float plein = step(CAMPAGNE_PLEIN - 0.5, q.z);
  vec3 lieu = p + coin, milieu = lieu - e.xyz;
  lieu = milieu + e.xyz * CampagneTaille(milieu, q.w, loinPart, coupe);
  lieu += CampagneVent(milieu, n.w / 127.0, temps);
  w = lieu; k = n.xyz / 127.0; t = c; m = vec2(plein, plein > 0.5 ? q.z - CAMPAGNE_PLEIN : q.z);
  f = vec4(plein > 0.5 ? q.xy : CampagneRameau(q.xy, q.z, q.w), mod(q.z, 16.0), q.w);
  gl_Position = vp * vec4(lieu, 1.0);
}"""
        self.p_camp = gl.program(vertex_shader=sommet, fragment_shader=commun + "TEXTURE2D(_EdsSolBruit);\nTEXTURE2D(_EdsSolPaves);\n" + sol.COMMUN + """
in vec3 w; in vec3 k; in vec4 t; in vec4 f; in vec2 m; out vec4 o; uniform float seuil;
void main() {
  vec3 n = normalize(k), v = normalize(oeil - w), c; float traverse = 0.0;
  if (m.x > 0.5) {
    vec2 u = f.xy; if (m.y < 0.5) u *= vec2(2.4, 0.55); else if (m.y > 2.5) u *= vec2(0.8, 3.0);
    c = CampagnePlein(t.rgb, m.y, texture(_EdsSolBruit, u / 0.9), texture(_EdsSolBruit, u / 4.3 + 0.2), texture(_EdsSolPaves, f.xy / 3.0), n.y);
  } else {
    vec4 i = texture(_EdsCampagneFeuilles, f.xy);
    if (i.a < seuil) discard;
    int e = int(f.z + 0.5);
    c = CampagneFeuille(i, _EdsCampagneEssences[e].rgb, t.rgb, e == 8 || e == 9 ? 1.0 : 0.0); traverse = i.b;
  }
  c = CampagneNeige(c, n.y, neigeSol);
  o = vec4(voile(CampagneEclaire(c, n, v, vers, soleilCouleur, ombre(w), ambiance(n), t.a, traverse, 1.0 - m.x), w), 1.0);
}""")
        self.p_noir = gl.program(vertex_shader=sommet, fragment_shader=commun + """
in vec3 w; in vec3 k; in vec4 t; in vec4 f; in vec2 m; uniform float seuil;
void main() { if (m.x < 0.5 && texture(_EdsCampagneFeuilles, f.xy).a < seuil) discard; }""")
        self.p_bloc = gl.program(vertex_shader="#version 330\nuniform mat4 vp; in vec3 p; in vec3 n; out vec3 w; out vec3 g; void main() { w = p; g = n; gl_Position = vp * vec4(p, 1.0); }",
                                 fragment_shader="#version 330\n" + sol.COMMUN + """
in vec3 w; in vec3 g; out vec4 o; void main() { vec3 n = normalize(g); o = vec4(voile(vec3(0.42, 0.38, 0.31) * (ambiance(n) + soleilCouleur * ombre(w) * max(dot(n, vers), 0.0)), w), 1.0); }""")
        self.p_ciel = gl.program(vertex_shader="#version 330\nout vec2 u; void main() { u = vec2(gl_VertexID & 1, gl_VertexID >> 1) * 4.0 - 1.0; gl_Position = vec4(u, 0.99999, 1.0); }",
                                 fragment_shader="""#version 330
in vec2 u; out vec4 o; uniform mat4 inv; uniform vec3 brume, zenith; void main() { vec4 a = inv * vec4(u, 1.0, 1.0), b = inv * vec4(u, 0.0, 1.0); vec3 d = normalize(a.xyz / a.w - b.xyz / b.w);
o = vec4(mix(brume, zenith, pow(clamp(d.y * 1.6, 0.0, 1.0), 0.6)), 1.0); }""")

    # --- Géométrie ---------------------------------------------------------------------------------------------------------------------------------------

    def grille(self, h, x0, z0, pas, garde=None):
        r, c = h.shape
        X, Z = np.meshgrid(x0 + np.arange(c) * pas, z0 + np.arange(r) * pas)
        dz, dx = np.gradient(h, pas)
        n = np.dstack([-dx, np.ones_like(h), -dz])
        n /= np.linalg.norm(n, axis=2)[..., None]
        v = np.dstack([X, h, Z, n]).reshape(-1, 6).astype(np.float32)
        i = (np.arange(r - 1)[:, None] * c + np.arange(c - 1)[None]).ravel()
        if garde is not None:
            mx, mz = X[:-1, :-1].ravel() + pas / 2, Z[:-1, :-1].ravel() + pas / 2
            i = i[garde(mx, mz)]
        index = np.stack([i, i + c, i + 1, i + 1, i + c, i + c + 1], 1).ravel().astype(np.int32)
        return self.gl.buffer(v.tobytes()), self.gl.buffer(index.tobytes())

    def lieu(self, nom, x, z):
        lieux = {l["nom"]: l for l in self.s["lieux"]}
        l = lieux.get(nom) or min(self.s["lieux"], key=lambda l: (l["x"] - x) ** 2 + (l["z"] - z) ** 2)
        gx, gz, n = l["sol"]
        n = int(n)
        near = np.fromfile(self.d / (l["nom"] + "_sol.f32"), np.float32).reshape(n, n)
        hw, hh, pas = self.s["hauteurs"]
        x0, z0, W, H = self.s["region"]
        loin = np.fromfile(self.d / "hauteurs.f32", np.float32).reshape(hh, hw)
        self.sol_h = lambda a, b: float(near[int(np.clip(round(b - gz), 0, n - 1)), int(np.clip(round(a - gx), 0, n - 1))]) if 0 <= a - gx < n and 0 <= b - gz < n else \
            float(loin[int(np.clip(round((b - z0) / pas), 0, hh - 1)), int(np.clip(round((a - x0) / pas), 0, hw - 1))])
        dehors = lambda a, b: ~((a > gx + 8) & (a < gx + n - 9) & (b > gz + 8) & (b < gz + n - 9)) & ((a - x) ** 2 + (b - z) ** 2 < 1000 ** 2)
        objets = [(self.p_sol, self.gl.vertex_array(self.p_sol, [(b, "3f 3f", "p", "n")], i), None) for b, i in (self.grille(near, gx, gz, 1), self.grille(loin - 0.15, x0, z0, pas, dehors))]
        # Les bâtiments : des blocs.
        v = []
        for o in self.s["obstacles"]:
            if o["bas"] or o["id"].split("_")[0].rstrip("0123456789") in ("arbre", "bois", "gorge", "ravin", "falaise", "haie", "eboulement"):
                continue
            pts = np.array(o["points"])
            if np.hypot(*(pts.mean(0) - [x, z])) > 700:
                continue
            y = min(self.sol_h(*p) for p in pts) - 0.3
            h = y + (1.2 if o["id"].startswith(("mur", "panneau")) else 4.5)
            m = pts.mean(0)
            for a, b in zip(pts, np.roll(pts, -1, 0)):
                e = np.array([b[1] - a[1], 0, a[0] - b[0]], float)
                e /= np.linalg.norm(e) + 1e-9
                if np.dot([e[0], e[2]], (a + b) / 2 - m) < 0:
                    e = -e
                A, B, C, D = (a[0], y, a[1]), (b[0], y, b[1]), (b[0], h, b[1]), (a[0], h, a[1])
                for q in (A, B, C, A, C, D):
                    v.append([*q, *e])
                for q in (D, C, (m[0], h + (0 if o["id"].startswith("mur") else 1.5), m[1])):
                    v.append([*q, 0, 1, 0])
        if v:
            objets.append((self.p_bloc, self.gl.vertex_array(self.p_bloc, [(self.gl.buffer(np.array(v, np.float32).tobytes()), "3f 3f", "p", "n")]), None))
        camp = []
        if os.environ.get("CAMPAGNE", "1") != "0":
            for q in l["pieces"]:
                b = self.gl.buffer((self.d / (q["fichier"] + ".sommets")).read_bytes())
                i = self.gl.buffer((self.d / (q["fichier"] + ".index")).read_bytes())
                f = "3f 4i1 4f1 4f2 4f2"
                camp.append((q, self.gl.vertex_array(self.p_camp, [(b, f, "p", "n", "c", "q", "e")], i), self.gl.vertex_array(self.p_noir, self.colonnes(self.p_noir, b, f), i)))
        return l, objets, camp

    def colonnes(self, p, b, f):
        noms = ("p", "n", "c", "q", "e")
        formes, gardes = [], []
        for nom, k in zip(noms, f.split()):
            if nom in p:
                formes.append(k)
                gardes.append(nom)
            else:
                formes.append({"3f": "12x", "4i1": "4x", "4f1": "4x", "4f2": "8x"}[k])
        return [(b, " ".join(formes), *gardes)]

    # --- Dessin ------------------------------------------------------------------------------------------------------------------------------------------

    def poser(self, p, valeurs):
        for nom, v in valeurs.items():
            if nom in p:
                if nom == "_EdsCampagneEssences":
                    p[nom].write(np.asarray(v, np.float32).tobytes())
                else:
                    p[nom].value = tuple(float(x) for x in np.ravel(v)) if np.ndim(v) else v
        for i, (nom, t) in enumerate(self.t.items()):
            if nom in p:
                t.use(i + 1)
                p[nom].value = i + 1

    def dessine(self, nom, ambiance="jour", saison="ete", essences=None):
        vx, vz, vy, cx, cz, cy = VUES[nom] if isinstance(nom, str) else nom
        l, objets, camp = self.lieu(nom if isinstance(nom, str) else "", vx, vz)
        A = {"jour": sol.JOUR, "soir": sol.SOIR, "nuit": sol.NUIT, "pluie": sol.PLUIE}[ambiance]
        oeil = np.array([vx, self.sol_h(vx, vz) + vy, vz], float)
        cible = np.array([cx, self.sol_h(cx, cz) + cy, cz], float)
        P = sol.vue_de(oeil, cible, 60, self.taille[0] / self.taille[1])
        haut = math.radians(A["haut"])
        # Le soleil des Vallons vient du sud (GroundPlan.TowardSun).
        vers = np.array([math.sin(math.radians(35)) * math.cos(haut), math.sin(haut), -math.cos(math.radians(35)) * math.cos(haut)])
        s = SAISONS[saison]
        neige = 0.65 if s == 3 else 0.0
        centre = oeil + (cible - oeil) / np.linalg.norm(cible - oeil) * 28
        O = self.ombre_vp(centre, vers, 60)
        x0, z0, W, H = self.s["region"]
        teinte = lambda c: sol.teinte(np.array(c))
        zenith = lin(A["zenith"])
        relais = float(os.environ.get("RELAIS", "110"))
        v = {"oeil": oeil, "vers": vers, "soleilCouleur": lin(A["sol"]) * A["force"] * (1.0 if ambiance != "nuit" else 1.0), "haut": lin(A["up"]), "cote": lin(A["side"]),
             "bas": lin(A["sdown"]) * neige / 0.65 + lin(A["down"]) * (1 - neige / 0.65), "brume": lin(A["brume"]), "brumeOu": (A["de"], A["a"]), "neigeSol": neige, "zenith": zenith,
             "region": (x0, z0, W, H), "_EdsSeasonTint": TEINTES[s], "_PlanPlace": (0, 0, 0, 0), "_EdsCampagnePlace": (x0, z0, 1 / W, 1 / H) if os.environ.get("CAMPAGNE", "1") != "0" else (0, 0, 0, 0),
             "_EdsSolHerbe": (1, 1, 1, 1), "_EdsSolForces": (1, 1, 1, 1), "_EdsSolNeige": (1, 1, 1, 1), "_EdsSolEau": (0, 0, 0, 0), "_EdsSnowSun": (*teinte(A["nsol"]), A["wrap"]),
             "_EdsSnowShade": (*teinte(A["nombre"]), 1), "_EdsGroundShine": (*lin(A["brume"]), 0), "_EdsCampagneOeil": (*oeil, relais), "_EdsCampagneHeros": (*(oeil + (0, -9999, 0)), 0.01),
             "_EdsCampagneEssences": essences if essences is not None else self.essences(s), "seuil": 0.5, "_EdsCampagneForce": 1.0, "temps": 3.0}
        gl = self.gl
        gl.disable(moderngl.CULL_FACE)
        self.ombre.use()
        self.ombre.clear(depth=1.0)
        self.poser(self.p_noir, {**v, "coupe": 0.0})
        self.p_noir["vp"].write(O.T.astype(np.float32).tobytes())
        for q, _, noir in camp:
            if q["loin"]:
                continue
            self.p_noir["coin"].value = (q["x"], 0.0, q["z"])
            self.p_noir["loinPart"].value = 0.0
            noir.render()
        self.plein.use()
        self.plein.clear(0, 0, 0, 1)
        gl.disable(moderngl.DEPTH_TEST)
        self.p_ciel["inv"].write(np.linalg.inv(P).T.astype(np.float32).tobytes())
        self.poser(self.p_ciel, v)
        gl.vertex_array(self.p_ciel, []).render(moderngl.TRIANGLES, vertices=3)
        gl.enable(moderngl.DEPTH_TEST)
        self.carte.use(15)
        for p in (self.p_sol, self.p_bloc, self.p_camp):
            self.poser(p, v)
            p["vp"].write(P.T.astype(np.float32).tobytes())
            if "ombreCarte" in p:
                p["ombreCarte"].value = 15
                p["ombreVP"].write(O.T.astype(np.float32).tobytes())
        for _, a, _ in objets:
            a.render()
        self.p_camp["coupe"].value = 1.0
        n = 0
        for q, a, _ in camp:
            self.p_camp["coin"].value = (q["x"], 0.0, q["z"])
            self.p_camp["loinPart"].value = 1.0 if q["loin"] else 0.0
            a.render()
            n += q["triangles"]
        gl.copy_framebuffer(self.plat, self.plein)
        x = np.frombuffer(self.plat.read(components=4, dtype="f2"), np.float16).reshape(self.taille[1], self.taille[0], 4)[::-1, :, :3].astype(float)
        x = sol.tons(np.maximum(x, 0) * 2 ** 0.35)
        gris = x.mean(-1, keepdims=True)
        x = np.clip(gris + (x - gris) * (1 + A["sat"] / 100), 0, 1)
        return Image.fromarray((x * 255 + 0.5).astype(np.uint8)), n

    def essences(self, s):
        return np.array(json.loads((self.d / "essences.json").read_text())[s], np.float32)

    def ombre_vp(self, centre, vers, demi):
        f = -vers
        a = np.cross([0, 1, 0], f)
        a /= np.linalg.norm(a)
        b = np.cross(f, a)
        v = np.eye(4)
        v[:3, :3] = [a, b, f]
        v[:3, 3] = -v[:3, :3] @ (centre + vers * 150)
        p = np.diag([1 / demi, 1 / demi, 2 / 300, 1.0])
        p[2, 3] = -1
        return p @ v


def principal():
    dossier, sortie = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    sortie.mkdir(parents=True, exist_ok=True)
    vues = sys.argv[3].split(",") if len(sys.argv) > 3 and sys.argv[3] else [v for v in VUES if v != "arbre"]
    ambiances = sys.argv[4].split(",") if len(sys.argv) > 4 and sys.argv[4] else ["jour"]
    w = int(sys.argv[5]) if len(sys.argv) > 5 else 1138
    scene = Scene(dossier, (w, w * 739 // 1138))
    for i, vue in enumerate(vues):   # une vue à soi : nom=x/z/hauteur/x/z/hauteur
        if "=" in vue:
            vues[i], valeurs = vue.split("=")
            VUES[vues[i]] = tuple(float(v) for v in valeurs.split("/"))
    for vue in vues:
        for a in ambiances:
            moment, _, saison = a.partition("-")
            image, n = scene.dessine(vue, moment, saison or "ete")
            nom = f"{vue}_{a}.png" if a != "jour" else f"{vue}.png"
            image.save(sortie / nom)
            print(nom, n, "triangles envoyés")


if __name__ == "__main__":
    principal()
