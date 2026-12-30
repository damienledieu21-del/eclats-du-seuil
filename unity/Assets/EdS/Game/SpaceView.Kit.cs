using System.Collections.Generic;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 : les objets du kit des dessous et leur eau. <see cref="KitLook"/> : la matière livrée (« Lit », image réduite au quart sur le PC de Damien) laisse la
    /// place à « EdS/Objet » (grain, usure, crasse, humidité, cristaux qui luisent), faite en jouant à partir d'elle : rien à préparer, rien à réimporter, et sans
    /// le shader rien ne change. <see cref="DungeonWater"/> : l'eau remplit le creux de l'enveloppe, ou suit la margelle de son bassin (<see cref="DungeonWaters"/>).
    /// </summary>
    public sealed partial class SpaceView
    {
        private readonly Dictionary<Material, Material> _kitMaterials = new Dictionary<Material, Material>();
        private readonly List<(GameObject Water, string Id, string Model, Vector4 Area, bool Flows)> _basins = new List<(GameObject, string, string, Vector4, bool)>();
        private Material _caveWater;

        /// <summary>Les dessous posés et leur enveloppe (null : l'ancienne boîte), pour l'ambiance, qui n'a pas de lien avec le décor. Le décor seul retient l'enveloppe.</summary>
        private static readonly List<(GameObject Root, CombatSpace Space, System.WeakReference<DungeonShell> Shell)> DressedSpaces =
            new List<(GameObject, CombatSpace, System.WeakReference<DungeonShell>)>();

        /// <summary>Le décor du dessous <paramref name="plan"/> est-il entièrement posé ? Rend son enveloppe, ou null s'il a gardé l'ancienne boîte.</summary>
        internal static bool Dressed(DungeonPlan plan, out DungeonShell shell)
        {
            shell = null;
            for (int i = DressedSpaces.Count - 1; i >= 0; i--)
            {
                (GameObject root, CombatSpace space, System.WeakReference<DungeonShell> held) = DressedSpaces[i];
                DungeonShell built = null;
                if (root == null || (held != null && !held.TryGetTarget(out built)))
                {
                    DressedSpaces.RemoveAt(i);   // décor détruit
                    continue;
                }
                if (Mathf.Abs(Raw(space.Min.X.Raw) - (float)plan.X0) > 0.01f || Mathf.Abs(Raw(space.Min.Z.Raw) - (float)plan.Z0) > 0.01f || Mathf.Abs(Raw(space.Max.X.Raw) - (float)plan.X1) > 0.01f
                    || Mathf.Abs(Raw(space.Max.Z.Raw) - (float)plan.Z1) > 0.01f || DungeonPlan.ThemeOf(space.Obstacles) != plan.Theme || (built != null && built.Plan.Boxes.Count != plan.Boxes.Count)) continue;
                shell = built;
                return true;
            }
            return false;
        }

        /// <summary>Donne aux matières d'une copie du modèle <paramref name="model"/> le shader des objets des dessous ; dehors et dans une maison, rien.</summary>
        private void KitLook(GameObject look, string model)
        {
            if (!_cave || look == null) return;
            foreach (Renderer renderer in look.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null) continue;
                    if (!_kitMaterials.TryGetValue(source, out Material kit))
                    {
                        kit = DungeonArt.Kit(source, model);
                        _kitMaterials[source] = kit != null ? Own(kit) : null;
                    }
                    if (kit == null) continue;
                    shared[i] = kit;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        /// <summary>
        /// L'eau de l'obstacle <paramref name="id"/>, dans la boîte de <paramref name="points"/> : posée vide, sa surface vient quand sa margelle est là
        /// (<see cref="SettleWaters"/>). <paramref name="model"/> : le modèle de sa margelle, null sans margelle ; <paramref name="flows"/> : elle court le long
        /// de sa boîte (canal, rivière).
        /// </summary>
        private GameObject DungeonWater(string id, string model, List<Vector3> points, bool flows)
        {
            Material material = CaveWater();
            if (material == null) return Prism(id + " eau", points.ConvertAll(p => new Vector3(p.x, 0.04f, p.z)), 0.04f, _water, false);   // sans le shader : l'eau d'avant
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (Vector3 p in points)
            {
                x0 = Mathf.Min(x0, p.x);
                x1 = Mathf.Max(x1, p.x);
                z0 = Mathf.Min(z0, p.z);
                z1 = Mathf.Max(z1, p.z);
            }
            var mesh = new Mesh { name = id + " eau" };
            _meshes.Add(mesh);
            GameObject water = DungeonArt.Show(mesh, id + " eau", _root.transform, material, false).gameObject;
            _basins.Add((water, id, model, new Vector4(x0, z0, x1, z1), flows));
            return water;
        }

        /// <summary>La matière de l'eau du lieu, à ses couleurs ; null sans le shader.</summary>
        private Material CaveWater()
        {
            if (_caveWater != null) return _caveWater;
            Shader shader = DungeonArt.Find(DungeonArt.WaterName, "EdS/EauDessous");
            if (shader == null || DungeonArt.Detail == null) return null;
            var look = DungeonWaters.Of(_sewer ? DungeonTheme.Sewer : _drowned ? DungeonTheme.Drowned : _crypt ? DungeonTheme.Crypt : _mine ? DungeonTheme.Mine : DungeonTheme.Cave);
            _caveWater = Own(new Material(shader) { name = "Eau du dessous" });
            _caveWater.SetVector("_Bord", new Vector4((float)look.Edge.R, (float)look.Edge.G, (float)look.Edge.B, 1f));
            _caveWater.SetVector("_Large", new Vector4((float)look.Deep.R, (float)look.Deep.G, (float)look.Deep.B, 1f));
            _caveWater.SetVector("_Ecume", new Vector4((float)look.Scum.R, (float)look.Scum.G, (float)look.Scum.B, (float)look.ScumShare));
            _caveWater.SetVector("_Courant", new Vector4((float)look.Flow, 0f, 0f, 0f));
            _caveWater.SetTexture("_Detail", DungeonArt.Detail);
            return _caveWater;
        }

        /// <summary>
        /// Tout le décor posé : chaque eau remplit le creux de l'enveloppe, ou prend le contour de sa margelle, d'après les bornes vraies du modèle ; sans modèle, un
        /// bord doux dans sa boîte. Et les anciennes lumières ponctuelles des pièces s'éteignent : les lampes du lieu (<see cref="DungeonLamps"/>) les remplacent,
        /// sauf la lueur d'un passage de marée, qui va et vient avec son eau et que l'enveloppe ne cuit pas.
        /// </summary>
        private void DungeonDress(CombatSpace space)
        {
            SettleWaters();
            if (DungeonPlan.ThemeOf(space.Obstacles) == DungeonTheme.None) return;
            foreach (Light light in _root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Point && light.name.StartsWith("Lumière ", System.StringComparison.Ordinal) && !_tidePools.Contains(light.gameObject))
                    light.gameObject.SetActive(false);   // l'objet, pas la lumière : un décor construit caché rallume les siennes en se montrant (Concealment.Show)
            DressedSpaces.Add((_root, space, _shell != null ? new System.WeakReference<DungeonShell>(_shell) : null));
        }

        /// <summary>L'enveloppe a-t-elle creusé le lit de l'eau <paramref name="id"/> ? Elle remplit alors ce creux jusqu'à la rive, et la margelle du kit n'est pas posée.</summary>
        private bool Bedded(string id)
        {
            if (_shell == null) return false;
            foreach (DungeonBox w in _shell.Plan.Waters)
                if (w.Id == id) return true;
            return false;
        }

        private void SettleWaters()
        {
            foreach ((GameObject water, string id, string model, Vector4 area, bool flows) in _basins)
            {
                if (water == null) continue;
                if (Bedded(id))
                {
                    Fill(water.GetComponent<MeshFilter>().sharedMesh, DungeonWaters.Bed(area.x, area.y, area.z, area.w, _sewer));
                    continue;
                }
                // Les copies du modèle portent le nom de l'obstacle : « bassin_… (bassin_egout) », « canal_… (tuile 2) (canal_egout) ».
                bool found = false;
                Bounds all = default;
                if (model != null)
                    for (int i = 0; i < _root.transform.childCount; i++)
                    {
                        Transform child = _root.transform.GetChild(i);
                        if (child.name.StartsWith(id + " (", System.StringComparison.Ordinal) && StyleLook.VisibleBounds(child.gameObject, out Bounds b))
                        {
                            if (found) all.Encapsulate(b);
                            else all = b;
                            found = true;
                        }
                    }
                WaterSheet sheet;
                if (flows && found) sheet = DungeonWaters.Strip(area.x, area.y, area.z, area.w, all.min.y + all.size.y * DungeonWaters.CanalLevel, DungeonWaters.CanalFrom, DungeonWaters.CanalTo);
                else if (flows) sheet = DungeonWaters.Strip(area.x, area.y, area.z, area.w, DungeonWaters.OpenLevel, 0, 1);
                else if (found && DungeonWaters.Has(model))
                    sheet = DungeonWaters.Basin(model, all.min.x, all.min.z, all.max.x, all.max.z, all.min.y, all.size.y, all.size.z > all.size.x * 1.08f);
                else sheet = DungeonWaters.Puddle(area.x, area.y, area.z, area.w, DungeonWaters.OpenLevel);
                Fill(water.GetComponent<MeshFilter>().sharedMesh, sheet);
            }
            _basins.Clear();
        }

        private static void Fill(Mesh mesh, WaterSheet sheet)
        {
            int n = sheet.Points.Count;
            var vertices = new Vector3[n];
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                (double x, double y, double z, double depth) = sheet.Points[i];
                vertices[i] = new Vector3((float)x, (float)y, (float)z);
                colors[i] = new Color((float)depth, 0f, 0f, 1f);
            }
            var triangles = new int[sheet.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = sheet.Triangles[i];
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }
    }
}
