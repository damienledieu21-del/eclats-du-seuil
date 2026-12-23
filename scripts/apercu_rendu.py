#!/usr/bin/env python3
"""Rendu de contrôle hors de Unity (essai du 22 décembre 2026) : la crue du gué de la vallée et le ciel d'orage, avec les formules mêmes des shaders.

Le premier essai de la crue n'avait été jugé que par la compilation. Ici, `Crue.hlsl` et `CielOrage.hlsl` (unity/Assets/EdS/Game) sont lus tels
quels, traduits par quelques #define, et dessinés par OpenGL logiciel (Mesa) sur la scène que le jeu calcule (`eds apercu-crue`). Le sol, l'herbe et
la lumière sont simplifiés : l'image juge les formes, l'échelle, le mouvement et le bord de l'eau, pas le rendu final de Unity.

    pip install moderngl numpy pillow
    dotnet run --project src/EdS.Cli -- apercu-crue /tmp/scene
    python3 scripts/apercu_rendu.py /tmp/scene /tmp/vues

Essai du 23 décembre 2026 : une crue jugée de près seulement passait pour une route vue de la caméra du jeu. Les vues `jeu_*` sont prises de sa hauteur
et de son angle, avec l'ombre des arbres ; et la neige de la place du Bourg se dessine aussi :

    dotnet run --project src/EdS.Cli -- apercu-neige /tmp/neige
    python3 scripts/apercu_rendu.py --neige /tmp/neige /tmp/vues
"""
import json
import math
import pathlib
import sys

import moderngl
import numpy as np
from PIL import Image

GAME = pathlib.Path(__file__).resolve().parent.parent / "unity" / "Assets" / "EdS" / "Game"
HLSL = """#version 330
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define saturate(x) clamp(x, 0.0, 1.0)
"""
SUN = np.array([0.45, 0.62, -0.42]) / np.linalg.norm([0.45, 0.62, -0.42])


def look(eye, target, fov, aspect):
    f = np.array(target, float) - eye
    f /= np.linalg.norm(f)
    s = np.cross([0, 1, 0], f)          # repère de Unity (main gauche)
    s /= np.linalg.norm(s)
    u = np.cross(f, s)
    view = np.eye(4)
    view[:3, :3] = [s, u, f]
    view[:3, 3] = -view[:3, :3] @ eye
    near, far, k = 0.1, 900.0, 1 / math.tan(math.radians(fov) / 2)
    proj = np.zeros((4, 4))
    proj[0, 0], proj[1, 1], proj[2, 2], proj[2, 3], proj[3, 2] = k / aspect, k, (far + near) / (far - near), -2 * far * near / (far - near), 1
    return proj @ view


