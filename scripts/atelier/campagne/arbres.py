"""V3.29.2 : les arbres de l'atelier vus hors de Unity, avant et après la correction du feuillage, et la correction de couleur de leurs imposteurs.

    <python de Blender> scripts/atelier/campagne/arbres.py extraire <dossier>          # les maillages LOD1 et LOD2 des FBX (module bpy)
    python3 -I scripts/atelier/campagne/arbres.py voir <dossier> <image.png>            # avant / après, de près, de loin et en imposteur
    python3 -I scripts/atelier/campagne/arbres.py imposteurs <dossier>                  # la table d'AtelierTrees.ImpostorGain

La lumière est celle de midi (LightTable, reprise par sol/apercu.py) ; le calcul d'URP (soleil, ciel, reflets) est recopié ici, FeuilleLumiere.hlsl est lu tel quel. Le reflet du
ciel est un dégradé : l'image juge la cause et les couleurs, pas le rendu final de Unity.
"""
import importlib.util
import math
import pathlib
import sys

import numpy as np

ICI = pathlib.Path(__file__).resolve().parent
RACINE = ICI.parents[2]
ARBRES = RACINE / "unity" / "Assets" / "EdS" / "Modeles" / "Arbres"
ESSENCES = ["chene", "hetre", "chataignier", "bouleau", "epicea", "pin", "saule", "aulne", "cypres", "pommier", "poirier", "mort", "foudroye", "corrompu"]
SAISONS = ["printemps", "ete", "automne", "hiver"]
AGES = ["adulte_a", "adulte_c"]
# AtelierTrees.LeafTint : facteurs de lumière sur les feuillages d'été peints trop pâles.
FEUILLES = {("saule", 1): (0.50, 0.66, 0.50), ("bouleau", 1): (0.76, 0.84, 0.72), ("pommier", 1): (0.72, 0.82, 0.70), ("poirier", 1): (0.85, 0.90, 0.80), ("aulne", 1): (1.0, 0.98, 0.70),
            **{(e, 0): (0.76, 0.80, 0.62) for e in ESSENCES if e not in ("epicea", "pin", "cypres", "mort", "foudroye", "corrompu")}}


def extraire(dossier):
    import bpy
    dossier.mkdir(parents=True, exist_ok=True)
    for e in ESSENCES:
        for age in AGES:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=str(ARBRES / e / f"{e}_{age}.fbx"))
            for o in bpy.data.objects:
                if o.type != "MESH" or not o.name.endswith(("LOD1", "LOD2", "LOD3")):
                    continue
                m = o.data
                m.calc_loop_triangles()
                boucles = np.zeros(len(m.loop_triangles) * 3, int)
                m.loop_triangles.foreach_get("loops", boucles)
                poly = np.zeros(len(m.loop_triangles), int)
                m.loop_triangles.foreach_get("polygon_index", poly)
                mat = np.zeros(len(m.polygons), int)
                m.polygons.foreach_get("material_index", mat)
                lv = np.zeros(len(m.loops), int)
                m.loops.foreach_get("vertex_index", lv)
                p = np.zeros(len(m.vertices) * 3)
                m.vertices.foreach_get("co", p)
                n = np.zeros(len(m.loops) * 3)
                m.corner_normals.foreach_get("vector", n)
                uv = np.zeros(len(m.loops) * 2)
                m.uv_layers[0].uv.foreach_get("vector", uv)
                p, n, uv = p.reshape(-1, 3)[lv[boucles]], n.reshape(-1, 3)[boucles], uv.reshape(-1, 2)[boucles]
                p, n = p * [-1, 1, 1], n * [-1, 1, 1]      # Unity : repère main gauche
                noms = [x.name.split(".")[0] for x in m.materials]
                feuille = np.array([noms[k].endswith(("_Feuillage", "_Imposteur")) for k in mat[poly]]).repeat(3)
                ordre = np.arange(len(p)).reshape(-1, 3)[:, ::-1].ravel()
                np.savez_compressed(dossier / f"{o.name}.npz", v=np.hstack([p, n, uv, feuille[:, None]])[ordre].astype(np.float32))


