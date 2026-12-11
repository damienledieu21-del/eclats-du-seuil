# Atelier Éclats du Seuil — kit de l'abbaye en ruine (V3.15.1) : finition dans Blender des modèles bruts de Tripo.
# python -I kit_abbaye.py <dossier des bruts> <dossier de sortie> <dossier des rendus> <code|tous> [code…]
#   bruts : <dossier>/<code>/<nom>.glb (kit_abbaye_tripo.py) ; sortie : <nom>.fbx, <nom>_couleur.jpg, <nom>_normale.png à plat
#   (unity/Assets/EdS/Modeles/Resources/Abbaye) ; rendus : <nom>.png, planche de contrôle Workbench (face, côté, dessus, oblique).
# Finition, comme les kits de novembre : un seul maillage, long côté sur X, mis à la taille de la fiche (kit_abbaye_fiches.json), pivot au
# sol au centre, allégé à environ 50 %, textures 1 024 px (couleur JPEG, relief PNG en espace tangent OpenGL), export FBX « Forward −Z, Up Y ».
# La couleur de la pierre est ramenée à une même teinte de calcaire clair pour tout le kit (Tripo la sort grise ou ocre selon le modèle),
# la mousse et le lierre gardés verts.
# Fiche : « teinte » (part du chemin vers la teinte du kit, 0.35 par défaut), « alleger » (part de triangles gardée, 0.5 par défaut : les modules répétés des dizaines de fois sont plus légers), « tourner »
# (degrés autour de la verticale avant la mise à la taille). Variable : TEXTURE (1024). Aucun secret, aucun réseau.
import bpy, bmesh, json, math, os, sys
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = int(os.environ.get("TEXTURE", "1024"))


def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])


def image_of(mat, socket):
    """Image branchée (directement ou par un nœud de relief) sur l'entrée <socket> du Principled."""
    for n in mat.node_tree.nodes:
        if n.type != "BSDF_PRINCIPLED":
            continue
        seen, todo = set(), [n.inputs[socket]]
        while todo:
            s = todo.pop()
            for l in s.links:
                if l.from_node.type == "TEX_IMAGE" and l.from_node.image:
                    return l.from_node.image
                if l.from_node.name not in seen:
                    seen.add(l.from_node.name)
                    todo.extend(l.from_node.inputs)
    return None


STONE = np.array([0.70, 0.66, 0.57], dtype=np.float32)   # calcaire clair patiné (sRGB), la teinte moyenne visée pour tout le kit


