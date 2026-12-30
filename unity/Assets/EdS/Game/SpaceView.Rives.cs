using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.29.1 (« l'eau et les chemins de la campagne ressemblent à des tracés de plan ») : la rive affichée des rivières, de l'étang et du grand lac
    /// (<see cref="ShoreLooks"/>), et ce qui pousse et traîne au bord de l'eau et des chemins (<see cref="PathLooks"/>). Les maillages se calculent sur un
    /// fil, en route pendant que le reste du décor se construit. Affichage seulement : aucun obstacle ne bouge.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>La rive et ses hauts-fonds de cette fenêtre, en calcul ou prêts ; null sans eau creusée, ou sans la matière « EdS/Berge ».</summary>
        private Task<(ShoreMesh Bank, ShoreMesh Shoals)> _shore;

        /// <summary>
        /// Lance le calcul de la rive de cette fenêtre (<see cref="Covered"/> : le terrain peint et sa marge). À appeler une fois les lits de
        /// <see cref="_rivers"/> connus, avant le sol : la matière de la berge dit au sol comment creuser (<see cref="StyleWorld.SoftBank"/>).
        /// </summary>
        private void ShoreBegin(AdventureMap map, GroundRelief relief, float minX, float minZ, float maxX, float maxZ)
        {
            StyleWorld.RiverBank();
            if (map != null)
            {
                System.Lazy<PathLooks> paths = PathLooks.Prepare(map);   // les chemins, portes comprises, avant que le sol ne les demande
                Task.Run(() => paths.Value);
            }
            if (_rivers.Count == 0 || !StyleWorld.SoftBank) return;
            var waters = _rivers.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList();
            float margin = StyleCatalog.Loaded != null ? StyleCatalog.Loaded.ForestMargin : 0f;
            var rect = ((double)(minX - margin), (double)(minZ - margin), (double)(maxX + margin), (double)(maxZ + margin));
            relief = relief ?? GroundRelief.Flat;
            // Les gués ouverts (absents des obstacles de la session) de cette fenêtre : un lit de galets d'un bout de rivière à l'autre.
            var fords = (map != null && !_envers ? map.Whole.Obstacles : Enumerable.Empty<SpaceObstacle>()).Where(o => ShoreLooks.IsFord(o.Id) && !_space.Obstacles.Any(s => s.Id == o.Id))
                .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => ((double)Raw(p.X.Raw), (double)Raw(p.Z.Raw))).ToList())
                .Where(f => f[0].X > minX && f[0].X < maxX && f[0].Z > minZ && f[0].Z < maxZ).ToList();
            _shore = Task.Run(() =>
            {
                System.Func<double, double, double> ground = (x, z) => relief.IsFlat ? 0 : relief.Height(x, z);
                var shore = new ShoreLooks(waters, map != null ? ShoreCalm.Of(map.Whole) : null);
                ShoreMesh bank = shore.Bank(rect, ground);
                ShoreLooks.Fords(fords, ground, bank);
                return (bank, shore.Shoals(rect));
            });
        }

        /// <summary>Pose la rive et le voile clair des hauts-fonds ; faux sans eux : l'ancienne bande de terre les remplace.</summary>
        private bool ShoreBanks()
        {
            if (_shore == null || _rivers.Count == 0) return false;
            (ShoreMesh bank, ShoreMesh shoals) = _shore.Result;
            _shore = null;
            ShoreObject("Berges de la rivière", bank, StyleWorld.RiverBank());
            Material shallow = StyleWorld.Shallows();
            if (shallow != null) ShoreObject("Hauts-fonds", shoals, shallow);
            return true;
        }

        private void ShoreObject(string name, ShoreMesh shape, Material material)
        {
            if (shape.Triangles.Count == 0) return;
            Mesh mesh = MeshOf(name, shape);
            _meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Le maillage Unity d'une rive ou d'un chemin : couleurs en racine (Berge.shader les remet en lumière linéaire), texture au sol.</summary>
        internal static Mesh MeshOf(string name, ShoreMesh shape)
        {
            int n = shape.Vertices.Count;
            var vertices = new Vector3[n];
            var uvs = new Vector2[n];
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                (double x, double y, double z) = shape.Vertices[i];
                (double r, double g, double b, double a) = shape.Colors[i];
                vertices[i] = new Vector3((float)x, (float)y, (float)z);
                uvs[i] = new Vector2((float)x / StyleWorld.BankUvMeters, (float)z / StyleWorld.BankUvMeters);
                colors[i] = new Color(Mathf.Sqrt((float)r), Mathf.Sqrt((float)g), Mathf.Sqrt((float)b), (float)a);
            }
            var mesh = new Mesh { name = name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = shape.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // mesure des UV pour le chargement progressif des mipmaps
            return mesh;
        }

        /// <summary>Ce qui garnit les rives et les chemins de toute la carte (une fois par carte : <see cref="SidesOf"/>).</summary>
        internal sealed class RiverSet
        {
            /// <summary>Pierres du bord de l'eau (la crue y prend celles qu'elle frappe) ; cailloux des chemins.</summary>
            public IReadOnlyList<RiverStone> Stones, Pebbles;
            public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Reeds, Tufts;

            /// <summary>De combien (m) descend le pied de chaque plante des mêmes rangs : sur la berge, ou sous l'eau.</summary>
            public IReadOnlyList<float> ReedFeet, TuftFeet;
            public IReadOnlyList<ShoreRoot> Roots;
            public ShoreLooks Shore;
        }

        private static string _sidesKey;
        private static Task<RiverSet> _sides;

        /// <summary>
        /// Les bords de la carte <paramref name="whole"/> (l'aire entière), calculés une fois sur un fil de calcul et gardés d'une fenêtre à l'autre ; la
        /// crue y prend les pierres que l'eau frappe (<see cref="MeteoView"/>).
        /// </summary>
        internal static Task<RiverSet> SidesOf(AdventureMap whole)
        {
            if (_sides != null && _sidesKey == whole.ReliefSignature) return _sides;
            _sidesKey = whole.ReliefSignature;
            return _sides = Task.Run(() =>
            {
                ShoreLooks shore = ShoreLooks.Of(whole);
                PathLooks paths = PathLooks.Of(whole);
                var reeds = RiverDecor.Reeds(whole).Concat(shore.Reeds(whole)).ToList();
                var tufts = RiverDecor.Tufts(whole).Concat(shore.Tufts(whole)).Concat(paths.Tufts()).ToList();
                return new RiverSet
                {
                    Shore = shore, Stones = RiverDecor.Stones(whole).Concat(shore.Stones(whole)).ToList(), Pebbles = paths.Stones(), Roots = shore.Roots(whole),
                    Reeds = reeds, ReedFeet = reeds.Select(p => shore.Foot(p.X, p.Z)).ToList(), Tufts = tufts, TuftFeet = tufts.Select(p => shore.Foot(p.X, p.Z)).ToList(),
                };
            });
        }

        /// <summary>
        /// Au bord de l'eau et des chemins, dans l'aire montrée : pierres et cailloux (roche brute du catalogue, un seul maillage), racines (écorce, un
        /// seul maillage), touffes d'herbe et roseaux, dessinés comme les cultures. Rien n'arrête la marche.
        /// </summary>
        private void RiverSides(RiverSet sides)
        {
            float minX = Raw(_space.Min.X.Raw), minZ = Raw(_space.Min.Z.Raw), maxX = Raw(_space.Max.X.Raw), maxZ = Raw(_space.Max.Z.Raw);
            bool Here(double x, double z) => x > minX && x < maxX && z > minZ && z < maxZ;
            Material rock = StyleWorld.Rock(out float tile);
            bool phone = DeviceQuality.Tier == DeviceTier.Phone;
            if (rock != null)
                Merge("Pierres de la rivière", rock, tile, (phone ? sides.Stones : sides.Stones.Concat(sides.Pebbles)).Where(s => Here(s.X, s.Z))
                    .Select(s => (RiverDecor.Shape(s), new Vector3((float)s.X, StyleWorld.GroundHeight((float)s.X, (float)s.Z), (float)s.Z))));
            if (phone) return;   // téléphone : ni racines, ni touffes, ni roseaux de plus
            Material bark = StyleWorld.Surface(StyleSurface.Bark, out float barkTile);
            if (bark != null && _rivers.Count > 0)
                Merge("Racines de la rive", bark, barkTile, sides.Roots.Where(r => Here(r.X, r.Z)).Select(r => (sides.Shore.RootShape(r), new Vector3(0f, StyleWorld.GroundHeight((float)r.X, (float)r.Z), 0f))));
            Grow(sides.Tufts, sides.TuftFeet, new Color(0.13f, 0.2f, 0.05f), new Color(0.33f, 0.43f, 0.15f));
            Grow(sides.Reeds, sides.ReedFeet, new Color(0.2f, 0.24f, 0.08f), new Color(0.5f, 0.46f, 0.24f));

            // Des cases de 24 m : ces plantes sont en lignes le long des bords, un dessin de 8 m n'en aurait que quelques-unes.
            void Grow(IReadOnlyList<(double X, double Z, double Yaw, double Scale)> spots, IReadOnlyList<float> feet, Color root, Color tip)
            {
                var here = Enumerable.Range(0, spots.Count).Where(i => Here(spots[i].X, spots[i].Z)).ToList();
                StyleGrass crop = StyleGrass.CreateCrop(here.Select(i => spots[i]).ToList(), root, tip, here.Select(i => feet[i]).ToList(), 24f);
                if (crop != null) _crops.Add(crop);
            }
        }

        /// <summary>Un seul maillage, un seul dessin, de toutes les formes de <paramref name="shapes"/> posées à leur place.</summary>
        private void Merge(string name, Material material, float tile, IEnumerable<(StyleMesh Shape, Vector3 At)> shapes)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach ((StyleMesh shape, Vector3 at) in shapes)
            {
                int start = vertices.Count;
                foreach (StyleVector v in shape.Vertices) vertices.Add(at + new Vector3((float)v.X, (float)v.Y, (float)v.Z));
                foreach ((double u, double v) in shape.Uvs) uvs.Add(new Vector2((float)u, (float)v) / Mathf.Max(0.1f, tile));
                foreach (int t in shape.Triangles) triangles.Add(start + t);
            }
            if (triangles.Count == 0) return;
            var mesh = new Mesh { name = name };
            _meshes.Add(mesh);
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
