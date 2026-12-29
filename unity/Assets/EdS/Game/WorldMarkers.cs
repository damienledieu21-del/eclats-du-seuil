using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot 12.8 : repères d'une zone du monde, en formes simples (provisoire) : les PNJ (capsules dorées), les nœuds de récolte
    /// (sphère verte pour une herbe, cube gris pour un filon ; cachés tant qu'ils repoussent) et les points sûrs (disques bleus au sol). Leurs
    /// noms s'affichent au-dessus d'eux quand le joueur est assez près. Depuis l'essai du 12.9 : la forge (enclume sombre). Affichage seulement : portées et règles sont celles du cœur.
    /// <para>
    /// Essai réaliste (demandes de Damien du 27 octobre 2026 : « la forge est à faire, les minerais et l'herbe de l'Aube aussi », « Odile est
    /// tournée du mauvais côté ») : les PNJ se tournent vers le joueur quand il approche ; l'herbe de l'Aube est une pervenche de Poly Haven,
    /// un filon un rocher réaliste veiné de fer, la forge une enclume avec son marteau, un foyer de pierre qui rougeoie, un tonneau et une
    /// caisse. Sans catalogue, les formes simples restent.
    /// </para>
    /// </summary>
    public sealed partial class WorldMarkers
    {
        private const float NpcLabelRange = 15f, NodeLabelRange = 7f, SafeLabelRange = 12f;

        /// <summary>Vitesse (degrés par seconde) à laquelle un PNJ se tourne.</summary>
        private const float TurnSpeed = 240f;

        private sealed class Marker
        {
            public WorldMarker Data;
            public GameObject Body;
            public float Height;
            public float Range;
            public Color Color;

            /// <summary>Sous-lot V2.24 : hauteur du corps au-dessus du sol affiché (il suit le relief en marchant).</summary>
            public float Base;

            /// <summary>Sous-lot V2.12.6 : rang de son étiquette quand plusieurs se recouvrent (PNJ 3, atelier et porte 2, point sûr 1, récolte 0).</summary>
            public int Rank;

            /// <summary>Personnage habillé (PNJ) : il se tourne vers le joueur.</summary>
            public bool Faces;

            /// <summary>V2.99 (défaut 14) : effacé tant qu'il cache le héros à la caméra.</summary>
            public readonly NearCameraHide Cut = new NearCameraHide();

            /// <summary>Angle de repos (degrés), repris quand le joueur s'éloigne.</summary>
            public float RestYaw;

            /// <summary>Sous-lot V2.1 : personnage habillé du PNJ (il marche quand il rentre chez lui ou revient à sa place).</summary>
            public StyleBody Look;

            /// <summary>Sous-lot V2.1 : il marche (il ne se tourne pas vers le joueur en chemin).</summary>
            public bool Walking;

            /// <summary>Sous-lot V2.1 : sa place de jour et son angle de repos là-bas.</summary>
            public Vector3 DayPlace;
            public float DayYaw;

            /// <summary>Sous-lot V2.3 : ce qu'il fait à cette heure (« au fournil »), sous son nom ; null : rien à montrer.</summary>
            public string Activity;
            public string Label;

            /// <summary>
            /// Sous-lot V2.3.1 (PNJ qui changent de lieu) : le PNJ est dans la zone pour le cœur (<see cref="WorldMarker.Present"/>) ; absent,
            /// son repère est à la porte par où il part ou reviendra.
            /// </summary>
            public bool Present = true;

            /// <summary>Sous-lot V2.3.1 : le PNJ est montré (caché une fois arrivé à la porte quand il part, montré à la porte quand il revient).</summary>
            public bool Shown = true;

            /// <summary>Sous-lot V2.3.1 : l'état montré est à appliquer (au premier passage de <see cref="Walk"/>, avec le corps de la pièce).</summary>
            public bool Dirty = true;

            /// <summary>
            /// Sous-lot V2.8 (recherche de chemin) : son trajet, qui contourne les maisons et les murs (recalculé quand sa place change) ;
            /// sans chemin, il va droit comme avant.
            /// </summary>
            // V3.25.5 : la noce (WorldMarkers.Wedding.cs) : sa pose, le geste joué, ce qu'il porte ce jour-là.
            public WeddingPose? Pose;
            public VillagerActivity? Playing;
            public List<GameObject> Worn;
            public WeddingSkirtView Skirt;
            public int TurnSide = -1;
            public List<(Animator, AnimatorCullingMode)> Animated;
            public List<(Animation, AnimationCullingType)> AnimatedOld;
            public float AnimatedSince;

            public readonly Walker Route = new Walker { StraightWhenBlocked = true };
        }

        private GameObject _root;   // V3.03 (11/n) : posé par Build
        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Material> _owned = new List<Material>();
        private readonly Dictionary<string, Marker> _nodes = new Dictionary<string, Marker>();

        /// <summary>Sous-lot V2.1 : repères des PNJ, pour les mener à leur place de l'heure (devant leur porte la nuit).</summary>
        private readonly Dictionary<string, Marker> _npcs = new Dictionary<string, Marker>();
        /// <summary>Sous-lot V2.12 (fusion avec la V2.10) : décor des jours de fête (guirlande, bannières, étals), montré seulement pendant une fête.</summary>
        private readonly List<GameObject> _festive = new List<GameObject>();
        private bool _festiveForced;

        /// <summary>V3.25.5 : tonneaux, caisses et charrettes de la place, rangés le jour des noces.</summary>
        private readonly List<GameObject> _tidied = new List<GameObject>();

        /// <summary>Sous-lot V2.14 : boutiques et marché (enseignes, fumée, étals), et les repères des enseignes (leur étiquette suit l'état).</summary>
        private ShopsView _shops;
        private readonly Dictionary<string, Marker> _signs = new Dictionary<string, Marker>();
        private int _signMinute = -1;

        // Pâtisseries de Firmin (19 novembre 2026) : l'étal du fournil, refait quand ce qui est en vente (ou la pièce présentée) change.
        private Transform _firminRoot;
        private Bounds _firminTop;
        private float _firminFace;
        private string _firminShown;
        private int _firminMinute = -1;
        private readonly List<GameObject> _firminPieces = new List<GameObject>();
        private const float SignLabelRange = 14f;
        private const float WaySignLabelRange = 45f;   // V2.99 (défaut 22)

        /// <summary>Sous-lot V2.1 : temps (s) depuis la dernière relecture des places des PNJ.</summary>
        private float _npcAge;

        /// <summary>Sous-lot V2.1 : vitesse (m/s) d'un PNJ qui rentre chez lui.</summary>
        private const float NpcWalk = 1.4f;
        private Light _fire;
        private float _fireBase;

        public WorldMarkers(AdventureSession adventure) : this(adventure, false)
        {
        }

        /// <summary>
        /// V3.03 (11/n) (relevé du jeu construit du 4 décembre 2026 : 1,2 à 1,8 s d'une seule image pour « repères et PNJ » à l'ouverture) :
        /// <paramref name="stepwise"/> vrai : les repères se posent par morceaux d'au plus <see cref="SpaceView.LoadSliceMs"/> ms
        /// (<see cref="Step"/>, une image chacun) ; faux : tout de suite, comme avant.
        /// </summary>
        public WorldMarkers(AdventureSession adventure, bool stepwise)
        {
            _building = Build(adventure).GetEnumerator();
            if (!stepwise) Finish();
        }

        private IEnumerator<bool> _building;

        /// <summary>V3.03 (11/n) : pose le morceau suivant des repères ; faux quand tout est posé.</summary>
        public bool Step()
        {
            if (_building == null) return false;
            if (_building.MoveNext()) return true;
            _building.Dispose();
            _building = null;
            return false;
        }

        /// <summary>V3.03 (11/n) : pose tout ce qui reste des repères.</summary>
        public void Finish()
        {
            while (Step()) { }
        }

        /// <summary>Les repères, dans l'ordre d'avant ; un <c>true</c> quand un morceau a pris plus de SpaceView.LoadSliceMs ms.</summary>
        private IEnumerable<bool> Build(AdventureSession adventure)
        {
            var slice = System.Diagnostics.Stopwatch.StartNew();
            _root = new GameObject("Repères");
            IReadOnlyList<WorldMarker> safePoints = adventure.SafePoints();
            // Sous-lot V1.6 : dans une pièce, le corps d'un PNJ qui parle est un villageois du décor (InteriorRules) ; le repère ne garde que
            // son nom (pas de capsule par-dessus), sauf sans personnages de villageois dans le catalogue.
            StyleCatalog catalog = StyleCatalog.Loaded;
            bool dressedIndoors = adventure.Indoors && catalog != null && catalog.Villagers > 0
                && (catalog.Character("paysan") != null || HumanBodies.Usable(catalog));   // sous-lot V2.9.2 : ou les corps humains
            // Relecture de la PR #99 : la place et la pose de jour viennent de l'histoire (NpcsByDay), même pour une partie chargée la nuit.
            var byDay = adventure.NpcsByDay().ToDictionary(n => n.Id);
            FrameProbe.Lap("zone : repères, PNJ du jour");   // V3.05 (5e partie) : relevé à part
            // Sous-lot V2.3.1 : tous ceux qui passent ici dans la journée ; un absent attend, caché, à la porte par où il reviendra.
            foreach (WorldMarker npc in adventure.NpcStage())
            {
                WorldMarker day = byDay.TryGetValue(npc.Id, out WorldMarker d0) ? d0 : npc;
                Marker m = Add(npc, PrimitiveType.Capsule, new Vector3(0.8f, 1f, 0.8f), 1f, new Color(0.95f, 0.78f, 0.3f), 2.3f, NpcLabelRange);
                m.Rank = 3;
                m.Present = npc.Present;
                m.Shown = npc.Present;
                _npcs[npc.Id] = m;
                if (dressedIndoors)
                {
                    m.Body.GetComponent<Renderer>().enabled = false;
                    continue;
                }
                // Essai réaliste (demande de Damien du 26 octobre 2026) : le PNJ prend son personnage Mixamo (dossier Odile, Maelle,
                // Gaspard) s'il existe, et respire en attendant (l'attente tourne en boucle sans autre mise à jour).
                StyleBody look = StyleLook.Dress(m.Body, StyleSlot.Character, npc.Id, 1.75f);
                if (look != null) look.Rest(RestPose.Relaxed(look.Outfit, false));   // V3.25.7 : debout, calme ; un garde en faction reste prêt
                if (look != null) look.Update(m.Body.transform.position, false, 0f);
                m.Faces = look != null;
                m.Look = look;
                // Au repos, il regarde le point sûr le plus proche (la place du village, le camp), d'où l'on arrive.
                WorldMarker home = null;
                double best = double.MaxValue;
                foreach (WorldMarker s in safePoints)
                {
                    double d = (s.X - day.X) * (s.X - day.X) + (s.Z - day.Z) * (s.Z - day.Z);
                    if (d < best && d > 0.01)
                    {
                        best = d;
                        home = s;
                    }
                }
                if (home != null) m.RestYaw = (float)StyleRules.FaceYaw(day.X, day.Z, home.X, home.Z);
                m.DayPlace = new Vector3((float)day.X, 0f, (float)day.Z);
                m.DayYaw = m.RestYaw;
                // Chargé la nuit devant sa porte : il regarde la rue, vers sa place de jour (dos à sa porte), comme s'il venait d'arriver.
                bool away = System.Math.Abs(npc.X - day.X) > 0.01 || System.Math.Abs(npc.Z - day.Z) > 0.01;
                if (away) m.RestYaw = (float)StyleRules.FaceYaw(npc.X, npc.Z, day.X, day.Z);
                m.Body.transform.rotation = Quaternion.Euler(0f, m.RestYaw, 0f);
                if (slice.Elapsed.TotalMilliseconds < SpaceView.LoadSliceMs) continue;
                FrameProbe.Lap("zone : repères, PNJ");   // revue Codex de la PR #326 : relevé avant de rendre la main
                yield return true;
                slice.Restart();
            }
            FrameProbe.Lap("zone : repères, PNJ");   // V3.05 (5e partie) : morceaux des repères relevés
            foreach (WorldMarker node in adventure.Nodes())
            {
                bool herb = node.Profession == "herboristerie";
                Marker m = Add(node, herb ? PrimitiveType.Sphere : PrimitiveType.Cube, herb ? new Vector3(0.7f, 0.5f, 0.7f) : new Vector3(0.8f, 0.7f, 0.8f),
                    herb ? 0.25f : 0.35f, herb ? new Color(0.35f, 0.8f, 0.35f) : new Color(0.55f, 0.55f, 0.6f), 1.2f, NodeLabelRange);
                // Lot C (16 novembre 2026) : la plante ou le filon modélisé pour ce nœud (LotCModels), sinon l'essai réaliste d'avant.
                if (!LotCNode(m))
                {
                    if (herb) Herb(m);
                    else Ore(m);
                }
                m.Body.SetActive(node.Ready);   // saisons : un nœud hors de sa saison (jamais prêt) reste caché jusqu'à sa saison
                _nodes[node.Id] = m;
                if (slice.Elapsed.TotalMilliseconds < SpaceView.LoadSliceMs) continue;
                FrameProbe.Lap("zone : repères, nœuds");   // revue Codex de la PR #326 : relevé avant de rendre la main
                yield return true;
                slice.Restart();
            }
            FrameProbe.Lap("zone : repères, nœuds");
            foreach (WorldMarker safe in adventure.SafePoints())
            {
                // Sous-lot V2.12.6 (essai du 9 novembre 2026 : « un disque bleu sombre en double » sous le cercle de la place) : le disque
                // (cylindre de 4 cm, qui affleurait dans les pavés de la place et y faisait un second bord sombre) devient un disque mince
                // posé au-dessus des pavés, lumineux, sans ombre portée.
                // V2.86 (essai du 1er décembre 2026 : « grands disques opaques turquoise au sol ») : disque plus petit et translucide.
                Marker disc = Add(safe, PrimitiveType.Cylinder, new Vector3(2.2f, 0.004f, 2.2f), 0.07f, new Color(0.3f, 0.55f, 1f), 0.6f, SafeLabelRange);
                disc.Rank = 1;
                Renderer r = disc.Body.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sharedMaterial = Faint(r.sharedMaterial, 0.28f);
                r.sharedMaterial.EnableKeyword("_EMISSION");
                r.sharedMaterial.SetColor("_EmissionColor", new Color(0.06f, 0.12f, 0.22f));
                _discs.Add((r, (float)safe.X, (float)safe.Z));   // V3.25.7
            }
            // Essai du 12.9 : la forge (enclume sombre au centre de l'atelier), où l'on fabrique. Cuisine et boulangerie (relecture de la
            // PR #183) : un marqueur par sorte d'atelier : le four de Firmin (voûte de briques), le feu de camp (braises).
            foreach (WorldMarker workshop in adventure.Workshops())
            {
                if (workshop.Id == "four_de_firmin")
                {
                    Marker oven = Add(workshop, PrimitiveType.Sphere, new Vector3(1.4f, 1.0f, 1.4f), 0.5f, new Color(0.62f, 0.3f, 0.18f), 1.6f, NpcLabelRange);
                    oven.Rank = 2;
                    continue;
                }
                if (workshop.Id == LakeLooks.CampfireWorkshop)
                {
                    Marker fire = Add(workshop, PrimitiveType.Cylinder, new Vector3(1.0f, 0.12f, 1.0f), 0.12f, new Color(0.95f, 0.45f, 0.12f), 1.2f, NpcLabelRange);
                    fire.Rank = 2;
                    Material embers = Made(new Color(0.4f, 0.12f, 0.04f));
                    embers.EnableKeyword("_EMISSION");
                    embers.SetColor("_EmissionColor", new Color(0.95f, 0.4f, 0.1f));
                    fire.Body.GetComponent<Renderer>().sharedMaterial = embers;
                    // V3.15.2 (essai complet du 10 décembre 2026, défaut 7 : « un disque orange plat ») : le vrai feu de camp (cercle de pierres,
                    // bûches, marmite au trépied ; flammes, étincelles et lueur par le code) ; sans son modèle, le cylindre « braises » reste.
                    Campfire(fire);
                    continue;
                }
                Marker w = Add(workshop, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.7f), 0.4f, new Color(0.3f, 0.3f, 0.34f), 1.6f, NpcLabelRange);
                w.Rank = 2;
                // V2.99 (défaut 16 de l'essai du 3 décembre 2026 : deux « MOULIN » côte à côte au-dessus de la porte) : un atelier qui porte le nom
                // d'une porte toute proche (le moulin d'Odile) n'a pas d'étiquette à lui ; celle de la porte suffit.
                if (AdventureSession.SameAsNearDoor(workshop, adventure.Doors())) w.Range = 0f;
                Forge(w);
            }
            // Intérieurs : chaque porte, un seuil doré au sol et le nom de ce qu'il y a derrière (« Auberge de l'Aube », « Bourg d'Aube »).
            foreach (WorldMarker door in adventure.Doors())
            {
                Marker m = Add(door, PrimitiveType.Cylinder, new Vector3(1.3f, 0.015f, 1.3f), 0.015f, new Color(0.95f, 0.72f, 0.32f), 2.6f, DoorLabelRange);
                m.Rank = 2;
                Material sill = Faint(Made(new Color(0.35f, 0.22f, 0.08f)), 0.35f);   // V2.86 : seuil translucide, moins vif
                sill.EnableKeyword("_EMISSION");
                sill.SetColor("_EmissionColor", new Color(0.45f, 0.28f, 0.09f));
                Renderer sr = m.Body.GetComponent<Renderer>();
                sr.sharedMaterial = sill;
                _discs.Add((sr, (float)door.X, (float)door.Z));   // V3.25.7
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (slice.Elapsed.TotalMilliseconds >= SpaceView.LoadSliceMs)
            {
                FrameProbe.Lap("zone : repères, points sûrs, ateliers, portes");   // revue Codex de la PR #326 : relevé avant de rendre la main
                yield return true;
                slice.Restart();
            }
            FrameProbe.Lap("zone : repères, points sûrs, ateliers, portes");
            // Sous-lot V2.11 (5e vague) : le fournil de Firmin, l'étal de Bertille, les champs, le hameau, les fêtes et le cœur du Seuil.
            if (!adventure.Indoors && catalog != null)
                foreach (bool part in Wave5Decor(adventure, byDay, catalog)) yield return part;
            FrameProbe.Lap("zone : repères, décor de la 5e vague");
            if (slice.Elapsed.TotalMilliseconds >= SpaceView.LoadSliceMs)
            {
                yield return true;
                slice.Restart();
            }
            // Sous-lot V2.14 : enseignes des boutiques (leur nom et leur état en étiquette), fumée du fournil, étals du grand jour de marché,
            // atelier couvert de la forge.
            if (!adventure.Indoors && adventure.RegionMap != null)
            {
                _shops = new ShopsView(_root.transform, adventure, Wave5View.Polygons(adventure.RegionMap.Obstacles));
                foreach (WorldMarker sign in adventure.ShopSigns())
                {
                    Marker m = Add(sign, PrimitiveType.Cube, new Vector3(0.05f, 0.05f, 0.05f), 2.55f, new Color(0.95f, 0.85f, 0.55f), 3.3f, SignLabelRange);
                    m.Rank = 2;
                    m.Body.GetComponent<Renderer>().enabled = false;   // la planche est dessinée par ShopsView ; le repère ne porte que l'étiquette
                    _signs[sign.Id] = m;
                }
                _shops.Workshops(adventure.Workshops());
                // Sous-lot V2.30.1 : panneaux des croisements du village au Bourg (le poteau est dessiné par SpaceView ; l'étiquette ici).
                foreach (WorldMarker sign in adventure.WaySigns())
                {
                    // V2.99 (décision de Damien du 3 décembre 2026, défaut 22 : « le Bourg introuvable en début de partie ») : le panneau « Bourg
                    // d'Aube : ouest, 1,0 km » se lit de plus loin (45 m au lieu de 14 : depuis la place du village, celui du hameau).
                    Marker m = Add(sign, PrimitiveType.Cube, new Vector3(0.05f, 0.05f, 0.05f), 2.4f, new Color(0.95f, 0.85f, 0.55f), 3.1f, WaySignLabelRange);
                    m.Rank = 2;
                    m.Body.GetComponent<Renderer>().enabled = false;
                }
            }
            FrameProbe.Lap("zone : repères, boutiques et panneaux");
        }

        /// <summary>
        /// Sous-lot V2.11 (5e vague) : décor posé près des PNJ et des lieux, à une place libre (jamais dans un mur) : le four à pain de Firmin
        /// (avec ses sacs de farine, sa table de pains scannés et de viennoiseries, et le son des braises tout près), la caisse de poires de
        /// Bertille, l'épouvantail et le foin des champs, la charrette du hameau, guirlande et bannières quand le bourg est en fête, cristaux et
        /// feu follet au cœur du Seuil. Chaque objet absent du catalogue n'est simplement pas posé.
        /// </summary>
        /// <remarks>V3.05 (8e partie) (essai du 7 décembre 2026 : 0,1 à 0,43 s d'une image) : par parties, une image entre deux.</remarks>
        private IEnumerable<bool> Wave5Decor(AdventureSession adventure, Dictionary<string, WorldMarker> byDay, StyleCatalog catalog)
        {
            AdventureMap map = adventure.RegionMap;
            if (map == null) yield break;
            List<IReadOnlyList<(double X, double Z)>> obstacles = Wave5View.Polygons(map.Obstacles);
            Transform root = _root.transform;
            WorldMarker Npc(string word) => byDay.Values.FirstOrDefault(n => StyleRules.Key(n.Id) == "npc" + word);
            MapPlace Place(string id) => map.Places.FirstOrDefault(p => p.Id == id);
            float Yaw(WorldMarker n) => _npcs.TryGetValue(n.Id, out Marker m) ? m.RestYaw : 0f;

            // Le fournil : le four à la droite de Firmin, la table à sa gauche.
            if (Npc("boulanger") is WorldMarker baker)
            {
                float face = Yaw(baker);
                GameObject oven = Wave5View.PlaceNear(root, Wave5Role.BreadOven, "four de Firmin", baker.X, baker.Z, face + 90, 3.2, 1.9, obstacles, face + 180);
                if (oven != null)
                {
                    Vector3 o = oven.transform.position;
                    Wave5View.PlaceNear(root, Wave5Role.FlourSack, "farine 1", o.x, o.z, face + 180, 2.2, 0.5, obstacles, StyleRules.Variant("farine1", 360));
                    Wave5View.PlaceNear(root, Wave5Role.FlourSack, "farine 2", o.x, o.z, face + 200, 2.9, 0.5, obstacles, StyleRules.Variant("farine2", 360));
                    OvenSound(oven, catalog);
                }
                GameObject table = Wave5View.PlaceNear(root, Wave5Role.BakeryTable, "table du fournil", baker.X, baker.Z, face - 90, 2.4, 1.1, obstacles, face);
                // Sous-lot V2.12 : sans la table de Poly Haven, l'étal marchand de RPG Food Props sert de vitrine.
                if (table == null) table = Wave5View.PlaceNear(root, Wave5Role.TraderTable, "étal du fournil", baker.X, baker.Z, face - 90, 2.4, 1.2, obstacles, face);
                // Pâtisseries de Firmin : avec leurs modèles préparés, l'étal montre ce que la boulangerie vend aujourd'hui (FirminStall) ;
                // sans eux, la vitrine d'avant (pains scannés).
                if (table != null && catalog.LotCModel(FirminPastries.All[0].ModelCode(3)) != null && StyleLook.VisibleBounds(table, out Bounds top))
                {
                    _firminRoot = root;
                    _firminTop = top;
                    _firminFace = face;
                    FirminStall(adventure);
                }
                else if (table != null) Showcase(root, table, catalog, face);
            }
            if (Npc("epiciere") is WorldMarker grocer)
            {
                Wave5View.PlaceNear(root, Wave5Role.PearCrate, "poires de Bertille", grocer.X, grocer.Z, Yaw(grocer) + 60, 1.4, 0.45, obstacles, Yaw(grocer));
                // Sous-lot V2.12 : l'étal de Bertille (table garnie de victuailles, caisses au pied), devant elle.
                MarketStall(root, grocer.X, grocer.Z, Yaw(grocer), obstacles, false, "étal de Bertille");
            }
            StoreDecor(adventure, root, obstacles, catalog);
            if (Place("champs") is MapPlace fields)
            {
                Wave5View.PlaceNear(root, Wave5Role.Scarecrow, "épouvantail", fields.CenterX, fields.CenterZ, 30, 3, 0.8, obstacles, 200);
                Wave5View.PlaceNear(root, Wave5Role.HayBales, "foin 1", fields.CenterX, fields.CenterZ, 140, 7, 0.8, obstacles, 20);
                Wave5View.PlaceNear(root, Wave5Role.HayBales, "foin 2", fields.CenterX, fields.CenterZ, 160, 8.5, 0.8, obstacles, 75);
            }
            FrameProbe.Lap("zone : repères, décor de la 5e vague (fournil et champs)");
            yield return true;
            // Décision de Damien du 9 novembre 2026 : les tours en ruine aux ruines, sur ordinateur seulement (Wave5 : jamais sur téléphone, où
            // les ruines restent en formes simples), à la taille du lieu, le long de son plus grand côté.
            // V2.25.2 : les murs en ruine de l'atelier (mur_nord, mur_sud) sont dans ce lieu : les tours de l'Asset Store ne sont plus posées.
            bool ownRuins = catalog != null && catalog.OwnBuilding("mur_nord") != null;
            if (!ownRuins && Place("ruines") is MapPlace ruins && Wave5View.Has(Wave5Role.RuinedTowers))
            {
                bool alongX = ruins.MaxX - ruins.MinX >= ruins.MaxZ - ruins.MinZ;
                GameObject towers = Wave5View.Place(root, Wave5Role.RuinedTowers, "tours en ruine", StyleWorld.OnGround(new Vector3((float)ruins.CenterX, 0f, (float)ruins.CenterZ)), alongX ? 90f : 0f);
                if (towers != null && StyleLook.VisibleBounds(towers, out Bounds tb))
                {
                    float side = (float)System.Math.Max(ruins.MaxX - ruins.MinX, ruins.MaxZ - ruins.MinZ) * 0.8f;
                    float longest = Mathf.Max(tb.size.x, tb.size.z);
                    if (longest > side) towers.transform.localScale *= side / longest;
                    StyleLook.Ground(towers, StyleWorld.StandHeight((float)ruins.CenterX, (float)ruins.CenterZ));   // revue Codex de la PR #144 : le sol affiché
                }
            }
            if (Place("hameau") is MapPlace hamlet)
                Wave5View.PlaceNear(root, Wave5Role.Cart, "charrette", hamlet.CenterX, hamlet.CenterZ, 250, 5, 2.2, obstacles, 70);
            FrameProbe.Lap("zone : repères, décor de la 5e vague (hameau)");
            yield return true;
            // Les fêtes : décor posé une fois, montré pendant une fête du jeu (V2.10 : marché, foire, moissons, veillée) ou si le réglage « Human
            // Festival » du catalogue est coché (essai), caché sinon (Sync).
            _festiveForced = catalog.HumanFestival;
            if (Place("bourg") is MapPlace town)
            {
                int before = root.childCount;
                // Sous-lot V2.12 : un étal sous tente au bourg les jours de fête (ordinateur seulement ; la table garnie seule sur téléphone).
                MarketStall(root, town.CenterX, town.CenterZ, 180f, obstacles, true, "étal de fête");
                // Lison devant son étal (jour de marché de la V2.10) : un étal garni à côté d'elle.
                if (Npc("lison") is WorldMarker lison) MarketStall(root, lison.X, lison.Z, Yaw(lison), obstacles, false, "étal de Lison");
                // Décision de Damien du 9 novembre 2026 : Maître Anseau, le colporteur venu de loin (V2.10, PNJ de passage les jours de fête),
                // a l'étal exotique des fruits rares et chers (tomates, oranges, pastèques, citrouilles).
                WorldMarker peddler = Npc("colporteur") ?? (_npcs.TryGetValue("npc.colporteur", out Marker pm) ? pm.Data : null);
                if (peddler != null) ExoticStall(root, peddler.X, peddler.Z, Yaw(peddler), obstacles, "étal du colporteur");
                Wave5View.PlaceNear(root, Wave5Role.Bunting, "guirlande", town.CenterX, town.CenterZ, 0, 3, 1.6, obstacles, 90);
                Wave5View.PlaceNear(root, Wave5Role.Banner, "bannière 1", town.CenterX, town.CenterZ, 90, 6, 0.6, obstacles, 270);
                Wave5View.PlaceNear(root, Wave5Role.Banner, "bannière 2", town.CenterX, town.CenterZ, 270, 6, 0.6, obstacles, 90);
                for (int i = before; i < root.childCount; i++) _festive.Add(root.GetChild(i).gameObject);
                bool shown = FestiveDecor(adventure);
                foreach (GameObject g in _festive) g.SetActive(shown);
            }
            FrameProbe.Lap("zone : repères, décor de la 5e vague (fêtes)");
            yield return true;
            // Le cœur du Seuil : le grand cristal, une couronne de cristaux lumineux et le feu follet qui flotte.
            if (Place("coeur_du_seuil") is MapPlace heart)
            {
                GameObject big = Wave5View.PlaceNear(root, Wave5Role.StrangeCrystal, "grand cristal", heart.CenterX, heart.CenterZ, 0, 3, 1.0, obstacles, 0);
                for (int i = 0; i < 4; i++)
                    Wave5View.PlaceNear(root, Wave5Role.Crystals, "cristaux " + i, heart.CenterX, heart.CenterZ, 45 + 90 * i, 7, 0.8, obstacles, 90 * i + 20);
                GameObject wisp = Wave5View.PlaceNear(root, Wave5Role.Wisp, "feu follet", heart.CenterX, heart.CenterZ, 180, 2.5, 0.5, obstacles, 0);
                if (wisp != null) wisp.transform.position += Vector3.up * 1.6f;
                if (big != null || wisp != null)
                {
                    var light = new GameObject("Lueur du cœur du Seuil (V2.11)").AddComponent<Light>();
                    light.transform.SetParent(root, false);
                    light.transform.position = StyleWorld.OnGround(new Vector3((float)heart.CenterX, 2.2f, (float)heart.CenterZ));   // V2.24 : sur la butte
                    light.type = LightType.Point;
                    light.color = new Color(0.55f, 0.65f, 1f);
                    light.range = 9f;
                    light.intensity = 1.6f;
                }
            }
        }

        /// <summary>
        /// Sous-lot V2.12 : un étal marchand (RPG Food Props) près de (<paramref name="x"/>, <paramref name="z"/>), face à <paramref name="face"/> :
        /// la table garnie de victuailles (jamais tomate, orange, pastèque ni citrouille : <see cref="AssetStore.Avoided"/>), deux caisses garnies
        /// au pied et, si <paramref name="tent"/>, la tente (ordinateur seulement). Public : le marché et les fêtes de la V2.10 (PR #120) pourront
        /// le poser à leurs places. Null sans la table (rien n'est posé).
        /// </summary>
        public static GameObject MarketStall(Transform root, double x, double z, float face, List<IReadOnlyList<(double X, double Z)>> obstacles, bool tent, string id)
        {
            GameObject stall = null;
            if (tent) stall = Wave5View.PlaceNear(root, Wave5Role.TraderTent, id + " (tente)", x, z, face, 2.6, 1.8, obstacles, face + 180f);
            if (stall == null) stall = Wave5View.PlaceNear(root, Wave5Role.TraderTable, id, x, z, face, 1.9, 1.1, obstacles, face + 180f);
            if (stall == null) return null;
            Wave5View.Spread(root, stall, Wave5Role.StoreFood, 8, face + 180f, 0.28f, id + " victuailles");
            Vector3 at = stall.transform.position;
            Wave5View.PlaceNear(root, Wave5Role.StoreCrate, id + " caisse 1", at.x, at.z, face + 100f, 1.3, 0.35, obstacles, face + 15f, 0f, StyleRules.Variant(id + "1", 6));
            Wave5View.PlaceNear(root, Wave5Role.StoreCrate, id + " caisse 2", at.x, at.z, face - 100f, 1.3, 0.35, obstacles, face - 20f, 0f, StyleRules.Variant(id + "2", 6));
            return stall;
        }

        /// <summary>
        /// Sous-lot V2.12 : décor des packs de l'Asset Store, à des places libres (jamais dans un mur), réglables au catalogue (échelle, rotation,
        /// décalage) : la forge (enclume, établi, présentoir d'armes, bac), la roue à eau entre le moulin et la rivière, l'abri à bêtes et le rouet du
        /// hameau, tonneaux, seaux, caisses, échelle, charrettes et souche au village et au bourg, tentes au camp des rôdeurs. Les bâtiments choisis
        /// par Damien (maisons de Sketchfab, moulin de Tim0) ne sont pas remplacés. Rien n'est posé sans le pack.
        /// </summary>
        private void StoreDecor(AdventureSession adventure, Transform root, List<IReadOnlyList<(double X, double Z)>> obstacles, StyleCatalog catalog)
        {
            AdventureMap map = adventure.RegionMap;
            MapPlace Place(string id) => map.Places.FirstOrDefault(p => p.Id == id);
            foreach (WorldMarker w in adventure.Workshops())
            {
                Wave5View.PlaceNear(root, Wave5Role.Anvil, "enclume " + w.Id, w.X, w.Z, 40, 1.7, 0.6, obstacles, 90);
                Wave5View.PlaceNear(root, Wave5Role.SmithTable, "établi " + w.Id, w.X, w.Z, 140, 2.6, 0.9, obstacles, 320);
                Wave5View.PlaceNear(root, Wave5Role.WeaponStand, "présentoir " + w.Id, w.X, w.Z, 230, 2.6, 0.7, obstacles, 50);
                Wave5View.PlaceNear(root, Wave5Role.QuenchTub, "bac " + w.Id, w.X, w.Z, 320, 2.0, 0.6, obstacles, 0);
                BarrelLook.Ensure(Wave5View.PlaceNear(root, Wave5Role.VillageBarrel, "tonneau " + w.Id, w.X, w.Z, 270, 3.2, 0.5, obstacles, 0));
            }
            // La roue à eau : sur la rive de la rivière la plus proche du moulin (le moulin de Tim0 reste ; position estimée, à régler par Offset).
            // Relecture de la PR #122 : à une place libre (FreeSpot, à 2,5 m de tout obstacle, moulin de Tim0 compris), sinon pas posée.
            // V2.25 : le moulin de l'atelier a sa propre roue, qui tourne : celle de l'Asset Store n'est plus posée.
            bool ownMill = catalog != null && catalog.OwnBuilding("moulin") != null;
            if (!ownMill && Place("moulin") is MapPlace mill && Place("riviere") is MapPlace river && Wave5View.Has(Wave5Role.WaterWheel))
            {
                double bx = System.Math.Max(river.MinX, System.Math.Min(river.MaxX, mill.CenterX)), bz = System.Math.Max(river.MinZ, System.Math.Min(river.MaxZ, mill.CenterZ));
                double yaw = System.Math.Atan2(bx - mill.CenterX, bz - mill.CenterZ) * 180.0 / System.Math.PI;
                if (Wave5.FreeSpot(new[] { (bx, bz) }.Concat(Wave5.Around(bx, bz, yaw + 180, 2.5)), obstacles, 2.5) is (double X, double Z) spot)
                    Wave5View.Place(root, Wave5Role.WaterWheel, "roue à eau", StyleWorld.OnGround(new Vector3((float)spot.X, 0f, (float)spot.Z)), (float)yaw + 90f);
            }
            DistantDecor(map, root, catalog);
            (Wave5Role Role, double Yaw, double Distance, double Clearance)[] village =
            {
                (Wave5Role.VillageBarrel, 20, 6, 0.5), (Wave5Role.VillageBarrel, 35, 6.6, 0.5), (Wave5Role.VillageBucket, 60, 5.5, 0.3),
                (Wave5Role.PropCrate, 110, 7, 0.6), (Wave5Role.PropCrate, 125, 7.4, 0.6), (Wave5Role.Ladder, 160, 8, 0.6), (Wave5Role.Handcart, 210, 7, 1.2),
                (Wave5Role.Stump, 300, 6, 0.5),
            };
            foreach (string placeId in new[] { "village", "bourg" })
                if (Place(placeId) is MapPlace p)
                    for (int i = 0; i < village.Length; i++)
                    {
                        GameObject piece = Wave5View.PlaceNear(root, village[i].Role, placeId + " décor " + i, p.CenterX, p.CenterZ, village[i].Yaw + (placeId == "bourg" ? 15 : 0),
                            village[i].Distance, village[i].Clearance, obstacles, StyleRules.Variant(placeId + i, 360), 0f, i);
                        if (village[i].Role == Wave5Role.VillageBarrel) piece = BarrelLook.Ensure(piece);
                        if (piece != null && placeId == "bourg") _tidied.Add(piece);
                    }
            GameObject cart = null;
            if (Place("bourg") is MapPlace town) cart = Wave5View.PlaceNear(root, Wave5Role.VillageCart, "charrette du bourg", town.CenterX, town.CenterZ, 320, 8, 2, obstacles, 40);
            if (cart != null) _tidied.Add(cart);
            if (Place("hameau") is MapPlace hamlet)
            {
                Wave5View.PlaceNear(root, Wave5Role.AnimalShed, "abri à bêtes", hamlet.CenterX, hamlet.CenterZ, 120, 9, 3.2, obstacles, 300);
                Wave5View.PlaceNear(root, Wave5Role.SpinningWheel, "rouet", hamlet.CenterX, hamlet.CenterZ, 30, 4, 0.6, obstacles, 210);
                Wave5View.PlaceNear(root, Wave5Role.VillageBucket, "seau du hameau", hamlet.CenterX, hamlet.CenterZ, 60, 4.5, 0.3, obstacles, 0);
                Wave5View.PlaceNear(root, Wave5Role.Stump, "souche du hameau", hamlet.CenterX, hamlet.CenterZ, 200, 5, 0.5, obstacles, 0);
            }
            if (Place("camp_des_rodeurs") is MapPlace camp)
            {
                Wave5View.PlaceNear(root, Wave5Role.CampTent, "tente 1", camp.CenterX, camp.CenterZ, 0, 4, 1.6, obstacles, 180);
                Wave5View.PlaceNear(root, Wave5Role.CampTent, "tente 2", camp.CenterX, camp.CenterZ, 120, 4.5, 1.6, obstacles, 300);
                Wave5View.PlaceNear(root, Wave5Role.PropCrate, "caisse du camp", camp.CenterX, camp.CenterZ, 240, 3, 0.5, obstacles, 60, 0f, 2);
            }
        }

        /// <summary>
        /// Décision de Damien du 9 novembre 2026 (PR #122) : quelques maisons, la taverne et le moulin du pack de village en décor lointain, au-delà
        /// du bord de l'aire de jeu (la moitié de la marge de forêt du terrain, 8 m au moins), tournés vers elle, sur ordinateur seulement
        /// (Heavy|NotOnPhone) ; les maisons de Sketchfab et le moulin de Tim0 restent à leurs places. Places estimées : Offset au catalogue.
        /// </summary>
        private static void DistantDecor(AdventureMap map, Transform root, StyleCatalog catalog)
        {
            if (!Wave5View.Has(Wave5Role.VillageHouse) && !Wave5View.Has(Wave5Role.Tavern) && !Wave5View.Has(Wave5Role.VillageWindmill)) return;
            double outside = System.Math.Max(8.0, catalog.ForestMargin * 0.5);
            MapPlace Place(string id) => map.Places.FirstOrDefault(p => p.Id == id);
            void Row(string placeId, Wave5Role role, int count, double spacing, int first)
            {
                if (!(Place(placeId) is MapPlace p) || !Wave5View.Has(role)) return;
                IReadOnlyList<(double X, double Z, double Yaw)> spots = AssetStore.DistantSpots(map.MinX, map.MinZ, map.MaxX, map.MaxZ, p.CenterX, p.CenterZ, outside, count, spacing);
                for (int i = 0; i < spots.Count; i++)
                    Wave5View.Place(root, role, "au loin " + placeId + " " + i, StyleWorld.OnGround(new Vector3((float)spots[i].X, 0f, (float)spots[i].Z)),
                        (float)spots[i].Yaw + StyleRules.Variant(placeId + i, 30) - 15, 0f, first + i);
            }
            Row("hameau", Wave5Role.VillageHouse, 3, 16, 0);
            Row("village", Wave5Role.VillageHouse, 2, 18, 3);
            Row("bourg", Wave5Role.Tavern, 1, 0, 0);
            Row("champs", Wave5Role.VillageWindmill, 1, 0, 0);
        }

        /// <summary>
        /// Décision de Damien du 9 novembre 2026 (PR #122) : l'étal d'un marchand venu de loin, aux fruits rares et chers (tomates, oranges,
        /// pastèques, citrouilles : <see cref="Wave5Role.ExoticFruit"/>), sous tente si elle est là : celui de Maître Anseau, le colporteur de la
        /// V2.10, les jours de fête (décor de fête, Sync). Affichage seulement : ses offres restent celles des données des marchands. Null sinon.
        /// </summary>
        public static GameObject ExoticStall(Transform root, double x, double z, float face, List<IReadOnlyList<(double X, double Z)>> obstacles, string id)
        {
            GameObject stall = Wave5View.PlaceNear(root, Wave5Role.TraderTent, id + " (tente)", x, z, face, 2.6, 1.8, obstacles, face + 180f);
            if (stall == null) stall = Wave5View.PlaceNear(root, Wave5Role.TraderTable, id, x, z, face, 1.9, 1.1, obstacles, face + 180f);
            if (stall == null) return null;
            Wave5View.Spread(root, stall, Wave5Role.ExoticFruit, 6, face + 180f, 0.32f, id + " fruits rares");
            return stall;
        }

        /// <summary>
        /// Pains en vitrine sur la table du fournil, chacun à sa place, sans se toucher : ceux de LUMI (V2.12) d'abord, puis les scans de
        /// Megascans, puis les autres ; viennoiseries de Poly Haven entre eux.
        /// </summary>
        private static void Showcase(Transform root, GameObject table, StyleCatalog catalog, float face)
        {
            if (!StyleLook.VisibleBounds(table, out Bounds top)) return;
            // Relecture de la PR #122 : le croissant de LUMI va avec les viennoiseries (en tête), le pain et la galette de LUMI en tête des pains ;
            // chaque pièce trouvée est posée une fois avant qu'une autre ne se répète (Wave5.ShowcaseOrder).
            List<Wave5Look> lumi = catalog.Looks(Wave5Role.StoreBread);
            var breads = lumi.Where(l => !AssetStore.IsPastry(l.Model.name)).ToList();
            var pastries = lumi.Where(l => AssetStore.IsPastry(l.Model.name)).ToList();
            breads.AddRange(catalog.Looks(Wave5Role.Bread));
            pastries.AddRange(catalog.Looks(Wave5Role.Pastry));
            IReadOnlyList<(bool Pastry, int Index)> order = Wave5.ShowcaseOrder(breads.Count, pastries.Count, 6);
            for (int i = 0; i < order.Count; i++)
            {
                Wave5Look look = order[i].Pastry ? pastries[order[i].Index] : breads[order[i].Index];
                float u = (i % 3 - 1) * 0.3f, v = (i / 3 - 0.5f) * 0.32f;
                Vector3 at = top.center + Quaternion.Euler(0f, face, 0f) * new Vector3(u * top.size.x / 1.2f, 0f, v);
                at.y = top.max.y;
                var holder = new GameObject("vitrine " + i + " (V2.11)");
                GameObject model = Object.Instantiate(look.Model, holder.transform, false);
                foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                Wave5View.Fix(holder, look.Model.name, look.Material);
                holder.transform.SetParent(root, false);
                // Un pain d'environ 30 cm (les scans et les modèles n'ont pas tous la même unité).
                if (StyleLook.VisibleBounds(holder, out Bounds b) && Mathf.Max(b.size.x, b.size.z) > 0.001f)
                    holder.transform.localScale = Vector3.one * (0.3f / Mathf.Max(b.size.x, b.size.z)) * (look.Scale > 0f ? look.Scale : 1f);
                holder.transform.rotation = Quaternion.Euler(0f, face + StyleRules.Variant("vitrine" + i, 60) - 30 + look.Yaw, 0f);
                holder.transform.position = at + look.Offset;
                StyleLook.Ground(holder, at.y + look.Offset.y);
            }
        }

        /// <summary>
        /// Pâtisseries de Firmin (19 novembre 2026) : les modèles du dossier posés sur la table du fournil, à la place des pains de la vitrine
        /// (même grille de 3 × 2) : la pièce que le joueur a présentée au concours aujourd'hui d'abord (au modèle de son niveau de réussite,
        /// <see cref="AdventureSession.PresentedPastry"/>), puis ce que la boulangerie a encore en vente (<see cref="AdventureSession.FirminShowcase"/>).
        /// Recalculé une fois par minute du monde, refait seulement si la liste change. Modèles à l'échelle réelle, sans collision.
        /// </summary>
        private void FirminStall(AdventureSession adventure)
        {
            int minute = adventure.World.Zone.Time.Minute;
            if (minute == _firminMinute) return;
            _firminMinute = minute;
            var codes = new List<string>();
            if (adventure.PresentedPastry is string presented) codes.Add(presented);
            foreach (string code in adventure.FirminShowcase())
                if (codes.Count < FirminPastries.ShowcaseSlots && !codes.Contains(code)) codes.Add(code);
            string key = string.Join(",", codes);
            if (key == _firminShown) return;
            _firminShown = key;
            foreach (GameObject g in _firminPieces)
                if (g != null) Object.Destroy(g);
            _firminPieces.Clear();
            for (int i = 0; i < codes.Count; i++)
            {
                float u = (i % 3 - 1) * 0.3f, v = (i / 3 - 0.5f) * 0.32f;
                Vector3 at = _firminTop.center + Quaternion.Euler(0f, _firminFace, 0f) * new Vector3(u * _firminTop.size.x / 1.2f, 0f, v);
                at.y = _firminTop.max.y;
                GameObject piece = LotCLook.Place(_firminRoot, codes[i], "étal de Firmin " + i, at, _firminFace + StyleRules.Variant("firmin" + codes[i], 40) - 20);
                if (piece != null) _firminPieces.Add(piece);
            }
        }

        /// <summary>Les braises du four (Sacha.Julien), entendues tout près du four seulement (son 3D en boucle).</summary>
        private static void OvenSound(GameObject oven, StyleCatalog catalog)
        {
            AudioClip clip = catalog.AmbienceClip(StyleAmbience.Bakery);
            if (clip == null) return;
            AudioSource source = oven.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 14f;
            SoundMixer.Track(source, SoundBus.Ambience, catalog.AmbienceVolume * 1.4f);   // revue de la PR #267 : volume de l'ambiance
            source.time = clip.length * StyleRules.Variant("four", 100) / 100f;
            source.Play();
        }

        /// <summary>Intérieurs : distance (m) d'où se lit le nom d'une porte.</summary>
        private const float DoorLabelRange = 9f;

        /// <summary>
        /// V2.86 : copie translucide (opacité <paramref name="alpha"/>) d'un matériau de repère, comme le fondu du décor (variante
        /// « EdsCouleurFondu » emportée par la construction).
        /// </summary>
        private Material Faint(Material source, float alpha)
        {
            var copy = new Material(source);
            _owned.Add(copy);   // relecture indépendante : détruite avec les repères (aucune fuite à chaque zone)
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
            if (copy.HasProperty("_BaseColor"))
            {
                Color c = copy.GetColor("_BaseColor");
                c.a = alpha;
                copy.SetColor("_BaseColor", c);
            }
            return copy;
        }

        private Marker Add(WorldMarker data, PrimitiveType shape, Vector3 scale, float y, Color color, float height, float range)
        {
            GameObject body = GameObject.CreatePrimitive(shape);
            body.name = data.Id;
            Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(_root.transform, false);
            body.transform.position = StyleWorld.OnGround(new Vector3((float)data.X, y, (float)data.Z));   // V2.24 : sur le sol affiché
            body.transform.localScale = scale;
            body.GetComponent<Renderer>().sharedMaterial = Made(color);
            var marker = new Marker { Data = data, Body = body, Height = height, Range = range, Color = color, Base = y };
            _markers.Add(marker);
            return marker;
        }

        /// <summary>
        /// Habille un repère d'un décor posé au sol à sa place (enfant d'un support sans échelle, lui-même enfant du repère pour être caché
        /// avec lui quand le nœud repousse) ; la forme simple n'est plus dessinée.
        /// </summary>
        private static Transform Holder(Marker m)
        {
            var holder = new GameObject(m.Data.Id + " (essai réaliste)");
            holder.transform.SetParent(m.Body.transform, false);
            Vector3 s = m.Body.transform.localScale;
            holder.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            holder.transform.position = StyleWorld.OnGround(new Vector3(m.Body.transform.position.x, 0f, m.Body.transform.position.z));   // V2.24
            return holder.transform;
        }

        private static void Hide(Marker m)
        {
            Renderer own = m.Body.GetComponent<Renderer>();
            if (own != null) own.enabled = false;
        }

        /// <summary>
        /// Lot C : le modèle Tripo du nœud (plante grossie 2 fois, filon à l'échelle réelle : <see cref="LotCModels.NodeScale"/>), tourné
        /// d'après son identifiant ; faux sans modèle relié ou sans catalogue.
        /// </summary>
        private static bool LotCNode(Marker m)
        {
            string code = LotCModels.ForNode(m.Data.Id);
            if (code == null || StyleCatalog.Loaded == null || StyleCatalog.Loaded.LotCModel(code) == null) return false;
            Transform holder = Holder(m);
            GameObject look = LotCLook.Place(holder, code, m.Data.Id, holder.position, StyleRules.Variant(m.Data.Id, 360), (float)LotCModels.NodeScale(code));
            if (look == null)
            {
                Object.Destroy(holder.gameObject);
                return false;
            }
            Hide(m);
            return true;
        }

        /// <summary>Herbe de l'Aube : une pervenche de Poly Haven (une variante du lot), plus grande que nature pour qu'on la voie.</summary>
        private static void Herb(Marker m)
        {
            Transform holder = Holder(m);
            GameObject plant = StyleLook.Prop(holder, StyleProp.Herb, m.Data.Id, holder.position, StyleRules.Variant(m.Data.Id, 360), 2.4f, true);
            if (plant == null)
            {
                Object.Destroy(holder.gameObject);
                return;
            }
            Hide(m);
        }

        /// <summary>
        /// Filon de fer : un rocher réaliste du catalogue (choisi d'après le nœud), d'un mètre de large, hérissé de quelques éclats de minerai
        /// rouille et métal.
        /// </summary>
        private void Ore(Marker m)
        {
            Transform holder = Holder(m);
            GameObject rock = StyleLook.Decor(holder, StyleSlot.Rock, m.Data.Id, holder.position, 0f, 1.1f);
            if (rock == null)
            {
                Object.Destroy(holder.gameObject);
                return;
            }
            Hide(m);
            StyleLook.VisibleBounds(rock, out Bounds b);
            Material ore = Made(new Color(0.42f, 0.27f, 0.2f));
            ore.SetFloat("_Metallic", 0.75f);
            ore.SetFloat("_Smoothness", 0.55f);
            for (int i = 0; i < 6; i++)
            {
                string key = m.Data.Id + "/eclat" + i;
                float angle = (i * 60f + StyleRules.Variant(key, 40)) * Mathf.Deg2Rad;
                float lift = 0.25f + 0.012f * StyleRules.Variant(key + "h", 50);
                var at = new Vector3(b.center.x + Mathf.Cos(angle) * b.extents.x * 0.75f, b.min.y + b.size.y * lift, b.center.z + Mathf.Sin(angle) * b.extents.z * 0.75f);
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "Éclat de minerai";
                Object.Destroy(shard.GetComponent<Collider>());
                shard.transform.SetParent(holder, false);
                shard.transform.position = at;
                float size = 0.12f + 0.002f * StyleRules.Variant(key + "s", 40);
                shard.transform.localScale = new Vector3(size, size * 2.2f, size);
                shard.transform.rotation = Quaternion.Euler(StyleRules.Variant(key + "x", 70) - 35f, angle * Mathf.Rad2Deg, StyleRules.Variant(key + "z", 70) - 35f);
                shard.GetComponent<Renderer>().sharedMaterial = ore;
            }
        }

        /// <summary>V2.72 : un toit (l'auvent de la forge) qui s'efface quand le joueur ou la caméra s'en approche.</summary>
        private sealed class AwningCover
        {
            public Renderer[] Renderers;
            public Bounds Bounds;
            public bool Hidden;
        }

        // Relecture indépendante de la PR #286 : une liste par instance (une zone reconstruite avant la destruction de l'ancienne ne perd pas ses toits).
        private readonly List<AwningCover> _awnings = new List<AwningCover>();

        /// <summary>
        /// V2.72 (essai joué du 30 novembre 2026, point 8 : « sous l'appentis de la forge, l'écran devient tout marron », « le toit cache Maëlle
        /// et Colombe ») : le toit de l'auvent est retiré quand le joueur est à moins de 7 m de son emprise (la caméra se tient jusqu'à 8 m du
        /// personnage et passerait dans le toit) ou que la caméra est dans l'emprise agrandie de 1 m ; il revient 1,5 m plus loin (pas de
        /// clignotement). Affichage seulement.
        /// </summary>
        private void FadeAwnings(Vector3 player)
        {
            Camera camera = Camera.main;
            foreach (AwningCover roof in _awnings)
            {
                if (roof.Renderers == null) continue;
                // V3.01 : aussi quand la ligne de vue caméra-joueur passe au-dessus du toit (le toit remplissait le bas de l'écran).
                Vector3 eye = camera != null ? camera.transform.position : player;
                bool hide = AwningRules.ShouldHide(roof.Hidden, Distance(roof.Bounds, player),
                    camera != null ? Distance(roof.Bounds, eye) : (double?)null,
                    camera != null ? AwningRules.SegmentDistance(roof.Bounds.min.x, roof.Bounds.max.x, roof.Bounds.min.z, roof.Bounds.max.z, eye.x, eye.z, player.x, player.z) : (double?)null);   // règles testées (AwningRules)
                if (hide == roof.Hidden) continue;
                roof.Hidden = hide;
                foreach (Renderer r in roof.Renderers) if (r != null) r.enabled = !hide;
            }
        }

        /// <summary>Distance (m, plan horizontal) d'un point à l'emprise d'une boîte ; 0 dedans.</summary>
        private static float Distance(Bounds box, Vector3 point)
        {
            float dx = Mathf.Max(0f, Mathf.Max(box.min.x - point.x, point.x - box.max.x));
            float dz = Mathf.Max(0f, Mathf.Max(box.min.z - point.z, point.z - box.max.z));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Décision de Damien du 16 novembre 2026 : les autres pièces de forge du lot C (soufflet, bac de trempe, tas de charbon, meule,
        /// râtelier d'armes, présentoir de fers, établi) autour de la forge en plein air, à leurs places de <see cref="LotCModels.ForgeYard"/>
        /// (testées : hors des passages, loin de Maëlle et de son apprentie), et les outils côte à côte sur l'établi. Sans modèle, rien.
        /// </summary>
        private static void ForgeYard(Transform holder, string id, List<AwningCover> awnings)
        {
            Vector3 center = holder.position;
            GameObject bench = null;
            foreach (LotCYardPiece piece in LotCModels.ForgeYard)
            {
                string code = LotCModels.ForVillage(piece.Key, id);
                if (code == null) continue;
                Vector3 at = StyleWorld.OnGround(new Vector3(center.x + (float)piece.Dx, 0f, center.z + (float)piece.Dz));
                GameObject placed = LotCLook.Place(holder, code, id + "/" + piece.Key, at, (float)piece.Yaw);
                if (piece.Key == "forge/etabli") bench = placed;
            }
            // Décision du 17 novembre 2026 : l'auvent au-dessus de la cour de travail (place testée : poteaux libres).
            LotCYardPiece awning = LotCModels.ForgeAwning;
            string awningCode = LotCModels.ForVillage(awning.Key, id);
            if (awningCode != null)
            {
                GameObject roof = LotCLook.Place(holder, awningCode, id + "/auvent", StyleWorld.OnGround(new Vector3(center.x + (float)awning.Dx, 0f, center.z + (float)awning.Dz)), (float)awning.Yaw);
                // V2.72 (essai joué du 30 novembre 2026, point 8) : le toit s'efface quand le joueur ou la caméra en approche (voir FadeAwnings).
                if (roof != null && StyleLook.VisibleBounds(roof, out Bounds roofBounds)) awnings.Add(new AwningCover { Renderers = roof.GetComponentsInChildren<Renderer>(), Bounds = roofBounds });
            }
            if (bench == null || !StyleLook.VisibleBounds(bench, out Bounds top)) return;
            // Les outils en rang sur le plateau, le long de son grand côté, chacun tourné en travers.
            IReadOnlyList<string> tools = LotCModels.ForgeToolCodes;
            bool alongX = top.size.x >= top.size.z;
            float length = (alongX ? top.size.x : top.size.z) * 0.8f;
            for (int i = 0; i < tools.Count; i++)
            {
                float t = -length / 2f + length * (i + 0.5f) / tools.Count;
                Vector3 at = new Vector3(top.center.x + (alongX ? t : 0f), top.max.y, top.center.z + (alongX ? 0f : t));
                LotCLook.Place(holder, tools[i], id + "/outil" + i, at, alongX ? 90f : 0f);
            }
        }

        /// <summary>
        /// Forge de Maëlle : une enclume (faite par le code, fer sombre) avec le marteau posé dessus, le foyer de pierre à côté avec ses
        /// braises et une lueur qui vacille, un tonneau et une caisse derrière. Sans le foyer dans le catalogue, l'enclume simple reste.
        /// </summary>
        private void Forge(Marker m)
        {
            Transform holder = Holder(m);
            // Maëlle se tient au centre de la forge : l'enclume est un pas derrière elle (au nord), le foyer à sa droite.
            Vector3 c = holder.position + new Vector3(0.2f, 0f, 1.6f);
            GameObject pit = StyleLook.Prop(holder, StyleProp.FirePit, m.Data.Id + "/foyer", c + new Vector3(1.9f, 0f, -0.2f), 0f);
            if (pit == null)
            {
                Object.Destroy(holder.gameObject);
                return;
            }
            Hide(m);
            // Lot C (16 novembre 2026) : l'enclume sur billot de Tripo, sinon celle faite par le code (table à 0,79 m).
            string anvilCode = LotCModels.ForVillage("forge/enclume", m.Data.Id);
            GameObject anvil = anvilCode != null ? LotCLook.Place(holder, anvilCode, m.Data.Id + "/enclume", c, 0f) : null;
            float anvilTop = 0.79f;
            // Relecture de la PR #197 : jamais deux enclumes ; celle du code seulement sans l'enclume Tripo.
            if (anvil == null) Anvil(holder, c);
            else if (StyleLook.VisibleBounds(anvil, out Bounds ab)) anvilTop = ab.max.y - c.y;
            string pitCode = LotCModels.ForVillage("prop/" + StyleProp.FirePit, m.Data.Id + "/foyer");
            bool lotCPit = pitCode != null && pit.name.EndsWith("(" + pitCode + ")");
            // Le marteau couché sur la table de l'enclume.
            GameObject hammer = StyleLook.Prop(holder, StyleProp.Hammer, m.Data.Id + "/marteau", c + new Vector3(0.05f, anvilTop, 0.02f), 20f);
            if (hammer != null)
            {
                hammer.transform.rotation = Quaternion.Euler(90f, 20f, 0f);
                StyleLook.Ground(hammer, c.y + anvilTop);   // V2.24 : au-dessus du sol affiché
            }
            // Sous-lot V2.12.7 (essai du 9 novembre 2026 : tonneau bleu uni) : le modèle du catalogue s'il a l'air de bois, sinon un tonneau de
            // bois à cercles sombres fait par le code (BarrelLook).
            Vector3 barrelAt = c + new Vector3(-1.5f, 0f, 0.3f);
            GameObject barrel = StyleLook.Prop(holder, StyleProp.Barrel, m.Data.Id + "/tonneau", barrelAt, 35f);
            if (barrel == null || !BarrelLook.LooksWooden(barrel))
            {
                if (barrel != null) Object.Destroy(barrel);
                BarrelLook.Make(holder, m.Data.Id + "/tonneau", barrelAt, 35f);
            }
            StyleLook.Prop(holder, StyleProp.Crate, m.Data.Id + "/caisse", c + new Vector3(-1.7f, 0f, -1.6f), 75f);
            ForgeYard(holder, m.Data.Id, _awnings);
            // Braises au fond du foyer et lueur orange (une seule lumière par forge).
            StyleLook.VisibleBounds(pit, out Bounds b);
            GameObject embers = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            embers.name = "Braises";
            Object.Destroy(embers.GetComponent<Collider>());
            embers.transform.SetParent(holder, false);
            // Lot C : le foyer maçonné de Tripo a sa sole vers 0,85 m et une hotte haute : braises sur la sole, lueur juste au-dessus.
            float bed = lotCPit ? 0.85f : 0.08f;
            embers.transform.position = new Vector3(b.center.x, b.min.y + bed, b.center.z);
            embers.transform.localScale = new Vector3(b.size.x * (lotCPit ? 0.35f : 0.55f), 0.03f, b.size.z * (lotCPit ? 0.35f : 0.55f));
            Material glow = Made(new Color(0.25f, 0.06f, 0.02f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1.4f, 0.42f, 0.1f));   // V1.10 : moins fort, pour ne pas blanchir sous le halo
            embers.GetComponent<Renderer>().sharedMaterial = glow;
            var light = new GameObject("Lueur du foyer").AddComponent<Light>();
            light.transform.SetParent(holder, false);
            light.transform.position = new Vector3(b.center.x, lotCPit ? b.min.y + bed + 0.8f : b.max.y + 0.4f, b.center.z);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 5f;
            light.intensity = 2.5f;
            _fire = light;
            _fireBase = light.intensity;
            // Essai réaliste 8 : sur ordinateur, les flammes et la fumée du Particle Pack de Unity dans le foyer, s'il est importé.
            Effects.Ambient(StyleVfx.ForgeFire, holder, new Vector3(b.center.x, b.min.y + bed + 0.02f, b.center.z));
            // V1.10 (essai 10 : « fumée noire de la forge ») : la fumée du jeu, claire et non éclairée, à la place de celle du pack (Effects.Smoke).
            Effects.Smoke(holder, new Vector3(b.center.x, b.max.y + 0.2f, b.center.z));
        }

        /// <summary>Enclume de fer sombre faite de quatre pavés (pied, taille, table, bigorne), d'environ 0,8 m de haut.</summary>
        private void Anvil(Transform holder, Vector3 c)
        {
            Material iron = Made(new Color(0.16f, 0.16f, 0.18f));
            iron.SetFloat("_Metallic", 0.85f);
            iron.SetFloat("_Smoothness", 0.5f);
            Material wood = StyleWorld.Surface(StyleSurface.Wood, out float _) ?? Made(new Color(0.35f, 0.25f, 0.16f));
            void Block(string name, Vector3 center, Vector3 size, Material material)
            {
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Object.Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(holder, false);
                b.transform.position = c + center;
                b.transform.localScale = size;
                b.GetComponent<Renderer>().sharedMaterial = material;
            }
            Block("Billot", new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.5f, 0.6f), wood);
            Block("Enclume (pied)", new Vector3(0f, 0.55f, 0f), new Vector3(0.36f, 0.1f, 0.28f), iron);
            Block("Enclume (taille)", new Vector3(0f, 0.64f, 0f), new Vector3(0.2f, 0.1f, 0.16f), iron);
            Block("Enclume (table)", new Vector3(0f, 0.74f, 0f), new Vector3(0.56f, 0.1f, 0.2f), iron);
            GameObject horn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            horn.name = "Enclume (bigorne)";
            Object.Destroy(horn.GetComponent<Collider>());
            horn.transform.SetParent(holder, false);
            horn.transform.position = c + new Vector3(0.36f, 0.745f, 0f);
            horn.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            horn.transform.localScale = new Vector3(0.12f, 0.09f, 0.12f);
            horn.GetComponent<Renderer>().sharedMaterial = iron;
        }

        /// <summary>
        /// Essai réaliste (demande de Damien du 27 octobre 2026 : « Odile est tournée du mauvais côté ») : chaque PNJ habillé se tourne vers
        /// le joueur quand il est à moins de <see cref="StyleRules.FaceRange"/> mètres, puis reprend sa pose ; la lueur de la forge vacille.
        /// </summary>
        public void Face(Vector3 player, float deltaTime, Vector3? camera = null)
        {
            foreach (Marker m in _markers)
            {
                // V2.99 (défaut 14 de l'essai du 3 décembre 2026) : un PNJ habillé entre la caméra et le héros ne se dessine plus (son ombre reste).
                if (m.Look != null && camera == null && m.Body != null) m.Cut.Update(m.Body.transform, true, Time.time);   // V3.25.7 : un plan de la cérémonie
                if (m.Look != null && camera is Vector3 eye && m.Body != null)
                {
                    Vector3 stand = m.Body.transform.position;
                    m.Cut.Update(m.Body.transform, !CameraRules.HidesHero(eye.x, eye.y, eye.z, player.x, player.y + 0.5f, player.z, stand.x, stand.z,
                        CameraRules.PasserRadius, stand.y + Mathf.Max(0.9f, m.Base)), Time.time);
                }
                if (!m.Faces || m.Walking) continue;
                Vector3 at = m.Body.transform.position;
                float dx = player.x - at.x, dz = player.z - at.z;
                bool near = dx * dx + dz * dz < StyleRules.FaceRange * StyleRules.FaceRange;
                if (m.Pose is WeddingPose pose && (WeddingFirm(m, pose) || !near))
                {
                    m.Body.transform.rotation = Quaternion.Euler(0f, (float)StyleRules.Turn(m.Body.transform.eulerAngles.y, WeddingYaw(m, pose, at, player), TurnSpeed * deltaTime), 0f);
                    continue;
                }
                double target = near ? StyleRules.FaceYaw(at.x, at.z, player.x, player.z) : m.RestYaw;
                double yaw = StyleRules.Turn(m.Body.transform.eulerAngles.y, target, TurnSpeed * deltaTime);
                m.Body.transform.rotation = Quaternion.Euler(0f, (float)yaw, 0f);
            }
            if (_fire != null) _fire.intensity = _fireBase * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 3f, 0.5f));
            CampfireFlicker();   // V3.15.2 : la lueur du feu de camp vacille
            FadeAwnings(player);
        }

        /// <summary>
        /// Sous-lot V2.1 (jour et nuit) : chaque PNJ marche vers sa place de l'heure (<see cref="AdventureSession.Npcs"/> : devant sa porte la
        /// nuit pour ceux qui rentrent chez eux, sa place le jour), au pas. Les places sont relues deux fois par seconde ; on lui parle à la
        /// place du monde (le repère n'est que l'affichage).
        /// </summary>
        /// <param name="arena">Revue Codex de la PR #103 : dans une pièce, le corps visible d'un PNJ est un villageois du décor (le repère est
        /// caché) : il suit le repère, à chaque image (null : pas de corps à suivre).</param>
        /// <remarks>
        /// Sous-lot V2.3.1 (PNJ qui changent de lieu) : un PNJ qui part dans une autre zone marche jusqu'à la porte (son repère y est, <see
        /// cref="AdventureSession.NpcStage"/>), puis disparaît ; quand il revient, il apparaît à la porte et marche jusqu'à sa place. Le cœur
        /// le tient déjà pour parti (on ne lui parle plus ici dès l'heure de son créneau) : ce n'est que l'affichage.
        /// </remarks>
        /// <summary>V3.06 : temps (ms) de la marche des villageois par image au-delà duquel un trajet à refaire attend l'image suivante.</summary>
        public const double PlanBudgetMs = 6;

        public void Walk(AdventureSession adventure, float deltaTime, ArenaView arena = null)
        {
            _npcAge += deltaTime;
            if (WeddingChanged(adventure)) _npcAge = 0.5f;   // V3.25.5 : une réplique des vœux se voit tout de suite
            WalkPaths paths = adventure.PathsReady;   // sous-lot V2.8 ; V3.06 : grille refaite sur un fil de calcul (null en attendant)
            if (_npcAge >= 0.5f)
            {
                _npcAge = 0f;
                foreach (WorldMarker npc in adventure.NpcStage())
                    if (_npcs.TryGetValue(npc.Id, out Marker m))
                    {
                        m.Data = npc;
                        // Il revient : il apparaît à la porte (où son repère attendait), puis marche jusqu'à sa place.
                        // Correctifs du 21 décembre 2026 : sauf s'il est rentré pour la Nuit Rouge (il reste derrière sa porte jusqu'à l'aube).
                        if (npc.Present && !npc.BehindDoor && !m.Shown)
                        {
                            m.Shown = true;
                            m.Dirty = true;
                        }
                        m.Present = npc.Present;
                        WeddingGuest(adventure, m);   // V3.25.5
                        // Sous-lot V2.3 : son activité de l'emploi du temps, sous son nom (relue avec sa place).
                        string activity = adventure.ActivityOf(npc.Id);
                        if (activity != m.Activity || m.Label == null)
                        {
                            m.Activity = activity;
                            m.Label = activity == null ? null : npc.Name + " · " + activity;
                        }
                    }
            }
            FrameProbe.Lap("repères : emploi du temps des PNJ");   // V3.09 : relevé plus fin (défauts 3 et 7 de l'essai du soir)
            var planning = System.Diagnostics.Stopwatch.StartNew();
            foreach (Marker m in _npcs.Values)
            {
                Vector3 at = m.Body.transform.position;
                WeddingWalk(adventure, m, at.x);   // V3.25.5 : le cortège contourne l'officine
                float goX = m.Pose is WeddingPose set ? (float)set.X : (float)m.Data.X, goZ = m.Pose is WeddingPose put ? (float)put.Z : (float)m.Data.Z;
                // V2.24 : le corps suit le sol affiché (sa hauteur au-dessus du sol reste la même).
                var target = new Vector3(goX, m.Base + StyleWorld.StandHeight(goX, goZ), goZ);
                // V3.06 (essai joué du 8 décembre 2026 : 0,14 à 0,19 s d'une image quand tous refont leur trajet à la fois) : au plus
                // PlanBudgetMs ms par image ; un villageois dont le trajet est à refaire attend l'image suivante, tel quel.
                if (m.Shown && planning.Elapsed.TotalMilliseconds >= PlanBudgetMs && m.Route.WouldPlan(paths, at.x, at.z, target.x, target.z)) continue;
                // Sous-lot V2.8 : il vise le prochain point de passage de son trajet (le but lui-même si la ligne droite est libre).
                Vector3 aim = target;
                if (m.Shown)
                {
                    (double ax, double az) = m.Route.Next(paths, at.x, at.z, target.x, target.z);
                    aim = new Vector3((float)ax, m.Base + StyleWorld.StandHeight((float)ax, (float)az), (float)az);
                }
                Vector3 step = Vector3.MoveTowards(at, aim, NpcWalk * (m.Pose is WeddingPose hurry ? (float)hurry.Pace : 1f) * deltaTime);
                step.y = m.Base + StyleWorld.StandHeight(step.x, step.z);
                bool moving = (step - at).sqrMagnitude > 1e-8f;
                // Sous-lot V2.3.1 : parti, arrivé à la porte : il disparaît (un caché ne marche pas, il attend à la porte).
                // Correctifs du 21 décembre 2026 : de même un PNJ rentré pour la Nuit Rouge, arrivé devant sa porte.
                if ((!m.Present || m.Data.BehindDoor) && m.Shown && !moving)
                {
                    m.Shown = false;
                    m.Dirty = true;
                }
                if (!m.Shown && (target - at).sqrMagnitude > 1e-8f)
                {
                    m.Body.transform.position = step = target;
                    m.Route.Reset();
                    moving = false;
                }
                FrameProbe.Lap("repères : trajets des PNJ");
                if (m.Dirty)
                {
                    m.Dirty = false;
                    m.Body.SetActive(m.Shown);
                    if (arena != null) arena.ShowSpeaker(m.Data.Id, m.Shown);
                    FrameProbe.Lap("repères : PNJ montrés ou cachés");
                }
                m.Walking = moving;
                if (moving)
                {
                    m.Body.transform.position = step;
                    Vector3 way = aim - at;
                    way.y = 0f;
                    if (m.Faces && way.sqrMagnitude > 0.0001f) m.Body.transform.rotation = Quaternion.LookRotation(way);
                    // Arrivé : à sa place de jour, sa pose de jour ; devant sa porte, il regarde la rue (dos à la porte).
                    if ((target - step).sqrMagnitude < 1e-6f)
                    {
                        bool day = Mathf.Abs(target.x - m.DayPlace.x) < 0.01f && Mathf.Abs(target.z - m.DayPlace.z) < 0.01f;
                        if (day) m.RestYaw = m.DayYaw;
                        else if (way.sqrMagnitude > 0.0001f) m.RestYaw = Quaternion.LookRotation(way).eulerAngles.y + 180f;
                    }
                }
                double bodyBefore = planning.Elapsed.TotalMilliseconds;
                if (m.Look != null)
                {
                    if (!WeddingPlay(m, moving)) m.Look.Update(m.Body.transform.position, false, deltaTime);   // V3.25.5 : il danse ou salue
                }
                else if (arena != null && m.Data != null)
                {
                    Vector3 here = m.Body.transform.position;
                    arena.MoveSpeaker(m.Data.Id, here.x, here.z, deltaTime);
                }
                // V3.09 : relevé d'un corps de PNJ lent (défaut 7 de l'essai du soir : 0,08 à 0,27 s à la première image).
                double bodyMs = planning.Elapsed.TotalMilliseconds - bodyBefore;
                if (bodyMs >= 20.0) Debug.Log("PNJ lent : " + (m.Data != null ? m.Data.Id : "?") + (m.Look != null ? " (repère)" : " (corps de la pièce)") + " · "
                    + bodyMs.ToString("0") + " ms" + (moving ? " · en marche" : ""));
                FrameProbe.Lap("repères : corps des PNJ");
            }
        }

        /// <summary>Le décor ordinaire des fêtes (étal sous tente, guirlande, bannières) ; V3.25.5 : pas le jour des noces, dont le banquet prend cette place.</summary>
        private bool FestiveDecor(AdventureSession adventure) => adventure.WeddingNow == null && (_festiveForced || adventure.Festive);

        /// <summary>Nœuds récoltés cachés jusqu'à leur repousse.</summary>
        public void Sync(AdventureSession adventure)
        {
            // Sous-lot V2.12 : le décor de fête suit les fêtes de la V2.10.
            bool festive = FestiveDecor(adventure);
            foreach (GameObject g in _festive)
                if (g != null && g.activeSelf != festive) g.SetActive(festive);
            bool usual = adventure.WeddingNow == null;
            HideDiscs(adventure.WeddingNow);
            foreach (GameObject g in _tidied)
                if (g != null && g.activeSelf != usual) g.SetActive(usual);
            // Sous-lot V2.14 : étals selon la phase du marché, fumée du fournil ; l'étiquette des enseignes une fois par minute du monde.
            _shops?.Sync(adventure, Time.deltaTime);
            if (_firminRoot != null) FirminStall(adventure);   // pâtisseries de Firmin : une fois par minute du monde
            SyncFeastStall(adventure);   // sous-lot F4 : l'étal de fête du forain, refait quand la fête change
            if (_signs.Count > 0 && adventure.World.Zone.Time.Minute != _signMinute)
            {
                _signMinute = adventure.World.Zone.Time.Minute;
                foreach (WorldMarker sign in adventure.ShopSigns())
                    if (_signs.TryGetValue(sign.Id, out Marker m)) m.Label = sign.Name;
            }
            foreach (WorldMarker node in adventure.Nodes())
                if (_nodes.TryGetValue(node.Id, out Marker m))
                {
                    m.Data = node;
                    m.Body.SetActive(node.Ready);
                }
        }

        /// <summary>Noms des repères proches du joueur (essai réaliste 6 : dans l'interface uGUI, à chaque image).</summary>
        public void Labels(Camera camera, Vector3 player, HudView hud)
        {
            // Sous-lot V2.12.6 (essai du 9 novembre 2026 : étiquettes empilées et illisibles à la forge) : une étiquette par PNJ, les plus
            // importantes et les plus proches d'abord, une gênée montée d'un cran ou cachée (LabelLayout, testé dans le cœur).
            _layout.Clear();
            _shown.Clear();
            _screens.Clear();
            _opacities.Clear();
            float k = HudView.LabelScale;
            float h = HudView.LabelHeight / k;
            foreach (Marker m in _markers)
            {
                // Correctifs du 21 décembre 2026 : derrière sa porte, son corps est caché, son nom reste sur la porte (on lui parle à travers).
                if (!m.Body.activeSelf && !(m.Data.BehindDoor && m.Present)) continue;
                Vector3 at = m.Body.transform.position;
                float dx = at.x - player.x, dz = at.z - player.z;
                float d2 = dx * dx + dz * dz;
                if (d2 > m.Range * m.Range) continue;
                // Revue Codex de la PR #144 : le nom suit le sol affiché sous le repère (PNJ qui marchent compris).
                Vector3 screen = camera.WorldToScreenPoint(new Vector3(at.x, m.Height + StyleWorld.StandHeight(at.x, at.z), at.z));
                if (screen.z < WorldLabels.MinDepth) continue;   // V3.23.20
                // V3.26.1 : en promenade, un nom vient de près ou sous le regard ; celui qui sert à la quête passe avant tous les autres.
                bool awaited = hud.Awaited(m.Data.Id);
                float opacity = hud.NameOpacity(m.Data.Id, screen, Mathf.Sqrt(d2));
                if (opacity < HudPresence.NameFloor) continue;
                string text = m.Label ?? m.Data.Name;   // sous-lot V2.3 : et son activité
                // V3.07 (défaut 8 de l'essai joué du 8 décembre 2026) : un nom près du bord est décalé vers l'intérieur avant la mise en place,
                // pour que deux noms voisins ne se chevauchent pas une fois décalés (HudView.Label garde la même place) ; hors de l'écran, aucun.
                double inside = LabelLayout.KeepInside(screen.x, System.Math.Min(400.0, LabelLayout.TextWidth(text, HudView.LabelFont))
                    * LabelLayout.EdgeWidthFactor / k, Screen.width, LabelLayout.EdgeMargin / k);
                if (double.IsNaN(inside)) continue;
                screen.x = (float)inside;
                _layout.Add(m.Data.Id, text, screen.x, screen.y, LabelLayout.TextWidth(text, HudView.LabelFont) / k, h, (awaited ? 10 : m.Rank) * 1000.0 - Mathf.Sqrt(d2), at.x, at.z);
                _shown.Add(m);
                _screens.Add(screen);
                _opacities.Add(opacity);
            }
            _layout.Solve(h, 1);
            for (int i = 0; i < _shown.Count; i++)
                if (_layout.Shown(i))
                    hud.Label(_screens[i] + new Vector3(0f, (float)_layout.OffsetY(i), 0f), _shown[i].Label ?? _shown[i].Data.Name,
                        UiKit.Alpha(Color.Lerp(_shown[i].Color, Color.white, 0.5f), _opacities[i]));   // essai réaliste 6 : interface uGUI
        }

        private readonly LabelLayout _layout = new LabelLayout();
        private readonly List<Marker> _shown = new List<Marker>();
        private readonly List<Vector3> _screens = new List<Vector3>();
        private readonly List<float> _opacities = new List<float>();   // V3.26.1

        /// <summary>Matériau fait pour les repères, détruit avec eux (relecture : les repères sont refaits à chaque porte).</summary>
        private Material Made(Color color)
        {
            Material material = ArenaView.MakeMaterial(color);
            _owned.Add(material);
            return material;
        }

        /// <summary>
        /// V3.05 (8e partie) (portes sans écran) : ce qui décide des repères posés (zone, dedans ou dehors, jour du monde, carte de l'aire,
        /// PNJ qui passent ici, nœuds, points sûrs, ateliers, portes, enseignes et panneaux) : des repères gardés de côté ne sont repris
        /// que pour la même empreinte (le reste suit déjà à chaque image : <see cref="Sync"/>, <see cref="Walk"/>).
        /// </summary>
        public static string SignatureOf(AdventureSession adventure)
        {
            var text = new System.Text.StringBuilder();
            text.Append(adventure.CurrentZone).Append('|').Append(adventure.Indoors ? 1 : 0).Append('|').Append(adventure.World.Zone.Time.Day)
                // Relecture indépendante de la PR #329 : l'empreinte du relief (sans les PNJ à leur place de l'heure, qui changent les places
                // dégagées : les repères les replacent à chaque image), pas celle de la carte peinte.
                .Append('|').Append(adventure.RegionMap?.ReliefSignature);
            void Ids(string part, IEnumerable<WorldMarker> list)
            {
                text.Append('|').Append(part);
                foreach (WorldMarker m in list) text.Append(',').Append(m.Id);
            }
            Ids("pnj", adventure.NpcStage());
            Ids("noeuds", adventure.Nodes());
            Ids("surs", adventure.SafePoints());
            Ids("ateliers", adventure.Workshops());
            Ids("portes", adventure.Doors());
            Ids("enseignes", adventure.ShopSigns());
            Ids("panneaux", adventure.WaySigns());
            return text.ToString();
        }

        /// <summary>V3.05 (8e partie) : empreinte de la zone de ces repères (<see cref="SignatureOf"/>), posée par qui les construit.</summary>
        public string Signature { get; set; }

        /// <summary>V3.05 (8e partie) : repères d'une zone du dehors posés de côté (rien de montré ni d'allumé) quand on passe une porte.</summary>
        public void Hide()
        {
            // Relevé de l'essai du 7 décembre 2026 (1,3 s d'une image au retour au village) : la racine reste active (réactivée, elle refaisait
            // chaque animation des villageois) ; rien n'est montré, allumé, entendu ni animé (Concealment).
            _concealment.Hide(_root);
        }

        private readonly Concealment _concealment = new Concealment();

        /// <summary>
        /// V3.05 (8e partie) : repères gardés de côté repris (même empreinte) : montrés, chaque PNJ à sa place du moment (présent ou caché à
        /// sa porte, sans le faire marcher depuis sa place d'avant), le reste relu (<see cref="Sync"/>).
        /// </summary>
        public void Resume(AdventureSession adventure)
        {
            _concealment.Show();
            _npcAge = 1f;   // relu à la prochaine marche (activités)
            foreach (WorldMarker npc in adventure.NpcStage())
                if (_npcs.TryGetValue(npc.Id, out Marker m))
                {
                    m.Data = npc;
                    m.Present = npc.Present;
                    m.Shown = npc.Present;
                    m.Dirty = true;
                    m.Walking = false;
                    m.Route.Reset();
                    m.Body.transform.position = new Vector3((float)npc.X, m.Base + StyleWorld.StandHeight((float)npc.X, (float)npc.Z), (float)npc.Z);
                }
            Sync(adventure);
        }

        public void Destroy()
        {
            _awnings.Clear();   // V2.72
            foreach (Marker m in _npcs.Values) Undress(m);   // V3.25.5
            _shops?.Destroy();
            Object.Destroy(_root);
            foreach (Material material in _owned)
                if (material != null) Object.Destroy(material);
            _owned.Clear();
        }
    }
}