def limestone(image, pull=0.35):
    """Calcaire clair : la pierre (tout ce qui n'est pas verdure) est ramenée à la teinte moyenne du kit (gain par canal, borné) : les
    pierres de Tripo sortent grises ou ocre selon le modèle. Le vert de la mousse et du lierre est laissé tel quel."""
    px = np.empty(image.size[0] * image.size[1] * 4, dtype=np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    rgb = px[:, :3]
    green = np.clip((rgb[:, 1] - np.maximum(rgb[:, 0], rgb[:, 2])) * 12.0, 0.0, 1.0)[:, None]   # 1 sur la verdure
    lit = (rgb.max(axis=1) > 0.06) & (green[:, 0] < 0.2)                                         # ni fond noir de l'atlas, ni verdure
    mean = rgb[lit].mean(axis=0) if lit.any() else STONE
    gain = np.clip(STONE / np.maximum(mean, 1e-3), 0.6, 2.2)
    stone = rgb * gain
    lum = (stone * np.array([0.3, 0.59, 0.11], dtype=np.float32)).sum(axis=1, keepdims=True)
    tint = STONE / float((STONE * np.array([0.3, 0.59, 0.11])).sum())
    stone = np.clip(stone * (1.0 - pull) + lum * tint * pull, 0.0, 1.0)   # une part du chemin vers la teinte du kit : ni pierre jaune, ni pierre bleue
    px[:, :3] = rgb * green + stone * (1.0 - green)
    image.pixels.foreach_set(px.ravel())


def save(image, path, fmt, grade=None):
    copy = image.copy()
    copy.scale(TEX, TEX)
    if grade is not None:
        limestone(copy, grade)
    scene = bpy.context.scene
    scene.render.image_settings.file_format = fmt
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.quality = 90
    scene.view_settings.view_transform = "Standard"
    copy.save_render(path, scene=scene)
    bpy.data.images.remove(copy)


def stone_patch(image, cells=64):
    """Centre (u, v) et côté d'un petit carré de pierre unie de la texture de couleur : la case la plus proche de la teinte moyenne de la
    pierre, parmi les plus unies. Sert à peindre les cassures des pièces taillées."""
    w, h = image.size
    px = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(px)
    rgb = px.reshape(h, w, 4)[:, :, :3]
    cw, ch = w // cells, h // cells
    blocks = rgb[:ch * cells, :cw * cells].reshape(cells, ch, cells, cw, 3)
    mean, spread = blocks.mean(axis=(1, 3)), blocks.std(axis=(1, 3)).sum(axis=2)
    lit = mean.max(axis=2) > 0.2
    green = mean[:, :, 1] - np.maximum(mean[:, :, 0], mean[:, :, 2]) > 0.01
    score = np.abs(mean - mean[lit & ~green].mean(axis=0)).sum(axis=2) + 2.0 * spread + 10.0 * (~lit | green)
    row, col = np.unravel_index(np.argmin(score), score.shape)
    return ((col + 0.5) / cells, (row + 0.5) / cells, 0.6 / cells)


def cut(o, spans):
    """Ruine taillée dans un modèle debout : le maillage est découpé en pans le long de X ([u0, u1, h0, h1] : de u0 à u1, en parts de la
    longueur depuis le centre ; tout ce qui dépasse la droite de h0 à h1, en parts de la hauteur, est ôté), chaque coupe est rebouchée
    (la cassure prend la couleur de la pierre voisine), puis les pans sont réunis."""
    lo, hi = bounds(o)
    length, height = hi.x - lo.x, hi.z - lo.z
    # Le brut de Tripo double ses sommets aux coutures de la texture : on les soude le temps de la coupe (sinon elle ne se rebouche pas),
    # puis on rouvre les coutures (sinon l'allègement, qui les respecte quand elles sont ouvertes, étale la texture d'un îlot sur l'autre).
    src = bmesh.new(); src.from_mesh(o.data)
    bmesh.ops.remove_doubles(src, verts=src.verts[:], dist=1e-5)
    out = bmesh.new()
    uv_name = o.data.uv_layers.active.name
    patch = stone_patch(image_of(o.data.materials[0], "Base Color"))
    for k, (u0, u1, h0, h1) in enumerate(spans):
        bm = src.copy()
        uv = bm.loops.layers.uv[uv_name]
        xa, xb, za, zb = u0 * length, u1 * length, lo.z + h0 * height, lo.z + h1 * height
        slope = Vector((-(zb - za), 0.06 * (1 if k % 2 else -1), xb - xa)).normalized()   # normale de la cassure, un peu déversée
        planes = [(Vector(((xa + xb) / 2, 0, (za + zb) / 2)), slope)]
        if u0 > -0.5: planes.append((Vector((xa, 0, 0)), Vector((-1, 0, 0))))
        if u1 < 0.5: planes.append((Vector((xb, 0, 0)), Vector((1, 0, 0))))
        for co, no in planes:
            old = set(bm.faces)
            res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True)
            edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
            if not edges:
                continue
            fill = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges, normal=no)
            for f in [g for g in fill["geom"] if isinstance(g, bmesh.types.BMFace)]:
                for loop in f.loops:   # un petit carré de pierre unie de la texture, parcouru selon la place du sommet
                    v = loop.vert.co
                    loop[uv].uv = (patch[0] + patch[2] * (((v.x + v.z) * 0.37) % 1.0 - 0.5), patch[1] + patch[2] * (((v.y + v.z * 0.5) * 0.83) % 1.0 - 0.5))
        tmp = bpy.data.meshes.new("pan"); bm.to_mesh(tmp); bm.free()
        out.from_mesh(tmp); bpy.data.meshes.remove(tmp)
    src.free()
    bmesh.ops.recalc_face_normals(out, faces=out.faces[:])
    uv = out.loops.layers.uv[uv_name]
    seams = []
    for e in out.edges:
        if len(e.link_faces) != 2:
            continue
        a, b = e.link_faces
        for v in e.verts:
            ua = next(l[uv].uv for l in a.loops if l.vert == v)
            ub = next(l[uv].uv for l in b.loops if l.vert == v)
            if (ua - ub).length > 1e-5:
                seams.append(e)
                break
    bmesh.ops.split_edges(out, edges=seams)
    out.to_mesh(o.data); out.free()
    o.data.update()


