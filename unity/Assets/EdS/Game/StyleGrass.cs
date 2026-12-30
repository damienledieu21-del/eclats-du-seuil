using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « le maximum de réalisme ») : herbe en brins sur le sol de l'aire. Une
    /// touffe de brins faite par le code est dessinée des milliers de fois par la carte graphique (shader « EdS/Herbe » du catalogue :
    /// couleurs du pied à la pointe, vent), rangée par cases de <see cref="CellSize"/> mètres ; seules les cases proches de la caméra
    /// sont dessinées. Places fixes (<see cref="StyleRules.GrassSpots"/>), hors des obstacles et de l'eau. Le moteur ne la connaît pas.
    /// </summary>
    public sealed class StyleGrass
    {
        private const float CellSize = 8f;

        /// <summary>V3.29.1 : côté (m) des cases de cette nappe : plus grand pour des plantes clairsemées, un dessin pour neuf cases.</summary>
        private float _side = CellSize;

        /// <summary>Touffes par dessin répété : 511, limite de <c>Graphics.RenderMeshInstanced</c> avec les deux matrices.</summary>
        private const int Batch = 511;

        private readonly Mesh _mesh;
        private readonly Mesh _flowers;
        private readonly Material _material;
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly float _distance;

        internal sealed class Cell
        {
            public Vector3 Center;
            public Matrix4x4[] Items;
            public Bounds Bounds;

            /// <summary>Essai réaliste 5 : les touffes de ce paquet portent des fleurs.</summary>
            public bool Flowers;

            /// <summary>V3.26.5 : des cailloux, pas de l'herbe.</summary>
            public bool Stones;
        }

        private StyleGrass(Mesh mesh, Mesh flowers, Material material, float distance)
        {
            _mesh = mesh;
            _flowers = flowers;
            _material = material;
            _distance = distance;
        }

        /// <summary>
        /// Herbe sur [minX, maxX] × [minZ, maxZ], là où <paramref name="allowed"/> le permet ; null sans matériau d'herbe dans le catalogue
        /// ou si son shader ne se compile pas.
        /// </summary>
        /// <summary>
        /// V2.90 (essai du 1er décembre 2026 : l'herbe prenait 6 à 8 s à chaque entrée dans les Vallons) : les paquets d'herbe des deux
        /// dernières aires posées, par clé (signature de la carte, aire, densité) ; repris tels quels (ils ne sont jamais modifiés).
        /// </summary>
        private static readonly string[] CachedKeys = new string[3];   // V3.05 (3e partie) : 2 avant ; plus l'herbe préparée en approchant d'une porte
        private static readonly List<Cell>[] CachedCells = new List<Cell>[3];

        /// <summary>
        /// V3.05 (3e partie) : herbes en préparation d'avance (<see cref="Prepare"/>, fil du jeu seulement) : le décor qui demande la même
        /// clé avant la fin reprend ce calcul au lieu d'en lancer un second.
        /// </summary>
        private static int Generation;

        private static readonly Dictionary<string, System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)>> Pending =
            new Dictionary<string, System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)>>(System.StringComparer.Ordinal);
        private static int _nextCached;

        /// <summary>V3.26.5 : fin de la clé des herbes gardées, dont chaque touffe porte la pente de son sol (<see cref="Lean"/>).</summary>
        private const string Tilted = "|pente";

        /// <summary>Relecture indépendante de la PR #304 : oublie les paquets gardés (appelé par GroundCache.Clear).</summary>
        public static void ClearCache()
        {
            Pending.Clear();   // V3.05 (3e partie)
            Generation++;   // relecture indépendante de la PR #325 : une herbe préparée avant n'est plus gardée
            for (int i = 0; i < CachedKeys.Length; i++)
            {
                CachedKeys[i] = null;
                CachedCells[i] = null;
            }
        }

        public static StyleGrass Create(float minX, float minZ, float maxX, float maxZ, System.Func<float, float, bool> allowed, string cacheKey = null) =>
            Begin(minX, minZ, maxX, maxZ, allowed, cacheKey, false)?.Finish();

        /// <summary>
        /// V3.04 (relevé du 5 décembre 2026 : 1,9 s d'une seule image pour l'herbe au premier lancement d'un nouveau jeu construit) : comme
        /// <see cref="Create"/>, mais l'herbe à calculer l'est sur un fil de calcul quand <paramref name="background"/> (le filtre
        /// <paramref name="allowed"/> n'y doit que lire ; la hauteur du sol est figée au départ) ; <see cref="GrassJob.Finish"/> rend l'herbe
        /// (null sans son matériau : rien à faire).
        /// </summary>
        public static GrassJob Begin(float minX, float minZ, float maxX, float maxZ, System.Func<float, float, bool> allowed, string cacheKey, bool background)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || catalog.Grass == null || catalog.Grass.shader == null || !catalog.Grass.shader.isSupported || catalog.GrassDensity <= 0f)
                return null;
            bool phone = Application.isMobilePlatform;
            var material = new Material(catalog.Grass) { enableInstancing = true };
            SceneLoad load = DeviceQuality.Scene;   // V2.63 : allégé aussi sur PC modeste
            float distance = catalog.GrassDistance * load.GrassDistance;
            // Essai réaliste 5 (« l'herbe pourrait être encore mieux ») : brins plus nombreux et plus fins, touffes fleuries, et l'herbe
            // s'abaisse en douceur avant la limite de dessin au lieu d'apparaître d'un coup.
            var grass = new StyleGrass(Clump(phone ? 8 : 16, 0), Clump(phone ? 6 : 12, phone ? 2 : 4), material, distance);
            material.SetFloat("_FadeEnd", distance);
            material.SetFloat("_FadeStart", distance * 0.7f);
            material.SetFloat("_SolPart", GroundSkin.On ? 1f : 0f);   // V3.26.5 : la couleur du pré à son pied
            float density = catalog.GrassDensity * load.Grass;
            string kept = cacheKey == null ? null : cacheKey + System.FormattableString.Invariant($"|{minX}/{minZ}/{maxX}/{maxZ}/{density}{Tilted}");
            for (int i = 0; kept != null && i < CachedKeys.Length; i++)
                if (CachedKeys[i] == kept)
                {
                    grass._cells.AddRange(CachedCells[i]);
                    return new GrassJob(grass, null, null, null);
                }
            // V3.03 (8/n) (relevé du 4 décembre 2026 : 1,9 s pour l'herbe à chaque lancement) : l'herbe d'un lancement précédent du même jeu
            // construit est relue du disque. V3.04 (relevé du 5 décembre 2026 : 0,3 s sur le fil du jeu) : sur le fil de calcul aussi ; le
            // dossier et la clé (Unity) sont pris ici.
            string folder = kept != null ? GroundCache.DiskFolder : null, disk = folder != null ? GroundCache.DiskKeyOf(kept) : null;
            System.Func<float, float, float> height = StyleWorld.StandHeightNow();
            System.Func<(List<Cell> Cells, bool FromDisk)> compute = () =>
            {
                var read = new List<Cell>();
                if (disk != null && TryDisk(folder, disk, read)) return (read, true);
                return (Cells(minX, minZ, maxX, maxZ, density, allowed, height), false);
            };
            // V3.05 (3e partie) : une herbe de même clé déjà en préparation (porte approchée) est reprise, pas recalculée à côté.
            System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> pending = kept != null && Pending.TryGetValue(kept, out var p) ? p : null;
            return new GrassJob(grass, kept, compute, pending ?? (background ? System.Threading.Tasks.Task.Run(compute) : null));
        }

        /// <summary>
        /// V3.05 (3e partie) : prépare sur un fil de calcul l'herbe qu'un décor de mêmes données demandera (<see cref="Begin"/>, même clé,
        /// même filtre <paramref name="allowed"/>, hauteur du sol <paramref name="height"/> de ce décor une fois posé) : relue du disque si
        /// elle y est, sinon calculée ; <see cref="GrassPrep.Keep"/> la garde en mémoire. Null : pas d'herbe au catalogue ou déjà en mémoire.
        /// </summary>
        public static GrassPrep Prepare(float minX, float minZ, float maxX, float maxZ, System.Func<float, float, bool> allowed, string cacheKey,
            System.Func<float, float, float> height)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (cacheKey == null || catalog == null || catalog.Grass == null || catalog.Grass.shader == null || !catalog.Grass.shader.isSupported
                || catalog.GrassDensity <= 0f)
                return null;
            float density = catalog.GrassDensity * DeviceQuality.Scene.Grass;
            string kept = cacheKey + System.FormattableString.Invariant($"|{minX}/{minZ}/{maxX}/{maxZ}/{density}{Tilted}");
            for (int i = 0; i < CachedKeys.Length; i++)
                if (CachedKeys[i] == kept) return null;
            if (Pending.ContainsKey(kept)) return null;
            string folder = GroundCache.DiskFolder, disk = folder != null ? GroundCache.DiskKeyOf(kept) : null;
            System.Func<(List<Cell> Cells, bool FromDisk)> compute = () =>
            {
                var read = new List<Cell>();
                if (disk != null && TryDisk(folder, disk, read)) return (read, true);
                return (Cells(minX, minZ, maxX, maxZ, density, allowed, height), false);
            };
            var task = System.Threading.Tasks.Task.Run(compute);
            Pending[kept] = task;
            return new GrassPrep(kept, task, Generation);
        }

        /// <summary>V3.05 (3e partie) : une herbe préparée d'avance (<see cref="Prepare"/>).</summary>
        public sealed class GrassPrep
        {
            private readonly string _kept;
            private readonly System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> _task;
            private readonly int _generation;

            internal GrassPrep(string kept, System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> task, int generation)
            {
                _kept = kept;
                _task = task;
                _generation = generation;
            }

            /// <summary>L'herbe est-elle prête (ou le calcul en échec) ?</summary>
            public bool Done => _task.IsCompleted;

            /// <summary>Relue du disque (plutôt que calculée) ; vrai seulement une fois <see cref="Done"/>.</summary>
            public bool FromDisk => _task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && _task.Result.FromDisk;

            /// <summary>Garde l'herbe prête en mémoire (écrite sur le disque si elle a été calculée) ; faux si elle n'est pas prête ou en échec.</summary>
            public bool Keep()
            {
                if (!_task.IsCompleted) return false;
                EndPending(_kept, _task);
                if (_task.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Debug.LogWarning("Herbe préparée d'avance : échec (" + _task.Exception?.GetBaseException().Message + ")");
                    return false;
                }
                if (_generation != Generation) return false;   // herbes oubliées entre-temps (aventure quittée)
                (List<Cell> cells, bool fromDisk) = _task.Result;
                if (Remember(_kept, cells) && !fromDisk) SaveToDisk(_kept, cells);
                return true;
            }

            /// <summary>Préparation abandonnée : le décor ne l'attendra pas ; le calcul finit sans être gardé.</summary>
            public void Abandon() => EndPending(_kept, _task);
        }

        private static void EndPending(string kept, System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> task)
        {
            if (Pending.TryGetValue(kept, out var current) && current == task) Pending.Remove(kept);
        }

        /// <summary>
        /// V3.04 : l'herbe en calcul (<see cref="Begin"/>) : <see cref="Done"/> une fois prête ; <see cref="Finish"/> (fil du jeu) attend, garde
        /// les cases (mémoire, disque) et rend l'herbe. Un calcul en échec est refait sur le fil du jeu (l'erreur va au journal).
        /// </summary>
        public sealed class GrassJob
        {
            private readonly StyleGrass _grass;
            private readonly string _kept;
            private readonly System.Func<(List<Cell> Cells, bool FromDisk)> _compute;
            private readonly System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> _task;
            private bool _finished;

            internal GrassJob(StyleGrass grass, string kept, System.Func<(List<Cell> Cells, bool FromDisk)> compute,
                System.Threading.Tasks.Task<(List<Cell> Cells, bool FromDisk)> task)
            {
                _grass = grass;
                _kept = kept;
                _compute = compute;
                _task = task;
            }

            /// <summary>Le calcul est-il fini (sans attente) ?</summary>
            public bool Done => _task == null || _task.IsCompleted;

            /// <summary>Attend la fin du calcul (s'il y en a un) et rend l'herbe.</summary>
            public StyleGrass Finish()
            {
                if (_finished || _compute == null) return _grass;
                _finished = true;
                (List<Cell> Cells, bool FromDisk) cells;
                if (_task == null) cells = _compute();
                else
                {
                    try
                    {
                        cells = _task.GetAwaiter().GetResult();
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogException(e);
                        cells = _compute();
                    }
                }
                _grass._cells.AddRange(cells.Cells);
                if (_kept != null)
                {
                    EndPending(_kept, _task);   // V3.05 (3e partie) : une herbe préparée d'avance, reprise ici
                    if (Remember(_kept, _grass._cells) && !cells.FromDisk) SaveToDisk(_kept, _grass._cells);
                }
                return _grass;
            }
        }

        /// <summary>
        /// Les cases d'herbe de l'aire, sans Unity (V3.04 : matrices et boîtes calculées ici) : V2.90 (essai du 1er décembre 2026 : 6 à 8 s
        /// par entrée dans les Vallons) : le tri des touffes (allowed, en lecture seule) et la hauteur du sol se font en parallèle ; les
        /// matrices sont faites dans l'ordre.
        /// </summary>
        private static List<Cell> Cells(float minX, float minZ, float maxX, float maxZ, float density, System.Func<float, float, bool> allowed,
            System.Func<float, float, float> height)
        {
            var byCell = new Dictionary<(int, int, bool), List<Matrix4x4>>();
            var spots = new List<StyleRules.GrassSpot>(StyleRules.GrassSpots(minX, minZ, maxX, maxZ, density));
            var keep = new bool[spots.Count];
            var heights = new float[spots.Count];
            System.Threading.Tasks.Parallel.For(0, spots.Count, i =>
            {
                float px = (float)spots[i].X, pz = (float)spots[i].Z;
                if (!allowed(px, pz)) return;
                keep[i] = true;
                heights[i] = height(px, pz);
            });
            // V3.26.5 : la pente du sol, prise aux coins des cases (quatre hauteurs par case, pas par touffe).
            var corners = new Dictionary<(int, int), float>();
            float Corner(int cx, int cz)
            {
                if (!corners.TryGetValue((cx, cz), out float h)) corners[(cx, cz)] = h = height(cx * CellSize, cz * CellSize);
                return h;
            }
            for (int i = 0; i < spots.Count; i++)
            {
                if (!keep[i]) continue;
                StyleRules.GrassSpot spot = spots[i];
                float x = (float)spot.X, z = (float)spot.Z;
                var key = ((int)System.Math.Floor(x / CellSize), (int)System.Math.Floor(z / CellSize), spot.Flowers);
                if (!byCell.TryGetValue(key, out List<Matrix4x4> items)) byCell[key] = items = new List<Matrix4x4>();
                float u = x / CellSize - key.Item1, v = z / CellSize - key.Item2;
                float a = Corner(key.Item1, key.Item2), b = Corner(key.Item1 + 1, key.Item2), c = Corner(key.Item1, key.Item2 + 1), d = Corner(key.Item1 + 1, key.Item2 + 1);
                items.Add(YawScale(x, heights[i], z, (float)spot.Yaw, (float)spot.Scale));
                items[items.Count - 1] = Lean(items[items.Count - 1], ((b - a) * (1f - v) + (d - c) * v) / CellSize, ((c - a) * (1f - u) + (d - b) * u) / CellSize);
            }
            var cells = new List<Cell>();
            foreach (KeyValuePair<(int, int, bool), List<Matrix4x4>> cell in byCell)
            {
                // V2.24 : la case suit le relief affiché (sa boîte s'allonge d'une case de pente).
                float cx = (cell.Key.Item1 + 0.5f) * CellSize, cz = (cell.Key.Item2 + 0.5f) * CellSize;
                var center = new Vector3(cx, height(cx, cz), cz);
                // Par paquets de 511 au plus (revue Codex de la PR #59) : la limite d'un dessin répété quand le shader reçoit les deux
                // matrices de chaque touffe ; le shader déclare aussi l'échelle uniforme des touffes.
                for (int start = 0; start < cell.Value.Count; start += Batch)
                {
                    int count = System.Math.Min(Batch, cell.Value.Count - start);
                    cells.Add(new Cell
                    {
                        Center = center, Items = cell.Value.GetRange(start, count).ToArray(), Flowers = cell.Key.Item3,
                        Bounds = new Bounds(center + Vector3.up * 0.6f, new Vector3(CellSize + 2f, 2.4f + CellSize, CellSize + 2f)),
                    });
                }
            }
            return cells;
        }

        /// <summary>
        /// V3.04 : matrice d'une touffe (placée en x, y, z, tournée de <paramref name="yawDegrees"/> autour de la verticale, échelle uniforme),
        /// comme <c>Matrix4x4.TRS(position, Quaternion.Euler(0, yaw, 0), Vector3.one * scale)</c>, calculée sans Unity (fil de calcul).
        /// </summary>
        private static Matrix4x4 YawScale(float x, float y, float z, float yawDegrees, float scale)
        {
            double a = yawDegrees * System.Math.PI / 180.0;
            float c = (float)System.Math.Cos(a) * scale, s = (float)System.Math.Sin(a) * scale;
            var m = new Matrix4x4();
            m.m00 = c;
            m.m02 = s;
            m.m11 = scale;
            m.m20 = -s;
            m.m22 = c;
            m.m03 = x;
            m.m13 = y;
            m.m23 = z;
            m.m33 = 1f;
            return m;
        }

        /// <summary>
        /// V3.26.5 : la touffe pousse le long de la normale du sol, de pente (<paramref name="slopeX"/>, <paramref name="slopeZ"/>) : le shader lit cette normale dans
        /// la matrice (son axe vertical) et donne à la touffe la lumière du pré. Un sol trop raide compte pour 45 degrés.
        /// </summary>
        private static Matrix4x4 Lean(Matrix4x4 m, float slopeX, float slopeZ)
        {
            double steep = System.Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ), cut = steep > 1 ? 1 / steep : 1;
            double nx = -slopeX * cut, nz = -slopeZ * cut, length = m.m11 / System.Math.Sqrt(nx * nx + nz * nz + 1);
            m.m01 = (float)(nx * length);
            m.m11 = (float)length;
            m.m21 = (float)(nz * length);
            return m;
        }

        /// <summary>
        /// V3.26.5 : touffes et cailloux du pied des murs et du bord des pavés (<see cref="GroundPlan.Spots"/>), dans l'aire de ce décor ; moitié moins là où
        /// l'herbe est allégée. Ajoutés à cette herbe seulement, jamais aux paquets gardés.
        /// </summary>
        internal void AddEdges(IReadOnlyList<GroundSpot> spots, float minX, float minZ, float maxX, float maxZ)
        {
            var byCell = new Dictionary<(int, int, bool), List<Matrix4x4>>();
            for (int i = 0, step = GroundLooks.SpotStep(DeviceQuality.Scene.Grass); i < spots.Count; i += step)
            {
                GroundSpot spot = spots[i];
                float x = (float)spot.X, z = (float)spot.Z;
                if (x < minX || x > maxX || z < minZ || z > maxZ) continue;
                var key = (Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize), spot.Stones);
                if (!byCell.TryGetValue(key, out List<Matrix4x4> items)) byCell[key] = items = new List<Matrix4x4>();
                if (items.Count < Batch) items.Add(YawScale(x, StyleWorld.StandHeight(x, z), z, (float)spot.Yaw, (float)spot.Scale));
            }
            foreach (KeyValuePair<(int, int, bool), List<Matrix4x4>> cell in byCell)
            {
                float cx = (cell.Key.Item1 + 0.5f) * CellSize, cz = (cell.Key.Item2 + 0.5f) * CellSize;
                var center = new Vector3(cx, StyleWorld.StandHeight(cx, cz), cz);
                _cells.Add(new Cell
                {
                    Center = center, Items = cell.Value.ToArray(), Stones = cell.Key.Item3,
                    Bounds = new Bounds(center + Vector3.up * 0.6f, new Vector3(CellSize + 2f, 2.4f + CellSize, CellSize + 2f)),
                });
            }
            if (_stones == null) _stones = Pebbles();
        }

        private Mesh _stones;

        /// <summary>V3.26.5 : six petits cailloux à demi enterrés, sur 28 cm ; y = -1 dans les coordonnées de texture : « EdS/Herbe » les peint en pierre, sans vent.</summary>
        private static Mesh Pebbles()
        {
            const int Stones = 6, Sides = 6, Rings = 3;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            uint seed = 0x2F6E2B1;
            float Next()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (seed >> 8) / 16777216f;
            }
            for (int s = 0; s < Stones; s++)
            {
                float angle = Next() * 2f * Mathf.PI, radius = Mathf.Sqrt(Next()) * 0.28f, size = 0.018f + 0.042f * Next() * Next(), turn = Next() * 6f, flat = 0.5f + 0.3f * Next();
                var at = new Vector3(Mathf.Cos(angle) * radius, -0.004f, Mathf.Sin(angle) * radius);
                int first = vertices.Count;
                for (int r = 0; r <= Rings; r++)
                    for (int k = 0; k < Sides; k++)
                    {
                        float up = r * Mathf.PI / 2f / Rings, round = k * 2f * Mathf.PI / Sides + turn, rough = 0.85f + 0.3f * Next();
                        var n = new Vector3(Mathf.Cos(up) * Mathf.Cos(round) * 1.2f, Mathf.Sin(up) * flat, Mathf.Cos(up) * Mathf.Sin(round));
                        vertices.Add(at + n * (size * (r == Rings ? 1f : rough)));
                        normals.Add(Vector3.Normalize(n));
                        uvs.Add(new Vector2((s + 0.5f) / Stones, -1f));
                    }
                for (int r = 0; r < Rings; r++)
                    for (int k = 0; k < Sides; k++)
                    {
                        int a = first + r * Sides + k, b = first + r * Sides + (k + 1) % Sides;
                        triangles.AddRange(new[] { a, a + Sides, b, b, a + Sides, b + Sides });
                    }
            }
            var mesh = new Mesh { name = "Cailloux" };
            mesh.vertices = vertices.ToArray();
            mesh.normals = normals.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Garde les cases de <paramref name="kept"/> (V3.05, 3e partie : une seule fois ; faux si elles l'étaient déjà).</summary>
        private static bool Remember(string kept, List<Cell> cells)
        {
            for (int i = 0; i < CachedKeys.Length; i++)
                if (CachedKeys[i] == kept) return false;
            CachedKeys[_nextCached] = kept;
            CachedCells[_nextCached] = new List<Cell>(cells);
            _nextCached = (_nextCached + 1) % CachedKeys.Length;
            return true;
        }

        /// <summary>V3.03 (8/n) : relit l'herbe gardée sur le disque (jeu construit), ou false.</summary>
        private static bool TryDisk(string folder, string disk, List<Cell> into)
        {
            // V3.04 : sans Unity (fil de calcul) : dossier et clé pris sur le fil du jeu.
            string path = System.IO.Path.Combine(folder, GrassFile.FileName(disk));
            List<GrassCellData> cells;
            try
            {
                if (!System.IO.File.Exists(path) || !GrassFile.TryRead(System.IO.File.ReadAllBytes(path), disk, out cells)) return false;
                System.IO.File.SetLastWriteTimeUtc(path, System.DateTime.UtcNow);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                return false;
            }
            foreach (GrassCellData data in cells)
            {
                var items = new Matrix4x4[data.Items.Length / 16];
                for (int i = 0; i < items.Length; i++)
                {
                    var m = new Matrix4x4();
                    for (int k = 0; k < 16; k++) m[k] = data.Items[i * 16 + k];
                    items[i] = m;
                }
                into.Add(new Cell
                {
                    Center = new Vector3(data.Center[0], data.Center[1], data.Center[2]), Items = items, Flowers = data.Flowers,
                    Bounds = new Bounds(new Vector3(data.Bounds[0], data.Bounds[1], data.Bounds[2]), new Vector3(data.Bounds[3], data.Bounds[4], data.Bounds[5])),
                });
            }
            return true;
        }

        /// <summary>V3.03 (8/n) : garde l'herbe sur le disque (jeu construit), écrite sur un fil de calcul.</summary>
        private static void SaveToDisk(string kept, List<Cell> cells)
        {
            string folder = GroundCache.DiskFolder;
            if (folder == null) return;
            var data = new List<GrassCellData>(cells.Count);
            foreach (Cell cell in cells)
            {
                var items = new float[cell.Items.Length * 16];
                for (int i = 0; i < cell.Items.Length; i++)
                    for (int k = 0; k < 16; k++) items[i * 16 + k] = cell.Items[i][k];
                data.Add(new GrassCellData
                {
                    Center = new[] { cell.Center.x, cell.Center.y, cell.Center.z }, Flowers = cell.Flowers, Items = items,
                    Bounds = new[] { cell.Bounds.center.x, cell.Bounds.center.y, cell.Bounds.center.z, cell.Bounds.size.x, cell.Bounds.size.y, cell.Bounds.size.z },
                });
            }
            string disk = GroundCache.DiskKeyOf(kept);
            GroundCache.WriteFile(folder, GrassFile.FileName(disk), "herbe-", stream => GrassFile.Write(stream, disk, data), "Herbe");
        }

        /// <summary>
        /// Vallons agrandis : blé d'un ou plusieurs champs, aux places <paramref name="spots"/> (<see cref="TownShapes.CropSpots"/>) : les
        /// touffes de l'herbe, deux fois plus hautes (40 cm à 1 m), couleurs du pied et de l'épi données, moins de vent ; dessiné jusqu'à
        /// 90 m (40 sur téléphone) pour que les champs se voient de loin. Null sans place, sans matériau d'herbe ou sans son shader.
        /// </summary>
        /// <remarks>
        /// V3.29.1 : <paramref name="feet"/> (m, mêmes rangs) : de combien descend le pied de chaque touffe (roseaux dans l'eau) ; null : au sol.
        /// <paramref name="side"/> : côté (m) des cases, une par dessin.
        /// </remarks>
        public static StyleGrass CreateCrop(IReadOnlyList<(double X, double Z, double Yaw, double Scale)> spots, Color root, Color tip, IReadOnlyList<float> feet = null, float side = CellSize)
        {
            Material material = spots == null || spots.Count == 0 ? null : CropMaterial(root, tip);
            if (material == null) return null;
            var crop = new StyleGrass(CropClump(), null, material, CropDistance) { _side = side };   // une seule touffe (pas de fleurs)
            var byCell = new Dictionary<(int, int), List<Matrix4x4>>();
            // V3.05 (essai automatique du 5 décembre 2026 : 9,3 s d'une image pour les champs de l'Envers) : la hauteur du sol sous chaque
            // touffe est prise en parallèle (le relief n'est que lu), puis les matrices sont posées dans l'ordre, comme avant.
            var heights = new float[spots.Count];
            if (spots.Count >= 20000) System.Threading.Tasks.Parallel.For(0, spots.Count, i => heights[i] = StyleWorld.StandHeight((float)spots[i].X, (float)spots[i].Z));
            else for (int i = 0; i < spots.Count; i++) heights[i] = StyleWorld.StandHeight((float)spots[i].X, (float)spots[i].Z);   // petit champ : sur le fil du jeu
            for (int i = 0; feet != null && i < spots.Count; i++) heights[i] += feet[i];
            for (int i = 0; i < spots.Count; i++)
            {
                (double x, double z, double yaw, double scale) = spots[i];
                var key = (Mathf.FloorToInt((float)x / side), Mathf.FloorToInt((float)z / side));
                if (!byCell.TryGetValue(key, out List<Matrix4x4> items)) byCell[key] = items = new List<Matrix4x4>();
                items.Add(Matrix4x4.TRS(new Vector3((float)x, heights[i], (float)z), Quaternion.Euler(0f, (float)yaw, 0f), Vector3.one * (float)(2.0 * scale)));
            }
            foreach (KeyValuePair<(int, int), List<Matrix4x4>> cell in byCell)
            {
                // V2.24 : la case suit le relief affiché (sa boîte s'allonge d'une case de pente).
                float cx = (cell.Key.Item1 + 0.5f) * side, cz = (cell.Key.Item2 + 0.5f) * side;
                var center = new Vector3(cx, StyleWorld.StandHeight(cx, cz), cz);
                for (int start = 0; start < cell.Value.Count; start += Batch)
                {
                    int count = Mathf.Min(Batch, cell.Value.Count - start);
                    crop._cells.Add(new Cell
                    {
                        Center = center, Items = cell.Value.GetRange(start, count).ToArray(), Flowers = false,
                        Bounds = new Bounds(center + Vector3.up * 1.2f, new Vector3(side + 2f, 3f + side, side + 2f)),
                    });
                }
            }
            return crop;
        }

        /// <summary>Distance (m) où le blé des champs est dessiné.</summary>
        internal static float CropDistance => Application.isMobilePlatform ? 40f : 90f * DeviceQuality.Scene.GrassDistance;   // V2.63 : plus court sur PC modeste

        /// <summary>La touffe de blé (la même pour tous les champs, et pour celui de l'incendie : <see cref="FieldWheat"/>).</summary>
        internal static Mesh CropClump() => Clump(Application.isMobilePlatform ? 6 : 9, 0);

        /// <summary>Matériau du blé (herbe du catalogue, couleurs du pied et de l'épi, peu de vent) ; null sans matériau d'herbe ou sans son shader.</summary>
        internal static Material CropMaterial(Color root, Color tip)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || catalog.Grass == null || catalog.Grass.shader == null || !catalog.Grass.shader.isSupported) return null;
            var material = new Material(catalog.Grass) { enableInstancing = true };
            float distance = CropDistance;
            material.SetFloat("_FadeEnd", distance);
            material.SetFloat("_FadeStart", distance * 0.8f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", root);
            if (material.HasProperty("_TipColor")) material.SetColor("_TipColor", tip);
            if (material.HasProperty("_DryColor")) material.SetColor("_DryColor", Color.Lerp(tip, root, 0.3f));
            if (material.HasProperty("_Dryness")) material.SetFloat("_Dryness", 0.2f);
            if (material.HasProperty("_DryPatches")) material.SetFloat("_DryPatches", 0.1f);
            if (material.HasProperty("_Wind")) material.SetFloat("_Wind", 0.35f);
            return material;
        }

        // Rendu de la météo (21 décembre 2026) : touffes qui restent dans les paquets que le champ de l'incendie recouvre (FieldMask), par rang de
        // paquet ; les paquets eux-mêmes, partagés d'une visite à l'autre, ne sont jamais modifiés.
        private readonly Dictionary<int, Matrix4x4[]> _kept = new Dictionary<int, Matrix4x4[]>();
        private int _maskSeen;

        private void Mask()
        {
            _maskSeen = FieldMask.Version;
            _kept.Clear();
            if (!FieldMask.Any) return;
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell cell = _cells[i];
                if (!FieldMask.Touches(cell.Center.x, cell.Center.z, _side * 0.5f + 0.5f)) continue;
                var kept = new List<Matrix4x4>();
                foreach (Matrix4x4 m in cell.Items)
                    if (!FieldMask.Hides(m.m03, m.m23)) kept.Add(m);
                if (kept.Count < cell.Items.Length) _kept[i] = kept.ToArray();
            }
        }

        /// <summary>Dessine les cases proches de <paramref name="camera"/> (à appeler à chaque image).</summary>
        public void Draw(Vector3 camera)
        {
            if (_maskSeen != FieldMask.Version) Mask();
            float max = (_distance + _side) * (_distance + _side);
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell cell = _cells[i];
                float dx = cell.Center.x - camera.x, dz = cell.Center.z - camera.z;
                if (dx * dx + dz * dz > max) continue;
                Matrix4x4[] items = _kept.Count > 0 && _kept.TryGetValue(i, out Matrix4x4[] kept) ? kept : cell.Items;
                if (items.Length == 0) continue;
                var parameters = new RenderParams(_material) { worldBounds = cell.Bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                if (cell.Stones) Graphics.RenderMeshInstanced(parameters, _stones, 0, items);
                else Graphics.RenderMeshInstanced(parameters, cell.Flowers ? _flowers : _mesh, 0, items);
            }
        }

        public void Destroy()
        {
            Object.Destroy(_mesh);
            if (_flowers != null) Object.Destroy(_flowers);
            if (_stones != null) Object.Destroy(_stones);
            Object.Destroy(_material);
        }

        /// <summary>
        /// Touffe de <paramref name="blades"/> brins (20 à 55 cm, courbés, effilés jusqu'à la pointe), sur un disque de 15 cm, et
        /// <paramref name="flowers"/> tiges fleuries (essai réaliste 5) ; coordonnées de texture : x le brin, y la hauteur sur le brin (le
        /// shader en tire couleurs et vent), y = 2 pour les têtes de fleurs. Toujours la même touffe.
        /// </summary>
        private static Mesh Clump(int blades, int flowers)
        {
            const int Segments = 4;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            uint seed = 0x9E3779B9 + (uint)flowers;
            float Next()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (seed >> 8) / 16777216f;
            }
            for (int b = 0; b < blades + flowers; b++)
            {
                bool flower = b >= blades;
                float angle = Next() * 2f * Mathf.PI, radius = Mathf.Sqrt(Next()) * 0.15f;
                var root = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                float facing = Next() * 2f * Mathf.PI;
                var side = new Vector3(Mathf.Cos(facing), 0f, Mathf.Sin(facing));
                var forward = new Vector3(-side.z, 0f, side.x);
                // Brins plus fins et plus variés (essai réaliste 5) ; tiges de fleurs plus droites, plus fines, un peu plus hautes.
                float height = flower ? 0.3f + 0.2f * Next() : 0.2f + 0.35f * Next() * Next() + 0.1f * Next();
                float width = flower ? 0.006f : 0.009f + 0.01f * Next(), lean = flower ? 0.03f + 0.05f * Next() : 0.08f + 0.22f * Next();
                float u = (b + 0.5f) / (blades + flowers);
                int first = vertices.Count;
                Vector3 tip = root;
                for (int i = 0; i <= Segments; i++)
                {
                    float t = i / (float)Segments;
                    // Le brin se courbe vers l'avant en montant, et s'effile.
                    Vector3 spine = root + Vector3.up * (height * t) + forward * (lean * t * t * height);
                    float w = width * (1f - t * 0.9f);
                    var normal = Vector3.Normalize(forward * -1f + Vector3.up * (0.4f + t));
                    if (i < Segments)
                    {
                        vertices.Add(spine - side * w);
                        vertices.Add(spine + side * w);
                        normals.Add(normal);
                        normals.Add(normal);
                        uvs.Add(new Vector2(u, t));
                        uvs.Add(new Vector2(u, t));
                    }
                    else
                    {
                        vertices.Add(spine);
                        normals.Add(normal);
                        uvs.Add(new Vector2(u, 1f));
                        tip = spine;
                    }
                }
                for (int i = 0; i < Segments - 1; i++)
                {
                    int a = first + 2 * i;
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
                int last = first + 2 * (Segments - 1);
                triangles.AddRange(new[] { last, last + 2, last + 1 });
                if (!flower) continue;
                // Tête de fleur : deux petits carrés croisés au bout de la tige, à plat vers le ciel (uv.y = 2 : couleur de fleur).
                float size = 0.022f + 0.012f * Next();
                foreach (Vector3 axis in new[] { side, forward })
                {
                    Vector3 other = Vector3.Cross(axis, Vector3.up);
                    int k = vertices.Count;
                    vertices.Add(tip - axis * size + Vector3.up * 0.005f);
                    vertices.Add(tip + other * size * 0.45f + Vector3.up * 0.012f);
                    vertices.Add(tip + axis * size + Vector3.up * 0.005f);
                    vertices.Add(tip - other * size * 0.45f + Vector3.up * 0.012f);
                    for (int n = 0; n < 4; n++)
                    {
                        normals.Add(Vector3.up);
                        uvs.Add(new Vector2(u, 2f));
                    }
                    triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }
            var mesh = new Mesh { name = flowers > 0 ? "Touffe fleurie" : "Touffe d'herbe" };
            mesh.vertices = vertices.ToArray();
            mesh.normals = normals.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            return mesh;
        }
    }
}