def portee(essence, saison):
    """AtelierTrees.ImpostorGain : 1, le vert seulement ; 2, tout l'arbre."""
    return 2 if essence in ("pin", "mort", "foudroye", "corrompu") or saison >= 2 and essence not in ("epicea", "cypres") else 1


COMMUN = """
uniform vec3 oeil, vers, soleil, haut, cote, bas, brume, zenith; uniform vec2 brumeOu; uniform float apres;
vec3 ambiance(vec3 n) { return n.y > 0.0 ? mix(cote, haut, n.y) : mix(cote, bas, -n.y); }
vec3 reflet(vec3 r) { return r.y > 0.0 ? mix(brume, zenith, sqrt(r.y)) : mix(brume, bas * 0.5, min(1.0, -3.0 * r.y)); }
vec3 voile(vec3 c, vec3 w) { return mix(c, brume, clamp((distance(w, oeil) - brumeOu.x) / (brumeOu.y - brumeOu.x), 0.0, 1.0)); }
// UniversalFragmentPBR : une lumière, le ciel, son reflet (BRDF.hlsl, GlobalIllumination.hlsl).
vec3 pbr(vec3 a, vec3 n, vec3 v, float ombre, vec3 gi, float lisse, float f0) {
  float nl = clamp(dot(n, vers), 0.0, 1.0), nv = clamp(dot(n, v), 0.0, 1.0), p = 1.0 - lisse, r = max(p * p, 0.0078125), r2 = max(r * r, 6.1e-5);
  vec3 h = normalize(vers + v); float nh = clamp(dot(n, h), 0.0, 1.0), lh = clamp(dot(vers, h), 0.0, 1.0), d = nh * nh * (r2 - 1.0) + 1.00001;
  float s = r2 / (d * d * max(0.1, lh * lh) * (r * 4.0 + 2.0)), fr = pow(1.0 - nv, 4.0), rasant = clamp(lisse + f0, 0.0, 1.0);
  return a * (1.0 - f0) * (soleil * nl * ombre + gi) + f0 * s * soleil * nl * ombre + reflet(reflect(-v, n)) * (f0 + (rasant - f0) * fr) / (r2 + 1.0);
}
"""


