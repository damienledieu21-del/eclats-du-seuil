using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Lieux reconstruits, sous-lot V2.43.3 : le décor des chantiers suit l'état de chaque lieu (<see cref="RebuildDecor"/>,
    /// <see cref="AdventureSession.RebuildSpots"/>) : échafaudage fait par le code, tas de bois, chariot, éclats et outils pendant le
    /// chantier ; chariot chargé, caisse et tonneau une fois reconstruit. L'état est relu deux fois par seconde ; le décor est refait quand
    /// il change (un palier fini, un lieu reconstruit). Affichage seulement, sans collision.
    /// </summary>
    public sealed partial class SpaceView
    {
        private GameObject _rebuildRoot;
        private readonly List<Occluder> _rebuildOccluders = new List<Occluder>();   // revue Codex de la PR #225 : rendus à chaque refonte
        private readonly Dictionary<string, List<GameObject>> _obstacleParts = new Dictionary<string, List<GameObject>>();
        private Material _scaffoldWood, _scaffoldPlank;   // relecture indépendante de la PR #225 : une fois par vue, rendus avec elle
        private string _rebuildKey;
        private float _rebuildPoll;

        /// <summary>Marge (m) autour de la fenêtre dans laquelle le décor des chantiers est posé.</summary>
        private const float RebuildMargin = 40f;

        public void Rebuilds(AdventureSession adventure, float deltaTime)
        {
            if (adventure == null || _root == null || _indoor) return;   // relecture de la PR #225 : jamais en intérieur
            _rebuildPoll -= deltaTime;
            if (_rebuildPoll > 0f && _rebuildKey != null) return;
            _rebuildPoll = 0.5f;
            string key = adventure.RebuildDecorKey;
            if (key == _rebuildKey && _rebuildRoot != null) return;
            _rebuildKey = key;
            foreach (Occluder o in _rebuildOccluders) { ReleaseFade(o); _occluders.Remove(o); }
            _rebuildOccluders.Clear();
            if (_rebuildRoot != null) Object.Destroy(_rebuildRoot);
            _rebuildRoot = new GameObject("Chantiers");
            _rebuildRoot.transform.SetParent(_root.transform, false);
            var placed = new HashSet<string>();
            if (key.Length > 0) PlaceRebuilds(adventure, placed);
            // 20 novembre 2026 : l'obstacle que le grand décor d'un lieu remplace (la tour de signal) n'est plus dessiné, mais seulement si la
            // pièce qui le remplace a bien été posée (revue Codex de la PR #225 : sans catalogue ni modèle, l'original reste).
            var covered = new HashSet<string>();
            foreach ((string obstacle, string piece) in adventure.RebuildCovers())
                if (placed.Contains(piece)) covered.Add(obstacle);
            foreach (KeyValuePair<string, List<GameObject>> o in _obstacleParts)
                foreach (GameObject g in o.Value)
                    if (g != null) g.SetActive(!covered.Contains(o.Key));
        }

        /// <summary>Pose le décor des chantiers proche de la fenêtre ; <paramref name="placed"/> reçoit les pièces posées par un modèle.</summary>
        private void PlaceRebuilds(AdventureSession adventure, HashSet<string> placed)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            float minX = Raw(_space.Min.X.Raw) - RebuildMargin, maxX = Raw(_space.Max.X.Raw) + RebuildMargin;
            float minZ = Raw(_space.Min.Z.Raw) - RebuildMargin, maxZ = Raw(_space.Max.Z.Raw) + RebuildMargin;
            foreach (DecorSpot spot in adventure.RebuildSpots())
            {
                float x = (float)spot.X, z = (float)spot.Z;
                if (x < minX || x > maxX || z < minZ || z > maxZ) continue;
                if (spot.Piece.StartsWith(RebuildDecor.RuinPrefix, System.StringComparison.Ordinal)) { RuinAt(spot); continue; }
                GameObject prefab = catalog != null ? catalog.OwnDecorPiece(spot.Piece) : null;
                if (prefab == null && spot.Piece == RebuildDecor.Scaffold) { ScaffoldAt(x, z, (float)spot.Yaw); continue; }   // sans le modèle : fait par le code
                if (prefab == null) continue;   // modèle absent du catalogue : rien
                var holder = new GameObject(prefab.name + " (chantier)");
                holder.transform.SetParent(_rebuildRoot.transform, false);
                holder.transform.position = new Vector3(x, PieceGround(spot), z);
                holder.transform.rotation = Quaternion.Euler(0f, (float)spot.Yaw, 0f);
                GameObject model = Object.Instantiate(prefab, holder.transform, false);
                foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                placed.Add(spot.Piece);
                // Revue Codex de la PR #225 : les grands modèles (pont, tour, dortoir) s'effacent quand ils cachent le joueur, comme les bâtiments.
                if (RebuildDecor.Occludes(spot.Piece))
                {
                    int before = _occluders.Count;
                    AddModelOccluders(model);
                    for (int i = before; i < _occluders.Count; i++) _rebuildOccluders.Add(_occluders[i]);
                }
            }
        }

        /// <summary>
        /// Sol d'une pièce : au plus bas sous son pied (les petites pièces, comme le décor de l'atelier) ; un pont repose sur ses deux rives
        /// (le plus haut des deux bouts, pas le fond du ravin) ; un grand bâtiment sur le sol sous son centre.
        /// </summary>
        private static float PieceGround(DecorSpot spot)
        {
            float x = (float)spot.X, z = (float)spot.Z;
            if (!RebuildDecor.Models.TryGetValue(spot.Piece, out (double W, double D) size) || size.W < 6.0) return Ground(x, z, (float)RebuildDecor.Radius(spot.Piece));
            if (spot.Piece.StartsWith("pont_", System.StringComparison.Ordinal))
            {
                float a = (float)spot.Yaw * Mathf.Deg2Rad, half = (float)size.W / 2f, dx = Mathf.Cos(a) * half, dz = -Mathf.Sin(a) * half;
                return Mathf.Max(StyleWorld.StandHeight(x + dx, z + dz), StyleWorld.StandHeight(x - dx, z - dz));
            }
            return StyleWorld.StandHeight(x, z);
        }

        /// <summary>
        /// Échafaudage fait par le code (provisoire, faute de modèle) : quatre perches de 5 m, deux planchers à 1,8 m et 3,6 m, une
        /// échelle de deux montants, en bois brut ; 4 × 2 m au sol.
        /// </summary>
        private void ScaffoldAt(float x, float z, float yaw)
        {
            var holder = new GameObject("Échafaudage (chantier)");
            holder.transform.SetParent(_rebuildRoot.transform, false);
            holder.transform.position = new Vector3(x, Ground(x, z, 2.2f), z);
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (_scaffoldWood == null) _scaffoldWood = ArenaView.MakeMaterial(new Color(0.52f, 0.38f, 0.24f));
            if (_scaffoldPlank == null) _scaffoldPlank = ArenaView.MakeMaterial(new Color(0.62f, 0.48f, 0.31f));
            Material wood = _scaffoldWood, plank = _scaffoldPlank;
            var parts = new List<(Vector3 Center, Vector3 Size, Material Mat)>();
            foreach (float px in new[] { -2f, 2f })
                foreach (float pz in new[] { -1f, 1f })
                    parts.Add((new Vector3(px, 2.5f, pz), new Vector3(0.12f, 5f, 0.12f), wood));
            foreach (float h in new[] { 1.8f, 3.6f }) parts.Add((new Vector3(0f, h, 0f), new Vector3(4.2f, 0.08f, 2.1f), plank));
            foreach (float px in new[] { 2.3f, 2.7f }) parts.Add((new Vector3(px, 1.8f, -1.1f), new Vector3(0.07f, 3.6f, 0.07f), wood));
            for (float h = 0.4f; h < 3.6f; h += 0.45f) parts.Add((new Vector3(2.5f, h, -1.1f), new Vector3(0.45f, 0.05f, 0.05f), wood));
            foreach ((Vector3 center, Vector3 size, Material mat) in parts)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(holder.transform, false);
                p.transform.localPosition = center;
                p.transform.localScale = size;
                p.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        /// <summary>
        /// V2.96 (décision de Damien du 3 décembre 2026, défaut 27) : une pièce des ruines devant une porte fermée
        /// (<see cref="RebuildDecor.DoorRuins"/>) : le modèle de l'atelier (piliers, mur des ruines ; V2.97 : des rochers pour les gravats) ramené à sa hauteur et à sa longueur, ou un
        /// bloc de pierre fait par le code sans lui. Affichage seulement, sans collision.
        /// </summary>
        private void RuinAt(DecorSpot spot)
        {
            float x = (float)spot.X, z = (float)spot.Z, height = (float)RebuildDecor.RuinHeight(spot.Piece), length = (float)RebuildDecor.RuinLength(spot.Piece);
            var holder = new GameObject(spot.Piece + " (ruine)");
            holder.transform.SetParent(_rebuildRoot.transform, false);
            holder.transform.position = new Vector3(x, 0f, z);
            holder.transform.rotation = Quaternion.Euler(0f, (float)spot.Yaw, 0f);
            float ground = Ground(x, z, length / 2f);
            StyleCatalog catalog = StyleCatalog.Loaded;
            string name = spot.Piece.Substring(RebuildDecor.RuinPrefix.Length);
            if (spot.Piece == RebuildDecor.RuinRubble)
            {
                // V2.97 (Damien, 3 décembre 2026 : « remplace le ») : quelques rochers du décor ; sans eux, le tas d'éclats de la carrière.
                if (RubbleRocks(holder.transform, x, z)) return;
                name = RebuildDecor.Chips;
            }
            BuildingLook own = catalog != null ? catalog.OwnBuilding(name) : null;
            GameObject source = own != null && own.Model != null ? own.Model : catalog != null ? catalog.OwnDecorPiece(name) : null;
            if (source != null)
            {
                GameObject model = Object.Instantiate(source, holder.transform, false);
                foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                if (StyleLook.VisibleBounds(model, out Bounds b) && b.size.y > 0.01f)
                {
                    float k = height / b.size.y, wide = Mathf.Max(b.size.x, b.size.z) * k;
                    if (wide > length) k *= length / wide;
                    model.transform.localScale *= k;
                }
                RuinLook(model);
                StyleLook.Ground(model, ground);
                return;
            }
            if (_ruinStone == null) _ruinStone = ArenaView.MakeMaterial(new Color(0.48f, 0.46f, 0.42f));
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(block.GetComponent<Collider>());
            block.transform.SetParent(holder.transform, false);
            block.transform.localScale = new Vector3(length, height, spot.Piece == RebuildDecor.RuinWall ? 0.6f : length);
            block.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            block.GetComponent<Renderer>().sharedMaterial = _ruinStone;
            holder.transform.position = new Vector3(x, ground, z);
        }

        /// <summary>
        /// V2.97 : les gravats d'une ruine : les rochers de <see cref="RebuildDecor.RubbleRocks"/>, du décor de l'essai de style (comme les
        /// éboulements), chacun posé sur le sol affiché ; faux s'il n'y en a aucun (pas de rochers dans le décor chargé).
        /// </summary>
        private bool RubbleRocks(Transform holder, float x, float z)
        {
            int placed = 0;
            string at0 = "gravats/" + Mathf.RoundToInt(x * 10f).ToString(System.Globalization.CultureInfo.InvariantCulture) + "/"
                + Mathf.RoundToInt(z * 10f).ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < RebuildDecor.RubbleRocks.Count; i++)
            {
                (double side, double outward, double size) = RebuildDecor.RubbleRocks[i];
                Vector3 at = new Vector3(x, 0f, z) + holder.right * (float)side + holder.forward * (float)outward;
                at.y = Ground(at.x, at.z, (float)size / 2f);
                string id = at0 + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                GameObject rock = StyleLook.Decor(holder, StyleSlot.Rock, id, at, 0f, (float)size * (0.9f + 0.002f * StyleRules.Variant(id + "/taille", 100)));
                if (rock == null) continue;
                RuinLook(rock);   // essai du 3 décembre (11 h 11) : les rochers du décor, clairs, paraissaient blancs à côté des piliers
                placed++;
            }
            return placed > 0;
        }

        private Material _ruinStone;   // V2.96 : pierre des ruines faites par le code, rendue avec la vue

        /// <summary>
        /// V2.96 (essai automatique du 3 décembre 2026, captures du moulin à foulon et du relais du pont) : les pierres de l'atelier, claires,
        /// paraissaient blanches au soleil (le tas d'éclats de la carrière : un disque blanc dans le pré). Les ruines prennent une copie
        /// assombrie de leurs matériaux (<see cref="RuinTint"/>), une par matériau, partagée et rendue avec la vue.
        /// </summary>
        internal static readonly Color RuinTint = RockColor(RockLooks.RuinTint);   // V3.15.8 : une seule source, `RockLooks.RuinTint` (0,62 / 0,60 / 0,56, inchangée)

        private readonly System.Collections.Generic.Dictionary<Material, Material> _ruinMaterials = new System.Collections.Generic.Dictionary<Material, Material>();

        private void RuinLook(GameObject model)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null) continue;
                    if (!_ruinMaterials.TryGetValue(source, out Material tinted) || tinted == null)
                    {
                        tinted = Own(new Material(source) { name = source.name + " (ruine, V2.96)" });
                        ArenaView.ApplyColor(tinted, StyleLook.BaseColor(source) * RuinTint);
                        _ruinMaterials[source] = tinted;
                    }
                    shared[i] = tinted;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        /// <summary>
        /// V3.15.8 (essai en jeu du 11 décembre 2026 : rochers du catalogue presque blancs, crème, lisses) : teinte des rochers du catalogue
        /// posés par la zone (<see cref="RockLooks.Tint"/>, assombrie et réchauffée par rapport à <see cref="RuinTint"/>), une copie par
        /// matériau d'origine (<see cref="StyleLook.Retint"/>, comme <see cref="RuinLook"/>), rendue avec la vue. Les gravats des ruines ont
        /// déjà leur teinte : ils ne passent pas ici.
        /// </summary>
        internal static Color RockTint => RockColor(RockLooks.TintFor(null));   // TintFor : la règle pure ; les gravats n'y passent pas

        internal static Color RockColor((double R, double G, double B) tint) => new Color((float)tint.R, (float)tint.G, (float)tint.B);

        private readonly System.Collections.Generic.Dictionary<Material, Material> _rockMaterials = new System.Collections.Generic.Dictionary<Material, Material>();

        private void RockLook(GameObject rock)
        {
            var made = new System.Collections.Generic.List<Material>();
            StyleLook.Retint(rock, RockTint, _rockMaterials, made, "rocher, V3.15.8");
            foreach (Material m in made) Own(m);
        }

        /// <summary>Relecture indépendante de la PR #225 : les matériaux de l'échafaudage, rendus avec la vue (<see cref="Destroy"/>).</summary>
        private void ReleaseRebuilds()
        {
            if (_scaffoldWood != null) Object.Destroy(_scaffoldWood);
            if (_scaffoldPlank != null) Object.Destroy(_scaffoldPlank);
            if (_ruinStone != null) Object.Destroy(_ruinStone);
            _scaffoldWood = _scaffoldPlank = _ruinStone = null;
        }
    }
}
