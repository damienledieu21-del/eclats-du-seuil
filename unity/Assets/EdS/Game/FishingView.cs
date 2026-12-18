using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23 (pêche à l'écran) : la canne dans la main du héros, la ligne, le bouchon qui flotte puis plonge quand ça mord, le poisson qui sort de
    /// l'eau après une prise ; les trous de pêche sur la glace du lac (l'hiver) et la table du juge du concours du lac. Affichage seulement :
    /// la pêche est réglée par le monde (<see cref="AdventureSession.LineState"/>) ; positions et mouvements par des règles pures testées
    /// (<see cref="FishingLook"/>). Formes simples (aucun modèle) : liste des modèles utiles dans la PR du V3.23.
    /// </summary>
    public sealed class FishingView
    {
        private static readonly Color Cork = new Color(0.62f, 0.45f, 0.28f), Blank = new Color(0.16f, 0.12f, 0.08f), Reel = new Color(0.55f, 0.56f, 0.58f),
            Red = new Color(0.82f, 0.12f, 0.1f), White = new Color(0.95f, 0.94f, 0.9f), Thread = new Color(0.86f, 0.86f, 0.8f), Ice = new Color(0.08f, 0.13f, 0.18f),
            Wood = new Color(0.45f, 0.32f, 0.2f), Cloth = new Color(0.2f, 0.38f, 0.62f), Scale = new Color(0.62f, 0.66f, 0.6f);

        private readonly GameObject _root;
        private GameObject _rod, _bobber, _fish, _table;
        private Transform _tip;
        private LineRenderer _line;
        private readonly Vector3[] _points = new Vector3[14];
        private bool _holesMade;
        private GameObject _holes;
        private Vector3 _water;
        private bool _cast;
        private float _castTime, _now, _catchTime = -10f;
        private long _seenCatch = -1;

        public FishingView()
        {
            _root = new GameObject("Pêche (V3.23)");
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>
        /// Une image : <paramref name="player"/> est le corps du héros (sa place et son orientation) ; la canne n'est montrée que ligne à l'eau
        /// ou juste après une prise.
        /// </summary>
        public void Sync(AdventureSession a, Transform player, float deltaTime)
        {
            if (a == null || _root == null) return;
            _now += deltaTime;
            Decor(a);
            FishingLineState state = a.LineState;
            if (a.LastCatchTick != _seenCatch)
            {
                bool fresh = _seenCatch >= 0 || a.LastCatchTick >= 0 && a.World.Zone.WorldTick - a.LastCatchTick < 20;
                _seenCatch = a.LastCatchTick;
                if (fresh && a.LastCatchTick >= 0) _catchTime = _now;
            }
            float sinceCatch = _now - _catchTime;
            bool catching = sinceCatch < (float)FishingLook.CatchSeconds && _cast;
            if (player == null || (state == FishingLineState.None && !catching) || a.InScene)
            {
                Show(false);
                _cast = false;
                return;
            }
            Build();
            Show(true);
            Vector3 hand = player.position + player.right * 0.32f + player.forward * 0.25f + Vector3.up * 1.05f;
            if (state != FishingLineState.None && !_cast)
            {
                // Le lancer : le bouchon part devant le héros, sur l'eau (ou dans le trou de la glace, au poste).
                _cast = true;
                _castTime = _now;
                Vector3 f = player.forward;
                var spot = a.LineSpot;
                (double x, double z) = FishingLook.BobberPoint(player.position.x, player.position.z, f.x, f.z);
                float ground = StyleWorld.StandHeight((float)x, (float)z);
                bool ice = spot != null && a.World.CastSpot != null && a.World.CastSpot.Passage != null;
                if (ice)
                {
                    // Pêche sous la glace : la ligne descend dans le trou, au pied du héros.
                    x = spot.Value.X.Raw / 10000.0 + f.x * 0.9;
                    z = spot.Value.Z.Raw / 10000.0 + f.z * 0.9;
                    ground = StyleWorld.StandHeight((float)x, (float)z) - 0.02f;
                }
                else ground = Mathf.Min(ground, StyleWorld.StandHeight(player.position.x, player.position.z)) + (float)StyleRules.WaterLevel;
                _water = new Vector3((float)x, ground, (float)z);
            }
            double k = FishingLook.CastProgress(_now - _castTime);
            float pitch = (float)FishingLook.RodPitch(state, k, _now, catching ? sinceCatch : double.PositiveInfinity);
            _rod.transform.position = hand;
            Vector3 toward = _water - hand;
            toward.y = 0f;
            if (toward.sqrMagnitude < 0.01f) toward = player.forward;
            _rod.transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up) * Quaternion.Euler(-pitch, 0f, 0f);
            Vector3 tip = _tip.position;
            Vector3 bob = catching ? Vector3.Lerp(_water, hand, Mathf.Clamp01(sinceCatch / (float)FishingLook.CatchSeconds))
                : k < 1 ? Vector3.Lerp(tip, _water, (float)k) + Vector3.up * (float)FishingLook.ArcHeight(k)
                : _water + Vector3.up * (float)FishingLook.BobberDrop(state, _now);
            _bobber.transform.position = bob;
            _fish.SetActive(catching);
            if (catching)
            {
                float lift = Mathf.Sin(Mathf.Clamp01(sinceCatch / (float)FishingLook.CatchSeconds) * Mathf.PI) * 1.2f;
                _fish.transform.position = bob + Vector3.down * 0.18f + Vector3.up * lift;
                _fish.transform.rotation = Quaternion.Euler(0f, _now * 240f, 70f + 20f * Mathf.Sin(_now * 25f));
            }
            else if (state == FishingLineState.None) _cast = false;
            float sag = (float)FishingLook.LineSag(state, k);
            for (int i = 0; i < _points.Length; i++)
            {
                float u = i / (float)(_points.Length - 1);
                _points[i] = Vector3.Lerp(tip, bob, u) + Vector3.up * (float)FishingLook.LineDrop(u, sag);
            }
            _line.SetPositions(_points);
        }

        private long _openDay = -1;
        private object _openWorld;
        private bool _iceOpen;

        /// <summary>Les trous de pêche sur la glace (seulement passage ouvert) et la table du juge du concours (toujours là).</summary>
        private void Decor(AdventureSession a)
        {
            var book = a.World.FishingBook;
            if (book == null || !a.World.InStoryZone)
            {
                if (_holes != null) _holes.SetActive(false);
                if (_table != null) _table.SetActive(false);
                return;
            }
            if (!_holesMade)
            {
                _holesMade = true;
                _holes = new GameObject("Trous dans la glace");
                _holes.transform.SetParent(_root.transform, false);
                foreach (var spot in book.Spots)
                {
                    if (spot.Passage == null) continue;
                    // V3.23.14 (essai du 17 décembre 2026 : aucun trou visible) : posé sur la nappe de glace (WinterLook.IceHoleLift), pas dessous.
                    Vector3 at = StyleWorld.OnGround(new Vector3(spot.Position.X.Raw / 10000f, (float)WinterLook.IceHoleLift, spot.Position.Z.Raw / 10000f));
                    Part(PrimitiveType.Cylinder, "Trou", Ice, _holes.transform, new Vector3(0.7f, 0.01f, 0.7f), at + new Vector3(0.9f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, "Bord de neige", White, _holes.transform, new Vector3(0.95f, 0.008f, 0.95f), at + new Vector3(0.9f, -0.004f, 0f));
                    Part(PrimitiveType.Cube, "Seau", Wood, _holes.transform, new Vector3(0.3f, 0.35f, 0.3f), at + new Vector3(-0.6f, 0.17f, 0.5f));
                    Part(PrimitiveType.Cube, "Tabouret", Wood, _holes.transform, new Vector3(0.35f, 0.4f, 0.35f), at + new Vector3(0.1f, 0.2f, -0.7f));
                }
                if (book.Contest != null)
                {
                    _table = new GameObject("Table du juge du concours");
                    _table.transform.SetParent(_root.transform, false);
                    Vector3 at = StyleWorld.OnGround(new Vector3(book.Contest.Judge.X.Raw / 10000f, 0f, book.Contest.Judge.Z.Raw / 10000f));
                    Transform t = _table.transform;
                    Part(PrimitiveType.Cube, "Plateau", Wood, t, new Vector3(1.6f, 0.06f, 0.8f), at + new Vector3(0f, 0.78f, 0f));
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Cube, "Pied", Wood, t, new Vector3(0.07f, 0.76f, 0.07f), at + new Vector3(i % 2 == 0 ? -0.72f : 0.72f, 0.38f, i < 2 ? -0.32f : 0.32f));
                    Part(PrimitiveType.Cylinder, "Mât", Wood, t, new Vector3(0.06f, 1.3f, 0.06f), at + new Vector3(-0.85f, 1.3f, 0f));
                    Part(PrimitiveType.Cube, "Fanion", Cloth, t, new Vector3(0.02f, 0.45f, 0.7f), at + new Vector3(-0.85f, 2.3f, 0.36f));
                    Part(PrimitiveType.Cube, "Balance", Reel, t, new Vector3(0.3f, 0.12f, 0.2f), at + new Vector3(0.4f, 0.87f, 0f));
                    Part(PrimitiveType.Cube, "Registre", White, t, new Vector3(0.3f, 0.03f, 0.22f), at + new Vector3(-0.2f, 0.83f, 0.1f));
                }
            }
            // Relecture indépendante de la PR #369 : l'ouverture de la glace (passages saisonniers) relue toutes les 1 200 ticks (une minute), avec une
            // boucle indexée (pas d'énumérateur d'interface à chaque image).
            long day = a.World.Zone.WorldTick / 1200;   // une minute de jeu : la saison ne change pas plus vite
            if (day != _openDay || !ReferenceEquals(a.World, _openWorld))
            {
                if (!ReferenceEquals(a.World, _openWorld)) BuildIceSheet(a);   // V3.23.14 : relief de la session du moment
                _openDay = day;
                _openWorld = a.World;
                _iceOpen = false;
                for (int i = 0; i < book.Spots.Count; i++)
                    if (book.Spots[i].Passage != null && a.World.SpotOpen(book.Spots[i])) _iceOpen = true;
            }
            bool open = _iceOpen;
            // Revue Codex de la PR #369 : l'état affiché est celui de l'objet (créé actif, désactivé hors de la zone), pas un cache à part.
            if (_holes != null && _holes.activeSelf != open)
            {
                _holes.SetActive(open);
            }
            if (_sheet != null && _sheet.activeSelf != open) _sheet.SetActive(open);
            if (_table != null) _table.SetActive(true);
        }

        private GameObject _sheet;
        private Mesh _sheetMesh;

        /// <summary>
        /// V3.23.14 (essai du 17 décembre 2026, sauvegarde « glace » : le héros se tenait sur une eau liquide qui ondulait) : la nappe de glace
        /// opaque sur chaque bande praticable du lac (<see cref="AdventureSession.IceStrips"/>), mailles de 2 m qui suivent le sol affiché, à
        /// <see cref="WinterLook.IceSheetLift"/> au-dessus de lui : là où le héros marche. Elle ne dépend pas du gel de l'eau par son matériau ;
        /// montrée seulement quand la glace est praticable (comme les trous). Un seul maillage, refait à chaque nouvelle session.
        /// </summary>
        private void BuildIceSheet(AdventureSession a)
        {
            var strips = a.IceStrips();
            if (strips.Count == 0) return;
            if (_sheet == null)
            {
                _sheet = new GameObject("Glace du lac (V3.23.14)");
                _sheet.transform.SetParent(_root.transform, false);
                _sheetMesh = new Mesh { name = "Nappe de glace" };
                _sheet.AddComponent<MeshFilter>().sharedMesh = _sheetMesh;
                MeshRenderer r = _sheet.AddComponent<MeshRenderer>();
                r.sharedMaterial = ArenaView.MakeMaterial(new Color((float)WinterLook.IceSheetR, (float)WinterLook.IceSheetG, (float)WinterLook.IceSheetB));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            float lift = (float)WinterLook.IceSheetLift;
            foreach (var strip in strips)
                foreach (var c in WinterLook.IceSheetCells(strip))
                {
                    if (vertices.Count + 4 > 65000) break;   // un maillage à indices de 16 bits
                    int k = vertices.Count;
                    vertices.Add(StyleWorld.OnGround(new Vector3((float)c.X0, lift, (float)c.Z0)));
                    vertices.Add(StyleWorld.OnGround(new Vector3((float)c.X0, lift, (float)c.Z1)));
                    vertices.Add(StyleWorld.OnGround(new Vector3((float)c.X1, lift, (float)c.Z1)));
                    vertices.Add(StyleWorld.OnGround(new Vector3((float)c.X1, lift, (float)c.Z0)));
                    triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });   // face vers le haut
                }
            _sheetMesh.Clear();
            _sheetMesh.vertices = vertices.ToArray();
            _sheetMesh.triangles = triangles.ToArray();
            _sheetMesh.RecalculateNormals();
            _sheetMesh.RecalculateBounds();
            _sheet.SetActive(false);   // montrée par Decor si la glace est praticable
        }

        private void Build()
        {
            if (_rod != null) return;
            _rod = new GameObject("Canne à pêche");
            _rod.transform.SetParent(_root.transform, false);
            // La canne pointe le long de son axe avant (z) : poignée de liège, scion sombre qui s'affine, moulinet.
            float l = (float)FishingLook.RodLength;
            Transform handle = Part(PrimitiveType.Cylinder, "Poignée", Cork, _rod.transform, new Vector3(0.035f, 0.18f, 0.035f), new Vector3(0f, 0f, 0.05f));
            handle.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Transform blank = Part(PrimitiveType.Cylinder, "Scion", Blank, _rod.transform, new Vector3(0.018f, l * 0.45f, 0.018f), new Vector3(0f, 0f, 0.2f + l * 0.45f));
            blank.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Transform top = Part(PrimitiveType.Cylinder, "Pointe", Blank, _rod.transform, new Vector3(0.009f, l * 0.1f, 0.009f), new Vector3(0f, 0f, 0.2f + l * 0.95f));
            top.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(PrimitiveType.Cylinder, "Moulinet", Reel, _rod.transform, new Vector3(0.07f, 0.025f, 0.07f), new Vector3(0f, -0.05f, 0.2f)).localRotation = Quaternion.Euler(0f, 0f, 90f);
            _tip = new GameObject("Bout de la canne").transform;
            _tip.SetParent(_rod.transform, false);
            _tip.localPosition = new Vector3(0f, 0f, 0.2f + l * 1.05f);
            _bobber = new GameObject("Bouchon");
            _bobber.transform.SetParent(_root.transform, false);
            Part(PrimitiveType.Sphere, "Haut rouge", Red, _bobber.transform, new Vector3(0.07f, 0.06f, 0.07f), new Vector3(0f, 0.025f, 0f));
            Part(PrimitiveType.Sphere, "Bas blanc", White, _bobber.transform, new Vector3(0.065f, 0.05f, 0.065f), new Vector3(0f, -0.01f, 0f));
            Part(PrimitiveType.Cylinder, "Antenne", Red, _bobber.transform, new Vector3(0.008f, 0.04f, 0.008f), new Vector3(0f, 0.09f, 0f));
            _fish = new GameObject("Prise");
            _fish.transform.SetParent(_root.transform, false);
            Part(PrimitiveType.Sphere, "Corps", Scale, _fish.transform, new Vector3(0.1f, 0.09f, 0.32f), Vector3.zero);
            Transform tail = Part(PrimitiveType.Cube, "Queue", Scale, _fish.transform, new Vector3(0.01f, 0.1f, 0.08f), new Vector3(0f, 0f, -0.19f));
            tail.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _fish.SetActive(false);
            var line = new GameObject("Ligne");
            line.transform.SetParent(_root.transform, false);
            _line = line.AddComponent<LineRenderer>();
            _line.positionCount = _points.Length;
            _line.widthMultiplier = 0.006f;
            _line.useWorldSpace = true;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.sharedMaterial = ArenaView.MakeMaterial(Thread);
        }

        private void Show(bool shown)
        {
            if (_rod == null) return;
            if (_rod.activeSelf != shown) _rod.SetActive(shown);
            if (_bobber.activeSelf != shown) _bobber.SetActive(shown);
            if (_line.gameObject.activeSelf != shown) _line.gameObject.SetActive(shown);
            if (!shown && _fish.activeSelf) _fish.SetActive(false);
        }

        private static Transform Part(PrimitiveType shape, string name, Color color, Transform parent, Vector3 scale, Vector3 position)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer r = piece.GetComponent<Renderer>();
            r.sharedMaterial = ArenaView.MakeMaterial(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.transform.SetParent(parent, false);
            piece.transform.localScale = scale;
            piece.transform.localPosition = position;
            return piece.transform;
        }
    }
}