class Scene:
    def __init__(self, folder, size):
        self.folder, self.size = pathlib.Path(folder), size
        self.parts = json.loads((self.folder / "scene.json").read_text())
        self.gl = moderngl.create_context(standalone=True, backend="egl")
        self.target = self.gl.framebuffer(self.gl.renderbuffer(size, samples=4), self.gl.depth_renderbuffer(size, samples=4))
        self.flat = self.gl.framebuffer(self.gl.renderbuffer(size))
        self.depth = self.gl.depth_texture(size)
        self.depth.compare_func = ""
        self.below = self.gl.framebuffer(self.gl.renderbuffer(size), self.depth)
        solid = """#version 330
uniform mat4 vp; in vec3 p; in vec4 k; out vec3 w; out vec4 c; void main() { w = p; c = k; gl_Position = vp * vec4(p, 1.0); }"""
        paint = HLSL + """
in vec3 w; in vec4 c; out vec4 o; uniform vec3 sun, eye; uniform float snow, dim;
float h(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float n(vec2 p) { vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
  return mix(mix(h(i), h(i+vec2(1,0)), f.x), mix(h(i+vec2(0,1)), h(i+vec2(1,1)), f.x), f.y); }
void main() {
  vec3 normal = normalize(cross(dFdx(w), dFdy(w))); if (normal.y < 0.0) normal = -normal;
  float g = 0.6*n(w.xz*1.7) + 0.4*n(w.xz*9.0);
  vec3 grass = mix(vec3(0.045,0.085,0.02), vec3(0.10,0.16,0.04), g), soil = mix(vec3(0.10,0.07,0.045), vec3(0.2,0.15,0.1), g);
  vec3 base = c.a < 0.0 ? c.rgb * (0.7 + 0.5*g) : mix(grass, soil, smoothstep(0.35, 0.65, c.r + 0.25*(g-0.5)));
  float alpha = 1.0;
  if (c.b > 0.5) { base = soil * 0.62; alpha = smoothstep(0.25, 0.75, c.a + (g - 0.5) * 0.9 * (1.0 - abs(2.0*c.a - 1.0))); }
  float haze = 1.0 - exp(-distance(w, eye) / 420.0);
  vec3 col = base * (vec3(0.36,0.42,0.5) + vec3(1.25,1.15,0.95) * max(0.0, dot(normal, sun))) * 1.6;
  o = vec4(mix(col, vec3(0.42,0.5,0.55), haze) * dim, alpha); }"""
        self.solid = self.gl.program(vertex_shader=solid, fragment_shader=paint)
        # Comme l'eau du jeu sur ordinateur : la couleur vient de l'épaisseur d'eau traversée, le fond se voit près du bord.
        blue = """#version 330
in vec3 w; out vec4 o; uniform vec3 eye; uniform sampler2D under;
void main() {
  float n = 0.1, f = 900.0, z = texelFetch(under, ivec2(gl_FragCoord.xy), 0).r * 2.0 - 1.0, here = gl_FragCoord.z * 2.0 - 1.0;
  float thick = 2.0*n*f/(f+n-z*(f-n)) - 2.0*n*f/(f+n-here*(f-n));
  float deep = 1.0 - exp(-max(thick, 0.0) * 1.7);
  vec3 c = mix(vec3(0.13,0.17,0.13), vec3(0.04,0.14,0.2), deep);
  float graze = pow(1.0 - max(0.0, normalize(eye - w).y), 4.0);
  o = vec4(mix(mix(c, vec3(0.42,0.5,0.55), graze * 0.6), vec3(0.42,0.5,0.55), 1.0 - exp(-distance(w, eye)/420.0)), clamp(0.12 + 0.8*deep + 0.4*graze, 0.0, 1.0)); }"""
        self.river = self.gl.program(vertex_shader=solid, fragment_shader=blue)
        self.flood = self.gl.program(vertex_shader="""#version 330
uniform mat4 vp; uniform float offset; in vec3 p; in vec4 flow; in vec4 more; out vec3 w; out vec4 f; out vec4 m;
void main() { w = p + vec3(0.0, offset, 0.0); f = vec4(flow.xy, flow.z + offset, flow.w); m = more; gl_Position = vp * vec4(w, 1.0); }""",
            fragment_shader=HLSL + (GAME / "Crue.hlsl").read_text() + """
in vec3 w; in vec4 f; in vec4 m; out vec4 o; uniform vec3 sun, eye; uniform float t, feuillage; uniform vec4 stones[12]; uniform int count;
void main() {
  if (f.z <= 0.0) discard;
  float stone = 0.0; for (int i = 0; i < count; i++) stone = max(stone, CruePierre(f.xy - stones[i].xy, max(0.05, stones[i].z), t));
  float px = max(length(dFdx(f.xy)), length(dFdy(f.xy)));
  CrueEau e = CrueCalcul(f.xy, f.z, saturate(f.w), saturate(m.y), stone, t, px);
  vec2 aval = normalize(m.zw + vec2(1e-5, 0.0)), trav = vec2(-aval.y, aval.x), s = e.pente.x * aval + e.pente.y * trav;
  vec3 nn = normalize(vec3(-s.x, 1.0, -s.y)), v = normalize(eye - w);
  // L'ombre des arbres de la rive, en taches nettes, comme dans le jeu (`feuillage` : 0 sans arbre).
  float ombre = 1.0 - feuillage * smoothstep(0.02, 0.05, CrueBruit(w.xz * 0.45).x * 0.6 + CrueBruit(w.xz * 1.7).x * 0.4 - 0.5);
  vec3 c = CrueCouleur(e, f.z, nn, v, sun, vec3(1.35,1.25,1.05) * CrueOmbre(ombre), vec3(0.42,0.5,0.6), vec3(0.45,0.53,0.6));
  o = vec4(mix(c, vec3(0.42,0.5,0.55), 1.0 - exp(-distance(w, eye)/420.0)), saturate(e.opacite * m.x)); }""")
        self.build()

    def array(self, name):
        kind = np.float32 if (self.folder / (name + ".f32")).exists() else np.int32
        data = np.fromfile(self.folder / (name + (".f32" if kind is np.float32 else ".i32")), kind)
        return data.reshape(self.parts[name])

    def mesh(self, program, columns, data, index=None):
        data = np.ascontiguousarray(data, np.float32)
        names = [(n, k) for n, k in columns if n in program]
        buffers = []
        at = 0
        for n, k in columns:
            if n in program:
                buffers.append((self.gl.buffer(np.ascontiguousarray(data[:, at:at + k]).tobytes()), "%df" % k, n))
            at += k
        assert names
        return self.gl.vertex_array(program, buffers, self.gl.buffer(np.ascontiguousarray(index, np.int32).tobytes()) if index is not None else None)

    def build(self):
        ground, (cols, rows), (x0, z0, cell) = self.array("sol"), self.array("sol_grille").ravel(), self.array("sol_place").ravel()
        gx, gz = np.meshgrid(x0 + cell * np.arange(cols), z0 + cell * np.arange(rows))
        self.height = ground[:, 0].reshape(rows, cols)
        self.where = (x0, z0, cell)
        v = np.zeros((rows * cols, 7), np.float32)
        v[:, 0], v[:, 1], v[:, 2], v[:, 3], v[:, 6] = gx.ravel(), ground[:, 0], gz.ravel(), ground[:, 1], 1
        i = (np.arange(rows - 1)[:, None] * cols + np.arange(cols - 1)[None, :]).ravel()
        tri = np.stack([i, i + cols, i + 1, i + 1, i + cols, i + cols + 1], 1)
        p = [("p", 3), ("k", 4)]
        self.ground = self.mesh(self.solid, p, v, tri.ravel())

        def colored(name, color):
            a = self.array(name)
            return np.hstack([a, np.tile(np.array(color, np.float32), (len(a), 1))])
        self.water = self.mesh(self.river, p, colored("eau", (0, 0, 0, 1)))
        b = self.array("berge")
        self.bank = self.mesh(self.solid, p, np.hstack([b[:, :3], np.tile([0, 0, 1], (len(b), 1)), b[:, 3:]]), self.array("berge_triangles"))
        self.stones = self.mesh(self.solid, p, colored("pierres", (0.16, 0.155, 0.14, -1)), self.array("pierres_triangles"))
        # Herbe et roseaux : des brins plats, seulement pour l'échelle.
        rng, blades = np.random.default_rng(4), []
        near = rng.uniform([315, 625], [362, 690], (26000, 2))
        c = ((near - [x0, z0]) / cell).astype(int)
        keep = ground[:, 1].reshape(rows, cols)[c[:, 1], c[:, 0]] < 0.3
        for (x, z), y in zip(near[keep], self.height[c[:, 1], c[:, 0]][keep]):
            blades.append((x, y, z, 0.28 * rng.uniform(0.6, 1.2), 0.012, (0.10, 0.17, 0.04)))
        for x, y, z, s in self.array("roseaux"):
            for _ in range(9):
                a = rng.normal(0, 0.09, 2)
                blades.append((x + a[0], y - 0.05, z + a[1], 1.35 * s * rng.uniform(0.7, 1.05), 0.012, (0.2, 0.2, 0.08)))
        for x, y, z, s in self.array("touffes"):
            for _ in range(8):
                a = rng.normal(0, 0.09, 2)
                blades.append((x + a[0], y - 0.03, z + a[1], 1.35 * s * rng.uniform(0.6, 1.1), 0.012, (0.11, 0.18, 0.045)))
        # Deux dessins : toutes les plantes, et celles que la crue ne noie pas (`noye`, FloodCover : le jeu cache les autres).
        under = self.array("noye").reshape(rows, cols)
        self.grass, self.dry = [self.mesh(self.solid, p, self.tufts([b for b in blades if not wet or under[int((b[2] - z0) / cell), int((b[0] - x0) / cell)] < 0.5]))
                                for wet in (False, True)]
        self.crue = self.mesh(self.flood, [("p", 3), ("flow", 4), ("more", 4)], self.array("crue"), self.array("crue_triangles"))
        # Un repère d'1,80 m à la halte du gué, un autre au bord.
        people = []
        for x, z in ((342.5, 646.0), (340.0, 650.5)):
            y = self.ground_at(x, z)
            for a in range(12):
                t0, t1 = a * math.tau / 12, (a + 1) * math.tau / 12
                for h0, h1, r0, r1 in ((0, 1.45, 0.24, 0.26), (1.45, 1.8, 0.14, 0.1)):
                    c0, c1 = [(x + r0 * math.cos(t), y + h0, z + r0 * math.sin(t)) for t in (t0, t1)], [(x + r1 * math.cos(t), y + h1, z + r1 * math.sin(t)) for t in (t0, t1)]
                    for vert in (c0[0], c0[1], c1[0], c1[0], c0[1], c1[1]):
                        people.append((*vert, 0.35, 0.05, 0.04, -1))
        self.people = self.mesh(self.solid, p, np.array(people, np.float32))

    @staticmethod
    def tufts(blades):
        rng, q = np.random.default_rng(5), np.zeros((len(blades) * 3, 7), np.float32)
        for k, (x, y, z, h, w, col) in enumerate(blades):
            a, lean = rng.uniform(0, 6.28), rng.normal(0, 0.12 * h, 2)
            q[3 * k] = (x - w * math.cos(a), y, z - w * math.sin(a), *[0.5 * e for e in col], -1)
            q[3 * k + 1] = (x + w * math.cos(a), y, z + w * math.sin(a), *[0.5 * e for e in col], -1)
            q[3 * k + 2] = (x + lean[0], y + h, z + lean[1], *col, -1)
        return q

    def ground_at(self, x, z):
        x0, z0, cell = self.where
        return float(self.height[int((z - z0) / cell), int((x - x0) / cell)])

    def draw(self, path, eye, target, fov=50, time=3.0, flood=True, offset=0.0, shade=0.0):
        eye = np.array(eye, float)
        self.gl.enable(moderngl.DEPTH_TEST | moderngl.BLEND)
        self.gl.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
        vp = look(eye, target, fov, self.size[0] / self.size[1]).T.astype(np.float32).tobytes()
        for program in (self.solid, self.river, self.flood):
            for name, value in (("vp", vp), ("eye", tuple(eye)), ("sun", tuple(SUN)), ("dim", 1.0), ("t", time), ("offset", offset), ("feuillage", shade)):
                if name in program:
                    if name == "vp":
                        program[name].write(value)
                    else:
                        program[name].value = value
        stones = self.array("crue_pierres")
        packed = np.zeros((12, 4), np.float32)
        packed[:len(stones)] = stones
        self.flood["stones"].write(packed.tobytes())
        self.flood["count"].value = len(stones)
        for target in (self.below, self.target):
            target.use()
            self.gl.clear(0.46, 0.55, 0.62)
            for part in (self.ground, self.dry if flood else self.grass, self.stones, self.people, self.bank):
                part.render(moderngl.TRIANGLES)
        self.depth.use(0)
        self.target.depth_mask = False
        self.water.render(moderngl.TRIANGLES)
        if flood:
            self.crue.render(moderngl.TRIANGLES)
        self.target.depth_mask = True
        self.gl.copy_framebuffer(self.flat, self.target)
        image = np.frombuffer(self.flat.read(components=3), np.uint8).reshape(self.size[1], self.size[0], 3)[::-1]
        image = (np.clip((image / 255.0) ** (1 / 1.75), 0, 1) * 255).astype(np.uint8)   # lumière linéaire vers l'écran, à peu près
        Image.fromarray(image).save(path)