def dessin():
    import moderngl
    s = importlib.util.spec_from_file_location("sol_apercu", ICI.parent / "sol" / "apercu.py")
    sol = importlib.util.module_from_spec(s)
    s.loader.exec_module(sol)
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None

    class Dessin:
        def __init__(self, taille):
            self.taille = taille
            gl = self.gl = moderngl.create_context(standalone=True, backend="egl")
            gl.enable(moderngl.DEPTH_TEST)
            self.plein = gl.framebuffer(gl.renderbuffer(taille, 4, samples=4, dtype="f2"), gl.depth_renderbuffer(taille, samples=4))
            self.plat = gl.framebuffer(gl.renderbuffer(taille, 4, dtype="f2"))
            self.carte = gl.depth_texture((2048, 2048))
            self.carte.compare_func = ""
            self.ombre = gl.framebuffer(depth_attachment=self.carte)
            self.p = gl.program(vertex_shader="#version 330\nuniform mat4 vp; uniform vec3 pied; uniform vec4 st; uniform float lacet; in vec3 p; in vec3 n; in vec2 uv; in float f; out vec3 w, k; out vec2 u; out float g;\n"
                                "void main() { float c = cos(lacet), s = sin(lacet); w = vec3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z) + pied; k = vec3(c * n.x + s * n.z, n.y, -s * n.x + c * n.z); u = uv + st.zw; g = f; gl_Position = vp * vec4(w, 1.0); }",
                                fragment_shader=sol.HLSL + sol.source("FeuilleLumiere.hlsl") + COMMUN + """
in vec3 w, k; in vec2 u; in float g; out vec4 o; uniform sampler2D feuille, ecorce, ombreCarte; uniform mat4 ombreVP; uniform vec4 imposteur; uniform vec3 propre; uniform float trans, ete, avecOmbre;
float ombre(vec3 q) { vec4 a = ombreVP * vec4(q + vers * 0.10, 1.0); vec3 z = a.xyz * 0.5 + 0.5, e = abs(z - 0.5); if (avecOmbre < 0.5 || max(e.x, max(e.y, e.z)) > 0.495) return 1.0; return step(z.z - 0.0012, texture(ombreCarte, z.xy).r); }
void main() {
  vec3 n = normalize(k), v = normalize(oeil - w), houppier = n; vec4 a = g > 0.5 ? texture(feuille, u) : vec4(texture(ecorce, u).rgb, 1.0); a.rgb = pow(a.rgb, vec3(2.2));
  if (a.a < 0.5) discard;
  a.rgb *= mix(vec3(1.0), propre, apres * g * step(imposteur.a, 0.5));
  vec3 geo = normalize(cross(dFdx(w), dFdy(w))); bool face = dot(geo, v) > 0.0; bool devant = gl_FrontFacing;
  vec3 c;
  if (apres < 0.5) {
    if (!devant) n = -n;
    if (imposteur.a > 0.5) n = v;
    c = pbr(a.rgb, n, v, ombre(w), ambiance(n), 0.15, 0.04) + a.rgb * soleil * pow(clamp(dot(-v, vers), 0.0, 1.0), 4.0) * trans * g * ombre(w);
  } else {
    if (imposteur.a > 0.5) { vec2 q = fract(u * vec2(8.0, 4.0)) * 2.0 - 1.0; vec3 t = normalize(cross(vec3(0, 1, 0), v)); n = normalize(t * q.x * 1.3 + vec3(0, 1, 0) * (q.y * 1.1 + 0.25) + v * 0.55); a.rgb = FeuilleImposteur(a.rgb, imposteur); }
    vec3 gi = mix(ambiance(n), FeuilleCiel(ambiance(n)), g);
    c = pbr(a.rgb, n, v, ombre(w), gi, 0.15 * (1.0 - g), mix(0.04, 0.012, g));
    c += FeuilleTraverse(a.rgb, clamp(dot(-v, vers), 0.0, 1.0), dot(houppier, vers)) * soleil * trans * 1.3 * g * max(ombre(w), 0.6 * ombre(w + vers * 1.1));
  }
  float haut = max(c.r, max(c.g, c.b));
  if (haut > 0.22 && ete > 0.5) c *= mix(1.0, (0.22 + 0.2 * (1.0 - exp(-(haut - 0.22) / 0.2))) / haut, clamp((a.g - a.r) * 25.0, 0.0, 1.0));
  o = vec4(voile(c, w), 1.0);
}""")
            self.fond = gl.program(vertex_shader="#version 330\nuniform mat4 vp; in vec3 p; out vec3 w; void main() { w = p; gl_Position = vp * vec4(p, 1.0); }", fragment_shader="#version 330\n" + COMMUN + """
in vec3 w; out vec4 o; uniform sampler2D ombreCarte; uniform mat4 ombreVP; void main() { vec4 a = ombreVP * vec4(w, 1.0); vec3 z = a.xyz * 0.5 + 0.5, e = abs(z - 0.5); float s = max(e.x, max(e.y, e.z)) > 0.495 ? 1.0 : step(z.z - 0.0015, texture(ombreCarte, z.xy).r);
o = vec4(voile(vec3(0.074, 0.106, 0.031) * (soleil * vers.y * s + haut) * (1.0 + 0.0 * apres), w), 1.0); }""")
            self.noir = gl.program(vertex_shader="#version 330\nuniform mat4 vp; uniform vec3 pied; uniform float lacet; in vec3 p; in vec2 uv; in float f; out vec2 u; out float g;\n"
                                   "void main() { float c = cos(lacet), s = sin(lacet); u = uv; g = f; gl_Position = vp * vec4(vec3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z) + pied, 1.0); }",
                                   fragment_shader="#version 330\nin vec2 u; in float g; uniform sampler2D feuille; void main() { if (g > 0.5 && texture(feuille, u).a < 0.5) discard; }")
            self.images, self.mailles, self.sol = {}, {}, sol
            self.demi = 26.0

        def image(self, chemin):
            if chemin not in self.images:
                a = np.asarray(Image.open(chemin).convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM))
                t = self.gl.texture((a.shape[1], a.shape[0]), 4, a.tobytes())
                t.build_mipmaps()
                t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
                self.images[chemin] = t
            return self.images[chemin]

        def maille(self, dossier, nom):
            if nom not in self.mailles:
                v = np.load(dossier / f"{nom}.npz")["v"]
                b = self.gl.buffer(v.tobytes())
                self.mailles[nom] = (self.gl.vertex_array(self.p, [(b, "3f 3f 2f 1f", "p", "n", "uv", "f")]), self.gl.vertex_array(self.noir, [(b, "3f 12x 2f 1f", "p", "uv", "f")]), v)
            return self.mailles[nom]

        def scene(self, dossier, poses, oeil, cible, champ, apres, saison=1, ombres=True, gains=None, sol_=True, ambiance=None, fond=None):
            """poses : (essence, âge, niveau, x, z, lacet)."""
            gl, A = self.gl, ambiance or self.sol.JOUR
            lin = self.sol.lin
            haut = math.radians(A["haut"])
            vers = np.array([math.sin(math.radians(35)) * math.cos(haut), math.sin(haut), -math.cos(math.radians(35)) * math.cos(haut)])
            P = self.sol.vue_de(np.array(oeil, float), cible, champ, self.taille[0] / self.taille[1])
            f = -vers
            a = np.cross([0, 1, 0], f)
            a /= np.linalg.norm(a)
            V = np.eye(4)
            V[:3, :3] = [a, np.cross(f, a), f]
            V[:3, 3] = -V[:3, :3] @ (np.array([cible[0], 6, cible[2]]) + vers * 80)
            O = np.diag([1 / self.demi, 1 / self.demi, 2 / 160, 1.0])
            O[2, 3] = -1
            O = O @ V
            commun = {"oeil": oeil, "vers": vers, "soleil": lin(A["sol"]) * A["force"], "haut": lin(A["up"]), "cote": lin(A["side"]), "bas": lin(A["down"]), "brume": lin(A["brume"]), "zenith": lin(A["zenith"]),
                      "brumeOu": (A["de"], A["a"]), "apres": float(apres), "ete": float(saison == 1), "avecOmbre": float(ombres)}
            gl.disable(moderngl.CULL_FACE)
            self.ombre.use()
            self.ombre.clear(depth=1.0)

            def poser(p, x, z, lacet):
                p["pied"].value = (x, 0.0, z)
                p["lacet"].value = lacet
            for e, age, niveau, x, z, lacet in poses:
                if niveau == 3 or not ombres:
                    continue
                _, noir, _ = self.maille(dossier, f"{e}_{age}_LOD{niveau}")
                self.image(ARBRES / e / "textures" / f"{e}_feuillage_{SAISONS[saison]}_couleur.png").use(0)
                self.noir["feuille"].value = 0
                self.noir["vp"].write(O.T.astype(np.float32).tobytes())
                poser(self.noir, x, z, lacet)
                noir.render()
            self.plein.use()
            self.plein.clear(*(fond if fond is not None else (*lin(A["brume"]), 1.0)))
            self.carte.use(2)
            for p in (self.fond, self.p):
                for nom, v in commun.items():
                    if nom in p:
                        p[nom].value = tuple(np.ravel(v).tolist()) if np.ndim(v) else v
                p["vp"].write(P.T.astype(np.float32).tobytes())
                p["ombreCarte"].value = 2
                p["ombreVP"].write(O.T.astype(np.float32).tobytes())
            if sol_:
                q = np.array([[-900, 0, -900], [-900, 0, 900], [900, 0, -900], [900, 0, 900]], np.float32)
                gl.vertex_array(self.fond, [(gl.buffer(q.tobytes()), "3f", "p")]).render(moderngl.TRIANGLE_STRIP)
            for e, age, niveau, x, z, lacet in poses:
                T = ARBRES / e / "textures"
                a, _, _ = self.maille(dossier, f"{e}_{age}_LOD{niveau}")
                ecorce = T / f"{e}_ecorce_couleur.jpg"
                self.image(T / f"{e}_{age}_imposteur.png" if niveau == 3 else T / f"{e}_feuillage_{SAISONS[saison]}_couleur.png").use(0)
                self.image(ecorce if ecorce.exists() else T / f"{e}_{age}_imposteur.png").use(1)
                self.p["feuille"].value, self.p["ecorce"].value = 0, 1
                self.p["propre"].value = FEUILLES.get((e, saison), (1.0, 1.0, 1.0))
                self.p["trans"].value = 0.2 if niveau == 3 else 0.6
                self.p["imposteur"].value = (1, 1, 1, 0) if niveau != 3 else (*(gains[e][saison] if gains and apres else (1, 1, 1)), portee(e, saison))
                angle, colonne = lacet, 0
                if niveau == 3:   # face à la caméra, la cellule de l'angle le plus proche
                    dx, dz = oeil[0] - x, oeil[2] - z
                    angle = math.atan2(dx, dz)
                    lx, lz = math.cos(lacet) * dx - math.sin(lacet) * dz, math.sin(lacet) * dx + math.cos(lacet) * dz
                    colonne = int(math.floor(((math.degrees(math.atan2(lx, lz)) + 360) % 360) / 45 + 0.5)) % 8
                self.p["st"].value = (1, 1, colonne / 8 if niveau == 3 else 0, -saison / 4 if niveau == 3 else 0)
                poser(self.p, x, z, angle)
                a.render()
            gl.copy_framebuffer(self.plat, self.plein)
            return np.frombuffer(self.plat.read(components=4, dtype="f2"), np.float16).reshape(self.taille[1], self.taille[0], 4)[::-1].astype(float)

        def tons(self, x):
            x = self.sol.tons(np.maximum(x[..., :3], 0) * 2 ** 0.35)
            return Image.fromarray((np.clip(x, 0, 1) * 255 + 0.5).astype(np.uint8))
    return Dessin