def finish(sheet, raw, out, shots, sheets):
    name, (length, depth, height) = sheet["nom"], sheet["taille"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    origin = sheet
    if "coupe" in sheet:   # taillé dans un autre modèle du kit : mêmes brut, sens et taille que lui avant la coupe
        origin = next(m for m in sheets if m["code"] == sheet["coupe"]["de"])
        length, depth, source_height = origin["taille"]
        height, target = source_height, height
    bpy.ops.import_scene.gltf(filepath=os.path.join(raw, origin["code"], origin["nom"] + ".glb"))
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for other in [x for x in bpy.data.objects if x != o]:
        bpy.data.objects.remove(other)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = o.data
    # Long côté sur X (ou le quart de tour demandé par la fiche), puis taille de la fiche.
    lo, hi = bounds(o)
    turn = origin.get("tourner", 90 if (hi.y - lo.y) > (hi.x - lo.x) * 1.05 else 0)
    if turn:
        me.transform(Matrix.Rotation(math.radians(turn), 4, "Z"))
    lo, hi = bounds(o)
    size = hi - lo
    print("BRUT %s : proportions %.2f x %.2f x %.2f (long = 1)" % (name, 1.0, size.y / size.x, size.z / size.x), flush=True)
    uniform = height / size.z
    factors = (length / size.x, depth / size.y, height / size.z)
    me.transform(Matrix.Diagonal((factors[0], factors[1], factors[2], 1)))
    lo, hi = bounds(o)
    me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
    before = sum(len(p.vertices) - 2 for p in me.polygons)
    if "coupe" in sheet:
        cut(o, sheet["coupe"]["pans"])
        lo, hi = bounds(o)
        print("COUPE %s : hauteur après la coupe %.2f m (fiche : %.2f)" % (name, hi.z - lo.z, target), flush=True)
    mod = o.modifiers.new("Alleger", "DECIMATE")
    mod.ratio = float(sheet.get("alleger", 0.5))
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
    # L'allègement déplace un peu les bords : la pièce finie est remise exactement à la taille de sa fiche, pivot au sol au centre.
    lo, hi = bounds(o)
    final = sheet["taille"]
    me.transform(Matrix.Diagonal((final[0] / (hi.x - lo.x), final[1] / (hi.y - lo.y), final[2] / (hi.z - lo.z), 1)))
    lo, hi = bounds(o)
    me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
    for p in me.polygons:
        p.use_smooth = True
    o.name = name; me.name = name
    mat = me.materials[0]
    color, normal = image_of(mat, "Base Color"), image_of(mat, "Normal")
    os.makedirs(out, exist_ok=True)
    save(color, os.path.join(out, name + "_couleur.jpg"), "JPEG", grade=float(sheet.get("teinte", 0.35)))
    limestone(color, float(sheet.get("teinte", 0.35)))   # la planche de contrôle montre la couleur finie
    save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE", use_tspace=True)
    lo, hi = bounds(o)
    tris = len(me.polygons)
    print("FINI %s %s : %.2f x %.2f x %.2f m, %d -> %d triangles, étirement (long, épais, haut) / uniforme : %.2f, %.2f, %.2f" % (
        sheet["code"], name, hi.x - lo.x, hi.y - lo.y, hi.z - lo.z, before, tris, factors[0] / uniform, factors[1] / uniform, 1.0), flush=True)
    render(o, os.path.join(shots, name + ".png"), max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z), (hi.z - lo.z) / 2)
    return {"code": sheet["code"], "nom": name, "taille": [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)], "triangles": tris}


def render(o, path, span, mid):
    """Planche de contrôle : face (depuis −Y), côté (+X), dessus, oblique ; Workbench, texture de couleur, une silhouette humaine de 1,8 m."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = False
    scene.render.resolution_x = scene.render.resolution_y = 560
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("fond"); world.color = (0.32, 0.34, 0.36); scene.world = world
    # Repère d'échelle : un poteau de 1,8 m (la taille du héros) à côté de la pièce.
    bpy.ops.mesh.primitive_cylinder_add(radius=0.25, depth=1.8, location=(o.dimensions.x / 2 + 0.8, -o.dimensions.y / 2 - 0.8, 0.9))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = span * 1.12 + 2.2
    views = {"face": (0, -1, 0.0), "cote": (1, 0, 0.0), "dessus": (0, -0.001, 1), "oblique": (0.75, -1, 0.6)}
    tiles = []
    for key, d in views.items():
        v = Vector(d).normalized()
        cam.location = Vector((0, 0, mid)) + v * (span * 3 + 10)
        cam.rotation_euler = (-v).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = path[:-4] + "_" + key + ".png"
        bpy.ops.render.render(write_still=True)
        tiles.append(scene.render.filepath)
    # Assemble les quatre vues en une planche 2 × 2.
    n = 560
    sheet = bpy.data.images.new("planche", n * 2, n * 2)
    px = [0.0] * (n * 2 * n * 2 * 4)
    for k, t in enumerate(tiles):
        img = bpy.data.images.load(t); src = list(img.pixels)
        ox, oy = (k % 2) * n, (1 - k // 2) * n
        for y in range(n):
            a = ((oy + y) * n * 2 + ox) * 4
            px[a:a + n * 4] = src[y * n * 4:(y + 1) * n * 4]
        bpy.data.images.remove(img); os.remove(t)
    sheet.pixels = px
    sheet.filepath_raw = path; sheet.file_format = "PNG"; sheet.save()


if __name__ == "__main__":
    raw, out, shots, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    os.makedirs(shots, exist_ok=True)
    sheets = json.load(open(os.path.join(HERE, "kit_abbaye_fiches.json")))
    done = []
    for sheet in sheets["modeles"]:
        if "tous" in wanted or sheet["code"] in wanted:
            done.append(finish(sheet, raw, out, shots, sheets["modeles"]))
    print(json.dumps(done, ensure_ascii=False))
