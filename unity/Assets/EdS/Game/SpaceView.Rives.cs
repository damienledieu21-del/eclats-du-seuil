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
            relief = relief ?? GroundRelief.Flat;
            if (map != null)
            {
                PathLooks.Prepare(map);   // le sol et l'herbe demanderont les mêmes chemins, portes comprises
                EdgesOf(map.Whole);       // en route : les cases lointaines les liront
                if (!_envers) GarnishBegin(map.Whole, relief, (minX, minZ, maxX, maxZ));
            }
            if (_rivers.Count == 0 || !StyleWorld.SoftBank) return;
            var waters = _rivers.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList();
            float margin = StyleCatalog.Loaded != null ? StyleCatalog.Loaded.ForestMargin : 0f;
            var rect = ((double)(minX - margin), (double)(minZ - margin), (double)(maxX + margin), (double)(maxZ + margin));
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

        /// <summary>Les rives et les chemins de l'aire entière, sans rien de ce qui y pousse.</summary>
        internal sealed class Edges
        {
            public ShoreLooks Shore;
            public PathLooks Paths;
        }

        private static readonly List<(string Key, Task<Edges> Edges)> _edges = new List<(string, Task<Edges>)>();

        /// <summary>
        /// Les bords de la carte <paramref name="whole"/> (l'aire entière), calculés sur un fil et gardés d'une fenêtre à l'autre. Les ouvrages et les chemins
        /// dépendent des portes : elles sont dans la clé, avec le relief. Le fil du jeu n'attend jamais cette tâche : il la lit une fois finie.
        /// </summary>
        internal static Task<Edges> EdgesOf(AdventureMap whole)
        {
            string key = GroundPlan.KeyOf(whole) + (whole.Envers ? "|envers" : "");
            int known = _edges.FindIndex(e => e.Key == key);
            if (known >= 0) return _edges[known].Edges;
            System.Lazy<PathLooks> paths = PathLooks.Prepare(whole);
            Task<Edges> edges = Task.Run(() => new Edges { Shore = ShoreLooks.Of(whole), Paths = paths.Value });
            if (_edges.Count >= 3) _edges.RemoveAt(0);
            _edges.Add((key, edges));
            return edges;
        }

        private static string _stonesKey;
        private static Task<IReadOnlyList<RiverStone>> _riverStones;

        /// <summary>
        /// Les pierres de la rivière en rase campagne, que la crue frappe (<see cref="MeteoView"/>) : à part du reste, sur un fil ; à lire une fois la tâche
        /// finie, jamais à attendre. Elles ne dépendent que des obstacles et des routes (<see cref="AdventureMap.ReliefSignature"/>).
        /// </summary>
        internal static Task<IReadOnlyList<RiverStone>> RiverStonesOf(AdventureMap whole)
        {
            if (_riverStones != null && _stonesKey == whole.ReliefSignature) return _riverStones;
            _stonesKey = whole.ReliefSignature;
            return _riverStones = Task.Run(() => RiverDecor.Stones(whole));
        }

        /// <summary>Un maillage prêt pour Unity : plusieurs formes posées à leur place, en un seul dessin.</summary>
        private sealed class Merged
        {
            public Vector3[] Vertices;
            public Vector2[] Uvs;
            public int[] Triangles;
        }

        /// <summary>Ce qui garnit les bords de cette fenêtre, prêt à poser.</summary>
        private sealed class Garnish
        {
            public Merged Stones, Roots;
            public EdgeGarnish Plants;
        }

        private Task<Garnish> _garnish;
        private int _garnishNext;

        /// <summary>Lance le calcul des pierres, des racines et des plantes de cette fenêtre seule, une fois ses bords connus.</summary>
        private void GarnishBegin(AdventureMap whole, GroundRelief relief, (double, double, double, double) window)
        {
            StyleWorld.Rock(out float rockTile);
            StyleWorld.Surface(StyleSurface.Bark, out float barkTile);
            DeviceTier tier = DeviceQuality.Tier;
            _garnish = EdgesOf(whole).ContinueWith(edges =>
            {
                EdgeGarnish plants = EdgeGarnish.For(whole, edges.Result.Shore, edges.Result.Paths, window, tier);
                float Ground(double x, double z) => relief.IsFlat ? 0f : (float)relief.Height(x, z);
                return new Garnish
                {
                    Plants = plants,
                    Stones = Merge(plants.Stones.Select(s => (RiverDecor.Shape(s), new Vector3((float)s.X, Ground(s.X, s.Z), (float)s.Z))), rockTile),
                    Roots = Merge(plants.Roots.Select(r => (edges.Result.Shore.RootShape(r), new Vector3(0f, Ground(r.X, r.Z), 0f))), barkTile),
                };
            }, System.Threading.CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        /// <summary>
        /// Pose un morceau de ce qui garnit les bords, dès que le calcul est fini : pierres et cailloux (roche brute du catalogue), racines (écorce), touffes,
        /// roseaux (dessinés comme les cultures). Rien n'arrête la marche. Faux : rien à poser maintenant ; le fil du jeu n'attend jamais, la suite vient d'une
        /// image à l'autre.
        /// </summary>
        private bool GarnishStep()
        {
            if (_garnish == null || !_garnish.IsCompleted) return false;
            if (_garnish.Status != TaskStatus.RanToCompletion || _terrain == null)
            {
                if (_garnish.Exception != null) Debug.LogWarning("Bords de l'eau et des chemins : échec (" + _garnish.Exception.GetBaseException().Message + ")");
                _garnish = null;
                return false;
            }
            Garnish garnish = _garnish.Result;
            switch (_garnishNext++)
            {
                case 0:
                    MergedObject("Pierres de la rivière", StyleWorld.Rock(out _), garnish.Stones);
                    break;
                case 1:
                    MergedObject("Racines de la rive", StyleWorld.Surface(StyleSurface.Bark, out _), garnish.Roots);
                    break;
                case 2:
                    Grow(garnish.Plants.Tufts, garnish.Plants.TuftFeet, new Color(0.13f, 0.2f, 0.05f), new Color(0.33f, 0.43f, 0.15f));
                    break;
                default:
                    Grow(garnish.Plants.Reeds, garnish.Plants.ReedFeet, new Color(0.2f, 0.24f, 0.08f), new Color(0.5f, 0.46f, 0.24f));
                    _garnish = null;
                    break;
            }
            return true;
        }

        /// <summary>Des cases de 24 m : ces plantes sont en lignes le long des bords, un dessin de 8 m n'en aurait que quelques-unes.</summary>
        private void Grow(IReadOnlyList<(double X, double Z, double Yaw, double Scale)> spots, IReadOnlyList<float> feet, Color root, Color tip)
        {
            StyleGrass crop = StyleGrass.CreateCrop(spots, root, tip, feet, 24f);
            if (crop != null) _crops.Add(crop);
        }

        /// <summary>Un seul maillage de toutes les formes de <paramref name="shapes"/> posées à leur place (sur n'importe quel fil).</summary>
        private static Merged Merge(IEnumerable<(StyleMesh Shape, Vector3 At)> shapes, float tile)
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
            return new Merged { Vertices = vertices.ToArray(), Uvs = uvs.ToArray(), Triangles = triangles.ToArray() };
        }

        private void MergedObject(string name, Material material, Merged shape)
        {
            if (material == null || shape.Triangles.Length == 0) return;
            var mesh = new Mesh { name = name };
            _meshes.Add(mesh);
            if (shape.Vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = shape.Vertices;
            mesh.uv = shape.Uvs;
            mesh.triangles = shape.Triangles;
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