def former(gl, path, size, eye, target, fov):
    """L'eau de la crue d'avant le 22 décembre 2026 (EdS/Eau : vagues de 2,2 m, force 1,1), sur son rectangle de 25 m : d'où venait le quadrillage."""
    n, dx, dy = 256, 0, 0
    x, y = np.meshgrid(np.arange(n), np.arange(n))
    for kx, ky, a in zip((3, 2, 7, -5, 11), (1, -5, 4, 6, -3), (1, 0.6, 0.3, 0.25, 0.12)):    # StyleWorld.Ripples
        c = np.cos(math.tau / n * (kx * x + ky * y)) * a
        dx, dy = dx + kx * c, dy + ky * c
    v = np.stack([-dx * 0.06, -dy * 0.06, np.ones_like(dx)], -1)
    v = v / np.linalg.norm(v, axis=-1, keepdims=True) * 127 + 128
    waves = gl.texture((n, n), 3, v.astype(np.uint8).tobytes())
    waves.build_mipmaps()
    waves.filter = moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR
    water = gl.program(vertex_shader="#version 330\nuniform mat4 vp; in vec3 p; out vec3 w; void main() { w = p; gl_Position = vp * vec4(p, 1.0); }",
                       fragment_shader="""#version 330
in vec3 w; out vec4 o; uniform sampler2D waves; uniform vec3 eye;
vec2 slope(vec2 uv) { return texture(waves, uv).rg * 2.0 - 1.0; }
void main() {
  vec2 uv = w.xz / 2.2, s = slope(uv + vec2(0.7, 0.4)) + slope(uv * 1.73 + vec2(-0.5, 0.8)) * 0.6;
  vec3 n = normalize(vec3(s.x * 1.1, 1.0, s.y * 1.1)), v = normalize(eye - w), r = reflect(-v, n);
  float facing = clamp(dot(n, v), 0.0, 1.0), fresnel = 0.06 + 0.94 * pow(1.0 - facing, 3.0);
  vec3 sky = mix(vec3(0.75, 0.8, 0.85), vec3(0.25, 0.4, 0.65), clamp(abs(r.y) * 1.6, 0.0, 1.0));
  vec3 body = mix(vec3(0.2, 0.15, 0.09), vec3(0.34, 0.26, 0.16), 1.0 - facing * 0.6) * 1.3;
  o = vec4(pow(mix(body, sky, fresnel), vec3(1.0 / 1.75)), 1.0); }""")
    centre, along, across = np.array([335, 650.0]), np.array([0.493, 0.87]), np.array([0.87, -0.493])
    corners = [centre + along * 12.6 * a + across * 4.7 * b for a, b in ((-1, -1), (1, -1), (-1, 1), (1, 1))]
    sheet = gl.vertex_array(water, [(gl.buffer(np.array([(c[0], 0.55, c[1]) for c in corners], np.float32).tobytes()), "3f", "p")])
    picture = gl.framebuffer(gl.renderbuffer(size))
    picture.use()
    gl.disable(moderngl.DEPTH_TEST | moderngl.BLEND)
    gl.clear(0.25, 0.35, 0.12)
    water["vp"].write(look(np.array(eye), target, fov, size[0] / size[1]).T.astype(np.float32).tobytes())
    water["eye"].value = tuple(eye)
    waves.use(0)
    sheet.render(moderngl.TRIANGLE_STRIP)
    Image.fromarray(np.frombuffer(picture.read(components=3), np.uint8).reshape(size[1], size[0], 3)[::-1]).save(path)


