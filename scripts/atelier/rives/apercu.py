"""V3.29.1 : aperçu hors de Unity des rives et des chemins de la campagne, avec les formules mêmes des shaders (Sol.hlsl, Berge.hlsl, lus tels quels).

    dotnet run --project src/EdS.Cli -c Release -- apercu-rives <scène> <x> <z> [--loin]
    python3 scripts/atelier/rives/apercu.py <scène> <sortie> <vue> [<vue> …]

Une vue : « nom:x,z,hauteur,x,z,hauteur[,champ] » (œil, cible ; les places des photos du jeu). Le sol, les rives, les plantes et les pierres sont ceux
que le jeu calcule ; l'eau imite celle du jeu (reflet du ciel d'autant plus fort qu'on la regarde de biais, fond vu par transparence près du bord) ;
les pontons, les murs et les maisons sont des blocs ; il n'y a pas d'arbres. L'image juge les formes, les largeurs et les tons, pas le rendu final.
"""
import math
import pathlib
import sys

import moderngl
import numpy as np

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "sol"))
import apercu as sol  # noqa: E402

BRUME = sol.lin(sol.JOUR["brume"])


class Scene(sol.Scene):
    def images(self):
        # Pas de place pavée ici : un plan vide.
        (self.d / "plan.rgba").write_bytes(np.zeros((512, 512, 4), np.uint8).tobytes())
        super().images()

    def lire(self, nom, k, genre=np.float32):
        return np.fromfile(self.d / nom, genre).reshape(-1, k)

    def batiments(self):
        self.o_decor, blanc = [], self.texture(np.full((1, 1, 3), 200, np.uint8), floue=False)
        boites = {(.42, .38, .32, 1): [], (.2, .15, .1, 1): []}

        def boite(couleur, base, y0, y1):
            base = [np.array(p, float) for p in base]
            c = sum(base) / len(base)
            for i, a in enumerate(base):
                b = base[(i + 1) % len(base)]
                n = np.array([b[1] - a[1], a[0] - b[0]])
                n = n / (np.linalg.norm(n) + 1e-9) * (1 if n @ (a - c) > 0 else -1)
                q = [(a, y0), (b, y0), (b, y1), (a, y1)]
                for k in (0, 1, 2, 0, 2, 3):
                    boites[couleur].append([q[k][0][0], q[k][1], q[k][0][1], n[0], 0, n[1], 0, 0])
                for p in (c, a, b):
                    boites[couleur].append([p[0], y1, p[1], 0, 1, 0, 0, 0])
        for b in self.s["blocs"]:
            if not any(m in b["id"] for m in ("arbre", "bois", "roseliere")):
                boite((.42, .38, .32, 1), b["points"], b["pied"], b["pied"] + b["haut"])
        for o in self.s["objets"]:
            if o["genre"] == "Reeds":
                continue
            a, (l, h, w) = math.radians(o["lacet"]), o["taille"]
            u, v = np.array([math.cos(a), -math.sin(a)]) * l / 2, np.array([math.sin(a), math.cos(a)]) * w / 2
            c, haut = np.array([o["x"], o["z"]]), 1.38 if o["genre"].startswith("Jetty") else h
            boite((.2, .15, .1, 1), [c + u + v, c + u - v, c - u - v, c - u + v], o["y"] + (haut - .25 if o["genre"].startswith("Jetty") else 0), o["y"] + haut)
        c = [("p", 3), ("n", 3), ("uv", 2)]
        for couleur, v in boites.items():
            if v:
                self.o_decor.append((self.objet(self.p_decor, c, np.array(v)), self.objet(self.p_ombre, c, np.array(v)), blanc, couleur))
        # Les pierres et les racines.
        p, t = self.lire("solides.f32", 4), self.lire("solides.i32", 3, np.int32)
        for genre, couleur in ((0, (.19, .18, .155, 1)), (1, (.10, .075, .05, 1))):
            f = t[p[t[:, 0], 3] == genre] if len(t) else t
            if len(f):
                n = self.normales(p[:, :3], f)
                v = np.hstack([p[:, :3], n, np.zeros((len(p), 2))])
                self.o_decor.append((self.objet(self.p_decor, c, v, f.ravel()), self.objet(self.p_ombre, c, v, f.ravel()), blanc, couleur))
        self.nappes()

    @staticmethod
    def normales(p, t):
        n = np.zeros_like(p, dtype=float)
        k = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        for i in range(3):
            np.add.at(n, t[:, i], k)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

    def nappes(self):
        gl = self.gl
        self.p_berge = gl.program(vertex_shader="""#version 330
uniform mat4 vp; in vec3 p; in vec3 n; in vec4 k; out vec3 w; out vec3 q; out vec4 c; void main() { w = p; q = n; c = k; gl_Position = vp * vec4(p, 1.0); }""",
            fragment_shader=sol.HLSL + sol.source("Berge.hlsl") + sol.COMMUN + """
in vec3 w; in vec3 q; in vec4 c; out vec4 o; uniform sampler2D photoTerre; uniform float ronge;
void main() { float g = BergeGrain(w.xz), a = BergeOpacite(c.a, g, ronge); if (a < 0.02) discard; vec3 n = normalize(q);
  vec3 photo = clamp(texture(photoTerre, w.xz / 4.0).rgb / textureLod(photoTerre, vec2(0.5), 16.0).rgb, 0.0, 2.6);
  o = vec4(voile(BergeTeinte(w.xz, c.rgb, photo, g, ronge) * (ambiance(n) + soleilCouleur * ombre(w) * max(dot(n, vers), 0.0)), w), a); }""")
        self.p_eau = gl.program(vertex_shader="#version 330\nuniform mat4 vp; in vec3 p; out vec3 w; void main() { w = p; gl_Position = vp * vec4(p, 1.0); }",
            fragment_shader=sol.HLSL + sol.source("Berge.hlsl") + sol.COMMUN + """
in vec3 w; out vec4 o; uniform sampler2D dessous; uniform vec2 ecran;
void main() {
  float n = 0.1, f = 900.0, d = distance(w, oeil), z = texture(dessous, gl_FragCoord.xy / ecran).r * 2.0 - 1.0, ici = gl_FragCoord.z * 2.0 - 1.0;
  float epais = max(2.0*n*f/(f+n-z*(f-n)) - 2.0*n*f/(f+n-ici*(f-n)), 0.0), fond = 1.0 - exp(-epais * 1.1);
  vec2 r = (vec2(BergeBruit(w.xz * 1.9), BergeBruit(w.xz * 1.9 + 40.0)) + vec2(BergeBruit(w.xz * 4.7 + 9.0), BergeBruit(w.xz * 4.7 + 70.0)) * 0.6 - 0.8) * 0.22 / (1.0 + d * 0.02);
  vec3 v = normalize(oeil - w), m = normalize(vec3(r.x, 1.0, r.y)), e = reflect(-v, m); e.y = abs(e.y);
  float face = max(dot(m, v), 0.0), renvoi = 0.03 + 0.97 * pow(1.0 - face, 4.0);
  vec3 ciel = mix(brume, zenith * 0.55, pow(clamp(e.y, 0.0, 1.0), 0.45));
  vec3 corps = vec3(0.015, 0.060, 0.065) * (ambiance(vec3(0, 1, 0)) + soleilCouleur * 0.5);
  float a = max(clamp(fond * 0.9, 0.0, 1.0), renvoi);
  o = vec4(voile(mix(corps, ciel, renvoi / max(a, 0.001)), w), a); }""")
        c = [("p", 3), ("n", 3), ("k", 4)]
        self.o_nappes = {}
        for nom in ("rive", "voile", "rubans"):
            v, t = self.lire(nom + ".f32", 7), self.lire(nom + ".i32", 3, np.int32)
            self.o_nappes[nom] = self.objet(self.p_berge, c, np.hstack([v[:, :3], self.normales(v[:, :3], t), v[:, 3:]]), t.ravel()) if len(t) else None
        e = self.lire("eau.f32", 3)
        self.o_eau = self.objet(self.p_eau, [("p", 3)], e) if len(e) else None
        self.fond = gl.depth_texture(self.taille)
        self.fond.compare_func = ""
        self.sous = gl.framebuffer(gl.renderbuffer(self.taille, 4, dtype="f2"), self.fond)

    def touffes(self):
        self.lots = self.lire("touffes.f32", 6)
        # La forme d'une touffe de l'aperçu du sol, et une plus haute et raide pour les roseaux.
        r, formes = np.random.default_rng(7), []
        for brins, haut, large, penche, rayon in ((16, (.20, .55), .018, .27, .15), (11, (.5, .8), .012, .16, .16)):
            v = []
            for b in range(brins):
                a, rr, lace = r.random() * 6.283, math.sqrt(r.random()) * rayon, r.random() * 6.283
                h, w0, p, cx, cz, ux, uz = r.uniform(*haut), large * r.uniform(.6, 1.3), penche * r.random(), rr * math.cos(a), rr * math.sin(a), math.cos(lace), math.sin(lace)
                rang = []
                for k in range(5):
                    t = k / 4
                    w = w0 * (1 - t) ** .7
                    x, y, z = cx + ux * p * t * t, h * t * (1 - .15 * t), cz + uz * p * t * t
                    rang.append([[x - uz * w, y, z + ux * w, ux * .8, .5, uz * .8, b / 16, t], [x + uz * w, y, z - ux * w, ux * .8, .5, uz * .8, b / 16, t]])
                for k in range(4):
                    (i, j), (s, t) = rang[k], rang[k + 1]
                    v += [i, j, s, s, j, t]
            formes.append(np.array(v))
        self.formes = formes

    def rendre(self, vue):
        gl = self.gl
        x, z, h, tx, tz, th, *champ = vue
        oeil = np.array([x, self.hauteur(x, z) * (self.hauteur(x, z) > 0) + h, z])
        cible = (tx, max(self.hauteur(tx, tz), 0) + th, tz)
        vp = sol.vue_de(oeil, cible, champ[0] if champ else 55, self.taille[0] / self.taille[1])
        l = sol.JOUR
        tour, haut = math.radians(sol.SOLEIL_TOUR), math.radians(l["haut"])
        vers = -np.array([math.cos(haut) * math.sin(tour), -math.sin(haut), math.cos(haut) * math.cos(tour)])
        s = np.cross([0, 1, 0], -vers)
        s /= np.linalg.norm(s)
        v = np.eye(4)
        v[:3, :3] = [s, np.cross(-vers, s), -vers]
        sens = np.array([tx - x, 0, tz - z]) / max(math.hypot(tx - x, tz - z), 1e-6)
        v[:3, 3] = -v[:3, :3] @ (np.array([x, 0, z]) + sens * 38)
        ov = np.diag([1 / 45, 1 / 45, 1 / 120, 1]) @ v
        mat = lambda m: m.astype(np.float32).T.tobytes()
        self.ombre.use()
        gl.viewport = (0, 0, 4096, 4096)
        self.ombre.clear(depth=1.0)
        self.p_ombre["vp"].write(mat(ov))
        for _, o, _, _ in self.o_decor:
            o.render()
        px, pz, pc = self.s["plan"]
        g = {"vp": mat(vp), "ombreVP": mat(ov), "oeil": oeil, "vers": vers, "soleilCouleur": sol.lin(l["sol"]) * l["force"], "haut": sol.lin(l["up"]), "cote": sol.lin(l["side"]), "bas": sol.lin(l["down"]),
             "brume": BRUME, "brumeOu": (l["de"], l["a"]), "neigeSol": 0, "neige": 0, "zenith": sol.lin(l["zenith"]), "fenetre": (*self.s["fenetre"], 0), "planCoin": (px, pz), "ecran": self.taille,
             "_EdsSnowSun": (1, 1, 1, .15), "_EdsSnowShade": (1, 1, 1, 1), "_EdsGroundShine": (*BRUME, l["brille"]), "_EdsSeasonTint": (.5, .5, .5, 0), "_EdsSolHerbe": (1, 1, 1, 1),
             "_PlanPlace": (px, pz, 1 / pc, 0), "_EdsSolForces": (1, 1, 1, 1), "_EdsSolNeige": (1, 1, 1, 1), "_EdsSolEau": (0, 0, 0, 0)}
        self.carte.use(9)
        for k, t in enumerate(self.t.values()):
            t.use(k)
        for p in (self.p_sol, self.p_herbe, self.p_decor, self.p_berge, self.p_eau):
            for nom, valeur in g.items():
                if nom in p:
                    p[nom].write(valeur) if isinstance(valeur, bytes) else setattr(p[nom], "value", tuple(float(a) for a in valeur) if np.ndim(valeur) else float(valeur))
            for k, nom in enumerate(self.t):
                if nom in p:
                    p[nom].value = k
            if "ombreCarte" in p:
                p["ombreCarte"].value = 9
        self.p_eau["dessous"].value = 10
        self.p_decor["image"].value = 8
        d = np.hypot(self.lots[:, 0] - x, self.lots[:, 2] - z) if len(self.lots) else np.zeros(0)
        c = [("p", 3), ("n", 3), ("uv", 2)]
        herbes = [(self.objet(self.p_herbe, c, f, par=([("ou", 4), ("genre", 2)], lot)), len(lot)) for k, f in enumerate(self.formes)
                  for lot in [np.hstack([self.lots[:, :5], np.zeros((len(self.lots), 1), np.float32)])[(self.lots[:, 5] == k) & (d < 68)]] if len(lot)] if len(self.lots) else []
        gl.enable(moderngl.DEPTH_TEST)
        for but in (self.sous, self.plein):
            but.use()
            gl.viewport = (0, 0, *self.taille)
            but.clear(*(BRUME * .5 + sol.lin(l["zenith"]) * .5), 1, depth=1.0)
            gl.disable(moderngl.BLEND)
            self.o_sol.render()
            for o, _, t, uni in self.o_decor:
                t.use(8)
                self.p_decor["uni"].value = uni
                o.render()
            for o, n in herbes:
                o.render(instances=n)
            gl.enable(moderngl.BLEND)
            gl.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
            for nom in ("rive", "rubans"):
                if self.o_nappes[nom]:
                    self.p_berge["ronge"].value = 1
                    self.o_nappes[nom].render()
        self.fond.use(10)
        if self.o_eau:
            self.plein.depth_mask = False
            self.o_eau.render()
            self.plein.depth_mask = True
        if self.o_nappes["voile"]:
            self.p_berge["ronge"].value = .2
            self.o_nappes["voile"].render()
        gl.disable(moderngl.BLEND)
        gl.copy_framebuffer(self.plat, self.plein)
        a = np.frombuffer(self.plat.read(components=3, dtype="f2"), np.float16).reshape(self.taille[1], self.taille[0], 3)[::-1].astype(np.float64)
        k = sol.tons(a * 2 ** .35)
        gris = k @ [0.2126, 0.7152, 0.0722]
        return sol.Image.fromarray((np.clip(gris[..., None] + (k - gris[..., None]) * (1 + l["sat"] / 100), 0, 1) * 255 + .5).astype(np.uint8))


def main():
    dossier, sortie, vues = sys.argv[1], pathlib.Path(sys.argv[2]), sys.argv[3:]
    sortie.mkdir(parents=True, exist_ok=True)
    scene = Scene(dossier, (1138, 738))
    for vue in vues:
        nom, valeurs = vue.split(":")
        scene.rendre([float(v) for v in valeurs.split(",")]).save(sortie / (nom + ".png"))


if __name__ == "__main__":
    main()