def table(dossier):
    """Par essence et saison : la correction qui donne à l'imposteur la couleur moyenne de l'arbre (LOD2), sans ombres (au-delà de leur portée)."""
    d = dessin()((192, 192))
    gains = {}
    for e in ESSENCES:
        gains[e] = []
        for s in range(4):
            un = {e: [(1, 1, 1)] * 4}
            k = np.ones(3)
            for tour in range(4):
                un[e][s] = tuple(k)
                loin, plat = [], []
                for age in AGES:
                    for angle in (0, 90, 180, 270):
                        a = math.radians(angle + 20)
                        oeil = (math.sin(a) * 90, 7, math.cos(a) * 90)
                        for niveau, liste in ((2, loin), (3, plat)):
                            x = d.scene(dossier, [(e, age, niveau, 0, 0, 0.4)], oeil, (0, 7, 0), 16, True, s, False, un, False, dict(d.sol.JOUR, de=5000, a=9000), (0, 0, 0, 0))
                            m = x[..., 3] > 0.5
                            if m.any():
                                liste.append(x[m][:, :3].mean(0))
                k = np.clip(k * np.clip(np.mean(loin, 0) / np.maximum(np.mean(plat, 0), 1e-4), 0.3, 3), 0.45, 3.6)
            gains[e].append(tuple(k.round(2)))
    return gains


