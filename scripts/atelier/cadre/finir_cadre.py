# Atelier Éclats du Seuil — Cadre des Vallons (V3.24.10) : finition dans Blender du brut de Tripo.
#   python -I finir_cadre.py <dossier des bruts> <dossier de sortie> <dossier des rendus> K01
#   bruts : <bruts>/K01/cadre_des_vallons.glb (tripo_cadre.py) ; sortie : cadre_des_vallons.fbx, cadre_des_vallons_couleur.jpg,
#   cadre_des_vallons_normale.png à plat (unity/Assets/EdS/Modeles/Resources/Maison) ; rendus : planche de contrôle (face, côté, dessus,
#   oblique, poteau de 1,8 m) et <nom>_scene.png (Cycles : le meuble contre un mur, pour Damien). Reprend ../vallee/finir_vallee.py.
# Finition : un seul maillage, l'avant (les cartes) vers −Y (« tourner » de la fiche), une seule échelle (jamais d'étirement) : la plus grande
# qui fait tenir le modèle dans l'emprise et sous la hauteur de la fiche ; allégé puis sommets soudés, pivot au sol au centre de l'emprise,
# textures (couleur JPEG 1 024 px, relief PNG 512 px comme les meubles du lot C), export FBX « Forward −Z, Up Y ». Les mesures vont dans
# mesures.json, que reprend HomeModels.ValleyFrameSize. Aucun secret, aucun réseau.
import bpy, bmesh, json, math, os, sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "vallee"))
import finir_vallee as fv  # noqa: E402  (outils communs du kit de la vallée)


def finish(sheet, raw, out, shots):
    name = sheet["nom"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    o = fv.load(raw, sheet)
    me = o.data
    if sheet.get("tourner"):
        me.transform(Matrix.Rotation(math.radians(sheet["tourner"]), 4, "Z"))
    lo, hi = fv.bounds(o)
    print("BRUT", [round(hi[i] - lo[i], 3) for i in range(3)], flush=True)
    me.transform(Matrix.Scale(min(sheet["taille"][i] / (hi[i] - lo[i]) for i in range(3)), 4))   # tient dans la boîte de la fiche
    before = sum(len(p.vertices) - 2 for p in me.polygons)
    target = int(sheet["alleger"])
    if before > target:   # alléger, puis souder (dans l'autre ordre, la texture glisse d'un îlot d'UV sur l'autre)
        mod = o.modifiers.new("Alleger", "DECIMATE")
        mod.ratio = target / before
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0001)
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
    lo, hi = fv.bounds(o)
    me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))   # pivot au sol, au centre de l'emprise
    for p in me.polygons:
        p.use_smooth = True
    o.name = name; me.name = name
    mat = me.materials[0]
    color, normal = fv.image_of(mat, "Base Color"), fv.image_of(mat, "Normal")
    os.makedirs(out, exist_ok=True)
    fv.save(color, os.path.join(out, name + "_couleur.jpg"), "JPEG")
    if normal is not None:
        fv.TEX = 512
        fv.save(normal, os.path.join(out, name + "_normale.png"), "PNG")
        fv.TEX = 1024
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE", use_tspace=True)
    lo, hi = fv.bounds(o)
    measure = {"code": sheet["code"], "nom": name, "taille": [round(hi[i] - lo[i], 3) for i in range(3)],
               "triangles": len(me.polygons), "relief": normal is not None}
    print("FINI", json.dumps(measure, ensure_ascii=False), "(brut : %d triangles)" % before, flush=True)
    fv.render(o, os.path.join(shots, name + ".png"), max(hi[i] - lo[i] for i in range(3)), (hi.z - lo.z) / 2)
    return measure


def scene(out, name, path):
    """Rendu de contrôle Cycles d'après les fichiers finis (FBX et textures relus, pas le brut) : le meuble contre un mur, de trois quarts."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(out, name + ".fbx"))
    o = [x for x in bpy.context.selected_objects if x.type == "MESH"][0]
    mat = bpy.data.materials.new("fini"); mat.use_nodes = True
    nt = mat.node_tree; p = nt.nodes["Principled BSDF"]; p.inputs["Roughness"].default_value = 0.75
    c = nt.nodes.new("ShaderNodeTexImage"); c.image = bpy.data.images.load(os.path.join(out, name + "_couleur.jpg"))
    nt.links.new(c.outputs["Color"], p.inputs["Base Color"])
    normal = os.path.join(out, name + "_normale.png")
    if os.path.exists(normal):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(normal); n.image.colorspace_settings.name = "Non-Color"
        m = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs["Color"], m.inputs["Color"]); nt.links.new(m.outputs["Normal"], p.inputs["Normal"])
    o.data.materials.clear(); o.data.materials.append(mat)
    lo, hi = fv.bounds(o)

    def plain(rgb):
        x = bpy.data.materials.new("uni"); x.use_nodes = True
        x.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1); x.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
        return x
    bpy.ops.mesh.primitive_plane_add(size=12); bpy.context.object.data.materials.append(plain((0.16, 0.09, 0.05)))
    bpy.ops.mesh.primitive_plane_add(size=12, location=(0, hi.y + 0.01, 0), rotation=(math.radians(90), 0, 0)); bpy.context.object.data.materials.append(plain((0.55, 0.48, 0.38)))
    for loc, energy, size in (((-1.6, -2.4, 2.4), 90, 1.6), ((2.4, -2.0, 1.4), 30, 2.0)):
        light = bpy.data.lights.new("l", "AREA"); light.energy = energy; light.size = size; light.color = (1, 0.92, 0.8)
        lo_ = bpy.data.objects.new("l", light); bpy.context.scene.collection.objects.link(lo_); lo_.location = loc
        lo_.rotation_euler = (Vector((0, 0, 0.4)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    s = bpy.context.scene
    w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.55, 0.65, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.35; s.world = w
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); s.collection.objects.link(cam); s.camera = cam
    cam.data.lens = 50; cam.location = (0.95, -2.5, 1.15); cam.rotation_euler = (Vector((0, 0, (hi.z - lo.z) * 0.48)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.samples = int(os.environ.get("SAMPLES", "96")); s.cycles.use_denoising = False
    s.render.resolution_x, s.render.resolution_y = 1200, 1000
    s.view_settings.view_transform = "Standard"
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    raw, out, shots, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    os.makedirs(shots, exist_ok=True)
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    path = os.path.join(HERE, "mesures.json")
    measures = {}
    for sheet in sheets["modeles"]:
        if "tous" in wanted or sheet["code"] in wanted:
            measures[sheet["nom"]] = finish(sheet, raw, out, shots)
            scene(out, sheet["nom"], os.path.join(shots, sheet["nom"] + "_scene.png"))
    if measures:
        with open(path, "w", encoding="utf-8") as f:
            json.dump(measures, f, ensure_ascii=False, indent=1)
            f.write("\n")