def storm(gl, path, size, horizon, cover, dark, flash, time=40.0, pitch=0.22):
    """Le plafond de nuages de CielOrage.hlsl, par-dessus un ciel de jour uni, et devant lui des collines que la brume (`horizon`) efface au loin."""
    sky = gl.program(vertex_shader="#version 330\nin vec2 q; out vec2 v; void main() { v = q; gl_Position = vec4(q, 0.0, 1.0); }",
                     fragment_shader=HLSL + (GAME / "CielOrage.hlsl").read_text() + """
in vec2 v; out vec4 o; uniform vec3 horizon; uniform float t, cover, dark, flash, pitch, aspect;
void main() {
  vec3 d = normalize(vec3(v.x * aspect * 0.55, v.y * 0.55 + pitch, 1.0));
  vec4 c = OrageCiel(d, t, horizon, cover, dark, flash, normalize(vec3(0.35, 0.36, 1.0)), 23.7);
  vec3 blue = mix(vec3(0.2, 0.26, 0.3), vec3(0.05, 0.1, 0.2), saturate(d.y * 2.0));
  vec3 col = mix(blue, c.rgb, c.a);
  for (int i = 0; i < 4; i++) {   // quatre crêtes, de la plus lointaine (toute dans la brume) à la plus proche
    float k = float(i), crete = 0.2 - 0.075 * k + 0.05 * sin(d.x / d.z * (2.0 + k) + k * 2.1);
    if (d.y < crete) col = mix(horizon, vec3(0.03, 0.045, 0.02) * (0.35 + 0.65 * (1.0 - dark)), k * 0.27);
  }
  o = vec4(col, 1.0); }""")
    target = gl.framebuffer(gl.renderbuffer(size))
    target.use()
    gl.disable(moderngl.DEPTH_TEST | moderngl.BLEND)
    for name, value in (("horizon", horizon), ("t", time), ("cover", cover), ("dark", dark), ("flash", flash), ("pitch", pitch), ("aspect", size[0] / size[1])):
        sky[name].value = value
    quad = gl.vertex_array(sky, [(gl.buffer(np.array([-1, -1, 1, -1, -1, 1, 1, 1], np.float32).tobytes()), "2f", "q")])
    quad.render(moderngl.TRIANGLE_STRIP)
    image = np.frombuffer(target.read(components=3), np.uint8).reshape(size[1], size[0], 3)[::-1]
    Image.fromarray((np.clip((image / 255.0) ** (1 / 2.2), 0, 1) * 255).astype(np.uint8)).save(path)