def principal():
    quoi, dossier = sys.argv[1], pathlib.Path(sys.argv[2])
    if quoi == "extraire":
        return extraire(dossier)
    gains = table(dossier)
    if quoi == "imposteurs":
        for e in ESSENCES:
            print("            { " + ", ".join(f"({r:g}, {g:g}, {b:g})" for r, g, b in gains[e]) + " },   // " + e)
        return None
    from PIL import Image
    d = dessin()((980, 560))
    L = ["chene", "saule", "bouleau", "hetre", "aulne"]
    pres = [(e, "adulte_a", 1, (i - 2) * 15, 0, 0.7 * i) for i, e in enumerate(L)]
    loin = [(e, "adulte_c", n, (i - 2) * 15 + (38 if n == 3 else -38), 0, 0.5 * i) for n in (2, 3) for i, e in enumerate(L)]
    saison = int(sys.argv[4]) if len(sys.argv) > 4 else 1
    planche = Image.new("RGB", (2 * 980, 3 * 560))
    for j, apres in enumerate((False, True)):
        for i, (poses, oeil, cible, champ) in enumerate(((pres, (6, 3, 40), (0, 7, 0), 50), (pres, (-16, 3, -40), (0, 7, 0), 50), (loin, (0, 12, 88), (0, 6, 0), 40))):
            planche.paste(d.tons(d.scene(dossier, poses, oeil, cible, champ, apres, saison, i < 2, gains)), (j * 980, i * 560))
    planche.save(sys.argv[3])
    return None


if __name__ == "__main__":
    principal()
