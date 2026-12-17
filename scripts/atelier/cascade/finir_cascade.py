# Atelier Éclats du Seuil — cascade de glace sculptée (V3.23.17) : finition dans Blender du brut de Tripo.
#   python -I finir_cascade.py <dossier des bruts> <dossier de sortie> <dossier des rendus> G01
#   bruts : <bruts>/G01/cascade_glace.glb (tripo_cascade.py) ; sortie : cascade_glace.fbx, cascade_glace_couleur.jpg,
#   cascade_glace_normale.png à plat (unity/Assets/EdS/Modeles/Resources/Cascade) ; rendus : planche de contrôle (face, côté, dessus,
#   oblique, poteau de 1,8 m). Reprend les outils de ../vallee/finir_vallee.py (chargement, textures, planche).
# Finition : un seul maillage, axes du brut gardés (la face de glace vers −Y de Blender, +Z de Unity ; « tourner » de la fiche si
# besoin : l'empreinte est presque carrée, on ne tourne donc jamais d'après le plus long côté), échelle unique d'après la hauteur de la
# fiche (jamais d'étirement : c'est le jeu qui ajuste la cascade à la chute, FrozenFallLooks.IcePose), allégée au nombre de triangles de
# la fiche puis sommets soudés, pivot au sol au centre de l'emprise, textures de 1 024 px au plus, export FBX « Forward −Z, Up Y ». Les
# mesures du modèle fini vont dans mesures.json (à côté de ce script), que reprend FrozenFallLooks.IceModelSize. Aucun secret, aucun réseau.
import bpy, bmesh, json, math, os, sys
from mathutils import Matrix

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
    me.transform(Matrix.Scale(sheet["taille"][2] / (hi.z - lo.z), 4))   # la hauteur fixe l'échelle
    before = sum(len(p.vertices) - 2 for p in me.polygons)
    target = int(sheet.get("alleger", 12000))
    if before > target:   # alléger, puis souder (dans l'autre ordre, la texture glisse d'un îlot d'UV sur l'autre)
        mod = o.modifiers.new("Alleger", "DECIMATE")
        mod.ratio = target / before
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0005)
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
        fv.save(normal, os.path.join(out, name + "_normale.png"), "PNG")
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, axis_forward="-Z", axis_up="Y",
                             path_mode="STRIP", embed_textures=False, bake_anim=False, mesh_smooth_type="FACE", use_tspace=True)
    lo, hi = fv.bounds(o)
    measure = {"code": sheet["code"], "nom": name, "taille": [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)],
               "triangles": len(me.polygons), "relief": normal is not None}
    print("FINI", json.dumps(measure, ensure_ascii=False), "(brut : %d triangles)" % before, flush=True)
    fv.render(o, os.path.join(shots, name + ".png"), max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z), (hi.z - lo.z) / 2)
    return measure


if __name__ == "__main__":
    raw, out, shots, wanted = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    os.makedirs(shots, exist_ok=True)
    sheets = json.load(open(os.path.join(HERE, "modeles.json")))
    path = os.path.join(HERE, "mesures.json")
    measures = json.load(open(path)) if os.path.exists(path) else {}
    for sheet in sheets["modeles"]:
        if "tous" in wanted or sheet["code"] in wanted:
            measures[sheet["nom"]] = finish(sheet, raw, out, shots)
    with open(path, "w") as f:
        json.dump({m["nom"]: measures[m["nom"]] for m in sheets["modeles"] if m["nom"] in measures}, f, ensure_ascii=False, indent=1)
        f.write("\n")