def snow(folder, out, size=(1280, 720)):
    """La neige de la place du Bourg (essai du 23 décembre 2026) : l'ancienne nappe (`neige_avant`) et celle du jeu, sur le même sol, vues de l'étal de la
    boulangerie. Le masque des chemins et la hauteur de la nappe viennent de NeigeSol.hlsl ; les étals sont des repères de leur taille."""
    folder, out = pathlib.Path(folder), pathlib.Path(out)
    parts = json.loads((folder / "scene.json").read_text())

    def read(name, kind=np.float32):
        return np.fromfile(folder / (name + (".f32" if kind is np.float32 else ".i32")), kind).reshape(parts[name])
    gl = moderngl.create_context(standalone=True, backend="egl")
    target = gl.framebuffer(gl.renderbuffer(size, samples=4), gl.depth_renderbuffer(size, samples=4))
    flat = gl.framebuffer(gl.renderbuffer(size))
    ground, (x0, z0, cell, side) = read("sol"), read("sol_place").ravel()
    n = int(side)
    gx, gz = np.meshgrid(x0 + cell * np.arange(n), z0 + cell * np.arange(n))
    v = np.stack([gx.ravel(), ground[:, 0], gz.ravel(), np.zeros(n * n), np.ones(n * n), ground[:, 1]], 1).astype(np.float32)
    i = (np.arange(n - 1)[:, None] * n + np.arange(n - 1)[None, :]).ravel()
    tri = np.stack([i, i + n, i + 1, i + 1, i + n, i + n + 1], 1).astype(np.int32)
    roads = gl.texture((n, n), 1, ground[:, 1].astype(np.float32).tobytes(), dtype="f4")
    roads.filter = moderngl.LINEAR, moderngl.LINEAR
    roads.use(0)
    program = gl.program(vertex_shader=HLSL + (GAME / "NeigeSol.hlsl").read_text() + """
uniform mat4 vp; uniform vec3 eye; uniform float lift, pixel; in vec3 p; in vec3 k; out vec3 w; out vec3 nn;
void main() { w = p; nn = k; if (lift > 0.0) w.y += NeigeHauteur(lift, 0.9, distance(w, eye), pixel, 0.3, w.y); gl_Position = vp * vec4(w, 1.0); }""",
                         fragment_shader=HLSL + (GAME / "NeigeSol.hlsl").read_text() + """
in vec3 w; in vec3 nn; out vec4 o; uniform vec3 sun, eye, box; uniform float lift; uniform int kind; uniform sampler2D roads; uniform vec4 place;
void main() {
  vec3 normal = normalize(cross(dFdx(w), dFdy(w))); if (normal.y < 0.0) normal = -normal;
  float g = 0.6 * NeigeBruit(w.xz * 1.7) + 0.4 * NeigeBruit(w.xz * 9.0), alpha = 1.0;
  vec3 base = mix(mix(vec3(0.045,0.085,0.02), vec3(0.10,0.16,0.04), g), mix(vec3(0.10,0.07,0.045), vec3(0.2,0.15,0.1), g), nn.z);
  if (kind == 1) base = box;
  if (kind == 2) {   // la neige : normale lissée, chemins tassés (la nouvelle seulement)
    if (lift > 0.0) normal = normalize(nn);
    base = vec3(0.72, 0.76, 0.82) * (0.9 + 0.1 * NeigeBruit(w.xz * 0.23));
    if (lift > 0.0) alpha = NeigeTassee(w.xz, texture(roads, (w.xz - place.xy) * place.zw).r);
  }
  vec3 col = base * (vec3(0.36,0.42,0.5) + vec3(1.0,0.95,0.85) * max(0.0, dot(normal, sun)) * (kind == 2 ? 0.75 : 1.4));
  float haze = 1.0 - exp(-distance(w, eye) / 420.0);
  o = vec4(pow(mix(col, vec3(0.42,0.5,0.55), haze), vec3(1.0 / 2.0)), alpha); }""")

    def mesh(data, index):
        return gl.vertex_array(program, [(gl.buffer(np.ascontiguousarray(data, np.float32).tobytes()), "3f 3f", "p", "k")], gl.buffer(np.ascontiguousarray(index, np.int32).tobytes()))
    earth = mesh(v, tri)
    sheets = {name: mesh(read(name), read(name + "_triangles", np.int32)) for name in ("neige_avant", "neige")}
    # Un étal : quatre poteaux, une table et un toit, à la hauteur du sol de son milieu.
    boxes, faces = [], []
    for x, y, z in read("etals"):
        for cx, cy, cz, sx, sy, sz in [(a, 1.2, b, 0.1, 2.4, 0.1) for a in (-1.3, 1.3) for b in (-0.7, 0.7)] + [(0, 0.85, 0, 2.6, 0.08, 1.1), (0, 2.5, 0, 3.0, 0.1, 1.9)]:
            at = len(boxes)
            boxes += [(x + cx + sx * a, y + cy + sy * b, z + cz + sz * c, 0, 1, 0) for a in (-0.5, 0.5) for b in (-0.5, 0.5) for c in (-0.5, 0.5)]
            faces += [at + k for k in (0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3)]
    stalls = mesh(np.array(boxes, np.float32), np.array(faces, np.int32))
    bx, by, bz = read("etals")[0]
    out.mkdir(parents=True, exist_ok=True)
    for view, eye, look_at in (("etal", (bx + 3, by + 6, bz - 13), (bx + 2, by, bz + 4)), ("haut", (bx - 4, by + 13, bz - 20), (bx + 6, by, bz + 8)),
                                ("chemin", (bx - 12, by + 6, bz - 8), (bx - 21, by - 1, bz - 19))):
        vp = look(np.array(eye), look_at, 50, size[0] / size[1])
        for name, sheet in sheets.items():
            for key, value in (("eye", eye), ("sun", tuple(SUN)), ("pixel", 2 * math.tan(math.radians(25)) / size[1]), ("place", (x0 - cell / 2, z0 - cell / 2, 1 / (n * cell), 1 / (n * cell))), ("box", (0.32, 0.12, 0.07))):
                program[key].value = value
            program["vp"].write(vp.T.astype(np.float32).tobytes())
            target.use()
            gl.enable(moderngl.DEPTH_TEST | moderngl.BLEND)
            gl.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
            gl.clear(0.6, 0.68, 0.76)
            for kind, part, lift in ((0, earth, 0.0), (1, stalls, 0.0), (2, sheet, 0.03 if name == "neige" else 0.0)):
                program["kind"].value, program["lift"].value = kind, lift
                part.render(moderngl.TRIANGLES)
            gl.copy_framebuffer(flat, target)
            Image.fromarray(np.frombuffer(flat.read(components=3), np.uint8).reshape(size[1], size[0], 3)[::-1]).save(out / (name + "_" + view + ".png"))


