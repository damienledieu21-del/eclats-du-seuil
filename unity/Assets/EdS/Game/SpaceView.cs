using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot 11.6 : décor d'un combat positionné, construit par le code à partir de l'espace du scénario (formes simples). Le sol a la
    /// taille de l'aire ; chaque obstacle est un prisme de sa forme exacte, habillé selon son identifiant (moulin, rivière, arbre, mur,
    /// pilier ; le pont et le toit en sont déduits) ; les attaques annoncées sont dessinées au sol ; un décor qui cache le joueur à la
    /// caméra est coupé (abaissé, ou retiré pour un feuillage ou un toit). Affichage seulement : collisions, portées et ligne de vue sont
    /// celles du moteur, et la caméra ne change rien au combat.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>Décor qui peut cacher le joueur : abaissé (prisme) ou retiré (feuillage, toit) tant qu'il le cache.</summary>
        private sealed class Occluder
        {
            public Transform Transform;
            public Renderer Renderer;
            public bool Lower;
            public Vector3 Min;
            public Vector3 Max;
            public float Cut = 1f;

            /// <summary>V2.59 : retiré avec sa case de l'Envers (retrait groupé en un passage, <c>List.RemoveAll</c>).</summary>
            public bool Gone;

            /// <summary>V1.10 : décor au-dessus (poutres) : il disparaît en fondu dès que la caméra arrive à sa hauteur.</summary>
            public bool Overhead;

            /// <summary>V1.10 : fondu préparé (renderers, matériaux d'origine et leurs copies transparentes), ou non encore regardé.</summary>
            public bool FadeChecked;
            public Renderer[] Faded;
            public Material[][] Solid;
            public Material[][] Clear;
            public float[][] Alpha;
            public bool Clearing;

            /// <summary>V1.10 (relecture) : état d'origine de chaque renderer (un renderer éteint ailleurs le reste).</summary>
            public bool[] WasEnabled;

            /// <summary>V1.10 (relecture) : dernière opacité appliquée, et si le décor était dessiné (rien n'est réappliqué sans changement).</summary>
            public float Applied = 1f;
            public bool AppliedShown = true;

            /// <summary>V1.10 (relecture) : la caméra est-elle à hauteur de ce décor au-dessus (avec hystérésis) ?</summary>
            public bool AtHeight;

            /// <summary>
            /// V3.00 : ce que l'on voit d'un modèle de bâtiment (porche, avant-toit compris, au-delà de son emprise) ; la caméra dedans le fait
            /// passer en transparence (<see cref="OccluderRules.CameraInside"/>).
            /// </summary>
            public bool HasShell;
            public Vector3 ShellMin, ShellMax;

            /// <summary>
            /// V3.23.25 : décor d'un arbre ou d'une plante (ses matières découpées par la transparence sont du feuillage, son écorce reste
            /// solide, le reste est « plante » : <see cref="OccluderRules.KindOf"/>).
            /// </summary>
            public bool Plant;

            /// <summary>V3.23.25 : genre de chaque matière (<see cref="FadeKind"/>), posé avec le fondu.</summary>
            public FadeKind[][] Kind;

            /// <summary>V3.23.25 : maintien restant (s) après la dernière image où le décor cachait le héros (pas de clignotement).</summary>
            public float Held;

            /// <summary>V3.23.25 : opacités effacées appliquées (plante, feuillage ; solide : 0,25 ou 0) et état dessiné de chaque renderer.</summary>
            public float AppliedPlant = -1f, AppliedFoliage = -1f, AppliedSolid = -1f;
            public bool[] ShownEach;

            /// <summary>V3.23.25 (revue Codex) : avancée (0 à 1) du fondu entre « effacé pour de bon » (toit, poutre : 1) et transparent ; lisse caché ↔ transparent.</summary>
            public float HideMix;

            /// <summary>
            /// V3.23.25 (relecture indépendante de la PR #397) : matière au shader « EdS/Feuillage » (sa copie se fond par « _Fade », la
            /// découpe garde la forme des feuilles), et ombre d'origine de chaque renderer (un renderer effacé garde son ombre au sol).
            /// </summary>
            public bool[][] Leafy;
            public UnityEngine.Rendering.ShadowCastingMode[] Shadow;

            /// <summary>
            /// V3.23.25 (revue Codex de la PR #397) : le décor a-t-il des matières « EdS/Feuillage », et la version de la saison et de la
            /// lueur (<see cref="_leafVersion"/>) que ses copies en usage ont reprise (-1 : à reprendre au passage en transparence).
            /// </summary>
            public bool HasLeaf;
            public int LeafVersion = -1;
        }

        /// <summary>
        /// V3.23.25 (revue Codex de la PR #397) : version de la saison des arbres et de la lueur de leurs veines, avancée par
        /// <c>TreeSeason</c> et <c>TreeGlow</c> (seulement quand elles changent) : une copie de fondu en usage dont la version est autre
        /// reprend les textures et la lueur de sa matière d'origine (<see cref="LeafSync"/>), ombre découpée comprise.
        /// </summary>
        private int _leafVersion;

        /// <summary>
        /// Hauteur gardée par un prisme coupé, en mètres (sous les annonces au sol, dessinées à 0,16 m). Revue Codex de la PR #34 : le prisme
        /// est mis à l'échelle de cette hauteur rapportée à la sienne (un mur de 3 m garde 0,12 m, pas 12 % de sa hauteur).
        /// </summary>
        private const float CutHeight = 0.12f;

        private readonly GameObject _root;

        /// <summary>V2.44.3 : racine du décor (neige posée, SnowCover).</summary>
        public Transform Root => _root != null ? _root.transform : null;
        private readonly List<Occluder> _occluders = new List<Occluder>();

        /// <summary>Sous-lot V2.12.6 : boîtes des bâtiments (maisons, auberge, chapelle, grange…) contre lesquelles la caméra s'arrête.</summary>
        private readonly List<CameraBox> _cameraBoxes = new List<CameraBox>();

        public IReadOnlyList<CameraBox> CameraBlockers => _cameraBoxes;
        private readonly List<ZoneView> _zones = new List<ZoneView>();
        private readonly Dictionary<string, long> _firstSeen = new Dictionary<string, long>();
        private Material _fill;
        private Material _water;

        /// <summary>V2.44.3 : eau qui gèle en hiver (copie de l'eau, <c>_IceAllowed</c> à 1) : la seule bande praticable du lac.</summary>
        private Material _ice;

        /// <summary>V2.44.3 : copie de <paramref name="water"/> qui gèle (EdS/Eau) ; la même sans ce shader.</summary>
        internal static Material IceOf(Material water)
        {
            if (water == null || !water.HasProperty("_IceAllowed")) return water;
            var ice = new Material(water) { name = "Eau (glace du lac)" };
            ice.SetFloat("_IceAllowed", 1f);
            return ice;
        }
        private GameObject _terrain;

        /// <summary>Essai réaliste : polygones d'eau dont le lit est creusé dans le terrain (vide sans la vraie eau ou sans terrain).</summary>
        private List<List<Vector3>> _rivers;
        private Vector3 _roofMin;
        private Vector3 _roofMax;
        private bool _hasRoof;

        /// <summary>Vallons agrandis : routes et champs de la carte de l'aventure (vides hors aventure), taches du sol rangées par cases.</summary>
        private IReadOnlyList<StyleRoad> _roads;

        /// <summary>Intérieurs : portes de la zone (vide hors aventure).</summary>
        private IReadOnlyList<MapDoor> _doors;
        private IReadOnlyList<StyleField> _fields;
        private SpotGrid _spots;
        private readonly List<StyleGrass> _crops = new List<StyleGrass>();

        /// <summary>Relecture des Vallons agrandis : maillages faits par le code (rendus à la destruction du décor).</summary>
        private readonly List<Mesh> _meshes = new List<Mesh>();

        /// <summary>Obstacles en polygones avec leur boîte (herbe et plantes : hors du polygone, pas de sa boîte).</summary>
        private readonly List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)> _shapes =
            new List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)>();

        /// <summary>
        /// Vallons agrandis : clé du décor (aire, obstacles, routes). Le même espace et la même carte gardent le même décor : une halte ne le
        /// reconstruit plus (la zone est grande : terrain, bois, bourg) ; une porte ouverte change la clé, et le décor est refait.
        /// </summary>
        public string Key { get; }

        /// <summary>Sous-lot V2.27 : rectangle couvert par le sol de la zone (x, z) ; vide dans une pièce.</summary>
        public Rect Covered { get; private set; }

        /// <summary>Sous-lot V2.28c : bornes de l'aire entière (celles de l'espace, sauf pour une fenêtre de l'aire).</summary>
        private (double MinX, double MinZ, double MaxX, double MaxZ) _whole;

        /// <summary>Sous-lot V2.28c : le décor est-il celui d'une fenêtre de l'aire (carte plus petite que son aire entière) ?</summary>
        private bool _window;

        /// <summary>Clé du décor d'un espace et d'une carte (<see cref="Key"/>).</summary>
        public static string KeyOf(CombatSpace space, AdventureMap map)
        {
            var key = new System.Text.StringBuilder();
            key.Append(space.Min.X.Raw).Append(',').Append(space.Min.Z.Raw).Append(',').Append(space.Max.X.Raw).Append(',').Append(space.Max.Z.Raw);
            foreach (SpaceObstacle o in space.Obstacles) key.Append('|').Append(o.Id).Append(':').Append(o.Points.Count);
            if (map != null)
                foreach (StyleRoad road in map.Roads) key.Append('/').Append(road.Id);
            if (map != null && map.Envers) key.Append("|envers");   // V3.05 (8e partie) : jamais le décor de la surface gardé de côté pour l'Envers
            return key.ToString();
        }

        public SpaceView(CombatSpace space, Transform parent, AdventureMap map = null)
        {
            Key = KeyOf(space, map);
            _space = space;
            _root = new GameObject("Décor");
            _root.transform.SetParent(parent, false);
            // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,25 s d'une image pour le constructeur du décor caché de la fenêtre voisine) :
            // tout le décor se pose par morceaux, les formes, les champs et le sol compris (Begin, puis Dress).
            _dressing = Begin(space, map).GetEnumerator();
        }

        /// <summary>V3.05 (8e partie) : le début du décor (formes, routes, champs, relief, eau, sol, bords, Bourg), puis la suite (Dress).</summary>
        private IEnumerable<bool> Begin(CombatSpace space, AdventureMap map)
        {
            // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,14 à 0,22 s d'une image pour le décor caché) : les formes des obstacles et les
            // places du sol (données seules, rien de Unity) sur un fil de calcul ; le décor attend, sans bloquer l'image.
            // Fin forcée (Finish) : attendu ici ; en échec, refait sur ce fil (jamais un décor sans ses formes).
            var shapesAndSpots = System.Threading.Tasks.Task.Run(() => (ShapesOf(space), new SpotGrid(Spots(space))));
            while (!shapesAndSpots.IsCompleted && !_finishing)
            {
                FrameProbe.Wait("formes et places");
                yield return false;
            }
            try { shapesAndSpots.Wait(); }
            catch (System.AggregateException e) { Debug.LogWarning("Décor : formes et places refaites sur le fil du jeu (" + e.GetBaseException().Message + ")"); }
            (List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)> shapes, SpotGrid spots) =
                shapesAndSpots.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? shapesAndSpots.Result : (ShapesOf(space), new SpotGrid(Spots(space)));
            _shapes.AddRange(shapes);
            _spots = spots;
            _roads = map != null ? map.Roads : (IReadOnlyList<StyleRoad>)new List<StyleRoad>();
            _doors = map != null ? map.Doors : (IReadOnlyList<MapDoor>)new List<MapDoor>();
            FrameProbe.Lap("zone : formes et places");
            yield return true;   // V3.05 (8e partie) : une image entre deux
            if (map != null)
            {
                // Relecture indépendante de la PR #166 : champs placés d'après l'aire entière (mêmes champs d'une fenêtre à l'autre, aucune
                // couture), une fois par aire (gardés d'une fenêtre à l'autre) ; revue Codex (2e tour) : seuls ceux qui touchent la fenêtre sont
                // construits.
                _fields = map.WindowFields(_roads).ToList();
            }
            else _fields = new List<StyleField>();
            FrameProbe.Lap("zone : routes, taches et champs");   // V3.03 (9/n)
            yield return true;   // V3.05 (8e partie)
            _envers = map != null && map.Envers;   // V2.51b : l'Envers, reflet de la surface
            // Revue Codex de la PR #261 (P2) : le feuillage est construit d'emblée à l'automne mort de l'Envers (avant sa copie sombre).
            if (_envers) _worldSeason = AtelierTrees.Season(EnversLook.DecorSeason(true, _worldSeason));
            // Sous-lot V2.24 : relief affiché d'après la carte de la zone (plat dans une pièce ou sans carte) ; le moteur reste plat.
            StyleWorld.UseRelief(map);   // revue Codex de la PR #144 : plat sans terrain peint
            FrameProbe.Lap("zone : relief");   // V3.03 (9/n)
            _treeMap = map;   // V2.25.4 : lieux de la zone, pour l'essence des arbres de l'atelier
            _fill = Own(ArenaView.MakeMaterial(new Color(0.85f, 0.16f, 0.1f)));   // annonce sans le shader « EdS/Annonce » (V2.60 : rendu à la destruction)
            // Essai réaliste : l'eau de la rivière (vagues qui glissent) si le catalogue est là, sinon le bleu simple.
            _water = StyleWorld.Water() ?? ArenaView.MakeMaterial(new Color(0.18f, 0.36f, 0.62f));
            _ice = IceOf(_water);   // V2.44.3 : la bande du lac gelé (seule eau qui gèle)
            FrameProbe.Lap("zone : eau");   // V3.03 (9/n)

            // Chantier V2.46 : un dessous (la grotte de la cascade) : roche, pénombre, rideau d'eau, sans terrain, herbe, ciel ni pluie.
            if (map != null && map.Underground)
            {
                _rivers = new List<List<Vector3>>();
                foreach (bool step in Cave(space, map)) yield return step;
                SmallCasters();   // revue Codex de la PR #265 : bougies et lanternes aussi
                yield break;
            }
            // Intérieurs : une pièce (plancher, murs, meubles, lumières), sans terrain, herbe ni ciel.
            if (map != null && map.Indoor)
            {
                _rivers = new List<List<Vector3>>();
                Interior(space, map);
                SmallCasters();   // revue Codex de la PR #265 : bougies et lanternes aussi
                yield break;
            }
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            // Essai réaliste : un terrain peint (terre, roche, herbe) à la place du sol simple, s'il y a des textures de sol. Essai du 27 octobre
            // 2026 : avec la vraie eau, le lit de la rivière y est creusé (sous ses bras et sous le pont), l'eau coule sous le sol.
            _rivers = StyleWorld.RealWater ? Rivers(space, map) : new List<List<Vector3>>();
            if (_rivers.Count > 0 && map != null && !_envers) SidesOf(map.Whole);   // en route pendant que le reste se construit
            FrameProbe.Lap("zone : rivières");   // V3.03 (9/n)
            // V3.04 : un sol à calculer l'est sur un fil de calcul ; le premier morceau du décor (Dress) l'attend et le pose.
            _terrain = StyleWorld.GroundDeferred(_root.transform, minX, minZ, maxX, maxZ, Spots(space),
                _rivers.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList(), _roads, _fields,
                _shapes.Where((o, i) => TownRules.BuildingFor(space.Obstacles[i].Id) == StyleBuilding.Woods).Select(o => (IReadOnlyList<(double X, double Z)>)o.Points).ToList(),
                map != null ? map.Signature + "|" + _fields.Count : null, out _groundJob);   // V2.90 : sol repris d'une visite à l'autre (GroundCache)
            if (_terrain != null && !_envers) GroundSkin.PlanOf(map);   // V3.26.5 : en route pendant que le reste se construit (l'Envers garde ses pavés assombris)
            FrameProbe.Lap("zone : sol et relief");   // V2.90 : relevé des chargements de zone
            yield return true;   // V3.05 (8e partie)
            bool terrain = _terrain != null;
            // Sous-lot V2.27 : rectangle déjà couvert par ce sol (le terrain peint et sa marge, ou le pavé simple) ; le terrain de la région
            // chargé par cases (CellStreamView) n'est pas fait dessous.
            float margin = terrain && StyleCatalog.Loaded != null ? StyleCatalog.Loaded.ForestMargin : 0f;
            Covered = new Rect(minX - margin, minZ - margin, maxX - minX + 2f * margin, maxZ - minZ + 2f * margin);
            if (!terrain) _rivers.Clear();
            // Revue Codex de la PR #144 : sans terrain (pas de catalogue ni de texture de sol), le sol de remplacement est un pavé plat à 0 :
            // pas de relief, sinon personnages, décor et marqueurs flotteraient au-dessus.
            if (!terrain) StyleWorld.SetRelief(null);
            if (!terrain)
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "Sol";
                Object.Destroy(ground.GetComponent<Collider>());
                ground.transform.SetParent(_root.transform, false);
                ground.transform.position = new Vector3((minX + maxX) / 2f, -0.05f, (minZ + maxZ) / 2f);
                ground.transform.localScale = new Vector3(maxX - minX, 0.1f, maxZ - minZ);
                ground.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(new Color(0.33f, 0.42f, 0.25f));
            }
            // Bord de l'aire : quatre murets bas (on ne sort pas de l'aire, le moteur l'interdit). Essai réaliste : en pavés.
            Material border = Built(StyleSurface.Cobble, new Color(0.3f, 0.27f, 0.22f), out float borderTile);
            // Sous-lot V2.28c : décor d'une fenêtre de l'aire (surface étendue) : seuls les vrais bords de l'aire ont leur muret.
            _whole = map != null ? (map.Whole.MinX, map.Whole.MinZ, map.Whole.MaxX, map.Whole.MaxZ) : (minX, minZ, maxX, maxZ);
            _window = map != null && !ReferenceEquals(map.Whole, map);
            if (minX <= _whole.MinX) Border("Bord ouest", new Vector3(minX - 0.15f, 0f, minZ - 0.3f), new Vector3(minX - 0.15f, 0f, maxZ + 0.3f), border, borderTile);
            if (maxX >= _whole.MaxX) Border("Bord est", new Vector3(maxX + 0.15f, 0f, minZ - 0.3f), new Vector3(maxX + 0.15f, 0f, maxZ + 0.3f), border, borderTile);
            if (minZ <= _whole.MinZ) Border("Bord sud", new Vector3(minX, 0f, minZ - 0.15f), new Vector3(maxX, 0f, minZ - 0.15f), border, borderTile);
            if (maxZ >= _whole.MaxZ) Border("Bord nord", new Vector3(minX, 0f, maxZ + 0.15f), new Vector3(maxX, 0f, maxZ + 0.15f), border, borderTile);

            // V2.30.2 : Bourg d'Aube fortifié habillé des modèles de l'atelier, calculé sur l'aire entière (le même d'une fenêtre à l'autre).
            _bourg = map != null ? map.Bourg : BourgModels.Dress(space.Obstacles, _roads);
            _obstacleParts.Clear();   // V2.43.3 : ce qui dessine chaque obstacle de cette vue
            // V3.01 (relevé du jeu construit : la zone d'un seul tenant, 10,7 s d'une image au lancement) : la suite du décor se pose par
            // morceaux (Dress), d'un seul coup (Finish, ArenaView.Populate) ou une image par morceau (Step, ouverture du jeu).
            foreach (bool step in Dress(space, map, terrain, minX, minZ, maxX, maxZ)) yield return step;
        }

        /// <summary>V3.05 (8e partie) : boîtes et contours des obstacles (sur un fil de calcul : rien de Unity).</summary>
        private static List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)> ShapesOf(CombatSpace space) =>
            space.Obstacles.Select(o => (Raw(o.Points.Min(p => p.X.Raw)), Raw(o.Points.Min(p => p.Z.Raw)), Raw(o.Points.Max(p => p.X.Raw)),
                Raw(o.Points.Max(p => p.Z.Raw)), o.Points.Select(p => ((double)Raw(p.X.Raw), (double)Raw(p.Z.Raw))).ToList())).ToList();

        /// <summary>V3.01 : la suite du décor, morceau par morceau (null une fois posée, et pour une pièce ou un dessous).</summary>
        private IEnumerator<bool> _dressing;

        /// <summary>V3.04 : sol en calcul sur un fil de calcul (null s'il est posé).</summary>
        private StyleWorld.GroundJob _groundJob;

        /// <summary>V3.26.5 : le plan de la place pavée, et vrai quand le sol peint lui-même ses pavés (« EdS/Sol »).</summary>
        private GroundPlan _plan;
        private bool _paved;

        /// <summary>
        /// V3.05 (3e partie) : prépare d'avance le sol que le décor de <paramref name="map"/> (son espace, <see cref="AdventureMap.Space"/>)
        /// demandera : mêmes données et même clé que le constructeur (<see cref="StyleWorld.GroundDeferred"/>), avec le relief de l'aire
        /// entière <paramref name="relief"/>. Null : pas de sol (pièce, dessous, pas de carte ni de terrain peint) ou déjà en mémoire.
        /// </summary>
        public static StyleWorld.GroundPrep PrepareGround(AdventureMap map, GroundRelief relief)
        {
            CombatSpace space = map?.Space;
            if (space == null || map.Indoor || map.Underground) return null;
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            List<List<Vector3>> rivers = StyleWorld.RealWater ? Rivers(space, map) : new List<List<Vector3>>();
            IReadOnlyList<StyleRoad> roads = map.Roads;
            List<StyleField> fields = map.WindowFields(roads).ToList();
            var floors = space.Obstacles.Where(o => TownRules.BuildingFor(o.Id) == StyleBuilding.Woods)
                .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => ((double)Raw(p.X.Raw), (double)Raw(p.Z.Raw))).ToList()).ToList();
            return StyleWorld.PrepareGround(minX, minZ, maxX, maxZ, Spots(space),
                rivers.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList(), roads, fields, floors,
                map.Signature + "|" + fields.Count, relief);
        }

        /// <summary>V3.04 : <see cref="Finish"/> en cours : on attend un calcul au lieu de rendre la main à l'image suivante.</summary>
        private bool _finishing;

        /// <summary>V3.05 (7e partie) : tablier du pont posé par ce décor (flèche nulle : pas de pont).</summary>
        private (float X0, float Z0, float X1, float Z1, float Rise) _deck;

        /// <summary>
        /// V3.05 (7e partie) (deux décors à la fois) : temps de construction par morceau (ms) des obstacles ; <see cref="LoadSliceMs"/> au
        /// chargement, moins pour un décor construit caché pendant que le jeu tourne.
        /// </summary>
        public double SliceMs { get; set; } = LoadSliceMs;

        /// <summary>V3.05 (7e partie) : la construction est-elle finie (plus rien à faire par <see cref="Step"/>) ?</summary>
        public bool BuildDone => _dressing == null;

        /// <summary>
        /// V3.05 (7e partie) (relecture indépendante de la PR #328 : une racine inactive fausse les bornes des modèles et leurs traitements) :
        /// décor construit caché, sa racine active : ses rendus ne sont pas dessinés, ses lumières éteintes, son terrain pas dessiné (voir
        /// <see cref="Conceal"/>) ; il ne pose ni le tablier du pont, ni la sonde des reflets, ni le monde de l'Envers (<see cref="Reassert"/>).
        /// </summary>
        public bool Concealed { get; private set; }

        private readonly Concealment _concealment = new Concealment();

        /// <summary>
        /// V3.05 (7e partie) : cache ce qui est déjà posé de ce décor (à refaire après chaque morceau : les nouveaux objets aussi) ; il devient
        /// <see cref="Concealed"/>.
        /// </summary>
        /// <param name="still">
        /// V3.05 (8e partie) : animations sans calcul (décor gardé de côté, longtemps caché) ; sinon elles tournent, invisibles (décor
        /// construit caché : elles sont prêtes quand il est montré, au lieu de toutes démarrer à la même image).
        /// </param>
        public void Conceal(bool still = false)
        {
            Concealed = true;
            _concealment.Hide(_root, still);
        }

        /// <summary>V3.05 (7e partie) : montre ce décor caché (<see cref="Conceal"/>) : rendus, lumières et terrain reviennent.</summary>
        public void Reveal()
        {
            Concealed = false;
            _concealment.Show();
        }

        /// <summary>V3.05 (7e partie) : sonde des reflets à prendre quand ce décor caché sera montré (centre et taille), sinon null.</summary>
        private (Vector3 Center, Vector3 Size)? _reflectLater;

        /// <summary>
        /// V3.05 (7e partie) : ce décor devient celui qu'on voit (le précédent vient d'être détruit, ce qui a remis à zéro le tablier du pont
        /// et le monde de l'Envers) : les reprend.
        /// </summary>
        public void Reassert()
        {
            StyleWorld.Deck(_deck.X0, _deck.Z0, _deck.X1, _deck.Z1, _deck.Rise);
            if (_envers) StyleWorld.SetEnvers(true);
            if (_cave) StyleWorld.SetCave(true);   // V3.05 (8e partie) : un dessous construit caché pendant l'approche de sa porte
            if (_reflections != null) StyleWorld.UseProbe(_reflections);   // V3.05 (8e partie) : un décor gardé de côté reprend sa sonde
            // Relecture indépendante de la PR #328 : la sonde des reflets (partagée) est prise maintenant, le décor montré.
            if (_reflectLater is (Vector3 center, Vector3 size))
            {
                _reflections = StyleWorld.Reflections(_root.transform, center, size, _waters);
                _reflectLater = null;
            }
        }

        /// <summary>
        /// V3.05 (8e partie) (portes sans écran) : un décor du dehors peut être gardé de côté quand on passe une porte (ni intérieur, ni
        /// grotte, fini) ; il est repris tel quel au retour (<see cref="Unstash"/>).
        /// </summary>
        public bool Stashable => !_indoor && !_cave && BuildDone;

        /// <summary>
        /// V3.05 (8e partie) : met ce décor de côté : il n'est plus dessiné (<see cref="Conceal"/>) et rend ce qu'il partage (tablier du pont,
        /// monde de l'Envers, sonde des reflets), comme <see cref="Destroy()"/>, sans rien détruire.
        /// </summary>
        public void Stash()
        {
            StyleWorld.Deck(0f, 0f, 0f, 0f, 0f);
            if (_envers) StyleWorld.SetEnvers(false);
            StyleWorld.ForgetProbe(_reflections);
            if (_reflections != null) _reflections.enabled = false;   // relecture indépendante de la PR #329 : ni sa boîte de reflets
            Conceal(true);   // le relief reste : la zone d'arrivée a déjà posé le sien (ShowAdventureSessionSteps)
        }

        /// <summary>V3.05 (8e partie) : reprend ce décor mis de côté (<see cref="Stash"/>) : de nouveau dessiné, ce qu'il partage reposé.</summary>
        public void Unstash()
        {
            if (_reflections != null) _reflections.enabled = true;
            Reveal();
            Reassert();
        }

        /// <summary>V3.01 : pose le morceau suivant du décor ; faux quand tout est posé.</summary>
        public bool Step()
        {
            if (_dressing == null) return false;
            if (_dressing.MoveNext())
            {
                Waiting = !_dressing.Current;
                return true;
            }
            Waiting = false;
            _dressing.Dispose();
            _dressing = null;
            return false;
        }

        /// <summary>V3.02 (4/n) : temps de construction par image (ms) des morceaux longs du décor, au chargement d'une zone.</summary>
        public const double LoadSliceMs = 60;

        /// <summary>
        /// V3.05 (2e partie) : le dernier <see cref="Step"/> attend un calcul de fond (sol, herbe) : rien d'autre à faire avant l'image suivante.
        /// </summary>
        public bool Waiting { get; private set; }

        /// <summary>V3.03 (9/n) : un obstacle plus long à poser (ms) est nommé dans le journal du jeu (relevé du lancement).</summary>
        private const double SlowObstacleMs = 150;

        /// <summary>V3.01 : pose tout ce qui reste du décor.</summary>
        public void Finish()
        {
            _finishing = true;
            try
            {
                while (Step()) { }
            }
            finally
            {
                _finishing = false;
            }
        }

        /// <summary>
        /// V3.01 : le décor après le sol, les bords et le Bourg (obstacles et maisons, portes, pavés et champs, habitants, bêtes, plantes,
        /// forêts, pont, toits, herbe, failles, reflets) ; un <c>true</c> après chaque morceau relevé par <see cref="FrameProbe"/>.
        /// </summary>
        private IEnumerable<bool> Dress(CombatSpace space, AdventureMap map, bool terrain, float minX, float minZ, float maxX, float maxZ)
        {
            // V3.04 : le sol calculé sur un fil de calcul est attendu (une image à la fois à l'ouverture du jeu) puis posé, avant tout ce qui
            // se pose dessus.
            if (_groundJob != null)
            {
                while (!_groundJob.Done && !_finishing)
                {
                    FrameProbe.Lap("zone : attente du sol");
                    FrameProbe.Wait("sol");
                    yield return false;   // V3.05 (2e partie) : rien à faire cette image (pas d'attente active)
                }
                FrameProbe.Lap("zone : sol attendu");
                _groundJob.Finish();
                _groundJob = null;
                yield return true;
            }
            // V3.02 (4/n) : les obstacles et les maisons par paquets d'au plus LoadSliceMs ms (5,1 s d'une seule image sur le PC de Damien).
            StartWalls(space);   // V3.05 (8e partie)
            var slice = System.Diagnostics.Stopwatch.StartNew();
            foreach (SpaceObstacle obstacle in space.Obstacles)
            {
                if (_walls.TryGetValue(obstacle.Id, out var wall) && !wall.IsCompleted && !_finishing)
                {
                    // V3.05 (8e partie) : le muret de cette haie se calcule encore : rien à faire cette image.
                    FrameProbe.Lap("zone : obstacles (paquet)");
                    while (!wall.IsCompleted && !_finishing)
                    {
                        FrameProbe.Wait("muret");
                        yield return false;
                    }
                    slice.Restart();
                }
                double before = slice.Elapsed.TotalMilliseconds;
                Obstacle(obstacle);
                double took = slice.Elapsed.TotalMilliseconds - before;
                if (took >= SlowObstacleMs) FrameProbe.Mark("obstacle lent : " + obstacle.Id + " (" + took.ToString("0") + " ms)");   // V3.03 (9/n)
                if (slice.Elapsed.TotalMilliseconds < SliceMs) continue;
                FrameProbe.Lap("zone : obstacles (paquet)");   // V3.03 (9/n)
                yield return true;
                slice.Restart();
            }
            _walls.Clear();   // V3.05 (8e partie) : les maillages calculés ne sont plus utiles
            FrameProbe.Lap("zone : obstacles et maisons");   // V2.90 : relevé des chargements de zone
            yield return true;
            OpenGates(space, map);   // V2.25.2 : la barrière du moulin, ouverte, quand son obstacle n'est plus là
            OpenIce(space, map);   // V2.44.3 : la bande du lac gelé, ouverte (obstacle retiré), reste dessinée, en glace
            AbbeyBeyond(space, map);   // revue Codex de la PR #353 : les pièces de l'abbaye sous la fenêtre peinte, absentes de la session
            SeuilDecor(space);   // V2.25.2 : cercle de cailloux et touffes autour des pierres du Seuil de l'atelier
            QuarryDecor();   // V2.25.2 : accessoires de la carrière devant le front de taille de l'atelier
            ValleyDecor(space, map);   // V3.15.4 : souches, troncs couchés, pont suspendu ouvert et pièces du kit de la vallée absentes de la session
            CragDecor(map);   // V3.29.0 : éboulis des crêtes
            FortMineDecor(space, map);   // V3.15.6 : rails, wagonnets, failles, arche, pont et pièces du kit de la mine et du fort absentes de la session
            BourgDecor();   // V2.30.2 : palissade, tours et portes du Bourg fortifié (modèles de l'atelier)
            SewerEntrances();   // V2.49.2 : bouche d'égout du marché et déversoir du fossé (entrées des égouts)
            GalleryEntrance();   // V2.50b : entrée des galeries entre les pierres levées
            DrownedEntrances();   // V2.50.1b : entrée des grottes noyées dans les roselières du marais
            MouthDecor();   // V3.27.1 : les bouches de la mine, de la grotte et de la crypte, et la lanterne de chaque entrée
            LakeDecor();   // V3.15.2 : pontons, barques, séchoirs et roseaux du lac des Aubes (affichage seulement)
            CoteauxDecor(space, map);   // V3.15.5 : cuves, charrettes, moutons, chèvres et pièces du kit des coteaux absentes de la session
            FrameProbe.Lap("zone : portes, Bourg, entrées");   // V2.90 : relevé des chargements de zone
            yield return true;
            _rebuildKey = null;   // V2.43.3 : décor des chantiers refait à la première relecture (Rebuilds)
            _rebuildRoot = null;
            _rebuildOccluders.Clear();
            // V3.26.5 : le plan de la place, calculé sur un fil depuis le début du décor ; sans lui (ancien sol, échec), les pavés posés, comme avant.
            _paved = false;
            _plan = null;
            Terrain painted = _terrain != null ? _terrain.GetComponent<Terrain>() : null;
            if (painted != null) GroundSkin.Bind(painted.materialTemplate, painted.terrainData);
            System.Threading.Tasks.Task<GroundPlan> plan = painted != null && !_envers ? GroundSkin.PlanOf(map) : null;
            if (plan != null)
            {
                while (!plan.IsCompleted && !_finishing)
                {
                    FrameProbe.Wait("plan de la place");
                    yield return false;
                }
                try
                {
                    _plan = plan.GetAwaiter().GetResult();
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                }
                if (_plan != null && painted != null && GroundSkin.Ours(painted.materialTemplate))
                {
                    GroundSkin.SetPlan(painted.materialTemplate, _plan);
                    _paved = true;
                }
            }
            Pavements();
            FrameProbe.Lap("zone : pavés");   // V3.05
            // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,3 à 0,6 s d'une image pour les champs, 0,1 à 0,45 s pour les villageois) :
            // les champs et les villageois par morceaux d'au plus SliceMs ms.
            foreach (bool step in FieldsSteps()) yield return step;
            FrameProbe.Lap("zone : pavés et champs");   // V2.90 : relevé des chargements de zone
            yield return true;
            if (!_envers)   // essai réaliste 8 : les villageois du bourg (V2.51b : personne dans l'Envers)
                foreach (bool step in VillagersSteps(map)) yield return step;
            ResidentsOf(map);   // V2.58 : les habitants du Bourg et des hameaux, construits autour de la caméra
            FrameProbe.Lap("zone : villageois et habitants");   // V2.90 : relevé des chargements de zone
            yield return true;
            if (!_envers) Livestock(map);   // sous-lot V2.9 (2e vague) : vaches, chevaux, chiens, corbeaux, cris de la ferme
            NightDecor(space, map);   // sous-lot V2.1 : lanternes, réverbères, feux follets, hiboux
            WeatherDecor();   // sous-lot V2.2 : flaques le long des chemins
            FrameProbe.Lap("zone : bêtes, nuit, flaques");   // V2.90 : relevé des chargements de zone
            yield return true;
            Plants(space);
            FrameProbe.Lap("zone : plantes");   // V2.90 : relevé des chargements de zone
            yield return true;
            if (terrain) Forest(space);
            if (terrain) RegionForest(map);   // V3.00 (défaut 17) : les grandes forêts sous la fenêtre, en arbres détaillés
            FrameProbe.Lap("zone : forêt");   // V2.90 : relevé des chargements de zone
            yield return true;
            AtelierDecorTrees(space);   // V2.25.4 : vergers, berges, abords du Seuil (arbres de l'atelier)
            FrameProbe.Lap("zone : arbres de l'atelier");   // V2.90 : relevé des chargements de zone
            yield return true;
            Bridge(space);
            Roof(space);
            RiverBanks(space);   // V3.01 (défaut 18) : des berges de terre mouillée le long de la rivière
            // Essai du 22 décembre 2026 : pierres, herbe et roseaux au bord de l'eau, calculés sur un fil depuis le début du décor.
            if (_rivers.Count > 0 && _treeMap != null && !_envers)
            {
                System.Threading.Tasks.Task<RiverSet> sides = SidesOf(_treeMap.Whole);
                while (!sides.IsCompleted && !_finishing) yield return false;
                RiverSides(sides.Result);
            }
            FrameProbe.Lap("zone : pont, toits, berges");   // V2.90 : relevé des chargements de zone
            // V3.04 : l'herbe se calcule sur un fil de calcul (la place pavée et le tablier du pont sont posés : relecture indépendante de la
            // PR #321, la hauteur du sol est figée au départ) ; attendue à l'image suivante.
            StyleGrass.GrassJob grassJob = terrain ? GrassBegin(space, !_finishing) : null;
            yield return true;   // V3.02 (6/n) : l'herbe à part (2,1 s d'une image pour les quatre le 4 décembre 2026)
            if (grassJob != null)
            {
                while (!grassJob.Done && !_finishing)
                {
                    FrameProbe.Lap("zone : attente de l'herbe");
                    FrameProbe.Wait("herbe");
                    yield return false;   // V3.05 (2e partie) : rien à faire cette image (pas d'attente active)
                }
                FrameProbe.Lap("zone : herbe attendue");
                _grass = grassJob.Finish();
                if (_paved && _grass != null) _grass.AddEdges(_plan.Spots, minX, minZ, maxX, maxZ);   // V3.26.5 : touffes et cailloux des murs et des bords
            }
            FrameProbe.Lap("zone : herbe");
            yield return true;
            RiftDoors();   // V2.51b : les failles, des deux côtés
            if (_envers) EnversDecor(space, map);   // V2.51b : formes flottantes, matériaux sombres, cendres, lumière de l'Envers
            SmallCasters();   // V2.53 : les petits objets ne projettent plus d'ombre sur une machine allégée
            FrameProbe.Lap("zone : failles, Envers, ombres");   // V2.90 : relevé des chargements de zone
            yield return true;
            // Essai réaliste 4 : la rivière reflète ce qui l'entoure (sonde prise une fois, tout le décor posé).
            if (_waters.Count > 0)
            {
                float rx0 = _rivers.Min(r => r.Min(p => p.x)), rx1 = _rivers.Max(r => r.Max(p => p.x));
                float rz0 = _rivers.Min(r => r.Min(p => p.z)), rz1 = _rivers.Max(r => r.Max(p => p.z));
                var center = new Vector3((rx0 + rx1) / 2f, 1.5f, (rz0 + rz1) / 2f);
                var size = new Vector3(maxX - minX + 40f, 40f, maxZ - minZ + 40f);
                if (Concealed) _reflectLater = (center, size);   // V3.05 (7e partie) : prise quand ce décor sera montré (Reassert)
                else _reflections = StyleWorld.Reflections(_root.transform, center, size, _waters);
            }
            FrameProbe.Lap("zone : reflets de la rivière");   // V3.05 (5e partie) : dernier morceau du décor, relevé à part
        }

        /// <summary>
        /// V3.01 (défaut 18 de l'essai du 3 décembre 2026 : rivière en « ruban bleu plat, sans reflet ni bord ») : le long de chaque bord de la
        /// rivière (<see cref="StyleRules.RiverBanks"/>), une bande de terre mouillée posée sur le sol affiché, qui mord un peu sur l'eau.
        /// </summary>
        private void RiverBanks(CombatSpace space)
        {
            var rivers = space.Obstacles.Where(o => o.Id.StartsWith("riviere", System.StringComparison.Ordinal))
                .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => ((double)Raw(p.X.Raw), (double)Raw(p.Z.Raw))).ToList())
                .ToList();
            if (rivers.Count == 0) return;
            // Revue Codex de la PR #318 : la rivière continue sous le pont (le raccord de Rivers) ; sans lui, deux berges en travers du cours
            // d'eau, sous le pont et sur son tablier.
            if (BridgeGap(space) is (float gx0, float gz0, float gx1, float gz1))
                rivers.Add(new List<(double X, double Z)> { (gx0, gz0), (gx1, gz0), (gx1, gz1), (gx0, gz1) });
            StyleWorld.RiverBank();   // avant les largeurs : elles dépendent de la matière trouvée
            var banks = StyleRules.RiverBanks(rivers, StyleWorld.BankWidth, StyleWorld.BankOverlap, StyleWorld.BankStep);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            // Essai du 22 décembre 2026 : une berge fondue dans l'herbe, à la ligne d'eau irrégulière (RiverDecor.Bank) ; sinon la bande unie.
            List<Color> fade = StyleWorld.SoftBank && _rivers.Count > 0 ? new List<Color>() : null;
            var open = FloodCourse.Waters(space.Obstacles);   // la rivière en rase campagne ; au village et aux lacs, la berge ne prend rien sur l'eau
            const float lift = 0.04f;
            foreach (var strip in banks)
            {
                int start = vertices.Count;
                if (fade != null)
                {
                    foreach ((double x, double y, double z, double alpha) in RiverDecor.Bank(strip, (gx, gz) => StyleWorld.GroundHeight((float)gx, (float)gz), RiverDecor.SideOf(strip, open)))
                    {
                        vertices.Add(new Vector3((float)x, (float)y, (float)z));
                        uvs.Add(new Vector2((float)x / StyleWorld.BankUvMeters, (float)z / StyleWorld.BankUvMeters));
                        fade.Add(new Color(1f, 1f, 1f, (float)alpha));
                    }
                    int across = RiverDecor.BankColumns.Count;
                    for (int i = 0; i + 1 < strip.Count; i++)
                        for (int k = 0; k + 1 < across; k++)
                        {
                            int a = start + i * across + k, b = a + 1, c = a + across, d = c + 1;
                            bool up = Vector3.Cross(vertices[c] - vertices[a], vertices[b] - vertices[a]).y >= 0f;
                            if (up) triangles.AddRange(new[] { a, c, b, b, c, d });
                            else triangles.AddRange(new[] { a, b, c, b, d, c });
                        }
                    continue;
                }
                foreach (var pair in strip)
                {
                    float wx = (float)pair.Water.X, wz = (float)pair.Water.Z, lx = (float)pair.Land.X, lz = (float)pair.Land.Z;
                    // Revue Codex de la PR #318 : le sol seul, sans le tablier du pont (les berges passent dessous).
                    vertices.Add(new Vector3(wx, StyleWorld.GroundHeight(wx, wz) + lift, wz));
                    vertices.Add(new Vector3(lx, StyleWorld.GroundHeight(lx, lz) + lift, lz));
                    uvs.Add(new Vector2(wx / StyleWorld.BankUvMeters, wz / StyleWorld.BankUvMeters));
                    uvs.Add(new Vector2(lx / StyleWorld.BankUvMeters, lz / StyleWorld.BankUvMeters));
                }
                for (int i = 0; i + 1 < strip.Count; i++)
                {
                    int a = start + 2 * i, b = a + 1, c = a + 2, d = a + 3;   // a, c : bord de l'eau ; b, d : bord de la terre
                    // Face vers le haut quel que soit le sens du bord (Unity : normale = Cross(b − a, c − a)).
                    bool up = Vector3.Cross(vertices[c] - vertices[a], vertices[b] - vertices[a]).y >= 0f;
                    if (up) triangles.AddRange(new[] { a, c, b, b, c, d });
                    else triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            if (triangles.Count == 0) return;
            var mesh = new Mesh();
            _meshes.Add(mesh);
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            if (fade != null) mesh.colors = fade.ToArray();
            var go = new GameObject("Berges de la rivière");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = StyleWorld.RiverBank();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Ce qui garnit les berges de toute la rivière (une fois par carte : <see cref="SidesOf"/>).</summary>
        internal sealed class RiverSet
        {
            public IReadOnlyList<RiverStone> Stones;
            public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Reeds, Tufts;
        }

        private static string _sidesKey;
        private static System.Threading.Tasks.Task<RiverSet> _sides;

        /// <summary>
        /// Les berges de la carte <paramref name="whole"/> (l'aire entière), calculées une fois sur un fil de calcul (0,2 s la première fois) et gardées
        /// d'une fenêtre à l'autre ; la crue y prend les pierres que l'eau frappe (<see cref="MeteoView"/>).
        /// </summary>
        internal static System.Threading.Tasks.Task<RiverSet> SidesOf(AdventureMap whole)
        {
            if (_sides != null && _sidesKey == whole.ReliefSignature) return _sides;
            _sidesKey = whole.ReliefSignature;
            return _sides = System.Threading.Tasks.Task.Run(() => new RiverSet { Stones = RiverDecor.Stones(whole), Reeds = RiverDecor.Reeds(whole), Tufts = RiverDecor.Tufts(whole) });
        }

        /// <summary>
        /// Essai du 22 décembre 2026 (« un canal bleu tout droit ») : au bord de la rivière de la vallée et des champs, dans l'aire montrée : pierres et
        /// rochers (<see cref="RiverDecor.Stones"/>, en roche brute du catalogue, un seul maillage), touffes d'herbe sur la lèvre du lit et
        /// roseaux, dessinés comme les cultures. Rien n'arrête la marche : le tracé et les obstacles ne changent pas.
        /// </summary>
        private void RiverSides(RiverSet sides)
        {
            float minX = Raw(_space.Min.X.Raw), minZ = Raw(_space.Min.Z.Raw), maxX = Raw(_space.Max.X.Raw), maxZ = Raw(_space.Max.Z.Raw);
            bool Here(double x, double z) => x > minX && x < maxX && z > minZ && z < maxZ;
            Material rock = StyleWorld.Rock(out float tile);
            if (rock != null)
            {
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                foreach (RiverStone stone in sides.Stones)
                {
                    if (!Here(stone.X, stone.Z)) continue;
                    StyleMesh shape = RiverDecor.Shape(stone);
                    int start = vertices.Count;
                    var at = new Vector3((float)stone.X, StyleWorld.GroundHeight((float)stone.X, (float)stone.Z), (float)stone.Z);
                    foreach (StyleVector v in shape.Vertices) vertices.Add(at + new Vector3((float)v.X, (float)v.Y, (float)v.Z));
                    foreach ((double u, double v) in shape.Uvs) uvs.Add(new Vector2((float)u, (float)v) / Mathf.Max(0.1f, tile));
                    foreach (int t in shape.Triangles) triangles.Add(start + t);
                }
                if (triangles.Count > 0)
                {
                    var mesh = new Mesh { name = "Pierres de la rivière" };
                    _meshes.Add(mesh);
                    if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices = vertices.ToArray();
                    mesh.uv = uvs.ToArray();
                    mesh.triangles = triangles.ToArray();
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    mesh.RecalculateUVDistributionMetrics();
                    var go = new GameObject("Pierres de la rivière");
                    go.transform.SetParent(_root.transform, false);
                    go.AddComponent<MeshFilter>().mesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = rock;
                }
            }
            if (DeviceQuality.Tier == DeviceTier.Phone) return;   // téléphone : ni touffes ni roseaux de plus
            StyleGrass tufts = StyleGrass.CreateCrop(sides.Tufts.Where(t => Here(t.X, t.Z)).ToList(), new Color(0.13f, 0.2f, 0.05f), new Color(0.33f, 0.43f, 0.15f));
            if (tufts != null) _crops.Add(tufts);
            StyleGrass reeds = StyleGrass.CreateCrop(sides.Reeds.Where(t => Here(t.X, t.Z)).ToList(), new Color(0.2f, 0.24f, 0.08f), new Color(0.5f, 0.46f, 0.24f));
            if (reeds != null) _crops.Add(reeds);
        }

        /// <summary>Essai réaliste 4 : surfaces d'eau posées (pour la sonde de reflets, qui ne doit pas les voir).</summary>
        private readonly List<GameObject> _waters = new List<GameObject>();

        /// <summary>Essai réaliste 4 : herbe en brins (null sans son matériau).</summary>
        private StyleGrass _grass;

        /// <summary>
        /// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « le maximum de réalisme ») : herbe en brins sur l'aire, là où le sol
        /// est en herbe (<see cref="StyleRules.GroundMix"/>), hors des obstacles et loin de l'eau (<see cref="StyleGrass"/>).
        /// </summary>
        private StyleGrass.GrassJob GrassBegin(CombatSpace space, bool background)
        {
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            var rivers = _rivers.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList();
            var banks = StyleRules.UnionBoundary(rivers);
            // Vallons agrandis : ni sur les routes (terre battue), ni dans les champs (le blé y pousse) ; relecture : hors du polygone des
            // obstacles (à 40 cm près), pas de leur boîte (l'herbe manquait autour des bois, du lac, de la tour et des tentes).
            // V2.90 : le filtre tourne en parallèle (StyleGrass.Create) : la place pavée est lue ici, sur le fil principal (un objet Unity ne
            // se compare pas à null ailleurs).
            bool square = _hasSquare;
            var sq = _squareBounds;
            return StyleGrass.Begin(minX, minZ, maxX, maxZ, GrassFilter(_shapes, _fields, square, sq, rivers, banks, _spots, _roads),
                _treeMap != null ? _treeMap.Signature + "|" + _fields.Count + "|" + _rivers.Count : null, background);   // V2.90 : herbe reprise d'une visite à l'autre
        }

        /// <summary>
        /// Où pousse l'herbe (lecture seule, sur n'importe quel fil) : ni dans un obstacle (son polygone, à 40 cm près), ni dans un champ,
        /// ni sur la place pavée, loin de l'eau, et là où le sol est en herbe. V3.05 (3e partie) : partagé avec <see cref="PrepareGrass"/>.
        /// </summary>
        private static System.Func<float, float, bool> GrassFilter(List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)> shapes,
            IReadOnlyList<StyleField> fields, bool square, (double X0, double Z0, double X1, double Z1) sq,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<(double X0, double Z0, double X1, double Z1)> banks, SpotGrid spots,
            IReadOnlyList<StyleRoad> roads) =>
            (x, z) =>
                !InObstacle(shapes, x, z, 0.4f)
                && !InField(fields, x, z, 0.3f)
                && !(square && x >= sq.X0 - 0.3f && x <= sq.X1 + 0.3f && z >= sq.Z0 - 0.3f && z <= sq.Z1 + 0.3f)   // V2.86 : pas d'herbe sur les dalles
                && (banks.Count == 0 || StyleRules.UnionDistance(x, z, rivers, banks) < -0.7)
                && TownRules.RoadMix(spots.Mix(x, z), x, z, TownRules.RoadAt(x, z, roads)).Grass >= 0.5;

        /// <summary>
        /// V3.05 (3e partie) (essai des portes du 6 décembre 2026 : 34 à 84 images d'attente de l'herbe en arrivant dans un coin des Vallons
        /// ou de l'Envers) : prépare d'avance l'herbe que le décor de <paramref name="map"/> demandera (<see cref="GrassBegin"/>) : mêmes
        /// obstacles, champs, place pavée (Bourg de la carte), rivières, taches et routes, même clé ; hauteur du sol d'après le relief de
        /// l'aire entière <paramref name="relief"/> et le tablier du pont de l'espace (<see cref="DeckOf"/>), comme une fois le décor posé.
        /// Null : pas d'herbe (pièce, dessous, pas de terrain peint ni d'herbe au catalogue) ou déjà en mémoire.
        /// </summary>
        public static StyleGrass.GrassPrep PrepareGrass(AdventureMap map, GroundRelief relief)
        {
            CombatSpace space = map?.Space;
            if (space == null || map.Indoor || map.Underground || !StyleWorld.CanPaintGround) return null;
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            List<List<Vector3>> riverPoints = StyleWorld.RealWater ? Rivers(space, map) : new List<List<Vector3>>();
            var rivers = riverPoints.Select(r => (IReadOnlyList<(double X, double Z)>)r.Select(p => ((double)p.x, (double)p.z)).ToList()).ToList();
            var banks = StyleRules.UnionBoundary(rivers);
            var shapes = space.Obstacles.Select(o => (Raw(o.Points.Min(p => p.X.Raw)), Raw(o.Points.Min(p => p.Z.Raw)), Raw(o.Points.Max(p => p.X.Raw)),
                Raw(o.Points.Max(p => p.Z.Raw)), o.Points.Select(p => ((double)Raw(p.X.Raw), (double)Raw(p.Z.Raw))).ToList())).ToList();
            IReadOnlyList<StyleRoad> roads = map.Roads;
            List<StyleField> fields = map.WindowFields(roads).ToList();
            (bool square, var sq) = SquareOf(map.Bourg);
            var deck = DeckOf(space);
            return StyleGrass.Prepare(minX, minZ, maxX, maxZ, GrassFilter(shapes, fields, square, sq, rivers, banks, new SpotGrid(Spots(space)), roads),
                map.Signature + "|" + fields.Count + "|" + riverPoints.Count, StyleWorld.StandHeightFor(relief, deck.X0, deck.Z0, deck.X1, deck.Z1, deck.Rise));
        }

        /// <summary>
        /// V3.05 (3e partie) : tablier du pont que <see cref="Bridge"/> pose pour <paramref name="space"/> (emprise et flèche ; flèche nulle
        /// sans pont : le décor précédent a retiré le sien).
        /// </summary>
        private static (float X0, float Z0, float X1, float Z1, float Rise) DeckOf(CombatSpace space)
        {
            SpaceObstacle south = space.Obstacles.FirstOrDefault(o => o.Id == "riviere_sud");
            SpaceObstacle north = space.Obstacles.FirstOrDefault(o => o.Id == "riviere_nord");
            if (south == null || north == null) return (0f, 0f, 0f, 0f, 0f);
            float x0 = Raw(south.Points.Min(p => p.X.Raw)) - 0.6f, x1 = Raw(south.Points.Max(p => p.X.Raw)) + 0.6f;
            float z0 = Raw(south.Points.Max(p => p.Z.Raw)), z1 = Raw(north.Points.Min(p => p.Z.Raw));
            return z1 <= z0 ? (0f, 0f, 0f, 0f, 0f) : (x0, z0, x1, z1, BridgeRise);
        }

        private static float Raw(long raw) => raw / 10000f;

        private GameObject Block(string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            Object.Destroy(block.GetComponent<Collider>());
            block.transform.SetParent(_root.transform, false);
            block.transform.position = center;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = material;
            return block;
        }

        // --- Obstacles -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Sous-lot V2.24 : muret bas du bord de l'aire, de <paramref name="a"/> à <paramref name="b"/>, en tronçons de 4 m posés chacun sur
        /// le sol affiché (un seul bloc sur un sol plat).
        /// </summary>
        private void Border(string name, Vector3 a, Vector3 b, Material material, float tile)
        {
            float length = Vector3.Distance(a, b);
            int count = StyleWorld.HasRelief ? Mathf.Max(1, Mathf.CeilToInt(length / 4f)) : 1;
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            for (int i = 0; i < count; i++)
            {
                Vector3 c = Vector3.Lerp(a, b, (i + 0.5f) / count);
                float ground = Mathf.Min(StyleWorld.StandHeight(c.x - (alongX ? length / count / 2f : 0f), c.z - (alongX ? 0f : length / count / 2f)),
                    StyleWorld.StandHeight(c.x + (alongX ? length / count / 2f : 0f), c.z + (alongX ? 0f : length / count / 2f)));
                float piece = length / count + (count > 1 ? 0.05f : 0f);
                Box(count > 1 ? name + " " + i : name, new Vector3(c.x, ground + 0.1f, c.z), alongX ? new Vector3(piece, 0.5f + 0.3f, 0.3f) : new Vector3(0.3f, 0.5f + 0.3f, piece),
                    material, tile);
            }
        }

        /// <summary>
        /// Sous-lot V2.24 : un obstacle posé sur le sol affiché. Un obstacle bâti (<see cref="GroundRelief.Builds"/>) monte tout entier sur son
        /// replat horizontal ; un arbre monte au point le plus bas sous son pied (rien ne flotte) ; l'eau reste dans le creux, les bois et les
        /// murets de pierres sèches suivent le sol eux-mêmes. Ses coupes (occulteurs, boîtes de la caméra) montent avec lui.
        /// </summary>
        /// <summary>
        /// V2.44.3 : quand la glace est praticable, le passage du lac gelé n'est plus un obstacle de la session : sa bande (dans cette vue) est
        /// dessinée quand même, avec l'eau qui gèle, pour qu'on voie où marcher.
        /// </summary>
        private void OpenIce(CombatSpace space, AdventureMap map)
        {
            if (_rivers.Count == 0) return;
            foreach (SpaceObstacle o in OpenIceStrips(space, map))
                WaterSurface(o.Id + " (glace)", o.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList(), _ice);
        }

        /// <summary>V2.44.3 : bandes de glace praticable de l'aire entière, ouvertes (absentes de la session) et dans cette vue.</summary>
        private static IEnumerable<SpaceObstacle> OpenIceStrips(CombatSpace space, AdventureMap map)
        {
            if (map == null) yield break;
            foreach (SpaceObstacle o in map.Whole.Obstacles)
            {
                if (!WinterLook.IceWater(o.Id) || space.Obstacles.Any(s => s.Id == o.Id)) continue;
                if (o.Points.Max(p => p.X.Raw) < space.Min.X.Raw || o.Points.Min(p => p.X.Raw) > space.Max.X.Raw
                    || o.Points.Max(p => p.Z.Raw) < space.Min.Z.Raw || o.Points.Min(p => p.Z.Raw) > space.Max.Z.Raw) continue;
                yield return o;
            }
        }

        private void Obstacle(SpaceObstacle obstacle)
        {
            int first = _root.transform.childCount;
            ObstacleDrawn(obstacle);
            // V2.43.3 : ce qui dessine l'obstacle, pour le cacher quand le grand décor d'un lieu reconstruit le remplace.
            var parts = new List<GameObject>();
            for (int i = first; i < _root.transform.childCount; i++) parts.Add(_root.transform.GetChild(i).gameObject);
            _obstacleParts[obstacle.Id] = parts;
        }

        private void ObstacleDrawn(SpaceObstacle obstacle)
        {
            int children = _root.transform.childCount, occluders = _occluders.Count, boxes = _cameraBoxes.Count;
            _draped = false;
            ObstacleShape(obstacle);
            if (_cameraBoxes.Count == boxes) ObstacleCameraBox(obstacle, children);
            if (!StyleWorld.HasRelief || obstacle.Low || TownRules.BuildingFor(obstacle.Id) == StyleBuilding.Woods
                || StyleRules.FenceFor(obstacle.Id) == StyleFence.Hedge) return;
            // Revue Codex de la PR #170 : l'éboulement et les falaises (sans replat) ont chaque rocher posé sur son sol (QuarryFace) : pas de
            // déplacement d'ensemble ; 2e tour : seulement si les rochers ont bien été posés (sinon le prisme de secours est relevé comme avant).
            if (_draped) return;
            float cx = Raw((obstacle.Points.Min(p => p.X.Raw) + obstacle.Points.Max(p => p.X.Raw)) / 2);
            float cz = Raw((obstacle.Points.Min(p => p.Z.Raw) + obstacle.Points.Max(p => p.Z.Raw)) / 2);
            Lift(children, occluders, boxes, Ground(cx, cz, 0.4f));
        }

        /// <summary>Sous-lot V2.24 : hauteur la plus basse du sol affiché sous un pied de rayon <paramref name="r"/> (centre et quatre points).</summary>
        private static float Ground(float x, float z, float r) =>
            Mathf.Min(StyleWorld.StandHeight(x, z), Mathf.Min(Mathf.Min(StyleWorld.StandHeight(x - r, z), StyleWorld.StandHeight(x + r, z)),
                Mathf.Min(StyleWorld.StandHeight(x, z - r), StyleWorld.StandHeight(x, z + r))));

        /// <summary>
        /// Sous-lot V2.24 : monte de <paramref name="lift"/> mètres le décor posé depuis les rangs donnés (enfants du décor, occulteurs,
        /// boîtes de la caméra).
        /// </summary>
        private void Lift(int children, int occluders, int boxes, float lift)
        {
            if (lift == 0f) return;
            for (int i = children; i < _root.transform.childCount; i++) _root.transform.GetChild(i).position += Vector3.up * lift;
            for (int i = occluders; i < _occluders.Count; i++)
            {
                _occluders[i].Min += Vector3.up * lift;
                _occluders[i].Max += Vector3.up * lift;
            }
            for (int i = boxes; i < _cameraBoxes.Count; i++)
            {
                CameraBox b = _cameraBoxes[i];
                _cameraBoxes[i] = new CameraBox(b.MinX, b.MinY + lift, b.MinZ, b.MaxX, b.MaxY + lift, b.MaxZ);
            }
        }

        /// <summary>Sous-lot V2.24 : longueur (m) des morceaux d'un maillage posé au sol avant drapé (rues pavées, labours).</summary>
        private const double DrapeStep = 1.0;   // écart au sol de 5 cm au plus entre deux sommets (V224ReliefTests)

        /// <summary>
        /// V2.90 (essai joué du 1er décembre 2026, défaut 14 : la caméra passe dans les murs et les rochers) : un obstacle haut et compact
        /// du décor (mur, rocher, falaise, ruine) qui n'a pas reçu de boîte arrête aussi la caméra, à la hauteur de ce qui le dessine
        /// (CameraRules.FootprintBox). Pas les obstacles bas, les bois, les haies, ni les étals, tentes et puits (comme les bâtiments).
        /// </summary>
        private void ObstacleCameraBox(SpaceObstacle obstacle, int firstChild)
        {
            string id = obstacle.Id;
            if (obstacle.Low || _envers || StyleRules.FenceFor(id) == StyleFence.Hedge || id.StartsWith(AdventureSession.WaySignPrefix)) return;
            // Relecture indépendante de la PR #304 : une porte qui s'ouvre en jeu (barrière du moulin, GateSwing) n'a pas de boîte (elle
            // resterait fermée pour la caméra) ; l'Envers (formes flottantes) et les panneaux non plus.
            foreach ((string gate, GateSwing _) in _gates)
                if (gate == id) return;
            StyleBuilding kind = TownRules.BuildingFor(id);
            if (kind == StyleBuilding.Woods || !Blocks(kind)) return;
            float top = 0f;
            bool seen = false;
            // Seuls les modèles pleins comptent (pas les particules ni les lueurs, aux bornes larges).
            for (int i = firstChild; i < _root.transform.childCount; i++)
                foreach (MeshRenderer r in _root.transform.GetChild(i).GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled) continue;
                    top = seen ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                    seen = true;
                }
            if (!seen) return;
            var points = new List<(double X, double Z)>(obstacle.Points.Count);
            double cx = 0, cz = 0;
            foreach (GroundVector p in obstacle.Points)
            {
                points.Add((Raw(p.X.Raw), Raw(p.Z.Raw)));
                cx += Raw(p.X.Raw);
                cz += Raw(p.Z.Raw);
            }
            // Un obstacle posé sur son sol (drapé) est mesuré depuis ce sol, pas depuis zéro : un petit rocher sur une colline n'est pas haut.
            float ground = _draped && points.Count > 0 ? StyleWorld.StandHeight((float)(cx / points.Count), (float)(cz / points.Count)) : 0f;
            CameraBox? box = CameraRules.FootprintBox(points, top - ground);
            if (box.HasValue) _cameraBoxes.Add(new CameraBox(box.Value.MinX, ground, box.Value.MinZ, box.Value.MaxX, top, box.Value.MaxZ));
        }

        private void ObstacleShape(SpaceObstacle obstacle)
        {
            string id = obstacle.Id;
            if (_envers && EnversLieuObstacle(obstacle)) return;   // V2.52b : pièces des douze lieux, construites par case autour de la caméra
            if (_envers && EnversObstacle(obstacle)) return;   // V2.51b : arbres morts, ruines inversées, éclats noirs, autel de l'Aube
            // V3.23.13 : les côtés de la cage de la garde (obstacles bas) sont dessinés avec la cage, barreaux, toit et porte (StageFiguresView).
            if (GuardCage.IsBar(id)) return;
            if (MouthCovers(id)) return;   // V3.27.1 : la bouche de la mine, posée avec les entrées (MouthDecor), à la place de la palissade
            List<Vector3> points = obstacle.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList();
            // V3.15.4 : falaises, cabanes du pêcheur et du bûcheron, tanière et pierres des druides prennent les modèles de leur kit ; sans eux, l'habit d'avant.
            if (ValleyObstacle(obstacle, points)) return;
            if (CampagneObstacle(obstacle, points)) return;   // V3.29.0 : pierres taillées (carrière, ruines, ponts), maison du berger
            // Relecture indépendante de la PR #167 : gorge et ravins de la surface étendue, en creux de roche sombre (prisme bas, non occultant).
            if (StyleRules.Ravine(id))
            {
                Prism(id, points, 0.08f, Built(StyleSurface.Stone, new Color(0.22f, 0.2f, 0.18f), out float ravineTile), false, ravineTile);
                return;
            }
            if (id.StartsWith("riviere"))
            {
                // Essai réaliste (27 octobre 2026) : la vraie eau coule sous le sol, entre ses berges (le lit est creusé dans le terrain).
                Material water = WinterLook.IceWater(id) ? _ice : _water;   // V2.44.3 : seule la bande du lac gèle
                if (_rivers.Count > 0)
                {
                    WaterSurface(id, points, water);
                    return;
                }
                // Eau : prisme bas (la rivière arrête la marche et, au 11.6, la vue : un seul genre d'obstacle dans le moteur).
                Prism(id, points, 0.12f, water, false, 4f);
                return;
            }
            // V3.15.1 : l'abbaye en ruine des Vallons prend les modules de son kit (nef, cloître, enceinte…) ; sans le kit, l'habit d'avant.
            if (!_envers && AbbeyObstacle(obstacle, points)) return;
            // V3.15.2 : cabanes sur pilotis, roselières et ruine de l'île du marais du lac (kit du lac) ; sans leur modèle, l'habit d'avant.
            if (LakeObstacle(obstacle, points)) return;
            // V3.15.6 : treuil, maisons de mineur, chapelle, donjon, tours, tentes, cage, pierres levées, éclats, arche, refuge et poste de
            // péage prennent les modèles de leur kit ; sans eux, l'habit d'avant.
            if (FortMineObstacle(obstacle, points)) return;
            // V3.15.5 : château, tours, pressoir, chai, bergerie, enclos et cairns prennent les modèles de leur kit ; sans eux, l'habit d'avant.
            if (CoteauxObstacle(obstacle, points)) return;
            // V2.30.2 : un obstacle du Bourg fortifié habillé par les modèles de l'atelier (posés par BourgDecor) n'a pas de forme faite par le code.
            // V2.30.5 : un tronçon du fossé est creusé dans le relief (GroundRelief.Moat) : sans ses modules, aucune forme.
            if (BourgModels.IsDitch(id) && !BourgCovers(id)) return;
            if (BourgCovers(id))
            {
                _draped = true;   // chaque pièce est posée sur son sol : pas de relèvement d'ensemble (Obstacle)
                return;
            }
            // V2.25 : le modèle de l'atelier d'un obstacle qui n'est pas un bâtiment du bourg (le moulin et sa roue, les palissades du camp)
            // passe avant le moulin de Tim0 et la palissade de rondins faite par le code.
            if (TownRules.BuildingFor(id) == StyleBuilding.None && OwnPiece(id, points)) return;
            // Essai réaliste (27 octobre 2026) : palissade de rondins pour les murs et la porte, haie d'arbustes pour les haies.
            StyleFence fence = StyleRules.FenceFor(id);
            if (fence == StyleFence.Palisade)
            {
                Palisade(id, points);
                return;
            }
            // V2.44.4 (vendanges) : les rangs de vigne du château ne sont plus des murets, mais des rangs de vigne en trois états.
            if (VineLook.IsRow(id))
            {
                VineRowShape(id, points);
                return;
            }
            // Essai réaliste 5 (choix de Damien du 27 octobre 2026 : « le mur de feuilles, je ne suis pas fan » → muret de pierres sèches).
            if (fence == StyleFence.Hedge)
            {
                DryStoneWall(id, points);
                return;
            }
            // Vallons agrandis : bois, maisons, auberge, chapelle, grange, puits, étals, tour de guet, tentes.
            StyleBuilding building = TownRules.BuildingFor(id);
            if (building == StyleBuilding.Woods)
            {
                Woods(id, points);
                return;
            }
            if (building != StyleBuilding.None)
            {
                Building(building, id, points);
                return;
            }
            if (id.StartsWith(AdventureSession.WaySignPrefix))
            {
                // Lot C (16 novembre 2026) : le panneau sur poteau de Tripo, planté au centre de l'obstacle, tourné d'après son identifiant.
                string sign = LotCModels.ForObstacle(id);
                // Revue Codex de la PR #197 : posé sur son sol (OnGround), il n'est pas relevé une seconde fois avec l'obstacle (Obstacle → Lift).
                if (sign != null && LotCLook.Place(_root.transform, sign, id, StyleWorld.OnGround(Center(points)), StyleRules.Variant(id, 360)) != null)
                {
                    _draped = true;
                    return;
                }
                // Sous-lot V2.30.1 : panneau d'un croisement : poteau de bois et planche (son texte est l'étiquette de WorldMarkers).
                Material wood = ArenaView.MakeMaterial(new Color(0.42f, 0.3f, 0.18f));
                Prism(id, points, 2.2f, wood, true);
                Vector3 post = Center(points);
                Box(id + " (planche)", post + Vector3.up * 1.9f, new Vector3(1.2f, 0.35f, 0.08f), wood, 1f);
                return;
            }
            if (id.StartsWith("arbre"))
            {
                // Essai de style : un arbre des packs à la place du tronc et de sa boule de feuillage (même emprise au moteur).
                // Essai réaliste 4 : hauteur des arbres réglée dans le catalogue (les arbres de Sketchfab sont grands).
                // V2.25.4 : l'arbre de l'atelier de l'essence du lieu passe devant (monté sur le relief par Obstacle, comme avant).
                Vector3 foot = Center(points);
                if (AtelierTree(AtelierTrees.Spot(foot.x, foot.z, TreeSource.Obstacle, _treeMap, _space.Obstacles), true, true) != null) return;
                GameObject tree = StyleLook.Decor(_root.transform, StyleSlot.Tree, id, Center(points), TreeHeight() * 0.8f);
                if (tree != null)
                {
                    AddModelOccluders(tree, plant: true);   // V3.23.25
                    return;
                }
                Prism(id, points, 2.4f, ArenaView.MakeMaterial(new Color(0.36f, 0.25f, 0.15f)), true);
                Vector3 c = Center(points);
                GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                leaves.name = id + " (feuillage)";
                Object.Destroy(leaves.GetComponent<Collider>());
                leaves.transform.SetParent(_root.transform, false);
                leaves.transform.position = c + Vector3.up * 3.2f;
                leaves.transform.localScale = new Vector3(3.2f, 2.8f, 3.2f);
                leaves.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(new Color(0.2f, 0.45f, 0.18f));
                AddOccluder(leaves.transform, false, c + new Vector3(-1.6f, 1.8f, -1.6f), c + new Vector3(1.6f, 4.6f, 1.6f));
                _occluders[_occluders.Count - 1].Plant = true;   // V3.23.25 : boule de feuillage
                return;
            }
            if (id.StartsWith("moulin"))
            {
                // Essai réaliste (choix de Damien du 27 octobre 2026) : le moulin de Sketchfab, sa tour sur l'emprise, ses ailes qui tournent.
                float side = Mathf.Min(points.Max(p => p.x) - points.Min(p => p.x), points.Max(p => p.z) - points.Min(p => p.z));
                GameObject mill = StyleLook.Building(_root.transform, StyleProp.Mill, id, Center(points), 0f, side);
                if (mill != null)
                {
                    // V3.11 (essai joué du 9 décembre 2026, défaut 5 : sous l'avant-toit, côté rivière, le dessous du toit couvrait la moitié à deux
                    // tiers de l'écran) : la caméra dans la boîte du moulin le fait passer en transparence, comme le porche d'une maison (V3.00).
                    AddModelOccluders(mill, true);
                    return;
                }
                Material walls = Built(StyleSurface.Plaster, new Color(0.62f, 0.58f, 0.5f), out float wallTile);
                Prism(id, points, 6f, walls, true, wallTile);
                Vector3 c = Center(points);
                float half = points.Max(p => Mathf.Max(Mathf.Abs(p.x - c.x), Mathf.Abs(p.z - c.z)));
                Material tiles = Built(StyleSurface.Roof, new Color(0.45f, 0.2f, 0.15f), out float roofTile);
                GameObject roof = Box(id + " (toit)", c + Vector3.up * 6.6f, new Vector3(half * 2.2f, 1.2f, half * 2.2f), tiles, roofTile);
                AddOccluder(roof.transform, false, c + new Vector3(-half * 1.1f, 6f, -half * 1.1f), c + new Vector3(half * 1.1f, 7.2f, half * 1.1f));
                // Ailes du moulin, sur la face sud (essai réaliste : en planches).
                Material wood = Built(StyleSurface.Wood, new Color(0.5f, 0.38f, 0.25f), out float sailTile);
                Vector3 hub = new Vector3(c.x, 4.5f, c.z - half - 0.3f);
                GameObject a = Block(id + " (aile 1)", hub, new Vector3(7f, 0.4f, 0.1f), Own(Tiled(wood, 7f / sailTile, 0.4f / sailTile)));
                GameObject b = Block(id + " (aile 2)", hub, new Vector3(0.4f, 7f, 0.1f), Own(Tiled(wood, 0.4f / sailTile, 7f / sailTile)));
                a.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
                b.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
                AddOccluder(a.transform, false, hub - new Vector3(3.5f, 3.5f, 0.2f), hub + new Vector3(3.5f, 3.5f, 0.2f));
                AddOccluder(b.transform, false, hub - new Vector3(3.5f, 3.5f, 0.2f), hub + new Vector3(3.5f, 3.5f, 0.2f));
                return;
            }
            // Essai réaliste 5 : les piliers sont les poteaux de l'abri, construits avec lui (Roof).
            if (id.StartsWith("pilier")) return;
            // Essai réaliste 5 (« le gros bloc en brique, je ne sais pas à quoi il sert » : c'est le front de taille de la carrière) : une
            // paroi de gros rochers sur son emprise.
            // Sous-lot V2.28c : l'éboulement et les falaises de la surface étendue, de même (une paroi de rochers sur leur emprise).
            if (StyleRules.RockFace(id) && QuarryFace(id, points, StyleWorld.HasRelief && !GroundRelief.Builds(obstacle))) return;
            // Sous-lot V2.11 (5e vague) : les pierres du Seuil sont les menhirs aux runes lumineuses de DragonJojo, sur leur emprise ; sans
            // eux, un rocher des packs comme avant.
            if (StyleRules.Key(id).StartsWith("pierreseuil", System.StringComparison.Ordinal) && Wave5View.Has(Wave5Role.Menhir))
            {
                float span = Mathf.Max(points.Max(p => p.x) - points.Min(p => p.x), points.Max(p => p.z) - points.Min(p => p.z));
                GameObject menhir = Wave5View.Place(_root.transform, Wave5Role.Menhir, id, Center(points), StyleRules.Variant(id, 360),
                    Mathf.Clamp(span * 1.6f, 2f, 3.5f));
                if (menhir != null)
                {
                    AddModelOccluders(menhir);
                    return;
                }
            }
            // Essai de style : un rocher des packs sur l'emprise des blocs de la carrière et des pierres du Seuil.
            if (StyleRules.ForObstacle(id) == StyleSlot.Rock)
            {
                float width = Mathf.Max(points.Max(p => p.x) - points.Min(p => p.x), points.Max(p => p.z) - points.Min(p => p.z));
                GameObject rock = StyleLook.Decor(_root.transform, StyleSlot.Rock, id, Center(points), 0f, width * 1.1f);
                if (rock != null)
                {
                    RockLook(rock);   // V3.15.8 : rochers du catalogue assombris et réchauffés (presque blancs au soleil)
                    AddModelOccluders(rock);
                    return;
                }
            }
            Prism(id, points, 2f, Built(StyleSurface.Stone, new Color(0.45f, 0.42f, 0.38f), out float blockTile), true, blockTile);
        }

        /// <summary>
        /// V2.91 (essai du 1er décembre 2026 : les plantes prenaient 2 s à chaque entrée dans les Vallons) : places des plantes retenues au
        /// chargement, posées ensuite par lots à chaque image, les plus proches de la caméra d'abord (<see cref="PlantStep"/>), comme le Bourg.
        /// </summary>
        private readonly List<(string Name, Vector3 At, float Size)> _plantPending = new List<(string, Vector3, float)>();
        private int[] _plantOrder;
        private int _plantNext;
        private readonly System.Diagnostics.Stopwatch _plantWatch = new System.Diagnostics.Stopwatch();

        /// <summary>Essai du 23 décembre 2026 : plantes posées et leur place : celles qu'une crue noie se cachent (<see cref="FieldMask"/>).</summary>
        private readonly List<(GameObject Look, float X, float Z)> _planted = new List<(GameObject, float, float)>();
        private int _drownSeen;

        private void DrownPlants()
        {
            if (_drownSeen == FieldMask.Version) return;
            _drownSeen = FieldMask.Version;
            foreach ((GameObject look, float x, float z) in _planted)
            {
                bool shown = !FieldMask.Drowned(x, z);
                if (look != null && look.activeSelf != shown) look.SetActive(shown);
            }
        }

        /// <summary>V2.91 : pose les plantes retenues, dans le budget d'une image (celui des cases du sol), les plus proches d'abord.</summary>
        private void PlantStep(Vector3 camera)
        {
            if (_plantPending.Count == 0) return;
            if (_bourgPending.Count > 0) return;   // un seul budget par image : le Bourg d'abord, les plantes ensuite
            if (_plantOrder == null)
            {
                var spots = new List<(double X, double Z)>(_plantPending.Count);
                foreach ((string _, Vector3 at, float _) in _plantPending) spots.Add((at.x, at.z));
                _plantOrder = BourgBuild.Order(spots, camera.x, camera.z);
                _plantNext = 0;
            }
            double budget = StreamingProfile.For(DeviceQuality.Tier).BudgetMs;
            _plantWatch.Restart();
            int built = 0;
            while (_plantNext < _plantOrder.Length && BourgBuild.Continue(built, _plantWatch.Elapsed.TotalMilliseconds, budget))
            {
                (string name, Vector3 at, float size) = _plantPending[_plantOrder[_plantNext++]];
                GameObject plant = StyleLook.Decor(_root.transform, StyleSlot.Plant, name, at, size, 0f, true);
                SmallCasters(plant);   // comme le décor posé au chargement
                if (_envers && plant != null) DarkenUnder(plant);
                if (plant != null)
                {
                    _planted.Add((plant, at.x, at.z));
                    if (FieldMask.Drowned(at.x, at.z)) plant.SetActive(false);
                }
                built++;
            }
            _plantWatch.Stop();
            if (_plantNext < _plantOrder.Length) return;
            _plantPending.Clear();
            _plantOrder = null;
            _plantNext = 0;
        }

        /// <summary>Essai du 28 décembre 2026 : la plante toucherait un étal d'artisan ou son décor (<see cref="StallGround"/>).</summary>
        private bool OnStall(float x, float z) => _treeMap != null && _treeMap.Stalls.Covers(x, z, StallGround.PlantMargin);

        /// <summary>
        /// Essai de style : quelques plantes basses semées sur le sol praticable, hors des obstacles (simple décor : elles n'arrêtent rien,
        /// le moteur ne les connaît pas). Places tirées d'une suite fixe : les mêmes à chaque lancement ; posées ensuite par <see cref="PlantStep"/>.
        /// </summary>
        private void Plants(CombatSpace space)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || catalog.Plants == null || catalog.Plants.Length == 0) return;
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            if (_window)
            {
                WindowPlants(catalog, minX, minZ, maxX, maxZ);
                return;
            }
            uint seed = 12345;
            float Next()
            {
                seed = seed * 1664525u + 1013904223u;
                return (seed >> 8) / 16777216f;
            }
            // Essai réaliste : nombre réglé dans le catalogue (moitié sur téléphone), plantes à leur taille réelle quand elle est plausible.
            // Vallons agrandis : le nombre suit la surface (celle des premiers Vallons, 84 × 58 m, porte le nombre du catalogue ; quatre fois
            // au plus), ni sur les routes ni dans les champs.
            float area = (maxX - minX) * (maxZ - minZ);
            bool phone = Application.isMobilePlatform;
            int wanted = Mathf.RoundToInt(catalog.PlantCount * DeviceQuality.Scene.Plants * Mathf.Clamp(area / 4872f, 1f, phone ? 2f : 4f));   // V2.63
            int placed = 0;
            for (int i = 0; i < wanted * 8 && placed < wanted; i++)
            {
                float x = Mathf.Lerp(minX + 1f, maxX - 1f, Next()), z = Mathf.Lerp(minZ + 1f, maxZ - 1f, Next());
                if (InObstacle(x, z, 1f) || InField(x, z, 1f) || OnSquare(x, z, 1f) || OnStall(x, z) || TownRules.RoadAt(x, z, _roads).Edge < 0.6) continue;
                _plantPending.Add(("plante" + placed, new Vector3(x, Ground(x, z, 0.3f), z), 0.6f + 0.4f * Next()));   // V2.24 ; V2.91 : posée par lots
                placed++;
            }
        }

        /// <summary>
        /// Relecture indépendante de la PR #166 : les plantes d'une fenêtre de l'aire, tirées par case de 32 m du monde (graine de la case) :
        /// une case garde les mêmes plantes d'une fenêtre à l'autre (aucune couture au passage). Même densité qu'une aire entière.
        /// </summary>
        private void WindowPlants(StyleCatalog catalog, float minX, float minZ, float maxX, float maxZ)
        {
            const float Cell = 32f;
            bool phone = Application.isMobilePlatform;
            float perCell = catalog.PlantCount * DeviceQuality.Scene.Plants / 4872f * Cell * Cell;   // V2.63
            int placed = 0;
            for (int cx = Mathf.FloorToInt(minX / Cell); cx <= Mathf.FloorToInt(maxX / Cell); cx++)
                for (int cz = Mathf.FloorToInt(minZ / Cell); cz <= Mathf.FloorToInt(maxZ / Cell); cz++)
                {
                    uint seed = unchecked((uint)(cx * 73856093) ^ (uint)(cz * 19349663) ^ 12345u);
                    float Next()
                    {
                        seed = seed * 1664525u + 1013904223u;
                        return (seed >> 8) / 16777216f;
                    }
                    int wanted = Mathf.RoundToInt(perCell);
                    for (int i = 0, here = 0; i < wanted * 8 && here < wanted; i++)
                    {
                        float x = (cx + Next()) * Cell, z = (cz + Next()) * Cell, size = 0.6f + 0.4f * Next();
                        if (x < minX + 1f || x > maxX - 1f || z < minZ + 1f || z > maxZ - 1f) continue;
                        if (InObstacle(x, z, 1f) || InField(x, z, 1f) || OnSquare(x, z, 1f) || OnStall(x, z) || TownRules.RoadAt(x, z, _roads).Edge < 0.6) continue;
                        _plantPending.Add(("plante_" + cx + "_" + cz + "_" + here, new Vector3(x, Ground(x, z, 0.3f), z), size));   // V2.91 : posée par lots
                        here++;
                        placed++;
                    }
                }
        }

        /// <summary>
        /// Essai réaliste : la forêt autour de l'aire (hors de l'aire : le moteur ne la connaît pas, elle n'arrête rien), sur le terrain qui
        /// déborde de l'aire ; le tiers des arbres sur téléphone. Places fixes (<see cref="StyleRules.Forest"/>).
        /// </summary>
        private void Forest(CombatSpace space)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            bool atelier = catalog != null && catalog.HasAtelierTrees;   // V2.25.4
            if (catalog == null || (catalog.Trees == null || catalog.Trees.Length == 0) && !atelier) return;
            // Vallons agrandis : le nombre d'arbres suit le tour de l'aire (celui des premiers Vallons, 284 m, porte le nombre du catalogue).
            // Relecture indépendante de la PR #166 : la lisière d'après l'aire entière (mêmes arbres d'une fenêtre à l'autre, aucune couture) ;
            // une fenêtre ne pose que ceux qui la bordent.
            float perimeter = 2f * (float)(_whole.MaxX - _whole.MinX + _whole.MaxZ - _whole.MinZ);
            bool phone = Application.isMobilePlatform;
            int count = Mathf.RoundToInt((phone ? catalog.ForestTrees / 3 : catalog.ForestTrees * DeviceQuality.Scene.Forest) * Mathf.Clamp(perimeter / 284f, 1f, phone ? 2f : 3.5f));   // V2.63
            var spots = StyleRules.Forest(_whole.MinX, _whole.MinZ, _whole.MaxX, _whole.MaxZ, catalog.ForestMargin, count);
            float near = catalog.ForestMargin + 2f;
            float sx0 = Raw(space.Min.X.Raw) - near, sz0 = Raw(space.Min.Z.Raw) - near, sx1 = Raw(space.Max.X.Raw) + near, sz1 = Raw(space.Max.Z.Raw) + near;
            bool debris = catalog.Debris != null && catalog.Debris.Length > 0;
            for (int i = 0; i < spots.Count; i++)
            {
                // Sous-lot V2.28c : la lisière n'est plantée qu'au-delà des vrais bords de l'aire (pas au bord d'une fenêtre, en plein monde).
                if (spots[i].X >= _whole.MinX && spots[i].X <= _whole.MaxX && spots[i].Z >= _whole.MinZ && spots[i].Z <= _whole.MaxZ) continue;
                if (spots[i].X < sx0 || spots[i].X > sx1 || spots[i].Z < sz0 || spots[i].Z > sz1) continue;   // loin de la fenêtre
                string id = "lisiere" + i;
                var at = new Vector3((float)spots[i].X, Ground((float)spots[i].X, (float)spots[i].Z, 0.4f), (float)spots[i].Z);   // V2.24 : sur les collines
                // Une place sur quatre : du bois mort (souche, tronc couché) à sa taille réelle, s'il y en a.
                // V2.25.4 : l'arbre de l'atelier de l'essence du lieu le plus proche, s'il y en a.
                GameObject look = debris && i % 4 == 3
                    ? StyleLook.Decor(_root.transform, StyleSlot.Debris, id, at, 1f, 0f, true)
                    : atelier ? AtelierTree(AtelierTrees.Spot(spots[i].X, spots[i].Z, TreeSource.Edge, _treeMap, space.Obstacles), false)
                    : StyleLook.Decor(_root.transform, StyleSlot.Tree, id, at, TreeHeight() * (0.75f + 0.005f * StyleRules.Variant(id, 101)));
                // Revue Codex de la PR #56 : en vue 2, la caméra (6 m derrière le Bastion) peut entrer dans la lisière quand il longe le bord ;
                // ces arbres sont coupés comme ceux des obstacles quand ils le cachent. V3.23.25 : un arbre (pas le bois mort) est une plante.
                if (look != null) AddModelOccluders(look, plant: !(debris && i % 4 == 3));
            }
        }

        // --- Vallons agrandis : bourg, bois, rues pavées, champs -------------------------------------------------------------

        /// <summary>
        /// Vallons agrandis : un bâtiment fait par le code (<see cref="TownShapes.Building"/>) sur l'emprise de son obstacle, sa porte vers
        /// la route la plus proche, habillé des matières du catalogue (crépi, pierre, planches, tuiles) ; abaissé comme un mur quand il
        /// cache le joueur.
        /// </summary>
        private void Building(StyleBuilding kind, string id, List<Vector3> points)
        {
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            // Intérieurs : un bâtiment qui a une porte tourne sa façade vers elle (on la voit où l'on entre) ; sinon vers la route.
            bool hasDoor = _doors.Any(d => d.Building == id);
            (int, int) facing = TownRules.FacingOf(id, x0, z0, x1, z1, _roads, _doors);
            // V2.17 : le modèle de l'atelier fait pour ce bâtiment, s'il y en a un et qu'il tient sur son emprise ; il a sa propre lanterne.
            bool own = OwnBuilding(kind, id, x0, z0, x1, z1, facing);
            DoorLantern(kind, id, x0, z0, x1, z1, facing, own);   // sous-lot V2.1 : sa lanterne de porte, allumée la nuit
            if (own) return;
            // Essai réaliste 8 : le vrai bâtiment de Sketchfab s'il y en a un de ce genre dans le catalogue.
            if (ModelBuilding(kind, id, x0, z0, x1, z1, facing, hasDoor)) return;
            Material plaster = Built(StyleSurface.Plaster, new Color(0.86f, 0.82f, 0.74f), out float plasterTile);
            Material stone = Built(StyleSurface.Stone, new Color(0.5f, 0.48f, 0.44f), out float stoneTile);
            Material wood = Built(StyleSurface.Wood, new Color(0.42f, 0.3f, 0.19f), out float woodTile);
            Material roof = RoofMaterial(TownShapes.RoofLookOf(kind, id), out float roofTile);
            var footprint = points.Select(p => ((double)p.x, (double)p.z)).ToList();
            StyleBuildingShapes shapes = TownShapes.Building(kind, footprint, id, facing, plasterTile, stoneTile, woodTile, roofTile);
            Material walls = shapes.WallSurface == StyleSurface.Stone ? stone : shapes.WallSurface == StyleSurface.Wood ? wood : plaster;
            var go = new GameObject(id + " (bâtiment)");
            go.transform.SetParent(_root.transform, false);
            var parts = new (StyleMesh Mesh, Material Material, string Name)[]
            {
                (shapes.Walls, walls, "murs"), (shapes.Stone, stone, "pierre"), (shapes.Wood, wood, "bois"), (shapes.Roof, roof, "toit"),
                (shapes.Cloth, Plain(ClothColor(shapes.ClothColor)), "toile"), (shapes.ClothStripes, Plain(new Color(0.9f, 0.85f, 0.72f)), "bandes"),
                (shapes.Dark, Plain(new Color(0.045f, 0.045f, 0.05f)), "ouvertures"),
                (shapes.Windows, WindowGlass(), "fenêtres"),   // sous-lot V2.1 : allumées la nuit
            };
            foreach ((StyleMesh mesh, Material material, string name) in parts)
                if (mesh.Triangles.Count > 0) Shape(id + " (" + name + ")", mesh, material, go.transform);
            _occluders.Add(new Occluder { Transform = go.transform, Lower = true, Min = new Vector3(x0, 0f, z0), Max = new Vector3(x1, (float)shapes.Top, z1) });
            if (Blocks(kind)) _cameraBoxes.Add(new CameraBox(x0, 0, z0, x1, shapes.Top, z1));
        }

        /// <summary>
        /// Sous-lot V2.12.6 : bâtiments qui arrêtent la caméra (on ne voit pas à travers leurs murs) ; les étals, tentes et puits, bas ou
        /// ouverts, restent traversés (leur fondu suffit).
        /// </summary>
        private static bool Blocks(StyleBuilding kind) => kind != StyleBuilding.Stall && kind != StyleBuilding.Tent && kind != StyleBuilding.Well;

        /// <summary>
        /// Essai réaliste 8 (demande de Damien du 28 octobre 2026 : de vrais bâtiments en 3D) : un modèle de Sketchfab du genre
        /// <paramref name="kind"/>, choisi et posé par <see cref="TownModels.Pick"/> (face vers la route, pied ajusté à l'emprise, étiré
        /// d'un quart au plus), une maison sur deux en miroir ; abaissé comme un mur quand il cache le joueur. False sans modèle de ce genre
        /// (le bâtiment fait par le code reste).
        /// </summary>
        private bool ModelBuilding(StyleBuilding kind, string id, float x0, float z0, float x1, float z1, (int X, int Z) facing, bool locked = false)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return false;
            List<BuildingLook> models = catalog.BuildingsOf(kind);
            if (models.Count == 0) return false;
            var feet = models.Select(m => ((double)m.Size.x, (double)m.Size.y)).ToList();
            (int index, (int X, int Z) face, ModelFit fit) = TownModels.Pick(id, x1 - x0, z1 - z0, facing, feet, TownModels.Overflow(kind), locked);
            // Relecture indépendante de l'essai 8 : une pose de repli trop déformée laisse le bâtiment fait par le code.
            if (index < 0 || !TownModels.Usable(fit)) return false;
            PlaceModel(kind, id, x0, z0, x1, z1, models[index].Model, face, fit, kind == StyleBuilding.House && TownModels.Mirrored(id));
            return true;
        }

        /// <summary>
        /// Sous-lot V2.17 (décision de Damien du 9 novembre 2026 : « créer nous-mêmes les modèles 3D ») : le modèle de l'atelier dédié à
        /// l'obstacle <paramref name="id"/> (<see cref="StyleCatalog.OwnBuilding"/>), façade verrouillée vers <paramref name="facing"/> (la
        /// porte), jamais en miroir (l'enseigne peinte se lirait à l'envers), pied ajusté par <see cref="TownModels.Fit"/>. False sans modèle
        /// ou si la pose n'est pas utilisable : la suite (Sketchfab, puis le bâtiment fait par le code) reste.
        /// </summary>
        private bool OwnBuilding(StyleBuilding kind, string id, float x0, float z0, float x1, float z1, (int X, int Z) facing)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            BuildingLook own = catalog != null ? catalog.OwnBuilding(id) : null;
            if (own == null) return false;
            // V2.18 : échelle 1, pivot (centre du pied des murs) au centre de l'emprise, tourné vers la porte ; les débords sortent.
            // Revue Codex de la PR #145 : les exceptions d'orientation de l'atelier (la grange) valent aussi pour les bâtiments du bourg.
            facing = TownModels.OwnFacing(id, facing);
            GameObject model = PlaceModel(kind, id, x0, z0, x1, z1, own.Model, facing, TownModels.OwnFit(facing), false, true);
            FacadeLook(model, own.Model.name);   // V3.26.3 : bords nets, détail de près, fenêtres du soir
            OwnParts(own, model, facing);
            return true;
        }

        /// <summary>
        /// V2.25 : modèle de l'atelier d'un obstacle qui n'est pas un bâtiment du bourg (<see cref="TownRules.BuildingFor"/> : aucun) : le
        /// moulin (sa roue qui tourne, l'eau de son bief qui coule) et les palissades du camp, face extérieure hors du camp
        /// (<see cref="TownModels.OwnFacing"/>). Les palissades n'arrêtent pas la caméra, comme la palissade de rondins faite par le code.
        /// False sans modèle de l'atelier pour <paramref name="id"/>.
        /// </summary>
        private bool OwnPiece(string id, List<Vector3> points, bool openGate = false)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            BuildingLook own = catalog != null ? catalog.OwnBuilding(id) : null;
            if (own == null) return false;
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            // V2.25.2 : une pierre du Seuil tourne sa face gravée vers le centre du triangle des trois pierres (lacet quelconque).
            if (AtelierDecor.IsSeuilStone(id))
            {
                OwnStone(id, x0, z0, x1, z1, own);
                return true;
            }
            (int X, int Z) facing = TownModels.OwnFacing(id, TownRules.FacingOf(id, x0, z0, x1, z1, _roads, _doors));
            StyleBuilding kind = StyleRules.FenceFor(id) == StyleFence.Palisade ? StyleBuilding.Stall : StyleBuilding.None;
            GameObject model = PlaceModel(kind, id, x0, z0, x1, z1, own.Model, facing, TownModels.OwnFit(facing), false, true);
            FacadeLook(model, own.Model.name);   // V3.26.3 : le moulin et la tour ; sans effet sur les palissades, les ruines et la carrière
            OwnParts(own, model, facing);
            Gate(id, model, openGate);   // V2.25.2 : vantaux et chaînes de la barrière du moulin
            if (StyleRules.Key(id) == "frontdetaille") _quarryFront = (x0, z0, x1, z1, facing);
            return true;
        }

        // --- V2.25.2 : pierres du Seuil, barrière du moulin, carrière (modèles de l'atelier) ------------------------------------------

        /// <summary>Matériaux lumineux des pierres du Seuil (copies, détruites avec elles), lueur montrée (−1 : à poser).</summary>
        private readonly List<Material> _seuilGlow = new List<Material>();

        /// <summary>
        /// Revue Codex de la PR #147 : occulteurs des pierres du Seuil ; leurs copies transparentes (<see cref="PrepareFade"/>, pierre qui
        /// cache le personnage) suivent aussi la lueur, et restent détruites avec les autres copies (<see cref="ReleaseFade"/>).
        /// </summary>
        private readonly List<Occluder> _seuilOccluders = new List<Occluder>();
        private float _shownSeuilGlow = -1f;
        private int _seuilStones;

        /// <summary>Barrières de l'atelier (obstacle de leur passage) ; relues deux fois par seconde.</summary>
        private readonly List<(string Id, GateSwing Swing)> _gates = new List<(string, GateSwing)>();
        private float _gatePoll;
        private bool _gatesSynced;

        /// <summary>Emprise et face exploitée du front de taille de l'atelier, s'il est posé.</summary>
        private (float X0, float Z0, float X1, float Z1, (int X, int Z) Facing)? _quarryFront;

        /// <summary>
        /// V2.25.2 : un menhir de l'atelier au centre de son emprise, sa face gravée tournée vers le centre du triangle des pierres
        /// (<see cref="AtelierDecor.SeuilStoneYaw"/>). Ses fissures et ses éclats luisent (copie de sa matière, carte d'émission) d'après la
        /// lumière du monde (<see cref="Night"/>, <see cref="AtelierDecor.SeuilGlow"/>), sans lumière ajoutée : pas de halo.
        /// </summary>
        private void OwnStone(string id, float x0, float z0, float x1, float z1, BuildingLook own)
        {
            var center = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            (double X, double Z)? heart = AtelierDecor.SeuilCenter(_space.Obstacles);
            float yaw = heart != null ? (float)AtelierDecor.SeuilStoneYaw(center.x, center.z, heart.Value) : 0f;
            var go = new GameObject(id + " (pierre du Seuil)");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject model = Object.Instantiate(own.Model, go.transform, false);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            MaterialCopies copies = model.AddComponent<MaterialCopies>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                Material m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_EmissionColor") || m.GetTexture("_EmissionMap") == null) continue;
                var glow = new Material(m) { name = m.name + " (lueur)" };
                glow.EnableKeyword("_EMISSION");
                r.sharedMaterial = glow;
                copies.Copies.Add(glow);
                _seuilGlow.Add(glow);
            }
            int firstOccluder = _occluders.Count;
            AddModelOccluders(model);
            for (int i = firstOccluder; i < _occluders.Count; i++) _seuilOccluders.Add(_occluders[i]);
            _seuilStones++;
        }

        /// <summary>V2.25.2 : lueur des pierres du Seuil d'après la part d'allumage des lanternes du monde (à chaque image dehors).</summary>
        private void SeuilGlow(float lamps)
        {
            if (_seuilGlow.Count == 0 || Mathf.Abs(lamps - _shownSeuilGlow) <= 0.002f) return;
            _shownSeuilGlow = lamps;
            Color emission = Color.white * (float)AtelierDecor.SeuilGlow(lamps);
            foreach (Material m in _seuilGlow)
                if (m != null) m.SetColor("_EmissionColor", emission);
            // Revue Codex de la PR #147 : les copies transparentes d'une pierre en fondu (faites d'une matière lumineuse) aussi.
            foreach (Occluder o in _seuilOccluders)
            {
                if (o.Faded == null || o.Clear == null) continue;   // pas de fondu préparé (ou copies déjà détruites)
                for (int i = 0; i < o.Clear.Length; i++)
                    for (int k = 0; k < o.Clear[i].Length; k++)
                    {
                        Material m = o.Clear[i][k];
                        if (m != null && m.HasProperty("_EmissionColor") && m.GetTexture("_EmissionMap") != null) m.SetColor("_EmissionColor", emission);
                    }
            }
        }

        /// <summary>V2.25.2 : cercle de cailloux et touffes d'herbe pâle, seulement autour des pierres de l'atelier.</summary>
        private void SeuilDecor(CombatSpace space)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (_seuilStones == 0 || catalog == null) return;
            (double X, double Z)? heart = AtelierDecor.SeuilCenter(space.Obstacles);
            if (heart == null) return;
            foreach (DecorSpot spot in AtelierDecor.SeuilPebbles(heart.Value, space.Obstacles, _roads)) DecorPiece(catalog, spot, false);
            foreach (DecorSpot spot in AtelierDecor.SeuilTufts(space.Obstacles)) DecorPiece(catalog, spot, false);
        }

        /// <summary>V2.25.2 : chèvre, traîneau, outils et tas d'éclats devant le front de taille de l'atelier.</summary>
        private void QuarryDecor()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (_quarryFront == null || catalog == null) return;
            var f = _quarryFront.Value;
            foreach (DecorSpot spot in AtelierDecor.QuarryProps(f.X0, f.Z0, f.X1, f.Z1, f.Facing))
                if (!QuarrySpoil(spot)) DecorPiece(catalog, spot, true);   // V3.29.0 : le tas d'éclats en pierrailles
        }

        /// <summary>V2.25.2 : un petit décor de l'atelier à sa place (pivot au sol), tourné, à son échelle ; rien sans son modèle.</summary>
        private void DecorPiece(StyleCatalog catalog, DecorSpot spot, bool occludes)
        {
            GameObject prefab = catalog.OwnDecorPiece(spot.Piece);
            if (prefab == null) return;
            var holder = new GameObject(prefab.name + " (décor)");
            holder.transform.SetParent(_root.transform, false);
            // V2.24 : sur le sol affiché, au plus bas sous son pied (AtelierDecor.Foot) : rien ne flotte.
            float x = (float)spot.X, z = (float)spot.Z;
            holder.transform.position = new Vector3(x, Ground(x, z, (float)AtelierDecor.Foot(spot.Piece)), z);
            holder.transform.rotation = Quaternion.Euler(0f, (float)spot.Yaw, 0f);
            holder.transform.localScale = Vector3.one * (float)spot.Scale;
            GameObject piece = Object.Instantiate(prefab, holder.transform, false);
            foreach (Collider c in piece.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (occludes) AddModelOccluders(piece);
        }

        /// <summary>
        /// V2.25.2 : vantaux et chaînes d'un modèle de l'atelier qui en a (la barrière du moulin, objets « Vantail_G », « Vantail_D »,
        /// « Chaine_Fermee », « Chaine_Ouverte ») : chaque vantail est accroché à un axe posé sur sa charnière
        /// (<see cref="AtelierDecor.GatePivot"/>), la chaîne pendante suit le vantail gauche ; <see cref="GateSwing"/> les anime.
        /// </summary>
        private void Gate(string id, GameObject model, bool open)
        {
            if (model == null) return;
            Transform g = null, d = null;
            GameObject closed = null, opened = null;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                switch (AtelierDecor.GatePart(t.name))
                {
                    case "G": if (g == null) g = t; break;
                    case "D": if (d == null) d = t; break;
                    case "fermee": if (closed == null) closed = t.gameObject; break;
                    case "ouverte": if (opened == null) opened = t.gameObject; break;
                }
            if (g == null && d == null) return;
            GateSwing swing = model.AddComponent<GateSwing>();
            swing.LeafG = Hinge(g, "G", model);
            swing.LeafD = Hinge(d, "D", model);
            if (opened != null && swing.LeafG != null) opened.transform.SetParent(swing.LeafG, true);
            swing.ChainClosed = closed;
            swing.ChainOpen = opened;
            swing.Snap(open);
            _gates.Add((id, swing));
        }

        private static Transform Hinge(Transform leaf, string side, GameObject model)
        {
            (double X, double Z)? at = AtelierDecor.GatePivot(side);
            if (leaf == null || at == null) return null;
            Transform frame = model.transform.parent;
            var hinge = new GameObject(leaf.name + " (axe)").transform;
            hinge.SetParent(frame, false);
            hinge.localPosition = model.transform.localPosition + new Vector3((float)at.Value.X, 0f, (float)at.Value.Z);
            leaf.SetParent(hinge, true);
            return hinge;
        }

        /// <summary>V2.25.2 : barrière d'un passage déjà ouvert (son obstacle n'est plus dans l'espace) : posée ouverte.</summary>
        private void OpenGates(CombatSpace space, AdventureMap map)
        {
            if (map == null) return;
            foreach (SpaceObstacle gate in map.Gates)
            {
                if (space.Obstacles.Any(o => o.Id == gate.Id) || TownRules.BuildingFor(gate.Id) != StyleBuilding.None) continue;
                int children = _root.transform.childCount, occluders = _occluders.Count, boxes = _cameraBoxes.Count;
                if (!OwnPiece(gate.Id, gate.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList(), true)) continue;
                // Sur son replat (GroundRelief garde celui des portes des passages), comme un obstacle (Obstacle).
                if (StyleWorld.HasRelief)
                    Lift(children, occluders, boxes, Ground(Raw((gate.Points.Min(p => p.X.Raw) + gate.Points.Max(p => p.X.Raw)) / 2),
                        Raw((gate.Points.Min(p => p.Z.Raw) + gate.Points.Max(p => p.Z.Raw)) / 2), 0.4f));
            }
        }

        /// <summary>
        /// V2.25.2 : la barrière du moulin suit le registre du monde (relu deux fois par seconde) : elle s'ouvre doucement dès que la quête
        /// ouvre le passage (<see cref="AdventureSession.GateOpen"/>). Relecture de la PR #147 : à la première lecture après la construction
        /// de la vue, elle est posée d'un coup dans l'état du passage (<see cref="AtelierDecor.GateSnaps"/>) : une vue refaite après
        /// l'ouverture, l'obstacle encore là, ne rejoue pas l'animation.
        /// </summary>
        public void Gates(AdventureSession adventure, float deltaTime)
        {
            if (_gates.Count == 0 || adventure == null) return;
            _gatePoll -= deltaTime;
            if (_gatePoll > 0f && _gatesSynced) return;
            _gatePoll = 0.5f;
            bool snap = AtelierDecor.GateSnaps(_gatesSynced);
            _gatesSynced = true;
            foreach ((string id, GateSwing swing) in _gates)
            {
                if (swing == null) continue;
                bool open = adventure.GateOpen(id);
                if (snap) swing.Snap(open);
                else swing.Open = open;
            }
        }

        /// <summary>
        /// V2.25 : pièces animées d'un modèle de l'atelier, posées dans son repère : la roue (<see cref="BuildingLook.Wheel"/>) tourne
        /// autour de son axe x, passant par le centre de ses rendus (roue symétrique), à <see cref="TownModels.MillWheelDegreesPerSecond"/>,
        /// aubes basses dans le sens du courant ; l'eau (<see cref="BuildingLook.Water"/>) prend une eau dont la texture défile le long
        /// de v à <see cref="TownModels.MillWaterSpeed"/> (<see cref="MillTurn"/>). V3.14.7 : roue et eau dans le sens de la rivière
        /// (<see cref="TownModels.MillFlowSign"/> d'après la façade <paramref name="facing"/> : à l'envers pour le moulin façade au sud).
        /// </summary>
        private void OwnParts(BuildingLook own, GameObject model, (int X, int Z) facing)
        {
            if (model == null || (own.Wheel == null && own.Water == null)) return;
            Transform frame = model.transform.parent;
            Transform axle = null;
            if (own.Wheel != null)
            {
                GameObject wheel = Object.Instantiate(own.Wheel, frame, false);
                foreach (Collider c in wheel.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                if (SnapPart(wheel, frame, model, own.Model.name, "roue") && StyleLook.VisibleBounds(wheel, out Bounds b))
                {
                    axle = new GameObject(own.Wheel.name + " (axe)").transform;
                    axle.SetParent(frame, false);
                    axle.position = b.center;
                    wheel.transform.SetParent(axle, true);
                }
            }
            Material stream = null;
            if (own.Water != null)
            {
                GameObject water = Object.Instantiate(own.Water, frame, false);
                SnapPart(water, frame, model, own.Model.name, "eau");
                foreach (Collider c in water.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                stream = StyleWorld.Stream();
                foreach (Renderer r in water.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stream;
            }
            MillTurn turn = model.AddComponent<MillTurn>();
            turn.Axle = axle;
            turn.Water = stream;
            turn.Sign = TownModels.MillFlowSign(facing, TownModels.ValleyRiverFlow);
        }

        /// <summary>
        /// V2.25 : pose une pièce (<paramref name="part"/>) au centre de ses rendus attendu dans le repère du bâtiment
        /// (<see cref="TownModels.OwnPartCenter"/>, décalé comme le bâtiment), quoi que l'import ait fait de la position de son objet ;
        /// laissée telle quelle si ce centre n'est pas connu. Vrai si la pièce est posée.
        /// </summary>
        private static bool SnapPart(GameObject piece, Transform frame, GameObject model, string building, string part)
        {
            (double X, double Y, double Z)? at = TownModels.OwnPartCenter(building, part);
            if (at == null || !StyleLook.VisibleBounds(piece, out Bounds b)) return false;
            Vector3 wanted = frame.TransformPoint(model.transform.localPosition + new Vector3((float)at.Value.X, (float)at.Value.Y, (float)at.Value.Z));
            piece.transform.position += wanted - b.center;
            return true;
        }

        /// <summary>
        /// Pose d'un modèle de bâtiment (Sketchfab ou atelier) au centre de l'emprise, tourné et mis à l'échelle d'après <paramref name="fit"/>,
        /// le bas au sol, sans collisionneur ; abaissé comme un mur quand il cache le joueur, et arrêtant la caméra s'il le doit.
        /// </summary>
        /// <param name="pivotOnGround">Revue Codex de la PR #136 : un modèle de l'atelier a son pivot au niveau du sol (convention) ; il est
        /// posé à son pivot, pas à son point le plus bas. V2.18 : ce pivot est aussi le centre du pied des murs, posé au centre de l'emprise
        /// (pas le centre de ses contours, que les débords décalent).</param>
        private GameObject PlaceModel(StyleBuilding kind, string id, float x0, float z0, float x1, float z1, GameObject prefab, (int X, int Z) face,
            ModelFit fit, bool mirrored, bool pivotOnGround = false)
        {
            var center = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            var go = new GameObject(id + " (bâtiment)");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = center;
            var turn = new GameObject(prefab.name);
            turn.transform.SetParent(go.transform, false);
            turn.transform.localRotation = Quaternion.Euler(0f, (float)fit.Yaw, 0f);
            // Échelles dans les axes du modèle : tourné d'un quart de tour, son x suit le z du monde.
            bool across = face.X != 0;
            float mirror = mirrored ? -1f : 1f;
            turn.transform.localScale = new Vector3(mirror * (float)(across ? fit.ScaleZ : fit.ScaleX), (float)fit.ScaleY, (float)(across ? fit.ScaleX : fit.ScaleZ));
            GameObject model = Object.Instantiate(prefab, turn.transform, false);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // Le pied du modèle au centre de l'emprise, le bas au sol (un modèle de l'atelier : son pivot au sol).
            // V2.18 : un modèle de l'atelier reste à son pivot (centre du pied des murs, au sol, fixé à l'export), à l'échelle 1.
            if (!pivotOnGround && StyleLook.VisibleBounds(model, out Bounds b))
                model.transform.position += new Vector3(center.x - b.center.x, -b.min.y, center.z - b.center.z);
            // V2.25 : le centre de l'emprise du modèle (TownModels.OwnFootCenter : le moulin, 0,50 m à côté de son pivot) au centre de l'obstacle.
            if (pivotOnGround)
            {
                (double fx, double fz) = TownModels.OwnFootCenter(prefab.name);
                model.transform.localPosition -= new Vector3((float)fx, 0f, (float)fz);
            }
            bool seen = StyleLook.VisibleBounds(go, out Bounds all);
            float top = seen ? all.max.y : 8f;
            // V3.00 : ce que l'on voit du modèle (le porche qui dépasse de l'emprise) : la caméra dedans le fait passer en transparence.
            _occluders.Add(new Occluder { Transform = go.transform, Lower = true, Min = new Vector3(x0, 0f, z0), Max = new Vector3(x1, top, z1),
                HasShell = seen, ShellMin = seen ? Vector3.Min(all.min, new Vector3(x0, 0f, z0)) : Vector3.zero, ShellMax = seen ? Vector3.Max(all.max, new Vector3(x1, top, z1)) : Vector3.zero });
            // Sous-lot V2.12.6 : la caméra s'arrête au mur du modèle tel qu'on le voit (il déborde un peu de son emprise), sans aller au-delà
            // de l'emprise d'un quart de mètre (un auvent, une enseigne ne la repoussent pas loin du joueur).
            if (Blocks(kind))
                _cameraBoxes.Add(new CameraBox(seen ? Mathf.Max(all.min.x, x0 - 0.25f) : x0, 0, seen ? Mathf.Max(all.min.z, z0 - 0.25f) : z0,
                    seen ? Mathf.Min(all.max.x, x1 + 0.25f) : x1, top, seen ? Mathf.Min(all.max.z, z1 + 0.25f) : z1));
            return model;
        }

        /// <summary>Essai réaliste 8 : un villageois posé (son corps, son modèle) ; un marcheur garde son allée et son sens.</summary>
        private sealed class Villager
        {
            public StyleVillager Data;
            public Transform Body;
            public StyleBody Look;

            /// <summary>Sous-lot V2.15 : allure du moment (m/s) : il accélère au départ, ralentit pour arriver ou se retourner.</summary>
            public float Pace;
            public float Along;
            public bool Back;
            public float Yaw;
            /// <summary>Hauteur du centre du corps (m) : 1 m, fois la taille du villageois.</summary>
            public float Height = 1f;
            /// <summary>Sous-lot V2.3 : rentré chez lui pour sa course (caché).</summary>
            public bool Away;

            /// <summary>Sous-lot V2.3.1 : PNJ d'une pièce sorti par la porte (il est dans une autre zone) : caché.</summary>
            public bool Gone;

            /// <summary>Revue Codex de la PR #109 : corps d'un PNJ qui parle (« npc.… ») : ni la nuit, ni la pluie, ni les courses ne le cachent.</summary>
            public bool Speaker;
            /// <summary>Sous-lot V2.3 : l'activité jouée en ce moment (changée seulement quand elle change).</summary>
            public VillagerActivity Playing;
            /// <summary>Relecture de la PR #103 : sa course, calculée au placement ; la place visée, relue quand la minute change.</summary>
            public VillagerPlan Plan;
            public VillagerGoal Goal;
            public int GoalMinute = -1;

            /// <summary>Sous-lot V2.8 (recherche de chemin) : son trajet vers la place de sa course, qui contourne les maisons.</summary>
            public readonly Walker Route = new Walker { StraightWhenBlocked = true };
        }

        /// <summary>Sous-lot V2.8 : espace de la vue (pour les trajets des passants, construits à la première course).</summary>
        private readonly CombatSpace _space;
        private WalkPaths _paths;

        /// <summary>Sous-lot V2.8 : trajets des passants dans cet espace (construits une fois, à la première demande).</summary>
        private WalkPaths Paths
        {
            get
            {
                if (_paths == null) _paths = new WalkPaths(_space);
                return _paths;
            }
        }

        /// <summary>
        /// V2.98 : les mêmes trajets, pour préparer leur grille d'avance (<see cref="NavWarmup"/>) : la première course d'un passant ou d'une
        /// bête paisible ne construit plus la grille pendant l'image (environ 1 s sur le PC de Damien).
        /// </summary>
        public WalkPaths WalkPaths => Paths;

        /// <summary>
        /// Revue Codex de la PR #103 : dans une pièce, le corps visible d'un PNJ qui parle (Mathurin, Frère Anselme…) est un villageois du
        /// décor posé à sa place à l'entrée (<see cref="AdventureMap.Speakers"/>) ; il suit ensuite le repère du PNJ (<see cref="MoveSpeaker"/>).
        /// </summary>
        private readonly Dictionary<string, Villager> _speakers = new Dictionary<string, Villager>();

        /// <summary>
        /// Revue Codex de la PR #103 : le corps visible du PNJ <paramref name="id"/> d'une pièce va à (<paramref name="x"/>, <paramref name="z"/>),
        /// la place de son repère, qui marche déjà au pas vers la place de l'heure (emploi du temps) : il marche avec lui (animation de marche,
        /// tourné vers où il va), puis reprend sa pose. Faux si la pièce n'a pas de corps pour lui.
        /// </summary>
        public bool MoveSpeaker(string id, float x, float z, float deltaTime)
        {
            if (id == null || !_speakers.TryGetValue(id, out Villager v) || v.Body == null) return false;
            Vector3 at = v.Body.position;
            var target = new Vector3(x, v.Height + StyleWorld.StandHeight(x, z), z);   // V2.24 : sur le sol affiché
            Vector3 way = target - at;
            way.y = 0f;
            bool moving = way.sqrMagnitude > 1e-8f;
            if (moving)
            {
                v.Body.position = target;
                // Sous-lot V2.15 : virage lissé et borné (la place, elle, reste celle du repère).
                v.Yaw = (float)Locomotion.TurnStep(v.Yaw, StyleRules.FaceYaw(0, 0, way.x, way.z), 300.0, 0.12, Mathf.Max(deltaTime, 0.0001f));
                v.Body.rotation = Quaternion.Euler(0f, v.Yaw, 0f);
            }
            if (deltaTime > 0f) v.Pace = (float)Locomotion.Ease(v.Pace, way.magnitude / deltaTime, 0.15, 0.06, deltaTime);
            VillagerActivity play = moving ? VillagerActivity.Walk : v.Data.Activity;
            if (play != v.Playing && v.Look != null)
            {
                v.Playing = play;
                v.Look.Loop(play, StyleRules.Variant(v.Data.Id, 97));
            }
            if (moving && v.Look != null) v.Look.Pace(v.Pace);   // V2.15 : la cadence du pas suit la vitesse
            return true;
        }

        /// <summary>
        /// V3.27.1 : pendant un dialogue, le corps du PNJ <paramref name="id"/> d'une pièce se tourne vers le héros ; sans place donnée, il reprend sa pose.
        /// Assis, il ne pivote pas sur son banc. Faux quand il n'y a plus rien à tourner.
        /// </summary>
        public bool TurnSpeaker(string id, float? towardX, float? towardZ, float deltaTime)
        {
            if (id == null || !_speakers.TryGetValue(id, out Villager v) || v.Body == null || v.Data.Activity == VillagerActivity.Sit) return false;
            Vector3 at = v.Body.position;
            bool toward = towardX.HasValue && towardZ.HasValue;
            double aim = toward ? StyleRules.FaceYaw(at.x, at.z, towardX.Value, towardZ.Value) : v.Data.Yaw;
            v.Yaw = (float)Locomotion.TurnStep(v.Yaw, aim, 240.0, 0.12, deltaTime);
            v.Body.rotation = Quaternion.Euler(0f, v.Yaw, 0f);
            return toward || System.Math.Abs(CameraRules.Wrap(v.Yaw - v.Data.Yaw)) > 0.5;
        }

        /// <summary>
        /// Sous-lot V2.3.1 (PNJ qui changent de lieu) : montre ou cache le corps visible du PNJ <paramref name="id"/> d'une pièce (caché quand
        /// il est sorti par la porte, montré quand il rentre). Faux si la pièce n'a pas de corps pour lui.
        /// </summary>
        public bool ShowSpeaker(string id, bool shown)
        {
            if (id == null || !_speakers.TryGetValue(id, out Villager v) || v.Body == null) return false;
            v.Gone = !shown;
            bool visible = Shown(v);
            if (v.Body.gameObject.activeSelf != visible) v.Body.gameObject.SetActive(visible);
            return true;
        }

        /// <summary>Sous-lot V2.3 : places des courses des villageois du décor (auberge, puits, maisons) ; null dans un intérieur.</summary>
        private VillageSpots _errands;

        /// <summary>Sous-lot V2.3 : minute du monde montrée (−1 : pas encore donnée, chacun reste à son poste).</summary>
        private int _villageMinute = -1;

        /// <summary>
        /// Sous-lot V2.3 (villageois qui suivent leur journée) : la minute du monde, pour les allers-retours des villageois du décor
        /// (<see cref="VillageDay"/>) : le matin au puits, à midi chez eux, le soir devant l'auberge.
        /// </summary>
        /// <param name="redNight">Correctifs du 21 décembre 2026 : nuit de lune fendue (V3.24.7) : à 22 h, chaque passant rentre à pied à la
        /// maison la plus proche et n'en sort plus jusqu'à l'aube (<see cref="VillageDay.ShownOnRedNight"/>).</param>
        public void Village(int minute, bool redNight = false)
        {
            _villageMinute = minute;
            if (redNight == _redNight) return;
            _redNight = redNight;
            foreach (Villager v in _villagers)
            {
                if (v.Speaker || v.Body == null) continue;
                v.GoalMinute = -1;
                v.Route.Reset();
                v.Pace = 0f;
                // Elle commence : seuls ceux qu'on voyait marchent jusqu'à leur porte (un passant déjà rentré, à l'abri de la pluie, le reste).
                if (redNight) v.Away |= !v.Body.gameObject.activeSelf;
                else if (!_marketCrowd.Contains(v))
                {
                    // L'aube : chacun est de nouveau à son poste, comme après une nuit ordinaire.
                    v.Away = false;
                    v.Goal = v.Plan.Post;
                    v.Body.position = StyleWorld.OnGround(new Vector3((float)v.Data.X, v.Height, (float)v.Data.Z));
                }
            }
        }

        /// <summary>Correctifs du 21 décembre 2026 : nuit de lune fendue là où joue le personnage.</summary>
        private bool _redNight;

        /// <summary>Sous-lot V2.14 : la foule du grand jour de marché (habillée une fois, à la première demande), et si elle est sur la place.</summary>
        private readonly List<Villager> _marketCrowd = new List<Villager>();
        private bool _marketCrowdBuilt;

        /// <summary>
        /// Sous-lot V2.14 : montre ou cache la foule du marché <paramref name="spots"/> (AdventureSession.MarketCrowd) ; elle est habillée
        /// une fois (comme les villageois du bourg), puis seulement montrée pendant le marché.
        /// </summary>
        public void MarketCrowd(IReadOnlyList<StyleVillager> spots, bool shown)
        {
            if (!_marketCrowdBuilt)
            {
                if (!shown || spots == null || spots.Count == 0) return;   // habillée seulement le premier jour de marché vu
                _marketCrowdBuilt = true;
                int before = _villagers.Count;
                Villagers(spots);
                for (int i = before; i < _villagers.Count; i++) _marketCrowd.Add(_villagers[i]);
            }
            // Hors du marché, la foule est « partie » (Away) : la nuit et la pluie gardent ensuite leurs règles (VillageDay.Shown).
            foreach (Villager v in _marketCrowd)
            {
                if (v.Body == null || v.Away == !shown) continue;
                v.Away = !shown;
                v.Body.gameObject.SetActive(Shown(v));
            }
        }

        private readonly List<Villager> _villagers = new List<Villager>();

        /// <summary>Allure (m/s) des passants.</summary>
        private const float WalkSpeed = 1.1f;

        /// <summary>
        /// Essai réaliste 8 (demande de Damien du 28 octobre 2026 : des villageois dans le bourg) : les villageois d'affichage
        /// (<see cref="TownModels.Villagers"/>), habillés des personnages de Mixamo du catalogue (dossiers Paysan, Garde, Sentinelle), qui
        /// bavardent, regardent autour d'eux, cueillent ou passent ; le tiers sur téléphone. Le moteur ne les connaît pas : ils n'arrêtent rien.
        /// </summary>
        private IEnumerable<bool> VillagersSteps(AdventureMap map)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (map == null || catalog == null || catalog.Villagers <= 0) yield break;
            int max = Application.isMobilePlatform ? catalog.Villagers / 3 : Mathf.RoundToInt(catalog.Villagers * DeviceQuality.Scene.Villagers);   // V2.63 : moitié sur PC modeste
            _errands = VillageDay.Spots(map);   // sous-lot V2.3 : les courses de la journée
            FrameProbe.Lap("zone : villageois (courses)");
            yield return true;
            foreach (bool step in VillagersSteps(TownModels.Villagers(map, _fields, max))) yield return step;
        }

        /// <summary>Habille et pose les villageois d'affichage <paramref name="villagers"/> (bourg ou intérieur).</summary>
        private void Villagers(IEnumerable<StyleVillager> villagers)
        {
            foreach (bool _ in VillagersSteps(villagers)) { }
        }

        /// <summary>V3.05 (8e partie) : <see cref="Villagers(IEnumerable{StyleVillager})"/> par morceaux d'au plus SliceMs ms.</summary>
        private IEnumerable<bool> VillagersSteps(IEnumerable<StyleVillager> villagers)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || catalog.Villagers <= 0) yield break;
            bool humans = HumanBodies.Usable(catalog);   // sous-lot V2.9.2 : les corps humains, si les personnages de Mixamo manquent
            var slice = System.Diagnostics.Stopwatch.StartNew();
            foreach (StyleVillager v in villagers)
            {
                if (slice.Elapsed.TotalMilliseconds >= SliceMs)
                {
                    FrameProbe.Lap("zone : villageois (morceau)");
                    yield return true;
                    slice.Restart();
                }
                if (catalog.Character(v.Character) == null && !humans) continue;
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = v.Id + " (villageois)";
                Object.Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(_root.transform, false);
                body.transform.position = StyleWorld.OnGround(new Vector3((float)v.X, 1f, (float)v.Z));
                body.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
                body.transform.rotation = Quaternion.Euler(0f, (float)v.Yaw, 0f);
                StyleBody look = StyleLook.Dress(body, StyleSlot.Character, v.Character, 1.8f, v.Id);   // sous-lot V2.9.2 : l'aspect suit le villageois
                if (look == null)
                {
                    Object.Destroy(body);
                    continue;
                }
                // Tailles variées (± 5 %) : la hauteur du personnage du catalogue l'emporte dans Dress (relecture indépendante de l'essai 8) ;
                // le corps entier est donc mis à l'échelle après, les pieds restant au sol (bas de la capsule à 1 m sous son centre).
                float size = 1f + 0.01f * (StyleRules.Variant(v.Id, 11) - 5);
                body.transform.localScale = body.transform.localScale * size;
                body.transform.position = StyleWorld.OnGround(new Vector3((float)v.X, size, (float)v.Z));   // V2.24 : sur le sol affiché
                look.Rest(RestPose.Relaxed(look.Outfit, false));   // V3.25.7
                look.Loop(v.Activity, StyleRules.Variant(v.Id, 97));
                // Revue Codex de la PR #109 : le corps d'un PNJ qui parle ne fait pas de courses (le cœur le place).
                bool speaker = v.Id != null && v.Id.StartsWith("npc.", System.StringComparison.Ordinal);
                // Sous-lot V2.14 : la foule du marché reste devant les étals (pas de courses).
                bool market = v.Id != null && v.Id.StartsWith("marche/", System.StringComparison.Ordinal);
                VillagerPlan plan = market ? VillageDay.Plan(v, null) : VillageDay.Plan(v, speaker ? null : _errands);   // relecture de la PR #103 : une fois, au placement
                var placed = new Villager { Data = v, Body = body.transform, Look = look, Yaw = (float)v.Yaw, Height = size, Playing = v.Activity,
                    Plan = plan, Goal = plan.Post, Speaker = speaker };
                _villagers.Add(placed);
                // Revue Codex de la PR #103 : le corps d'un PNJ qui parle (identifiant « npc.… ») suit son repère.
                if (speaker) _speakers[v.Id] = placed;
            }
        }

        /// <summary>
        /// Essai réaliste 8 : les passants vont et viennent le long de leur allée, et se retournent au bout. Sous-lot V2.3 : les autres font
        /// leur course de la journée (<see cref="VillageDay.Goal"/>) : ils y marchent au pas, y bavardent, ou rentrent chez eux, puis reviennent.
        /// </summary>
        private void Walk(float deltaTime)
        {
            foreach (Villager v in _villagers)
            {
                if ((!v.Data.Walks || _redNight) && deltaTime > 0f && v.Body != null) Errand(v, deltaTime);
                if (!v.Data.Walks || _redNight || deltaTime <= 0f) continue;
                float dx = (float)(v.Data.ToX - v.Data.X), dz = (float)(v.Data.ToZ - v.Data.Z);
                float length = Mathf.Sqrt(dx * dx + dz * dz);
                if (length < 0.1f) continue;
                float target = (float)StyleRules.FaceYaw(0, 0, v.Back ? -dx : dx, v.Back ? -dz : dz);
                // Sous-lot V2.15 : il ralentit au bout de son allée, se retourne à petits pas, puis repart en accélérant.
                v.Pace = Stride(v.Pace, WalkSpeed, (v.Back ? v.Along : 1f - v.Along) * length, target - v.Yaw, deltaTime);
                v.Along += (v.Back ? -1f : 1f) * v.Pace * deltaTime / length;
                if (v.Along >= 1f || v.Along <= 0f)
                {
                    v.Along = Mathf.Clamp01(v.Along);
                    v.Back = !v.Back;
                }
                v.Yaw = (float)Locomotion.TurnStep(v.Yaw, target, 200.0, 0.12, deltaTime);
                if (v.Look != null) v.Look.Pace(v.Pace);
                v.Body.position = StyleWorld.OnGround(new Vector3((float)v.Data.X + dx * v.Along, v.Height, (float)v.Data.Z + dz * v.Along));
                v.Body.rotation = Quaternion.Euler(0f, v.Yaw, 0f);
            }
        }

        /// <summary>
        /// Sous-lot V2.15 : allure d'un passant : <paramref name="cruise"/> au plus, moins pendant un virage de <paramref name="turn"/> degrés
        /// (au carré : presque sur place pour un demi-tour, jamais de pas de côté), ralentie pour s'arrêter à <paramref name="left"/> m ;
        /// accélération de 1 m/s², freinage de 1,6 m/s².
        /// </summary>
        private static float Stride(float pace, float cruise, float left, float turn, float deltaTime)
        {
            double factor = Locomotion.TurnSpeedFactor(turn);
            double wanted = Locomotion.ArriveSpeed(cruise * factor * factor, left, 1.2);
            if (left > 0.02f) wanted = System.Math.Max(wanted, System.Math.Min(0.12, cruise));   // il finit toujours par arriver
            return (float)Locomotion.Accelerate(pace, wanted, 1.0, 1.6, deltaTime);
        }

        /// <summary>Sous-lot V2.3 : un villageois du décor va vers la place de sa course (ou revient à son poste), au pas.</summary>
        private void Errand(Villager v, float deltaTime)
        {
            if (_redNight && (v.Speaker || v.Away)) return;   // un PNJ d'une pièce suit son repère ; rentré pour la Nuit Rouge, il y reste
            if (_villageMinute < 0 || !_redNight && v.Plan.Errand == VillagerErrand.None) return;
            if (v.GoalMinute != _villageMinute)
            {
                v.GoalMinute = _villageMinute;
                v.Goal = _redNight ? VillageDay.Home(v.Data, _errands) ?? new VillagerGoal(v.Body.position.x, v.Body.position.z, v.Yaw, false, true, VillagerActivity.Idle)
                    : VillageDay.Goal(v.Plan, _villageMinute);
            }
            VillagerGoal goal = v.Goal;
            Vector3 at = v.Body.position;
            // Sous-lot V2.8 : il suit son trajet, qui contourne les maisons (le but lui-même si la ligne droite est libre).
            (double ax, double az) = v.Route.Next(Paths, at.x, at.z, goal.X, goal.Z);
            var target = new Vector3((float)ax, v.Height + StyleWorld.StandHeight((float)ax, (float)az), (float)az);   // V2.24
            // Sous-lot V2.15 : départ en accélérant, virage avant d'avancer franchement, ralenti pour s'arrêter sur la place.
            Vector3 way = target - at;
            way.y = 0f;
            float aim = way.sqrMagnitude > 1e-6f ? (float)StyleRules.FaceYaw(0, 0, way.x, way.z) : v.Yaw;
            float left = Mathf.Sqrt((at.x - (float)goal.X) * (at.x - (float)goal.X) + (at.z - (float)goal.Z) * (at.z - (float)goal.Z));
            v.Pace = way.sqrMagnitude > 1e-8f ? Stride(v.Pace, WalkSpeed, left, aim - v.Yaw, deltaTime) : 0f;
            Vector3 step = Vector3.MoveTowards(at, target, v.Pace * deltaTime);
            step.y = v.Height + StyleWorld.StandHeight(step.x, step.z);   // V2.24 : les pieds sur le sol affiché
            bool moving = (step - at).sqrMagnitude > 1e-8f;
            if (moving)
            {
                v.Body.position = step;
                v.Yaw = (float)Locomotion.TurnStep(v.Yaw, aim, 200.0, 0.12, deltaTime);
            }
            else v.Yaw = (float)Locomotion.TurnStep(v.Yaw, goal.Yaw, 120.0, 0.2, deltaTime);
            v.Body.rotation = Quaternion.Euler(0f, v.Yaw, 0f);
            VillagerActivity play = moving ? VillagerActivity.Walk : goal.Activity;
            if (play != v.Playing && v.Look != null)
            {
                v.Playing = play;
                v.Look.Loop(play, StyleRules.Variant(v.Data.Id, 97));
            }
            if (moving && v.Look != null) v.Look.Pace(v.Pace);   // V2.15 : la cadence du pas suit la vitesse
            bool away = goal.Indoors && !moving;
            if (away != v.Away)
            {
                v.Away = away;
                v.Body.gameObject.SetActive(Shown(v));
            }
        }

        private static readonly Dictionary<StyleRoofLook, Material> RoofMaterials = new Dictionary<StyleRoofLook, Material>();
        private static readonly Dictionary<Color, Material> PlainMaterials = new Dictionary<Color, Material>();

        /// <summary>Couverture d'un toit : tuiles du catalogue (assombries pour l'auberge, bleuies en ardoises), bardeaux de planches.</summary>
        private static Material RoofMaterial(StyleRoofLook look, out float tile)
        {
            Material source = look == StyleRoofLook.Shingles ? Built(StyleSurface.Wood, new Color(0.4f, 0.3f, 0.2f), out tile)
                : Built(StyleSurface.Roof, new Color(0.55f, 0.25f, 0.16f), out tile);
            if (look == StyleRoofLook.Tiles) return source;
            if (RoofMaterials.TryGetValue(look, out Material cached) && cached != null) return cached;
            var tint = look == StyleRoofLook.DarkTiles ? new Color(0.72f, 0.6f, 0.58f) : look == StyleRoofLook.Slate ? new Color(0.48f, 0.54f, 0.66f) : new Color(0.78f, 0.7f, 0.6f);
            var copy = new Material(source);
            if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", copy.GetColor("_BaseColor") * tint);
            if (copy.HasProperty("_Color")) copy.SetColor("_Color", copy.GetColor("_Color") * tint);
            RoofMaterials[look] = copy;
            return copy;
        }

        private static Material _soil;

        /// <summary>Terre des labours (texture de terre du catalogue, ou une couleur), partagée d'une construction du décor à l'autre.</summary>
        private static Material Soil(StyleCatalog catalog)
        {
            if (_soil != null) return _soil;
            bool textured = catalog != null && catalog.SoilColor != null;
            _soil = ArenaView.MakeMaterial(textured ? Color.white : new Color(0.4f, 0.3f, 0.2f));
            if (!textured) return _soil;
            _soil.SetTexture("_BaseMap", catalog.SoilColor);
            _soil.SetTexture("_MainTex", catalog.SoilColor);
            if (catalog.SoilNormal != null)
            {
                _soil.SetTexture("_BumpMap", catalog.SoilNormal);
                _soil.EnableKeyword("_NORMALMAP");
            }
            return _soil;
        }

        /// <summary>Matériau d'une couleur unie (toiles, ouvertures), partagé.</summary>
        private static Material Plain(Color color)
        {
            if (PlainMaterials.TryGetValue(color, out Material cached) && cached != null) return cached;
            Material material = ArenaView.MakeMaterial(color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
            PlainMaterials[color] = material;
            return material;
        }

        /// <summary>Toile : rouge, bleue (auvents rayés), écrue ou sombre (tentes).</summary>
        private static Color ClothColor(int kind) => kind == 0 ? new Color(0.62f, 0.16f, 0.13f) : kind == 1 ? new Color(0.18f, 0.3f, 0.55f)
            : kind == 2 ? new Color(0.8f, 0.74f, 0.6f) : new Color(0.52f, 0.44f, 0.33f);

        /// <summary>
        /// Vallons agrandis : un bois, massif qu'on ne traverse pas (l'obstacle du moteur) : les arbres du catalogue serrés sur son emprise
        /// (<see cref="TownRules.WoodTrees"/>, comme la carte peinte), du bois mort au cœur ; les arbres de la lisière sont coupés quand ils
        /// cachent le joueur. Un arbre du cœur sur trois sur téléphone (sous-bois de terre sombre en dessous). Sans arbre dans le catalogue, un
        /// bloc vert.
        /// </summary>
        private void Woods(string id, List<Vector3> points)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            bool atelier = catalog != null && catalog.HasAtelierTrees;   // V2.25.4
            if (catalog == null || (catalog.Trees == null || catalog.Trees.Length == 0) && !atelier)
            {
                Prism(id, points, 7f, ArenaView.MakeMaterial(new Color(0.16f, 0.3f, 0.12f)), true);
                return;
            }
            IReadOnlyList<StyleWoodTree> trees = TownRules.WoodTrees(points.Select(p => ((double)p.x, (double)p.z)).ToList(), id, MapPainter.WoodSpacing);
            bool phone = Application.isMobilePlatform;
            bool debris = catalog.Debris != null && catalog.Debris.Length > 0;
            for (int i = 0; i < trees.Count; i++)
            {
                StyleWoodTree tree = trees[i];
                if (!atelier && phone && !tree.Edge && i % 3 != 0) continue;   // relecture : un arbre du cœur sur trois sur téléphone (arbres téléchargés ; ceux de l'atelier ont leur propre filtre, revue Codex #152)
                // V2.25.4 : les arbres de l'atelier sont à leur taille réelle (houppiers de 10 à 17 m) : un arbre du cœur sur deux (sur quatre
                // sur téléphone), et aucun sur une route, un point sûr, une porte ou un autre obstacle.
                if (atelier && (!tree.Edge && i % (phone ? 4 : 2) != 0 || !AtelierTrees.WoodFree(tree.X, tree.Z, _treeMap, _space.Obstacles))) continue;
                string part = id + "/" + i;
                var at = new Vector3((float)tree.X, Ground((float)tree.X, (float)tree.Z, 0.4f), (float)tree.Z);   // V2.24 : sur la pente
                GameObject look = debris && !tree.Edge && i % 6 == 5
                    ? StyleLook.Decor(_root.transform, StyleSlot.Debris, part, at, 1f, 0f, true)
                    : atelier ? AtelierTree(AtelierTrees.Spot(tree.X, tree.Z, TreeSource.Woods, _treeMap, _space.Obstacles), false)
                    : StyleLook.Decor(_root.transform, StyleSlot.Tree, part, at, TreeHeight() * (float)(0.6 + 0.3 * tree.Scale));
                // V3.16 (défaut 8 de l'essai complet du 10 décembre 2026 : « en forêt, un sapin couvre la moitié de l'écran ») : tous les arbres
                // des bois, pas seulement ceux de la lisière, sont coupés quand ils cachent le héros. V3.23.25 : un arbre (pas le bois mort) est une plante.
                if (look != null) AddModelOccluders(look, plant: !(debris && !tree.Edge && i % 6 == 5));
            }
        }

        /// <summary>Vallons agrandis : les rues pavées (la place du bourg), en pavés du catalogue posés sur le sol (<see cref="TownShapes.Pavement"/>).</summary>
        private void Pavements()
        {
            if (_paved) return;   // V3.26.5 : les pavés sont peints par le sol
            foreach (StyleRoad road in _roads.Where(r => r.Paved))
            {
                Material cobble = Built(StyleSurface.Cobble, new Color(0.42f, 0.4f, 0.37f), out float tile);
                DrapedShape("Rue pavée " + road.Id, TownShapes.Pavement(road, tile, 24, StyleWorld.HasRelief ? DrapeStep : 0), cobble, out _, out _);   // V2.24 : découpé, drapé
            }
        }

        /// <summary>
        /// Vallons agrandis : les champs des lieux de culture (<see cref="TownRules.Fields"/>, comme la carte peinte) : blé mûr ou vert en
        /// rangs (touffes dessinées par la carte graphique, comme l'herbe, plus hautes et dorées), labours en billons de terre.
        /// </summary>
        private IEnumerable<bool> FieldsSteps()
        {
            if (_fields.Count == 0) yield break;
            var slice = System.Diagnostics.Stopwatch.StartNew();
            StyleCatalog catalog = StyleCatalog.Loaded;
            float step = DeviceQuality.Scene.WheatStep;   // relecture : moins de blé sur téléphone
            var ripe = new List<(double X, double Z, double Yaw, double Scale)>();
            var green = new List<(double X, double Z, double Yaw, double Scale)>();
            float soilTile = catalog != null && catalog.SoilColor != null ? catalog.GroundTile / 2f : 2f;
            foreach (StyleField field in _fields)
            {
                if (field.Crop == 2)
                {
                    Material soil = Soil(catalog);
                    DrapedShape("Labour", TownShapes.Furrows(field, soilTile, StyleWorld.HasRelief ? DrapeStep : 0), soil, out _, out _);   // V2.24 : découpé, drapé
                }
                else (field.Crop == 0 ? ripe : green).AddRange(TownShapes.CropSpots(field, step));
                if (slice.Elapsed.TotalMilliseconds < SliceMs) continue;
                FrameProbe.Lap("zone : champs (morceau)");
                yield return true;
                slice.Restart();
            }
            FrameProbe.Lap("zone : champs (labours)");
            yield return true;
            StyleGrass wheat = StyleGrass.CreateCrop(ripe, FieldWheat.Shade(MeteoLooks.WheatRoot), FieldWheat.Shade(MeteoLooks.WheatTip));   // les mêmes couleurs que le champ de l'incendie
            if (wheat != null) _crops.Add(wheat);
            FrameProbe.Lap("zone : champs (blé mûr)");
            yield return true;
            StyleGrass young = StyleGrass.CreateCrop(green, new Color(0.18f, 0.3f, 0.08f), new Color(0.5f, 0.66f, 0.24f));
            if (young != null) _crops.Add(young);
        }

        /// <summary>
        /// Essai réaliste : les endroits qui changent la couche du sol (roche autour des blocs, des pierres du Seuil, des murs et des
        /// piliers ; terre autour des arbres et du moulin), d'après les obstacles (<see cref="StyleRules.GroundFor"/>).
        /// </summary>
        private static List<StyleSpot> Spots(CombatSpace space) =>
            // Vallons agrandis : règles communes avec la carte peinte (un obstacle allongé donne une rangée de taches ; terre battue autour
            // des bâtiments).
            TownRules.GroundSpots(space.Obstacles.Select(o => (o.Id, (double)Raw(o.Points.Min(p => p.X.Raw)), (double)Raw(o.Points.Min(p => p.Z.Raw)),
                (double)Raw(o.Points.Max(p => p.X.Raw)), (double)Raw(o.Points.Max(p => p.Z.Raw)))));

        /// <summary>Le point est-il dans un obstacle (son polygone, à <paramref name="margin"/> mètres près) ?</summary>
        private bool InObstacle(float x, float z, float margin) => InObstacle(_shapes, x, z, margin);

        private static bool InObstacle(List<(float MinX, float MinZ, float MaxX, float MaxZ, List<(double X, double Z)> Points)> shapes, float x, float z, float margin)
        {
            foreach (var o in shapes)
                if (x >= o.MinX - margin && x <= o.MaxX + margin && z >= o.MinZ - margin && z <= o.MaxZ + margin
                    && StyleRules.InsideDistance(x, z, o.Points) > -margin) return true;
            return false;
        }

        /// <summary>Vallons agrandis : le point est-il dans un champ (à <paramref name="margin"/> mètres près) ?</summary>
        private bool InField(float x, float z, float margin) => InField(_fields, x, z, margin);

        private static bool InField(IReadOnlyList<StyleField> fields, float x, float z, float margin)
        {
            foreach (StyleField f in fields)
                if (x >= f.MinX - margin && x <= f.MaxX + margin && z >= f.MinZ - margin && z <= f.MaxZ + margin) return true;
            return false;
        }

        /// <summary>Hauteur des arbres du catalogue (11 m sans catalogue).</summary>
        private static float TreeHeight() => StyleCatalog.Loaded != null ? StyleCatalog.Loaded.TreeHeight : 11f;

        private static Vector3 Center(List<Vector3> points) =>
            new Vector3(points.Average(p => p.x), 0f, points.Average(p => p.z));

        /// <summary>
        /// Essai réaliste : l'eau à creuser dans le terrain : chaque bras de rivière (« riviere… »), et la coupure entre « riviere_sud » et
        /// « riviere_nord » sous le pont (la rivière y coule aussi ; on la passe sur le pont, le moteur n'y met pas d'obstacle).
        /// </summary>
        private static List<List<Vector3>> Rivers(CombatSpace space, AdventureMap map = null)
        {
            var rivers = space.Obstacles.Where(o => o.Id.StartsWith("riviere"))
                .Select(o => o.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList()).ToList();
            // V2.44.3 (revue Codex de la PR #232) : la bande du lac gelé, ouverte (obstacle retiré), garde son lit creusé sous la glace.
            foreach (SpaceObstacle o in OpenIceStrips(space, map))
                rivers.Add(o.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList());
            // V3.15.4 : le passage du pont suspendu, ouvert (obstacle retiré), garde son lit creusé : l'eau coule sous le pont.
            foreach (var bed in ValleyLooks.PassageBeds(map, space, ValleyReady(ValleyPiece.Bridge)))
                rivers.Add(bed.Points.Select(p => new Vector3((float)p.X, 0f, (float)p.Z)).ToList());
            if (BridgeGap(space) is (float x0, float z0, float x1, float z1))
                rivers.Add(new List<Vector3> { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1) });
            return rivers;
        }

        /// <summary>Coupure entre les deux bras de la rivière (bande x0..x1 de la rivière, z0..z1 entre les bras), ou null.</summary>
        private static (float X0, float Z0, float X1, float Z1)? BridgeGap(CombatSpace space)
        {
            SpaceObstacle south = space.Obstacles.FirstOrDefault(o => o.Id == "riviere_sud");
            SpaceObstacle north = space.Obstacles.FirstOrDefault(o => o.Id == "riviere_nord");
            if (south == null || north == null) return null;
            float z0 = Raw(south.Points.Max(p => p.Z.Raw)), z1 = Raw(north.Points.Min(p => p.Z.Raw));
            if (z1 <= z0) return null;
            return (Raw(south.Points.Min(p => p.X.Raw)), z0, Raw(south.Points.Max(p => p.X.Raw)), z1);
        }

        /// <summary>
        /// Essai réaliste (demande de Damien du 27 octobre 2026) : surface de l'eau, à <see cref="StyleRules.WaterLevel"/> sous le sol, sur
        /// le polygone de la rivière (ses berges creusées l'entourent) ; matériau « EdS/Eau ».
        /// </summary>
        private GameObject WaterSurface(string name, List<Vector3> points, Material material = null)
        {
            float y = (float)StyleRules.WaterLevel;
            var vertices = points.Select(p => new Vector3(p.x, y, p.z)).ToList();
            var triangles = new List<int>();
            for (int i = 1; i + 1 < vertices.Count; i++)
            {
                // Face vers le haut quel que soit le sens des sommets.
                Vector3 n = Vector3.Cross(vertices[i] - vertices[0], vertices[i + 1] - vertices[0]);
                if (n.y >= 0f) triangles.AddRange(new[] { 0, i, i + 1 });
                else triangles.AddRange(new[] { 0, i + 1, i });
            }
            var mesh = new Mesh();
            _meshes.Add(mesh);
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.uv = StyleWorld.GroundUv(vertices, StyleWorld.WaterUvMeters).ToArray();   // V3.00 (défaut 18) : les rides de l'eau du sample
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            var go = new GameObject(name + " (eau)");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material != null ? material : _water;
            _waters.Add(go);
            return go;
        }

        /// <summary>
        /// Essai réaliste (choix de Damien du 27 octobre 2026 : « Rondins faits par moi ») : palissade de rondins taillés en pointe sur
        /// l'emprise d'un mur ou d'une porte (<see cref="StyleRules.Palisade"/>), un seul maillage, écorce du catalogue (planches à défaut).
        /// Abaissée comme un mur quand elle cache le joueur.
        /// </summary>
        private void Palisade(string id, List<Vector3> points)
        {
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            IReadOnlyList<StyleLog> logs = StyleRules.Palisade(x0, z0, x1, z1, id);
            // Sous-lot V2.30 (relecture de la PR #188) : un long pan qui suit le sol (la palissade du Bourg fortifié, sans replat) a chaque
            // rondin posé sur le sol affiché ; tout pan est découpé en tronçons de 150 m au plus (un maillage reste sous 65 535 sommets).
            bool drape = StyleWorld.HasRelief && GroundRelief.FollowsGround(id);
            bool alongX = x1 - x0 >= z1 - z0;
            float from = alongX ? x0 : z0;
            // Revue Codex de la PR #188 : le découpage dépend de la longueur seule (aussi sans relief : sol de remplacement), pour que
            // chaque maillage reste sous la limite des indices de 16 bits.
            int pieces = Mathf.Max(1, Mathf.CeilToInt((alongX ? x1 - x0 : z1 - z0) / PalisadePiece));
            for (int k = 0; k < pieces; k++)
            {
                float a = from + k * PalisadePiece, b = k == pieces - 1 ? float.MaxValue : a + PalisadePiece;
                var part = pieces == 1 ? logs : logs.Where(l => { float t = (float)(alongX ? l.X : l.Z); return t >= a && t < b; }).ToList();
                if (part.Count > 0) PalisadePart(pieces == 1 ? id : id + " " + k, id, part, drape);
            }
            if (drape) _draped = true;   // posée rondin par rondin : pas de relèvement d'ensemble (Obstacle)
        }

        /// <summary>Sous-lot V2.30 : longueur (m) d'un tronçon de palissade posé sur le sol.</summary>
        private const float PalisadePiece = 150f;

        private void PalisadePart(string name, string id, IReadOnlyList<StyleLog> logs, bool drape)
        {
            Material bark = StyleWorld.Surface(StyleSurface.Bark, out float tile) ?? Built(StyleSurface.Wood, new Color(0.4f, 0.3f, 0.2f), out tile);
            const int Sides = 10;
            const float Tip = 0.38f;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float scale = 1f / Mathf.Max(0.1f, tile);
            float top = 0f, low = float.MaxValue, high = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (StyleLog log in logs)
            {
                float r = (float)log.Radius, h = (float)log.Height, cx = (float)log.X, cz = (float)log.Z;
                float g = drape ? Ground(cx, cz, r) : 0f;
                top = Mathf.Max(top, h);
                low = Mathf.Min(low, g);
                high = Mathf.Max(high, g + h);
                minX = Mathf.Min(minX, cx - r); maxX = Mathf.Max(maxX, cx + r); minZ = Mathf.Min(minZ, cz - r); maxZ = Mathf.Max(maxZ, cz + r);
                // Chaque rondin tourné autrement, pour que l'écorce ne se répète pas d'un rondin à l'autre.
                float turn = StyleRules.Variant(id + "/" + vertices.Count, 360) * Mathf.Deg2Rad;
                // Fût : anneaux du bas (sous le sol) et du haut, couture doublée pour la texture.
                int start = vertices.Count;
                for (int ring = 0; ring < 2; ring++)
                    for (int s = 0; s <= Sides; s++)
                    {
                        float a = 2f * Mathf.PI * s / Sides + turn;
                        float y = ring == 0 ? -0.2f : h - Tip;
                        vertices.Add(new Vector3(cx + Mathf.Cos(a) * r, g + y, cz + Mathf.Sin(a) * r));
                        uvs.Add(new Vector2(2f * Mathf.PI * r * s / Sides * scale, y * scale));
                    }
                for (int s = 0; s < Sides; s++)
                {
                    int a = start + s, b = start + s + 1, c = start + Sides + 1 + s, d = start + Sides + 2 + s;
                    // Vu de dehors : (bas, haut, bas suivant) tourne dans le sens des aiguilles d'une montre (angles croissants).
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
                // Pointe taillée : un cône de l'anneau du haut jusqu'au sommet.
                int apex = vertices.Count;
                vertices.Add(new Vector3(cx, g + h, cz));
                uvs.Add(new Vector2(Mathf.PI * r * scale, h * scale));
                int ringTop = vertices.Count;
                for (int s = 0; s <= Sides; s++)
                {
                    float a = 2f * Mathf.PI * s / Sides + turn;
                    vertices.Add(new Vector3(cx + Mathf.Cos(a) * r, g + h - Tip, cz + Mathf.Sin(a) * r));
                    uvs.Add(new Vector2(2f * Mathf.PI * r * s / Sides * scale, (h - Tip) * scale));
                }
                for (int s = 0; s < Sides; s++) triangles.AddRange(new[] { ringTop + s, apex, ringTop + s + 1 });
            }
            var mesh = new Mesh();
            _meshes.Add(mesh);
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();   // revue Codex de la PR #58 (3e tour) : le relief de l'écorce, comme celui des prismes
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            var go = new GameObject(name + " (palissade)");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = bark;
            _occluders.Add(new Occluder { Transform = go.transform, Renderer = renderer, Lower = true,
                Min = new Vector3(minX, drape ? low : 0f, minZ), Max = new Vector3(maxX, drape ? high : top, maxZ) });
        }

        /// <summary>
        /// Essai réaliste 5 (choix de Damien du 27 octobre 2026) : muret de pierres sèches sur l'emprise d'une haie
        /// (<see cref="StyleShapes.DryStoneWall"/>), en pierre brute du catalogue (pierre des murs à défaut) ; abaissé comme un mur quand il
        /// cache le joueur.
        /// </summary>
        private void DryStoneWall(string id, List<Vector3> points)
        {
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            Material stone = Stone(out float tile);
            // V3.05 (8e partie) : le muret calculé et drapé d'avance sur un fil de calcul (StartWalls), sinon ici.
            // Un calcul encore en cours n'est attendu ici qu'en fin forcée (Finish).
            (Draped Data, float Top) wall = _walls.TryGetValue(id, out var job) && !job.IsFaulted && !job.IsCanceled
                ? job.Result
                : WallData(id, x0, z0, x1, z1, tile, _root.transform.localToWorldMatrix, _root.transform.worldToLocalMatrix,
                    StyleWorld.HasRelief ? (System.Func<float, float, float>)StyleWorld.StandHeight : null);
            GameObject go = DrapedObject(id + " (muret de pierres sèches)", wall.Data, stone, out float low, out float high);   // V2.24 : le muret suit le sol affiché
            _occluders.Add(new Occluder { Transform = go.transform, Renderer = go.GetComponent<Renderer>(), Lower = true, Min = new Vector3(x0, low, z0), Max = new Vector3(x1, wall.Top + high, z1) });
        }

        /// <summary>V3.05 (8e partie) : murets de pierres sèches en calcul (identifiant de la haie → maillage drapé et hauteur du muret).</summary>
        private readonly Dictionary<string, System.Threading.Tasks.Task<(Draped Data, float Top)>> _walls =
            new Dictionary<string, System.Threading.Tasks.Task<(Draped, float)>>();

        /// <summary>
        /// V3.05 (8e partie) (essai du 7 décembre 2026 : 0,24 à 0,79 s d'une image pour le muret « haie_ouest », 118 728 sommets) : les
        /// murets de toutes les haies de l'espace, calculés et posés sur le sol du moment (figé : <see cref="StyleWorld.StandHeightNow"/>)
        /// sur un fil de calcul, avant la boucle des obstacles qui attend chacun sans bloquer l'image. Mêmes maillages qu'avant.
        /// </summary>
        private void StartWalls(CombatSpace space)
        {
            _walls.Clear();
            Material stone = null;
            float tile = 1f;
            Matrix4x4 toWorld = _root.transform.localToWorldMatrix, toLocal = _root.transform.worldToLocalMatrix;
            System.Func<float, float, float> height = StyleWorld.HasRelief ? StyleWorld.StandHeightNow() : null;
            // Un identifiant porté par deux haies (aucune aujourd'hui) : chacune refait son muret à sa place, comme avant.
            var twice = new HashSet<string>(space.Obstacles.GroupBy(o => o.Id).Where(g => g.Count() > 1).Select(g => g.Key));
            foreach (SpaceObstacle obstacle in space.Obstacles)
            {
                if (StyleRules.FenceFor(obstacle.Id) != StyleFence.Hedge || VineLook.IsRow(obstacle.Id) || twice.Contains(obstacle.Id)) continue;
                if (stone == null) stone = Stone(out tile);
                string id = obstacle.Id;
                float x0 = obstacle.Points.Min(p => Raw(p.X.Raw)), x1 = obstacle.Points.Max(p => Raw(p.X.Raw));
                float z0 = obstacle.Points.Min(p => Raw(p.Z.Raw)), z1 = obstacle.Points.Max(p => Raw(p.Z.Raw));
                float t = tile;
                _walls[id] = System.Threading.Tasks.Task.Run(() => WallData(id, x0, z0, x1, z1, t, toWorld, toLocal, height));
            }
        }

        /// <summary>V3.05 (8e partie) : maillage drapé d'un muret et sa hauteur (sans Unity : fil de calcul possible).</summary>
        private static (Draped Data, float Top) WallData(string id, float x0, float z0, float x1, float z1, float tile, Matrix4x4 toWorld,
            Matrix4x4 toLocal, System.Func<float, float, float> height)
        {
            StyleMesh wall = StyleShapes.DryStoneWall(x0, z0, x1, z1, id, tile);
            return (Drape(wall, toWorld, toLocal, height, wall.Vertices.Count >= ParallelVertices), (float)wall.Bounds().Max.Y);
        }

        /// <summary>Pierre brute du catalogue (muret, culées, socles), sinon la pierre des murs, sinon une couleur.</summary>
        private static Material Stone(out float tile) =>
            StyleWorld.Rock(out tile) ?? Built(StyleSurface.Stone, new Color(0.45f, 0.43f, 0.38f), out tile);

        /// <summary>
        /// Essai réaliste 5 : front de taille de la carrière en paroi de gros rochers du catalogue, serrés le long de son grand côté, un
        /// second rang plus bas au pied et quelques blocs tombés devant. False sans rocher dans le catalogue (le bloc simple reste).
        /// </summary>
        /// <summary>Revue Codex de la PR #170 : le dernier obstacle construit a-t-il eu ses rochers posés chacun sur son sol ?</summary>
        private bool _draped;

        private bool QuarryFace(string id, List<Vector3> points, bool drape)
        {
            int placed = 0;
            // Relecture indépendante de la PR #167 : seuls les rochers de l'espace du moment (et 8 m autour) ; une falaise de 1,3 km n'en pose
            // plus 400. Mêmes rangs et mêmes places d'un espace à l'autre. Revue Codex : le long du grand axe du polygone (la crête en biais).
            var outline = points.Select(p => ((double)p.x, (double)p.z)).ToList();
            foreach (var spot in StyleRules.RockFaceSpots(outline, Raw(_space.Min.X.Raw), Raw(_space.Min.Z.Raw), Raw(_space.Max.X.Raw), Raw(_space.Max.Z.Raw), 8))
            {
                int i = spot.Index;
                float depth = (float)spot.Depth;
                var dir = new Vector3((float)spot.DirX, 0f, (float)spot.DirZ);
                var normal = new Vector3((float)spot.NormalX, 0f, (float)spot.NormalZ);
                string part = id + "/" + i;
                float jitter = (StyleRules.Variant(part, 100) - 50) * 0.008f;
                Vector3 at = new Vector3((float)spot.X, 0f, (float)spot.Z) + normal * jitter;
                // Revue Codex de la PR #170 : sans replat (éboulement, falaises), chaque rocher sur le sol affiché sous lui.
                if (drape) at.y = Ground(at.x, at.z, 0.4f);
                GameObject rock = StyleLook.Decor(_root.transform, StyleSlot.Rock, part, at, 0f, depth * (1.0f + 0.003f * StyleRules.Variant(part + "/taille", 100)));
                if (rock == null) continue;
                RockLook(rock);   // V3.15.8
                AddModelOccluders(rock);
                placed++;
                // Second rang, plus petit, et un bloc tombé de temps en temps, dans l'emprise (côté de l'aire : vers le plus petit x ou z) :
                // aucun rocher du décor ne fait croire à un obstacle là où l'on peut marcher.
                string low = part + "/pied";
                Vector3 foot = at + dir * 1.6f - normal * (depth * 0.3f);
                if (drape) foot.y = Ground(foot.x, foot.z, 0.4f);
                GameObject small = StyleLook.Decor(_root.transform, StyleSlot.Rock, low, foot, 0f, depth * (0.45f + 0.003f * StyleRules.Variant(low, 100)));
                if (small != null)
                {
                    RockLook(small);   // V3.15.8
                    AddModelOccluders(small);
                }
                if (i % 3 == 1)
                {
                    string fallen = part + "/eboulis";
                    Vector3 front = at - dir * 0.8f - normal * (depth * 0.4f);
                    if (drape) front.y = Ground(front.x, front.z, 0.4f);
                    GameObject block = StyleLook.Decor(_root.transform, StyleSlot.Rock, fallen, front, 0f, 0.9f + 0.006f * StyleRules.Variant(fallen, 100));
                    if (block != null)
                    {
                        RockLook(block);   // V3.15.8
                        AddModelOccluders(block);
                    }
                }
            }
            _draped = drape && placed > 0;
            return placed > 0;
        }

        /// <summary>Essai réaliste 5 : objet d'une forme faite par le code (<see cref="StyleMesh"/>), avec ses tangentes pour le relief.</summary>
        private GameObject Shape(string name, StyleMesh shape, Material material) => Shape(name, shape, material, _root.transform);

        /// <summary>V3.05 : sommets à partir desquels un drapé se calcule en parallèle.</summary>
        private const int ParallelVertices = 20000;

        /// <summary>
        /// V3.03 (10/n) (relevé du jeu construit du 4 décembre 2026 : 0,84 s d'une image pour le muret « haie_ouest », 118 728 sommets) :
        /// maillage fait par le code posé sur le sol affiché (sous-lot V2.24 : chaque sommet monte de la hauteur du sol sous lui ; chemins
        /// pavés, labours, murets de pierres sèches), en une fois : les sommets sont posés avant de faire le maillage (hauteurs calculées en
        /// parallèle, le relief n'étant que lu), normales et tangentes calculées une seule fois (avant : deux, au maillage puis au drapé).
        /// Même maillage final ; <paramref name="low"/> et <paramref name="high"/> : écart des hauteurs ajoutées (0 sans relief).
        /// </summary>
        private GameObject DrapedShape(string name, StyleMesh shape, Material material, out float low, out float high)
        {
            Transform parent = _root.transform;
            Draped data = Drape(shape, parent.localToWorldMatrix, parent.worldToLocalMatrix,
                StyleWorld.HasRelief ? (System.Func<float, float, float>)StyleWorld.StandHeight : null,
                shape.Vertices.Count >= ParallelVertices);
            return DrapedObject(name, data, material, out low, out high);
        }

        /// <summary>V3.05 (8e partie) : sommets drapés, UV et triangles d'un maillage fait par le code, prêts pour Unity.</summary>
        private sealed class Draped
        {
            public Vector3[] Vertices;
            public Vector2[] Uvs;
            public int[] Triangles;
            public float Low, High;
        }

        /// <summary>
        /// V3.05 (8e partie) : la partie de <see cref="DrapedShape"/> sans Unity (sommets posés sur le sol <paramref name="height"/>, null
        /// sans relief), faisable sur un fil de calcul : <paramref name="toWorld"/> et <paramref name="toLocal"/> sont les repères du parent.
        /// </summary>
        private static Draped Drape(StyleMesh shape, Matrix4x4 toWorld, Matrix4x4 toLocal, System.Func<float, float, float> height, bool parallel)
        {
            var data = new Draped { Vertices = new Vector3[shape.Vertices.Count] };
            Vector3[] vertices = data.Vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = new Vector3((float)shape.Vertices[i].X, (float)shape.Vertices[i].Y, (float)shape.Vertices[i].Z);
            if (height != null && vertices.Length > 0)
            {
                // L'objet est posé sans décalage sous parent : ses repères sont ceux de parent.
                var heights = new float[vertices.Length];
                void Drop(int i)
                {
                    Vector3 w = toWorld.MultiplyPoint3x4(vertices[i]);
                    float h = height(w.x, w.z);
                    heights[i] = h;
                    vertices[i] = toLocal.MultiplyPoint3x4(new Vector3(w.x, w.y + h, w.z));
                }
                // V3.05 (essai automatique du 5 décembre 2026 : 9,3 s d'une image pour la place pavée de l'Envers, 2 880 sommets) : en parallèle
                // seulement pour un grand maillage ; un petit se fait sur le fil du jeu (une boucle parallèle attend aussi ses aides, qui peuvent
                // attendre un fil libre derrière les calculs de fond : sol, herbe, navigation).
                if (parallel) System.Threading.Tasks.Parallel.For(0, vertices.Length, Drop);
                else for (int i = 0; i < vertices.Length; i++) Drop(i);
                data.Low = float.MaxValue;
                data.High = float.MinValue;
                foreach (float h in heights)
                {
                    data.Low = Mathf.Min(data.Low, h);
                    data.High = Mathf.Max(data.High, h);
                }
            }
            data.Uvs = shape.Uvs.Select(uv => new Vector2((float)uv.U, (float)uv.V)).ToArray();
            data.Triangles = shape.Triangles.ToArray();
            return data;
        }

        /// <summary>V3.05 (8e partie) : l'objet Unity d'un maillage drapé (fil du jeu).</summary>
        private GameObject DrapedObject(string name, Draped data, Material material, out float low, out float high)
        {
            low = data.Low;
            high = data.High;
            Transform parent = _root.transform;
            var mesh = new Mesh { name = name };
            _meshes.Add(mesh);
            if (data.Vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = data.Vertices;
            mesh.uv = data.Uvs;
            mesh.triangles = data.Triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private GameObject Shape(string name, StyleMesh shape, Material material, Transform parent)
        {
            var mesh = new Mesh { name = name };
            _meshes.Add(mesh);
            if (shape.Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = shape.Vertices.Select(v => new Vector3((float)v.X, (float)v.Y, (float)v.Z)).ToArray();
            mesh.uv = shape.Uvs.Select(uv => new Vector2((float)uv.U, (float)uv.V)).ToArray();
            mesh.triangles = shape.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Prisme droit de base <paramref name="points"/> (polygone convexe), de hauteur <paramref name="height"/>, faces vers l'extérieur.</summary>
        /// <summary>
        /// Prisme droit de base <paramref name="points"/> (polygone convexe, posé à la hauteur de ses points), de hauteur
        /// <paramref name="height"/>, faces vers l'extérieur. Essai réaliste : coordonnées de texture à l'échelle du monde (une répétition
        /// tous les <paramref name="tile"/> mètres ; dessus en x et z, flancs le long du bord et en hauteur), pour la pierre, le crépi, les
        /// planches et l'eau.
        /// </summary>
        private GameObject Prism(string name, List<Vector3> points, float height, Material material, bool occludes, float tile = 2.5f)
        {
            Vector3 c = Center(points) + Vector3.up * (height / 2f);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float scale = 1f / Mathf.Max(0.1f, tile);
            void Triangle(Vector3 a, Vector3 b, Vector3 d, Vector3 outward, System.Func<Vector3, Vector2> uv)
            {
                // Face visible du côté de sa normale (produit vectoriel, comme Mesh.RecalculateNormals) : ordre corrigé vers l'extérieur.
                Vector3 n = Vector3.Cross(b - a, d - a);
                if (Vector3.Dot(n, outward) < 0f)
                {
                    Vector3 t = b;
                    b = d;
                    d = t;
                }
                int k = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(d);
                uvs.Add(uv(a) * scale);
                uvs.Add(uv(b) * scale);
                uvs.Add(uv(d) * scale);
                triangles.Add(k);
                triangles.Add(k + 1);
                triangles.Add(k + 2);
            }
            Vector3 up = Vector3.up * height;
            System.Func<Vector3, Vector2> top = v => new Vector2(v.x, v.z);
            for (int i = 1; i + 1 < points.Count; i++) Triangle(points[0] + up, points[i] + up, points[i + 1] + up, Vector3.up, top);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i], q = points[(i + 1) % points.Count];
                Vector3 outward = (p + q) / 2f + Vector3.up * (height / 2f) - c;
                outward.y = 0f;
                Vector3 along = q - p;
                along.y = 0f;
                along = along.normalized;
                System.Func<Vector3, Vector2> side = v => new Vector2(Vector3.Dot(v - p, along), v.y);
                Triangle(p, q, q + up, outward, side);
                Triangle(p, q + up, p + up, outward, side);
            }
            var mesh = new Mesh();
            _meshes.Add(mesh);
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            // Revue Codex de la PR #57 (2e tour) : les cartes de relief (murs, tuiles, planches, vagues) ont besoin des tangentes.
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!occludes) return go;
            var min = new Vector3(points.Min(p => p.x), 0f, points.Min(p => p.z));
            var max = new Vector3(points.Max(p => p.x), height, points.Max(p => p.z));
            _occluders.Add(new Occluder { Transform = go.transform, Renderer = renderer, Lower = true, Min = min, Max = max });
            return go;
        }

        /// <summary>
        /// Essai réaliste : pavé droit aligné (centre, taille), en prisme pour avoir des textures à l'échelle du monde ; même place que le
        /// bloc simple qu'il remplace.
        /// </summary>
        private GameObject Box(string name, Vector3 center, Vector3 size, Material material, float tile)
        {
            float y = center.y - size.y / 2f, hx = size.x / 2f, hz = size.z / 2f;
            var points = new List<Vector3>
            {
                new Vector3(center.x - hx, y, center.z - hz), new Vector3(center.x + hx, y, center.z - hz),
                new Vector3(center.x + hx, y, center.z + hz), new Vector3(center.x - hx, y, center.z + hz),
            };
            return Prism(name, points, size.y, material, false, tile);
        }

        /// <summary>Matériau d'une matière de bâtiment (textures du catalogue), ou la couleur simple sans elles.</summary>
        private static Material Built(StyleSurface kind, Color color, out float tile) =>
            StyleWorld.Surface(kind, out tile) ?? Plain(color);   // relecture des Vallons agrandis : couleur simple partagée

        /// <summary>
        /// V2.60 (essai automatique du 29 novembre 2026 : mémoire réservée qui monte d'environ 15 Mo à chaque porte) : matériaux copiés pour
        /// ce seul décor (annonces au sol, ailes du moulin), rendus à sa destruction ; avant, une copie restait à chaque zone reconstruite.
        /// </summary>
        private readonly List<Material> _ownMaterials = new List<Material>();

        private Material Own(Material material)
        {
            if (material != null) _ownMaterials.Add(material);
            return material;
        }

        /// <summary>Copie d'un matériau texturé répétée (u, v) fois sur un bloc simple (les ailes du moulin, tournées).</summary>
        private static Material Tiled(Material material, float u, float v)
        {
            var copy = new Material(material);
            copy.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(0.05f, u), Mathf.Max(0.05f, v)));
            return copy;
        }

        private void AddOccluder(Transform transform, bool lower, Vector3 min, Vector3 max) =>
            _occluders.Add(new Occluder { Transform = transform, Renderer = transform.GetComponent<Renderer>(), Lower = lower, Min = min, Max = max });

        /// <summary>
        /// Essai de style (revue Codex de la PR #55) : un arbre ou un rocher des packs garde la coupe du décor qu'il remplace : chacune de ses
        /// parties est retirée tant que le modèle (sa boîte entière) se trouve entre la caméra et le joueur. V3.23.25 : <paramref name="plant"/>
        /// pour un arbre ou une plante (feuillage bien plus effacé qu'un mur, <see cref="OccluderRules.KindOf"/>).
        /// </summary>
        private void AddModelOccluders(GameObject model, bool shell = false, bool plant = false)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0) return;
            Bounds box = renderers[0].bounds;
            foreach (Renderer r in renderers) box.Encapsulate(r.bounds);
            foreach (Renderer r in renderers)
                _occluders.Add(new Occluder { Transform = r.transform, Renderer = r, Lower = false, Min = box.min, Max = box.max, Plant = plant,
                    HasShell = shell, ShellMin = shell ? box.min : Vector3.zero, ShellMax = shell ? box.max : Vector3.zero });
        }

        /// <summary>
        /// Sous-lot V2.11 (décision de Damien du 9 novembre 2026) : le pont de pierre (« Medieval Bridge » de JooL, 15,4 m de long) posé en
        /// travers de la rivière (suivant x), un peu plus long que le passage, son parapet à hauteur de main au-dessus du tablier où l'on
        /// marche ; l'échelle et la rotation se règlent dans le catalogue. Faux sans le modèle.
        /// </summary>
        private bool StoneBridge(float x0, float z0, float x1, float z1)
        {
            if (!Wave5View.Has(Wave5Role.StoneBridge)) return false;
            var center = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            GameObject bridge = Wave5View.Place(_root.transform, Wave5Role.StoneBridge, "pont de pierre", center, 90f);
            if (bridge == null || !StyleLook.VisibleBounds(bridge, out Bounds b) || b.size.x < 0.5f)
            {
                if (bridge != null) Object.Destroy(bridge);
                return false;
            }
            // Son long côté suit x une fois tourné : à la longueur du passage (+15 %), largeur gardée en proportion.
            float k = (x1 - x0) * 1.15f / b.size.x;
            bridge.transform.localScale *= k;
            StyleLook.VisibleBounds(bridge, out b);
            bridge.transform.position += new Vector3(center.x - b.center.x, BridgeRise + 1.0f - b.max.y, center.z - b.center.z);
            AddModelOccluders(bridge);
            return true;
        }

        /// <summary>Flèche (m) du pont cintré : le milieu du tablier est à 4 cm + 35 cm au-dessus du sol.</summary>
        private const float BridgeRise = 0.35f;

        /// <summary>
        /// Pont entre les deux bras de la rivière (« riviere_sud » et « riviere_nord »), s'ils existent. La rivière coule suivant z (bande
        /// x0..x1) ; le passage est la coupure entre ses deux bras (z0..z1), et le pont se traverse suivant x, d'une rive à l'autre
        /// (revue Codex de la PR #34 : axes précisés). Essai réaliste 5 (choix de Damien du 27 octobre 2026 : « pont cintré fait par moi ») :
        /// pont de bois bombé fait par le code (<see cref="StyleShapes.Bridge"/>) : planches une à une, longerons, poteaux et lisses de
        /// rondins, culées de pierres ; les personnages montent avec son tablier (<see cref="StyleWorld.StandHeight"/>).
        /// </summary>
        private void Bridge(CombatSpace space)
        {
            // V3.05 (3e partie) : l'emprise du tablier est celle de DeckOf (l'herbe préparée d'avance la reprend).
            (float x0, float z0, float x1, float z1, float rise) = DeckOf(space);
            if (rise <= 0f) return;
            // Essai réaliste (demande de Damien du 27 octobre 2026 : « le pont n'est pas réaliste ») : la rivière coule sous le pont.
            if (_rivers.Count > 0 && BridgeGap(space) is (float gx0, float gz0, float gx1, float gz1))
                WaterSurface("Rivière (sous le pont)", new List<Vector3> { new Vector3(gx0, 0f, gz0), new Vector3(gx1, 0f, gz0), new Vector3(gx1, 0f, gz1), new Vector3(gx0, 0f, gz1) });
            // Décision de Damien du 9 novembre 2026 : le pont de pierre de JooL remplace le pont cintré de bois, s'il est déposé (sinon le
            // pont cintré, comme avant) ; on y marche à la même hauteur (le tablier du moteur ne change pas).
            _deck = (x0, z0, x1, z1, BridgeRise);   // V3.05 (7e partie) : repris quand ce décor devient celui qu'on voit (Reassert)
            if (StoneBridge(x0, z0, x1, z1))
            {
                if (!Concealed) StyleWorld.Deck(x0, z0, x1, z1, BridgeRise);   // caché : le tablier du décor montré reste
                return;
            }
            Material wood = Built(StyleSurface.Wood, new Color(0.55f, 0.4f, 0.24f), out float woodTile);
            Material bark = StyleWorld.Surface(StyleSurface.Bark, out float barkTile) ?? wood;
            Material stone = Stone(out float stoneTile);
            StyleBridgeShapes bridge = StyleShapes.Bridge(x0, z0, x1, z1, BridgeRise, "pont", woodTile, barkTile, stoneTile);
            Shape("Pont (planches et poutres)", bridge.Wood, wood);
            Shape("Pont (rambardes)", bridge.Bark, bark);
            Shape("Pont (culées)", bridge.Stone, stone);
            if (!Concealed) StyleWorld.Deck(x0, z0, x1, z1, BridgeRise);   // caché : le tablier du décor montré reste
        }

        /// <summary>
        /// Abri sur les piliers (« pilier… ») s'il y en a : ses poteaux sont les piliers du moteur. Essai réaliste 5 (demande de Damien du
        /// 27 octobre 2026 : « il faudrait texturer le bâtiment ») : vraie charpente faite par le code (<see cref="StyleShapes.Shelter"/>) :
        /// poteaux sur socles de pierre, sablières, entraits, aisseliers, et toit à deux pans couvert de tuiles. Le toit (et ce qui est
        /// dessous : chevrons, faîtage) cache ce qui est dessous et est retiré quand le joueur y entre.
        /// </summary>
        private void Roof(CombatSpace space)
        {
            List<SpaceObstacle> pillars = space.Obstacles.Where(o => o.Id.StartsWith("pilier")).ToList();
            if (pillars.Count < 2) return;
            // V2.25.2 : les piliers de l'atelier sont des piliers en ruine (1,20 à 3,40 m) : plus d'abri sur eux.
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog != null && pillars.Any(o => catalog.OwnBuilding(o.Id) != null)) return;
            int children = _root.transform.childCount, occluders = _occluders.Count, boxes = _cameraBoxes.Count;
            var posts = pillars.Select(o => ((double)Raw((o.Points.Min(p => p.X.Raw) + o.Points.Max(p => p.X.Raw)) / 2),
                (double)Raw((o.Points.Min(p => p.Z.Raw) + o.Points.Max(p => p.Z.Raw)) / 2))).ToList();
            Material wood = Built(StyleSurface.Wood, new Color(0.42f, 0.3f, 0.2f), out float woodTile);
            Material tiles = Built(StyleSurface.Roof, new Color(0.5f, 0.22f, 0.16f), out float roofTile);
            Material stone = Stone(out float stoneTile);
            StyleShelterShapes shelter = StyleShapes.Shelter(posts, "abri", woodTile, roofTile, stoneTile);
            Shape("Abri (charpente)", shelter.Frame, wood);
            Shape("Abri (socles)", shelter.Stone, stone);
            GameObject roof = Shape("Toit", shelter.RoofTiles, tiles);
            GameObject under = Shape("Toit (voliges et chevrons)", shelter.RoofWood, wood);
            float x0 = Raw(pillars.Min(o => o.Points.Min(p => p.X.Raw))) - 0.8f, x1 = Raw(pillars.Max(o => o.Points.Max(p => p.X.Raw))) + 0.8f;
            float z0 = Raw(pillars.Min(o => o.Points.Min(p => p.Z.Raw))) - 0.8f, z1 = Raw(pillars.Max(o => o.Points.Max(p => p.Z.Raw))) + 0.8f;
            float top = (float)shelter.RoofTop;
            _roofMin = new Vector3(x0, 0f, z0);
            _roofMax = new Vector3(x1, top, z1);
            _hasRoof = true;
            var min = new Vector3((float)shelter.X0, 3f, (float)shelter.Z0);
            var max = new Vector3((float)shelter.X1, top, (float)shelter.Z1);
            AddOccluder(roof.transform, false, min, max);
            AddOccluder(under.transform, false, min, max);
            // V2.24 : l'abri monte sur le replat de ses piliers (le même pour tous : ils sont groupés).
            float lift = StyleWorld.StandHeight((x0 + x1) / 2f, (z0 + z1) / 2f);
            Lift(children, occluders, boxes, lift);
            _roofMin += Vector3.up * lift;
            _roofMax += Vector3.up * lift;
        }

        /// <summary>
        /// V2.53 (audit des performances, docs/PERFS.md) : sur un PC modeste ou un téléphone, les petits objets du décor (moins de
        /// <see cref="PerfRules.SmallCaster"/> m : bougies, gobelets, cailloux, petites caisses) ne projettent plus d'ombre ; chacun était
        /// redessiné dans chaque cascade de la carte d'ombres. Les corps animés gardent la leur. Rien ne change sur le PC complet.
        /// </summary>
        private void SmallCasters() => SmallCasters(_root);

        /// <summary>V2.59 : la même coupure sous <paramref name="root"/> (décor posé après coup : pièces du Bourg, cases de l'Envers).</summary>
        private static void SmallCasters(GameObject root)
        {
            DeviceTier tier = DeviceQuality.Tier;
            if (root == null || !PerfRules.Reduced(tier)) return;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.On) continue;
                Vector3 size = r.bounds.size;
                if (!PerfRules.CastsShadow(size.x, size.y, size.z, tier)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // --- Coupe des décors qui cachent le joueur --------------------------------------------------------------------------

        /// <summary>
        /// Coupe ce qui se trouve entre la caméra et le joueur (et le toit quand il est dessous) ; le reste reprend sa taille. Seul
        /// l'affichage change : un ennemi derrière une paroi reste caché (<see cref="EdS.Runtime.OtherState.InSight"/>).
        /// <paramref name="player"/> est le **milieu du corps** affiché (les pieds plus 1 m, comme <c>ArenaView.Feet</c> l'enlève), le
        /// repère de <see cref="OccluderRules.BodyPoints"/> (V1.10).
        /// </summary>
        public void Cut(Vector3 camera, Vector3 player, float deltaTime)
        {
            // V2.96 (essai joué du 2 décembre 2026, défaut 35 : le Bourg à 12 images/s, « décor de l'espace » à 105 ms par image lente) : le
            // relevé des saccades sépare maintenant ce que coûte chaque partie de la coupe.
            FrameProbe.Lap("décor : annonces au sol");
            BourgStep(camera);   // V2.59 : le Bourg posé par lots, le plus proche de la caméra d'abord
            FrameProbe.Lap("décor : Bourg posé par lots");
            PlantStep(camera);   // V2.91 : les plantes aussi
            DrownPlants();   // essai du 23 décembre 2026 : celles que la crue recouvre
            FrameProbe.Lap("décor : plantes posées par lots");
            _grass?.Draw(camera);   // essai réaliste 4 : l'herbe en brins proche de la caméra
            FrameProbe.Lap("décor : herbe en brins");
            Walk(deltaTime);   // essai réaliste 8 : les passants du bourg
            ResidentsStep(camera, player, deltaTime);   // V2.58 : les habitants qui suivent leur journée
            FrameProbe.Lap("décor : passants et habitants");
            if (_indoor) Flicker();
            if (_cave) CaveDaylight(1f - StyleWorld.NightShare);   // V2.46 : le jour du rideau d'eau suit l'heure   // intérieurs : le feu, les bougies et les lanternes vacillent
            foreach (StyleGrass crop in _crops) crop.Draw(camera);   // Vallons agrandis : le blé des champs
            StyleWorld.AnimateWater(Time.time);   // essai réaliste : les vagues de la rivière glissent
            bool underRoof = _hasRoof && player.x >= _roofMin.x && player.x <= _roofMax.x && player.z >= _roofMin.z && player.z <= _roofMax.z;
            // V2.53 (audit des performances) : boîte des segments caméra-corps ; un décor au repos (entier, pas au-dessus, pas de toit)
            // dont la boîte ne la touche pas est sauté sans appel à Unity (des milliers de pièces par image dans le Bourg).
            var reach = OccluderRules.Reach((camera.x, camera.y, camera.z), (player.x, player.y, player.z));
            for (int i = 0; i < _occluders.Count; i++)
            {
                Occluder o = _occluders[i];
                // V3.00 : la boîte de ce que l'on voit d'un modèle (porche compris) contient sa boîte d'emprise.
                Vector3 lo = o.HasShell ? o.ShellMin : o.Min, hi = o.HasShell ? o.ShellMax : o.Max;
                if (!o.Overhead && !underRoof && o.Cut >= 1f && o.Held <= 0f
                    && !OccluderRules.Overlap((lo.x - OccluderRules.ShellMargin, lo.y - OccluderRules.ShellMargin, lo.z - OccluderRules.ShellMargin),
                        (hi.x + OccluderRules.ShellMargin, hi.y + OccluderRules.ShellMargin, hi.z + OccluderRules.ShellMargin), reach.Min, reach.Max)) continue;
                if (o.Transform == null) continue;
                // V1.10 (essai 10) : un décor au-dessus atteint par la caméra, ou le toit sous lequel on se tient, disparaît ; un décor entre
                // la caméra et le corps (bas des jambes, milieu ou tête : avant, la tête seule) cache le joueur.
                if (o.Overhead) o.AtHeight = OccluderRules.Overhead(camera.y, o.Min.y, o.AtHeight);
                bool hidden = o.Overhead && o.AtHeight || underRoof && o.Min.y >= 2.9f && Overlaps(o, _roofMin, _roofMax);
                // V3.00 : la caméra posée dans un modèle (sur le toit de son porche, contre un avant-toit) le fait aussi passer en transparence.
                bool masksNow = hidden || Masks(camera, player, o)
                    || o.HasShell && OccluderRules.CameraInside((camera.x, camera.y, camera.z), (lo.x, lo.y, lo.z), (hi.x, hi.y, hi.z));
                // V3.23.25 : un décor qui vient de cacher le héros le reste un court instant (au bord de la ligne de vue, pas de clignotement).
                bool masks = OccluderRules.Held(masksNow, o.Held);
                o.Held = (float)OccluderRules.Hold(masksNow, o.Held, deltaTime);
                if (!o.FadeChecked && masks) PrepareFade(o);
                if (o.Faded != null)
                {
                    // V1.10 : fondu en transparence (matériaux d'URP), au lieu de s'abaisser ou de disparaître d'un coup. V3.23.25 : Cut est
                    // l'avancée du fondu (1 plein, 0 effacé), chaque matière s'efface jusqu'à l'opacité de son genre (feuillage, plante, solide)
                    // selon la distance de la caméra au décor ; le retour au plein est plus doux que l'effacement.
                    o.Cut = (float)OccluderRules.Advance(o.Cut, masks, deltaTime);
                    float distance = (float)OccluderRules.DistanceToBox((camera.x, camera.y, camera.z), (o.Min.x, o.Min.y, o.Min.z), (o.Max.x, o.Max.y, o.Max.z));
                    ApplyFade(o, hidden, distance, deltaTime);
                    // V3.23.25 (revue Codex de la PR #397) : au passage en transparence, et à chaque changement de saison ou de lueur pendant
                    // que l'arbre reste effacé, ses copies reprennent la matière d'origine (sans allocation ; rien sinon).
                    if (o.HasLeaf && o.Clearing && o.LeafVersion != _leafVersion) SyncLeaves(o, _leafVersion);
                    continue;
                }
                // Décor sans matériau qui sache devenir transparent (shader d'un pack) : coupe d'avant, abaissé ou retiré.
                float height = o.Max.y - o.Min.y;
                float target = !masks ? 1f : o.Lower && height > CutHeight ? CutHeight / height : CutHeight;
                float before = o.Cut;
                o.Cut = Mathf.MoveTowards(o.Cut, target, deltaTime * 4f);
                // V2.53 : rien n'est réécrit dans Unity sans changement (avant : une écriture par décor et par image).
                if (o.Lower)
                {
                    if (o.Cut != before)
                    {
                        Vector3 s = o.Transform.localScale;
                        o.Transform.localScale = new Vector3(s.x, o.Cut, s.z);
                    }
                }
                else if (o.Renderer != null && o.Renderer.enabled != o.Cut > 0.5f) o.Renderer.enabled = o.Cut > 0.5f;
            }
            FadeProps(camera, player, deltaTime);   // V3.27.1 : les petits meubles aussi
            FrameProbe.Lap("décor : coupe et eau");
        }

        /// <summary>V1.10 : le décor est-il entre la caméra et l'un des points du corps (<see cref="OccluderRules.BodyPoints"/>) ?</summary>
        private static bool Masks(Vector3 camera, Vector3 player, Occluder o)
        {
            return OccluderRules.MasksBody((camera.x, camera.y, camera.z), (player.x, player.y, player.z), (o.Min.x, o.Min.y, o.Min.z), (o.Max.x, o.Max.y, o.Max.z));
        }

        /// <summary>
        /// V1.10 : prépare le fondu d'un décor, la première fois qu'il cache le joueur : ses renderers (ceux de ses enfants pour un mur
        /// d'intérieur, qui porte aussi ses meubles accrochés), leurs matériaux et une copie transparente de chacun. Un seul matériau qui
        /// ne sait pas devenir transparent (shader sans « _Surface » ni « _BaseColor », et pas « EdS/Feuillage ») : pas de fondu, la coupe
        /// d'avant reste. Les particules (feu de la cheminée) ne s'effacent pas. V3.23.25 (relecture indépendante de la PR #397) : les
        /// matières « EdS/Feuillage » (arbres de l'atelier) ont leur copie transparente (<see cref="LeafFade"/>).
        /// </summary>
        private static void PrepareFade(Occluder o)
        {
            o.FadeChecked = true;
            Renderer[] all = o.Renderer != null ? new[] { o.Renderer } : o.Transform.GetComponentsInChildren<Renderer>();
            var renderers = new List<Renderer>();
            foreach (Renderer r in all)
                if (r != null && !(r is ParticleSystemRenderer) && r.gameObject.name != WinterLook.OverlayName) renderers.Add(r);   // V2.44.3 : la neige posée suit son modèle (SnowCover)
            if (renderers.Count == 0) return;
            var copies = new Dictionary<Material, Material>();
            var solid = new Material[renderers.Count][];
            var clear = new Material[renderers.Count][];
            var alpha = new float[renderers.Count][];
            var kind = new FadeKind[renderers.Count][];
            var leafy = new bool[renderers.Count][];
            for (int i = 0; i < renderers.Count; i++)
            {
                Material[] materials = renderers[i].sharedMaterials ?? new Material[0];
                solid[i] = materials;
                clear[i] = new Material[materials.Length];
                alpha[i] = new float[materials.Length];
                kind[i] = new FadeKind[materials.Length];
                leafy[i] = new bool[materials.Length];
                for (int k = 0; k < materials.Length; k++)
                {
                    Material m = materials[k];
                    bool leaf = m != null && m.HasProperty(FadeId);
                    if (m == null || !leaf && (!m.HasProperty("_Surface") || !m.HasProperty(BaseColorId)))
                    {
                        foreach (Material made in copies.Values) Object.Destroy(made);
                        return;
                    }
                    if (!copies.TryGetValue(m, out Material copy)) copies[m] = copy = leaf ? LeafFade(m) : Transparent(m);
                    clear[i][k] = copy;
                    alpha[i][k] = leaf ? 1f : m.GetColor(BaseColorId).a;
                    kind[i][k] = KindOf(m, o.Plant);
                    leafy[i][k] = leaf;
                    o.HasLeaf |= leaf;
                }
            }
            o.Faded = renderers.ToArray();
            o.WasEnabled = renderers.Select(r => r.enabled).ToArray();
            o.Shadow = renderers.Select(r => r.shadowCastingMode).ToArray();
            o.Leafy = leafy;
            o.Applied = 1f;
            o.AppliedShown = true;
            o.AppliedPlant = o.AppliedFoliage = o.AppliedSolid = -1f;
            o.ShownEach = new bool[renderers.Count];
            for (int i = 0; i < renderers.Count; i++) o.ShownEach[i] = true;
            o.Solid = solid;
            o.Clear = clear;
            o.Alpha = alpha;
            o.Kind = kind;
        }

        /// <summary>
        /// V3.23.25 : genre d'une matière (<see cref="OccluderRules.KindOf"/>) d'après son nom, celui de sa texture et sa découpe par la
        /// transparence (« _AlphaClip » d'URP). Appelé une fois par matière, quand le fondu se prépare.
        /// </summary>
        private static FadeKind KindOf(Material m, bool plant)
        {
            Texture texture = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            bool clip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f || m.IsKeywordEnabled("_ALPHATEST_ON");
            return OccluderRules.KindOf(m.name, texture != null ? texture.name : null, clip, plant);
        }

        private const string FadeId = "_Fade", BaseColorId = "_BaseColor", BaseMapName = "_BaseMap", BumpMapId = "_BumpMap", PrevMapId = "_PrevMap",
            HasPrevId = "_HasPrev", PrevColorId = "_PrevColor", GlowColorId = "_GlowColor";

        /// <summary>
        /// V3.23.25 (relecture indépendante de la PR #397 : les arbres de l'atelier, au shader découpé « EdS/Feuillage » sans « _Surface »,
        /// s'éteignaient en entier, tronc compris) : copie transparente d'une matière « EdS/Feuillage » : passe éclairée en mélange alpha
        /// (« _FadeSrc », « _FadeDst »), sans écriture de profondeur, file des transparents ; son opacité est « _Fade » (la découpe par
        /// l'alpha de la texture et de « _BaseColor » garde la forme des feuilles et l'ombre portée inchangée).
        /// </summary>
        private static Material LeafFade(Material source)
        {
            var copy = new Material(source);
            ParticleBlend blend = ParticleRules.Transparent(0);   // le mélange alpha des copies d'URP (SrcAlpha, OneMinusSrcAlpha, file 3000)
            copy.SetFloat("_FadeSrc", blend.Src);
            copy.SetFloat("_FadeDst", blend.Dst);
            copy.SetFloat("_FadeZWrite", 0f);
            copy.SetFloat(FadeId, 1f);
            copy.SetOverrideTag("RenderType", "Transparent");
            copy.renderQueue = blend.Queue;
            return copy;
        }

        /// <summary>
        /// V3.23.25 : la copie d'une matière « EdS/Feuillage » reprend ce que la saison et l'heure ont changé depuis (feuillage de la saison,
        /// saison d'avant en fondu, lueur des veines) : au passage en transparence, puis à chaque changement de saison ou de lueur tant
        /// qu'elle est en usage (revue Codex de la PR #397, <see cref="SyncLeaves"/>). Sans allocation.
        /// </summary>
        private static void LeafSync(Material solid, Material copy)
        {
            if (solid == null || copy == null) return;
            if (solid.HasProperty(BaseMapName)) copy.SetTexture(BaseMapName, solid.GetTexture(BaseMapName));
            if (solid.HasProperty(BumpMapId)) copy.SetTexture(BumpMapId, solid.GetTexture(BumpMapId));
            if (solid.HasProperty(PrevMapId)) copy.SetTexture(PrevMapId, solid.GetTexture(PrevMapId));
            if (solid.HasProperty(HasPrevId)) copy.SetFloat(HasPrevId, solid.GetFloat(HasPrevId));
            if (solid.HasProperty(PrevColorId))   // V3.29.2 : la teinte des feuilles suit la saison
            {
                copy.SetColor(PrevColorId, solid.GetColor(PrevColorId));
                copy.SetColor(BaseColorId, solid.GetColor(BaseColorId));
            }
            if (solid.HasProperty(GlowColorId)) copy.SetColor(GlowColorId, solid.GetColor(GlowColorId));
        }

        /// <summary>
        /// V3.23.25 (revue Codex de la PR #397) : les copies « EdS/Feuillage » du décor reprennent leur matière d'origine (saison, lueur), et
        /// la version reprise devient <paramref name="version"/>. Sans allocation.
        /// </summary>
        private static void SyncLeaves(Occluder o, int version)
        {
            for (int i = 0; i < o.Clear.Length; i++)
                for (int k = 0; k < o.Clear[i].Length; k++)
                    if (o.Leafy[i][k]) LeafSync(o.Solid[i][k], o.Clear[i][k]);
            o.LeafVersion = version;
        }

        /// <summary>
        /// V1.10 : copie transparente (mélange alpha d'URP, sans écriture de profondeur, file des transparents) d'un matériau d'URP. Le modèle
        /// transparent est emporté par la construction (<c>EdsBuildShaders</c>, « EdsCouleurFondu ») pour que sa variante reste dans le jeu.
        /// </summary>
        private static Material Transparent(Material source)
        {
            var copy = new Material(source);
            if (source.GetFloat("_Surface") > 0.5f) return copy;   // déjà transparent (rais de lumière) : son mélange reste
            ParticleBlend blend = ParticleRules.Transparent(0);
            copy.SetFloat("_Surface", blend.Surface);
            copy.SetFloat("_Blend", blend.Blend);
            copy.SetFloat("_SrcBlend", blend.Src);
            copy.SetFloat("_DstBlend", blend.Dst);
            copy.SetFloat("_SrcBlendAlpha", blend.SrcAlpha);
            copy.SetFloat("_DstBlendAlpha", blend.DstAlpha);
            copy.SetFloat("_ZWrite", 0f);
            copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            copy.SetOverrideTag("RenderType", "Transparent");
            copy.renderQueue = blend.Queue;
            return copy;
        }

        /// <summary>
        /// V1.10 : met l'opacité du décor (copies transparentes tant qu'il n'est pas plein, matériaux d'origine sinon). Relecture : rien
        /// n'est réappliqué si rien n'a changé ; un renderer n'est allumé ou éteint qu'au passage du seuil <see cref="OccluderRules.Shown"/>,
        /// et un renderer éteint avant le fondu (ailleurs dans le jeu) n'est jamais rallumé. V3.23.25 : chaque matière va de son opacité
        /// pleine à celle de son genre (<see cref="OccluderRules.FadeAlphaFor"/> à <paramref name="distance"/> m de la caméra ; 0 pour un décor
        /// au-dessus, <paramref name="hidden"/>) selon l'avancée <c>o.Cut</c> ; un renderer dont toutes les matières sont effacées n'est plus
        /// dessiné (feuillage tout près de la caméra) mais garde son ombre au sol (relecture indépendante de la PR #397 : « ombres
        /// seulement », sans saut d'ombre ; un décor au-dessus ou un toit s'éteint comme avant). Sans allocation.
        /// </summary>
        private static void ApplyFade(Occluder o, bool hidden, float distance, float deltaTime)
        {
            bool clear = OccluderRules.Clear(o.Cut);
            // V3.23.25 (revue Codex de la PR #397) : le passage caché (toit, poutre effacés : 0) ↔ transparent (opacité de son genre) est lissé
            // comme l'avancée Cut (4 par seconde, 0,25 s), au lieu de sauter d'un coup quand « hidden » change pendant le maintien. Tant que
            // le décor est plein (rien de visible à lisser), l'état est pris tel quel. Sans allocation.
            float hideTarget = hidden ? 1f : 0f;
            o.HideMix = clear ? Mathf.MoveTowards(o.HideMix, hideTarget, deltaTime * 4f) : hideTarget;
            float keep = 1f - o.HideMix;
            float solidFloor = (float)OccluderRules.FadeAlphaFor(FadeKind.Solid, distance) * keep;
            float plantFloor = (float)OccluderRules.FadeAlphaFor(FadeKind.Plant, distance) * keep;
            float foliageFloor = (float)OccluderRules.FadeAlphaFor(FadeKind.Foliage, distance) * keep;
            // Plein et déjà plein : rien à faire ; sinon, rien de changé (avancée et opacités à 1/1000 près) : rien non plus.
            if (Mathf.Abs(o.Cut - o.Applied) < 1e-4f && (!clear || Mathf.Abs(solidFloor - o.AppliedSolid) < 1e-3f
                && Mathf.Abs(plantFloor - o.AppliedPlant) < 1e-3f && Mathf.Abs(foliageFloor - o.AppliedFoliage) < 1e-3f)) return;
            bool anyShown = false;
            for (int i = 0; i < o.Faded.Length; i++)
            {
                Renderer r = o.Faded[i];
                if (r == null) continue;
                if (clear != o.Clearing) r.sharedMaterials = clear ? o.Clear[i] : o.Solid[i];
                bool shown = true;
                if (clear)
                {
                    shown = false;
                    for (int k = 0; k < o.Clear[i].Length; k++)
                    {
                        FadeKind kind = o.Kind[i][k];
                        float floor = kind == FadeKind.Foliage ? foliageFloor : kind == FadeKind.Plant ? plantFloor : solidFloor;
                        float mix = (float)OccluderRules.Mix(o.Cut, floor);
                        if (OccluderRules.Shown(mix)) shown = true;
                        Material m = o.Clear[i][k];
                        if (o.Leafy[i][k])
                        {
                            m.SetFloat(FadeId, mix);   // la découpe (_BaseColor) ne bouge pas : forme des feuilles et ombre gardées
                            continue;
                        }
                        Color c = m.GetColor(BaseColorId);
                        c.a = o.Alpha[i][k] * mix;
                        m.SetColor(BaseColorId, c);
                    }
                }
                Show(o, i, shown, !hidden);
                o.ShownEach[i] = shown;
                anyShown |= shown;
            }
            if (!clear) o.LeafVersion = -1;   // V3.23.25 : copies à reprendre au prochain passage en transparence (SyncLeaves)
            o.Clearing = clear;
            o.AppliedShown = anyShown;
            o.Applied = o.Cut;
            o.AppliedSolid = solidFloor;
            o.AppliedPlant = plantFloor;
            o.AppliedFoliage = foliageFloor;
        }

        /// <summary>
        /// V3.23.25 (relecture indépendante de la PR #397) : renderer <paramref name="i"/> dessiné ou effacé. Effacé avec
        /// <paramref name="keepShadow"/> (feuillage tout près) : « ombres seulement », son ombre au sol reste ; sans (décor au-dessus, toit) ou
        /// sans ombre d'origine : éteint, comme avant. Dessiné : son état d'origine. Un renderer éteint avant le fondu n'est jamais rallumé.
        /// Rien n'est réécrit sans changement.
        /// </summary>
        private static void Show(Occluder o, int i, bool shown, bool keepShadow)
        {
            Renderer r = o.Faded[i];
            UnityEngine.Rendering.ShadowCastingMode origin = o.Shadow[i];
            bool shadowOnly = !shown && keepShadow && origin != UnityEngine.Rendering.ShadowCastingMode.Off;
            bool enabled = o.WasEnabled[i] && (shown || shadowOnly);
            UnityEngine.Rendering.ShadowCastingMode mode = shadowOnly ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : origin;
            if (r.enabled != enabled) r.enabled = enabled;
            if (r.shadowCastingMode != mode) r.shadowCastingMode = mode;
        }

        /// <summary>V1.10 : rend au décor ses matériaux d'origine et libère les copies transparentes.</summary>
        private static void ReleaseFade(Occluder o)
        {
            if (o.Faded == null) return;
            var made = new HashSet<Material>();
            for (int i = 0; i < o.Faded.Length; i++)
            {
                if (o.Faded[i] != null)
                {
                    o.Faded[i].sharedMaterials = o.Solid[i];
                    // Rendu à son état d'origine (V3.23.25 : renderer par renderer, ombre comprise).
                    if (o.ShownEach != null && !o.ShownEach[i])
                    {
                        o.Faded[i].enabled = o.WasEnabled[i];
                        o.Faded[i].shadowCastingMode = o.Shadow[i];
                    }
                }
                foreach (Material m in o.Clear[i]) made.Add(m);
            }
            foreach (Material m in made) Object.Destroy(m);
            o.Faded = null;
            o.FadeChecked = false;
            o.Clearing = false;
            o.LeafVersion = -1;
        }

        private static bool Overlaps(Occluder o, Vector3 min, Vector3 max) =>
            o.Max.x >= min.x && o.Min.x <= max.x && o.Max.z >= min.z && o.Min.z <= max.z;

        // --- Attaques annoncées au sol -------------------------------------------------------------------------------------

        /// <summary>
        /// Dessine les attaques annoncées. Essai réaliste 6 (essai de Damien du 27 octobre 2026 : « la charge rouge du sanglier ou les rond
        /// des autres personnages ») : une forme translucide au bord lumineux (shader « EdS/Annonce »), dont le front avance jusqu'au bout
        /// au moment de l'impact, avec des chevrons ou des ondes ; rouge vif et pulsée si l'attaque est imparable ; une zone qui reste
        /// pulse pendant ses impulsions. Une attaque dirigée annoncée (sans forme) est un cercle sous sa cible.
        /// </summary>
        public void Zones(IReadOnlyList<AnnouncedAttack> announced, double now, System.Func<string, Vector3?> position,
            System.Func<string, string, bool> unblockable)
        {
            var seen = new HashSet<string>();
            int used = 0;
            foreach (AnnouncedAttack attack in announced)
            {
                string key = attack.Actor + "/" + attack.Attack + "/" + attack.ImpactTick;
                seen.Add(key);
                if (!_firstSeen.TryGetValue(key, out long first))
                {
                    first = (long)now;
                    _firstSeen[key] = first;
                }
                double span = System.Math.Max(1, attack.ImpactTick - first);
                float progress = Mathf.Clamp01((float)((now - first) / span));
                bool lingering = now >= attack.ImpactTick && attack.LastTick > attack.ImpactTick;
                if (used == _zones.Count) _zones.Add(new ZoneView(_root.transform, _fill));
                ZoneView zone = _zones[used++];
                bool danger = unblockable(attack.Actor, attack.Attack);
                if (attack.Zone != null) zone.Show(attack.Zone, progress, danger, lingering);
                else if (attack.Target != null && position(attack.Target) is Vector3 p) zone.ShowCircle(p.x, p.z, 1.1f, progress, danger, false);
                else zone.Hide();
            }
            for (int i = used; i < _zones.Count; i++) _zones[i].Hide();
            foreach (string gone in _firstSeen.Keys.Where(k => !seen.Contains(k)).ToList()) _firstSeen.Remove(gone);
        }

        public void Destroy() => Destroy(true);

        /// <summary>
        /// V3.05 (7e partie) : détruit ce décor ; <paramref name="shared"/> faux pour un décor construit caché qui n'a jamais été montré :
        /// le tablier du pont, le relief et les mondes (pièce, grotte, Envers) restent ceux du décor montré.
        /// </summary>
        public void Destroy(bool shared)
        {
            StyleWorld.Release(_terrain);   // essai réaliste : données du terrain créées par le code, rendues avec lui
            _grass?.Destroy();
            foreach (StyleGrass crop in _crops) crop.Destroy();
            foreach (Mesh mesh in _meshes) Object.Destroy(mesh);   // relecture des Vallons agrandis : les maillages faits par le code
            foreach (Occluder o in _occluders) ReleaseFade(o);   // V1.10 : copies transparentes des décors passés en fondu
            if (shared)
            {
                StyleWorld.Deck(0f, 0f, 0f, 0f, 0f);   // essai réaliste 5 : plus de pont cintré sous les pieds
                StyleWorld.SetRelief(null);   // V2.24 : plus de relief sous les pieds
                if (_indoor) StyleWorld.SetIndoors(false);   // intérieurs : le ciel, le soleil et la brume reviennent
                if (_cave) StyleWorld.SetCave(false);   // V2.46 : sortie de la grotte
            }
            else _envers = false;   // V3.05 (7e partie) : ReleaseEnvers ne quitte pas l'Envers du décor montré
            if (_caveCrystal != null) Object.Destroy(_caveCrystal);
            ReleaseNight();   // sous-lot V2.1 : matériaux du décor de nuit
            ReleaseWeather();   // sous-lot V2.2 : matériau des flaques
            ReleaseRebuilds();   // V2.43.3 : matériaux de l'échafaudage des chantiers
            ReleaseHome();   // V2.53.3 : matériaux de la maison du joueur
            ReleaseVines();   // V2.44.4 : matériaux des rangs de vigne
            _bourgPending.Clear();   // V2.59 : pièces du Bourg pas encore posées
            _planted.Clear();
            _plantPending.Clear();   // V2.91 : plantes pas encore posées
            _plantOrder = null;
            _bourgOrder = null;
            _reflections = null;
            ReleaseEnvers();   // V2.51b : variantes sombres des matériaux, lumière de l'Envers
            if (_ice != null && _ice != _water) Object.Destroy(_ice);   // V2.44.3 (revue Codex de la PR #232) : copie de l'eau qui gèle
            foreach (Material m in _ownMaterials) if (m != null) Object.Destroy(m);   // V2.60 : annonces au sol, ailes du moulin
            _ownMaterials.Clear();
            _pavingMaterials.Clear();   // V2.95 : copies teintées des dalles de la place (rendues avec _ownMaterials)
            Object.Destroy(_root);
        }

        /// <summary>
        /// Vallons agrandis : le décor est gardé pour un nouveau combat sur le même espace (<see cref="Key"/>) : les annonces au sol sont
        /// effacées et tout ce qui avait été coupé reprend sa taille.
        /// </summary>
        public void Reset()
        {
            Finish();   // V3.01 (relecture indépendante de la PR #318) : un décor dont la pose a été interrompue est fini avant d'être repris
            _firstSeen.Clear();
            foreach (ZoneView zone in _zones) zone.Hide();
            foreach (Occluder o in _occluders)
            {
                o.Cut = 1f;
                o.Held = 0f;   // V3.23.25 : plus de maintien
                if (o.Faded != null)
                {
                    o.HideMix = 0f;
                    ApplyFade(o, false, 0f, 0f);   // V1.10 : matériaux d'origine, décor plein
                    continue;
                }
                if (o.Lower)
                {
                    Vector3 s = o.Transform.localScale;
                    o.Transform.localScale = new Vector3(s.x, 1f, s.z);
                }
                else if (o.Renderer != null) o.Renderer.enabled = true;
            }
        }
    }

    /// <summary>
    /// Essai réaliste 6 : matériau des annonces au sol (shader « EdS/Annonce ») : celui emporté par la construction
    /// (<c>Resources/EdsAnnonce</c>, voir <c>EdsBuildShaders</c>), sinon le shader du projet ; null s'il manque (forme pleine ordinaire).
    /// Sert aussi aux anneaux de la cible et de l'allié visé (<see cref="ArenaView"/>).
    /// </summary>
    internal static class Annonces
    {
        public const string MaterialName = "EdsAnnonce";
        private static Material _template;
        private static bool _loaded;

        public static Material Template
        {
            get
            {
                if (_loaded) return _template;
                _loaded = true;
                _template = Resources.Load<Material>(MaterialName);
                if (_template == null)
                {
                    Shader shader = Shader.Find("EdS/Annonce");
                    if (shader != null && shader.isSupported) _template = new Material(shader);
                }
                return _template;
            }
        }

        /// <summary>
        /// Remplit <paramref name="mesh"/> avec la forme <paramref name="shape"/> : avancée et largeur dans les premières coordonnées de
        /// texture, distance au bord et portée dans les secondes ; <paramref name="followDeck"/> : chaque sommet monte avec le tablier du
        /// pont cintré (revue Codex de la PR #60 : une annonce qui touche le pont suit son tablier ; les cases d'environ 30 cm suffisent).
        /// </summary>
        public static void Fill(Mesh mesh, TelegraphMesh shape, bool followDeck)
        {
            int n = shape.Vertices.Count;
            var vertices = new Vector3[n];
            var uv = new Vector2[n];
            var uv2 = new Vector2[n];
            bool deck = followDeck && n > 0 && (StyleWorld.HasRelief || StyleWorld.OnDeck((float)shape.Vertices.Min(v => v.X), (float)shape.Vertices.Min(v => v.Z),
                (float)shape.Vertices.Max(v => v.X), (float)shape.Vertices.Max(v => v.Z)));   // V2.24 : ou le relief
            for (int i = 0; i < n; i++)
            {
                float x = (float)shape.Vertices[i].X, z = (float)shape.Vertices[i].Z;
                vertices[i] = new Vector3(x, deck ? StyleWorld.StandHeight(x, z) : 0f, z);
                uv[i] = new Vector2((float)shape.Progress[i], (float)shape.Side[i]);
                uv2[i] = new Vector2((float)shape.Edge[i], (float)shape.Reach);
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.uv2 = uv2;
            mesh.triangles = shape.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }

    /// <summary>
    /// Sous-lot 11.6 : une forme d'attaque annoncée au sol, refaite à chaque image ; dessinée au-dessus de la plus haute surface où l'on
    /// marche (tablier du pont, eau, décor abaissé : 0,12 m), les bandes ont les bouts arrondis du moteur (revue Codex de la PR #34).
    /// Essai réaliste 6 : une seule forme pleine (<see cref="TelegraphShapes"/>) dessinée par le shader « EdS/Annonce » (bord lumineux,
    /// front qui avance jusqu'à l'impact, chevrons ou ondes, rouge pulsé si imparable) ; sans ce shader, la forme pleine ordinaire.
    /// </summary>
    internal sealed class ZoneView
    {
        private const float Height = 0.16f;
        private readonly GameObject _body;
        private readonly MeshRenderer _renderer;
        private readonly Mesh _mesh = new Mesh();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly bool _styled;

        public ZoneView(Transform parent, Material plain)
        {
            _body = new GameObject("Annonce");
            _body.transform.SetParent(parent, false);
            _body.transform.position = new Vector3(0f, Height, 0f);
            _body.AddComponent<MeshFilter>().mesh = _mesh;
            _renderer = _body.AddComponent<MeshRenderer>();
            Material template = Annonces.Template;
            _styled = template != null;
            _renderer.sharedMaterial = template ?? plain;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        public void Hide() => _body.SetActive(false);

        /// <summary>Forme du maillage actuel : il n'est refait que si elle change (relecture de l'essai 6 : pas de maillage neuf à chaque image).</summary>
        private string _shape;

        public void Show(AttackZone zone, float progress, bool unblockable, bool lingering)
        {
            string key = zone.Shape + "|" + zone.OriginX + "|" + zone.OriginZ + "|" + zone.AxisX + "|" + zone.AxisZ + "|" + zone.Reach + "|" + zone.Angle + "|"
                + zone.HalfWidth + "|" + zone.InnerReach;
            if (key != _shape)
            {
                _shape = key;
                float ox = zone.OriginX / 10000f, oz = zone.OriginZ / 10000f, reach = zone.Reach / 10000f;
                float ax = zone.AxisX / 10000f, az = zone.AxisZ / 10000f;
                TelegraphMesh shape = zone.Shape == AttackShape.Cone ? TelegraphShapes.Cone(ox, oz, Mathf.Atan2(az, ax), zone.Angle * Mathf.Deg2Rad, reach)
                    : zone.Shape == AttackShape.Line ? TelegraphShapes.Line(ox, oz, ax, az, reach, zone.HalfWidth / 10000f)
                    : zone.Shape == AttackShape.Ring ? TelegraphShapes.Ring(ox, oz, zone.InnerReach / 10000f, reach)   // V3.23 : anneau du Seuil
                    : TelegraphShapes.Circle(ox, oz, reach);   // cercle, zone qui reste
                Annonces.Fill(_mesh, shape, true);
            }
            _body.transform.position = new Vector3(0f, Height, 0f);
            Style(zone.Shape == AttackShape.Cone || zone.Shape == AttackShape.Line ? 1f : 0f, progress, unblockable, lingering);
        }

        /// <summary>
        /// Cercle sous la cible d'une attaque dirigée : maillage centré, refait seulement si le rayon change ; l'annonce suit la cible
        /// (rehaussée du tablier du pont sous son centre).
        /// </summary>
        public void ShowCircle(float x, float z, float radius, float progress, bool unblockable, bool lingering)
        {
            // V2.24 : avec du relief, le cercle est refait à sa place (tous les 10 cm) et chaque sommet suit le sol affiché.
            bool relief = StyleWorld.HasRelief;
            string key = "cible|" + Mathf.RoundToInt(radius * 1000f) + (relief ? "|" + Mathf.RoundToInt(x * 10f) + "|" + Mathf.RoundToInt(z * 10f) : "");
            if (key != _shape)
            {
                _shape = key;
                Annonces.Fill(_mesh, relief ? TelegraphShapes.Circle(x, z, radius) : TelegraphShapes.Circle(0, 0, radius), relief);
            }
            _body.transform.position = relief ? new Vector3(0f, Height, 0f) : new Vector3(x, Height + StyleWorld.StandHeight(x, z), z);
            Style(0f, progress, unblockable, lingering);
        }

        private void Style(float kind, float progress, bool unblockable, bool lingering)
        {
            if (_styled)
            {
                _block.SetFloat("_Progress", lingering ? 1f : progress);
                _block.SetFloat("_Kind", kind);
                _block.SetFloat("_Unblockable", unblockable ? 1f : 0f);
                _block.SetFloat("_Linger", lingering ? 1f : 0f);
                _renderer.SetPropertyBlock(_block);
            }
            _body.SetActive(true);
        }
    }

    /// <summary>
    /// V3.05 (8e partie) : ce qu'un décor ou des repères cachés, leur racine restant active (une racine désactivée puis réactivée refait
    /// chaque animation : 1,3 s d'une image au retour au village, essai du 7 décembre 2026), ne montrent ni ne font plus : rendus, lumières,
    /// terrains et sons coupés, particules en pause, animations sans calcul (culling complet, sans les désactiver). <see cref="Hide"/> peut
    /// être refait (nouveaux objets) ; <see cref="Show"/> rend chaque élément tel qu'il était.
    /// </summary>
    public sealed class Concealment
    {
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Behaviour> _switched = new List<Behaviour>();
        private readonly List<Terrain> _terrains = new List<Terrain>();
        private readonly List<ParticleSystem> _particles = new List<ParticleSystem>();
        private readonly List<(Animator Animator, AnimatorCullingMode Mode)> _animators = new List<(Animator, AnimatorCullingMode)>();
        private readonly List<(Animation Animation, AnimationCullingType Type)> _animations = new List<(Animation, AnimationCullingType)>();

        public void Hide(GameObject root, bool still = true)
        {
            if (root == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (!r.forceRenderingOff)
                {
                    r.forceRenderingOff = true;
                    _renderers.Add(r);
                }
            foreach (Light l in root.GetComponentsInChildren<Light>(true)) Switch(l);
            foreach (AudioSource a in root.GetComponentsInChildren<AudioSource>(true)) Switch(a);
            foreach (Terrain t in root.GetComponentsInChildren<Terrain>(true))
                if (t.drawHeightmap)
                {
                    t.drawHeightmap = false;
                    _terrains.Add(t);
                }
            foreach (ParticleSystem p in root.GetComponentsInChildren<ParticleSystem>(true))
                if (p.isPlaying)
                {
                    p.Pause(false);
                    _particles.Add(p);
                }
            if (!still) return;
            foreach (Animator a in root.GetComponentsInChildren<Animator>(true))
                if (a.cullingMode != AnimatorCullingMode.CullCompletely)
                {
                    _animators.Add((a, a.cullingMode));
                    a.cullingMode = AnimatorCullingMode.CullCompletely;
                }
            foreach (Animation a in root.GetComponentsInChildren<Animation>(true))
                if (a.cullingType != AnimationCullingType.BasedOnRenderers)
                {
                    _animations.Add((a, a.cullingType));
                    a.cullingType = AnimationCullingType.BasedOnRenderers;
                }
        }

        private void Switch(Behaviour part)
        {
            if (!part.enabled) return;
            part.enabled = false;
            _switched.Add(part);
        }

        public void Show()
        {
            foreach (Renderer r in _renderers) if (r != null) r.forceRenderingOff = false;
            foreach (Behaviour b in _switched) if (b != null) b.enabled = true;
            foreach (Terrain t in _terrains) if (t != null) t.drawHeightmap = true;
            foreach (ParticleSystem p in _particles) if (p != null) p.Play(false);
            foreach ((Animator a, AnimatorCullingMode mode) in _animators) if (a != null) a.cullingMode = mode;
            foreach ((Animation a, AnimationCullingType type) in _animations) if (a != null) a.cullingType = type;
            _renderers.Clear();
            _switched.Clear();
            _terrains.Clear();
            _particles.Clear();
            _animators.Clear();
            _animations.Clear();
        }
    }
}