def main():
    if sys.argv[1] == "--neige":
        snow(sys.argv[2], sys.argv[3])
        return
    folder, out = sys.argv[1], pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    scene = Scene(folder, (1280, 720))
    back = (346.5, 6.2, 636.5)     # la caméra de l'essai : derrière le héros, la rivière vers l'amont
    # La caméra du jeu : derrière le héros, à 11, 14 et 24 m, de 22 à 32 degrés de haut (CameraRules).
    hero = np.array([338.5, 1.7, 652.0])
    for name, distance, pitch, yaw, shade in (("jeu_aval", 11, 22, 205, 0), ("jeu_ombre", 14, 28, 24, 1), ("jeu_clair", 14, 28, 24, 0), ("jeu_haut", 24, 32, 30, 1)):
        a, b = math.radians(pitch), math.radians(yaw)
        scene.draw(out / (name + ".png"), hero + distance * np.array([-math.sin(b) * math.cos(a), math.sin(a), -math.cos(b) * math.cos(a)]), hero, 50, shade=shade)
    scene.draw(out / "crue_gue.png", back, (338.5, 0.6, 656), 55)
    scene.draw(out / "crue_gue_0s4.png", back, (338.5, 0.6, 656), 55, time=3.4)
    scene.draw(out / "crue_rase.png", (341.5, 1.9, 646.5), (336.5, 0.2, 653), 60)
    scene.draw(out / "crue_dessus.png", (337, 62, 652), (337.01, 0, 652.6), 45)
    scene.draw(out / "crue_long.png", (352, 26, 612), (356, 0, 690), 60)
    scene.draw(out / "riviere_gue.png", back, (338.5, 0.6, 656), 55, flood=False)
    scene.draw(out / "riviere_dessus.png", (344.5, 24, 672), (344.51, 0, 672.6), 50, flood=False)
    scene.draw(out / "riviere_berge.png", (344.5, 2.2, 660.5), (342.5, -0.2, 668), 55, flood=False)
    former(scene.gl, out / "ancien.png", (1280, 720), back, (338.5, 0.6, 656), 55)
    day, slate = (0.255, 0.283, 0.337), (0.109, 0.121, 0.146)   # brume d'une averse et d'un orage à midi (AirLooks.Fog, en lumière linéaire)
    storm(scene.gl, out / "ciel_averse.png", (1280, 720), day, 1.0, 0.09, 0.0)
    storm(scene.gl, out / "ciel_orage.png", (1280, 720), slate, 1.0, 1.0, 0.0)
    storm(scene.gl, out / "ciel_eclair.png", (1280, 720), slate, 1.0, 1.0, 1.0)
    storm(scene.gl, out / "ciel_arrive.png", (1280, 720), day, 0.45, 0.3, 0.0)
    # Une planche de contrôle.
    sheet = Image.new("RGB", (1440, 1215))
    for i, name in enumerate(("jeu_clair", "jeu_ombre", "jeu_haut", "crue_rase", "ciel_orage", "ciel_eclair")):
        sheet.paste(Image.open(out / (name + ".png")).resize((720, 405)), ((i % 2) * 720, (i // 2) * 405))
    sheet.save(out / "planche.jpg", quality=80)


if __name__ == "__main__":
    main()
