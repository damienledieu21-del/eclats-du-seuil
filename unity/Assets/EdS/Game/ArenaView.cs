using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot 9.3 : arène construite par le code (graphismes provisoires : formes simples). Le joueur est une capsule bleue avec un
    /// bouclier visible en garde (doré pendant la fenêtre de parade) ; les assaillants sont des capsules rouges, le mannequin un
    /// cylindre, un allié une capsule verte ; la cible est cerclée de jaune, l'allié visé par les soutiens de vert (lot 10, à deux). Les
    /// positions sont purement visuelles : le cœur n'a pas de système de positions. Sert au combat solo comme au combat en réseau
    /// (<see cref="ICombatClient"/>, sous-lot 10.4). Sous-lot 11.6 : dans un combat positionné, le décor vient de l'espace du scénario
    /// (<see cref="SpaceView"/>), chaque combattant est à la place que lui donne le moteur (entre deux ticks, l'affichage glisse de la
    /// place précédente à la suivante), avec son orientation et sa taille ; un ennemi hors de vue du joueur n'est pas affiché.
    /// </summary>
    public sealed class ArenaView
    {
        public const float Radius = 14f;

        private readonly GameObject _root;
        private readonly Dictionary<string, GameObject> _bodies = new Dictionary<string, GameObject>();

        /// <summary>Sous-lot V2.9.2 : oursons (décor) posés près de leur ourse, par ourse ; détruits au prochain Populate.</summary>
        private readonly Dictionary<string, GameObject> _cubs = new Dictionary<string, GameObject>();

        /// <summary>
        /// Revue Codex de la PR #117 (tour 3) : ourses habillées dont les oursons attendent la vraie place de leur mère (au moment de
        /// l'habillage, le corps est encore sur une place provisoire ou à l'origine) : ils sont posés au premier Place où elle est là.
        /// </summary>
        private readonly HashSet<string> _cubsPending = new HashSet<string>();
        private readonly Dictionary<string, Renderer> _renderers = new Dictionary<string, Renderer>();

        /// <summary>Sous-lot V1.9.8 : matériaux des formes qui brillent (<see cref="Glow"/>), détruits au prochain <see cref="Populate"/>.</summary>
        private readonly Dictionary<string, Material> _glowing = new Dictionary<string, Material>();
        private readonly Dictionary<string, Color> _baseColors = new Dictionary<string, Color>();
        private GameObject _player;
        private string _playerId;

        /// <summary>Essai de style : corps habillés d'un modèle (aucun sans catalogue).</summary>
        private readonly Dictionary<string, StyleBody> _looks = new Dictionary<string, StyleBody>();

        /// <summary>Sous-lot V2.4 : bêtes paisibles dessinées en formes simples (cerfs, lièvres), par combattant.</summary>
        private readonly Dictionary<string, WildlifeLook> _wild = new Dictionary<string, WildlifeLook>();

        // V3.23.12 : le modèle de chaque forme du Grand Solitaire, et celles déjà tombées (sa mort jouée une fois, voir AurochsModel.Fall).
        private readonly Dictionary<string, GameObject> _aurochs = new Dictionary<string, GameObject>();
        private readonly HashSet<string> _aurochsFallen = new HashSet<string>();

        /// <summary>Sous-lot V2.9 : voix des bêtes (hurlements, brame, grognements, lièvre qui détale), faites au premier besoin.</summary>
        private BeastVoices _voices;

        // Sous-lot V2.9.1 : échos fantômes (shader « EdS/Echo »), la nuit lissée et les cicatrices du Seuil qui les rendent plus forts.
        private readonly EchoGhosts _ghosts = new EchoGhosts();
        private float _night;
        private float _nightTarget;
        private IReadOnlyList<ScarView> _scarList;

        /// <summary>Sous-lot V2.9.1 : les effets en particules (braises et traînée des échos) ; null : sans particules.</summary>
        public Effects Effects { get; set; }
        private GameObject _shield;
        private Renderer _shieldRenderer;
        private GameObject _targetRing;
        private GameObject _allyRing;
        private Material _shieldGuard;
        private Material _shieldParry;
        private Material _shieldBroken;

        // Sous-lot 11.6 : combat positionné (null sinon) ; places du tick précédent et du tick affiché, pour glisser entre les deux.
        private SpaceView _space;

        /// <summary>
        /// V3.05 (7e partie) (deux décors à la fois ; essai du 6 décembre 2026 : 1,1 s d'une seule image en marchant d'un secteur à l'autre) :
        /// le décor de la fenêtre voisine, construit caché par petits morceaux pendant que le personnage marche vers elle ; il remplace le
        /// décor montré au passage (<see cref="PromoteNext"/>) ; null : aucun.
        /// </summary>
        private SpaceView _next;

        /// <summary>V3.05 (7e partie) : temps de construction par morceau (ms) du décor caché, pendant que le jeu tourne.</summary>
        public const double NextSliceMs = 8;

        /// <summary>
        /// V3.05 (7e partie) : commence le décor caché de <paramref name="map"/> (une fenêtre voisine de l'aire montrée), s'il n'est pas déjà
        /// celui en cours ; un autre décor caché est jeté sans rien changer au décor montré.
        /// </summary>
        /// <param name="center">Centre (mètres) des cases du sol du décor caché (l'arrivée derrière une porte) ; null : le personnage.</param>
        public void PrepareNext(AdventureMap map, Vector2? center = null)
        {
            CombatSpace decor = map?.Space;
            if (decor == null || _space == null) return;
            string key = SpaceView.KeyOf(decor, map);
            if (_next != null && _next.Key == key) return;
            DropNext();
            if (_space.Key == key || _aside != null && _aside.Key == key) return;   // V3.05 (8e partie) : déjà là, ou gardé de côté
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // Revue Codex de la PR #328 : le relief (partagé, qui place aussi les personnages) reste celui du décor montré ; celui du décor
            // caché ne vaut que pendant sa construction (StepNext) et une fois montré (PromoteNext).
            var shown = StyleWorld.ReliefState;
            _next = new SpaceView(decor, _root.transform, map) { SliceMs = NextSliceMs };
            _nextRelief = StyleWorld.ReliefState;
            StyleWorld.RestoreRelief(shown);
            _nextMap = map;
            _nextCenter = center;
            _nextMs = clock.Elapsed.TotalMilliseconds;   // relevé : la première image du décor caché (ce que le constructeur pose)
            _nextFrames = 1;
            _next.Conceal();   // relecture indépendante de la PR #328 : racine active (bornes et traitements justes), rien de dessiné
        }

        /// <summary>
        /// V3.05 (7e partie) : avance le décor caché d'au plus <paramref name="budgetMs"/> ms à cette image (un morceau commencé va à son
        /// terme) ; rien s'il attend un calcul de fond (sol, herbe) ou s'il est fini.
        /// </summary>
        /// <param name="decor">Faux : seules les cases du sol suivent le personnage (une préparation de porte ou de fenêtre est en cours).</param>
        public void StepNext(double budgetMs, bool decor = true)
        {
            if (_next == null) return;
            if (_next.BuildDone)
            {
                // V3.05 (7e partie) : le décor caché fini, les cases du sol de sa fenêtre, autour du personnage, à chaque image (essai du
                // 7 décembre 2026 : arrêtées pendant une autre préparation, elles n'étaient plus autour de lui au passage).
                if (_nextCenter != null || _player != null)
                {
                    var shownRelief = StyleWorld.ReliefState;
                    StyleWorld.RestoreRelief(_nextRelief);   // les cases de sa fenêtre, sur son relief
                    // Relecture indépendante de la PR #329 : derrière une porte, autour de l'arrivée (pas du personnage, dans une autre zone).
                    Vector2 at = _nextCenter ?? new Vector2(_player.transform.position.x, _player.transform.position.z);
                    CellStreamView.StepNext(_nextMap, _next.Covered, _next.RegionForestRadius, at, budgetMs, _next.Key);
                    StyleWorld.RestoreRelief(shownRelief);
                }
                return;
            }
            if (!decor) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var shown = StyleWorld.ReliefState;
            StyleWorld.RestoreRelief(_nextRelief);   // revue Codex de la PR #328 : ses morceaux, sur son relief
            while (clock.Elapsed.TotalMilliseconds < budgetMs && _next.Step())
                if (_next.Waiting) break;
            _nextRelief = StyleWorld.ReliefState;
            StyleWorld.RestoreRelief(shown);
            _next.Conceal();   // ce que ces morceaux ont posé
            _nextMs += clock.Elapsed.TotalMilliseconds;
            _nextFrames++;
            // Relevé (journal du jeu, essai des portes) : le décor caché fini, en combien d'images et de temps de travail.
            if (_next.BuildDone)
                Debug.Log("Décor caché de la fenêtre voisine prêt : " + _nextFrames + " images, travail " + (_nextMs / 1000.0).ToString("0.0") + " s");
        }

        private double _nextMs;
        private int _nextFrames;

        /// <summary>V3.05 (8e partie) : un décor caché est-il encore en construction (essai des portes : l'attendre) ?</summary>
        public bool NextBuilding => _next != null && !_next.BuildDone;

        /// <summary>V3.05 (7e partie) : carte de la fenêtre du décor caché (ses cases du sol), ou null.</summary>
        private AdventureMap _nextMap;
        private Vector2? _nextCenter;   // V3.05 (8e partie) : centre des cases du sol du décor caché (null : le personnage)

        /// <summary>Revue Codex de la PR #328 : relief du décor caché, posé seulement pendant sa construction et quand il est montré.</summary>
        private (GroundRelief Relief, string Key) _nextRelief;

        /// <summary>
        /// V3.05 (8e partie) (portes sans écran) : un décor du dehors et ses cases du sol sont gardés de côté en passant une porte, sauf sur
        /// téléphone (mémoire).
        /// </summary>
        public static bool KeepAside => DeviceQuality.Tier != DeviceTier.Phone;

        /// <summary>V3.05 (8e partie) : décor du dehors gardé de côté (<see cref="SpaceView.Stash"/>), repris au retour (même clé), ou null.</summary>
        private SpaceView _aside;

        private void DropAsideDecor()
        {
            _aside?.Destroy(false);   // il a déjà rendu ce qu'il partageait (Stash)
            _aside = null;
        }

        /// <summary>V3.05 (8e partie) : jette le décor et les cases du sol gardés de côté (aventure quittée).</summary>
        public void DropAside()
        {
            DropAsideDecor();
            CellStreamView.DropAside();
        }

        /// <summary>V3.05 (7e partie) : jette le décor caché (sans toucher au décor montré).</summary>
        public void DropNext()
        {
            _next?.Destroy(false);
            _next = null;
            _nextMap = null;
            CellStreamView.DropNext();   // ses cases du sol aussi
        }

        /// <summary>
        /// V3.05 (7e partie) : au passage dans la fenêtre de <paramref name="map"/> : si le décor caché est le sien, il est fini (ce qui reste)
        /// et remplace le décor montré (le relief, le tablier du pont et l'Envers suivent) ; le décor suivant (<see cref="Populate"/>) le
        /// garde alors au lieu de le refaire. Faux sinon (le décor caché, d'une autre fenêtre, est jeté).
        /// </summary>
        public bool PromoteNext(AdventureMap map)
        {
            CombatSpace decor = map?.Space;
            if (_next == null || decor == null || _next.Key != SpaceView.KeyOf(decor, map))
            {
                DropNext();
                return false;
            }
            StyleWorld.RestoreRelief(_nextRelief);   // revue Codex de la PR #328 : le relief du décor caché, qui devient celui montré
            _next.Finish();
            var relief = StyleWorld.ReliefState;
            _next.Conceal();
            _space?.Destroy();
            _space = _next;
            _next = null;
            _nextMap = null;   // ses cases du sol préparées sont reprises par le décor suivant (CellStreamView.UseSteps)
            StyleWorld.RestoreRelief(relief);
            _space.Reveal();
            _space.Reassert();
            _space.SliceMs = SpaceView.LoadSliceMs;
            _areaSight = CombatDisplay.SightObstacles(decor);
            return true;
        }

        /// <summary>V2.44.3 : racine du décor de l'espace affiché (neige posée), ou null.</summary>
        public Transform DecorRoot => _space?.Root;

        /// <summary>V2.44.4 : état de la vigne des coteaux (rangs, grappes, objets de vendange).</summary>
        public void Vines(EdS.Data.Seasons.VineState? state, int season) => _space?.Vines(state, season);

        /// <summary>V2.50.1b : la marée du lac, pour l'eau des passages de marée des grottes noyées.</summary>
        public void Tide(bool high) => _space?.Tide(high);

        /// <summary>V2.51b : dans l'Envers, les formes flottantes et les cendres qui montent (densité de 0 à 1,5).</summary>
        public void EnversFrame(Vector3 camera, float seconds, float density) => _space?.EnversFrame(camera, seconds, density);
        private IReadOnlyList<ConvexPolygon> _obstacles;
        private GameObject _defaultGround;
        private readonly Dictionary<string, Vector3> _from = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Vector3> _to = new Dictionary<string, Vector3>();
        private long _shownTick = -1;

        // Sous-lot V2.28b (3) : glissement du personnage à travers un passage de secteur, créatures des autres secteurs ouverts et vue sur
        // le décor de l'aire entière.
        private readonly PassageGlide _glide = new PassageGlide();
        private SectorCrowdView _crowdView;
        private IReadOnlyList<ConvexPolygon> _areaSight;

        /// <summary>Matériau modèle emporté par la construction (nom partagé avec <c>EdsBuildShaders.TemplateName</c>).</summary>
        public const string TemplateName = "EdsCouleur";

        private static Material _template;
        private static bool _templateLoaded;

        public Transform Player => _player != null ? _player.transform : null;

        /// <summary>Sous-lot V1.2 : l'équipement visible du joueur (arme, bouclier, cape).</summary>
        private GearLook _gear;

        /// <summary>Sous-lot V1.2 : montre l'arme, le bouclier et la cape portés par le joueur (rien ne se refait s'ils n'ont pas changé).</summary>
        public void ShowGear(VisibleGear gear) => _gear?.Show(gear);

        /// <summary>V2.56.1 : la pâtisserie tenue dans la main gauche du héros (null : rien).</summary>
        public void ShowHeld(HeldPastry held) => _gear?.ShowHeld(held);

        /// <summary>
        /// Sous-lot 12.8 : couleur d'un combattant choisie par le jeu (le chef d'une zone, par exemple) ; null : couleur ordinaire (ennemi
        /// rouge, allié vert, mannequin brun).
        /// </summary>
        public System.Func<string, Color?> Paint { get; set; }

        /// <summary>Combat positionné affiché (décor du scénario, places du moteur).</summary>
        public bool Spatial => _space != null;

        public ArenaView()
        {
            _root = new GameObject("Arène");
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "Sol";
            ground.transform.SetParent(_root.transform, false);
            ground.transform.localScale = new Vector3(Radius * 2f + 2f, 0.05f, Radius * 2f + 2f);
            ground.transform.position = new Vector3(0f, -0.05f, 0f);
            ground.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.22f, 0.23f, 0.26f));
            _defaultGround = ground;

            if (Object.FindFirstObjectByType<Light>() == null)
            {
                var sun = new GameObject("Soleil");
                sun.transform.SetParent(_root.transform, false);
                Light light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                light.shadows = Application.isMobilePlatform ? LightShadows.None : LightShadows.Soft;   // sous-lot 11.8 : allégé sur téléphone
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            _shieldGuard = MakeMaterial(new Color(0.65f, 0.7f, 0.78f));
            _shieldParry = MakeMaterial(new Color(1f, 0.82f, 0.25f));
            _shieldBroken = MakeMaterial(new Color(0.75f, 0.15f, 0.12f));
            Reactions = new HitReactions(_root.transform);   // V3.27.0
        }

        /// <summary>
        /// Matériau opaque compatible avec le rendu actif (URP si configuré, sinon le rendu intégré). Correctif du sous-lot 11.8 : dans un
        /// jeu construit, il copie le matériau modèle emporté par la construction (<c>Resources/EdsCouleur</c>, voir
        /// <c>EdsBuildShaders</c>), seul moyen d'avoir le shader sur le téléphone ; dans l'éditeur, il le cherche par son nom comme avant.
        /// Sans shader, une erreur claire plutôt qu'un matériau vide.
        /// </summary>
        public static Material MakeMaterial(Color color)
        {
            if (!_templateLoaded)
            {
                _template = Resources.Load<Material>(TemplateName);
                _templateLoaded = true;
            }
            Material material;
            if (_template != null) material = new Material(_template);
            else
            {
                Shader shader = null;
                if (GraphicsSettings.currentRenderPipeline != null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    throw new System.InvalidOperationException("aucun shader de couleur dans le jeu (URP Lit ou Standard) : reconstruire le jeu depuis "
                        + "l'éditeur, rendu URP configuré.");
                material = new Material(shader);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        /// <summary>
        /// Remplace les combattants affichés par ceux d'un nouveau combat. Vallons agrandis : <paramref name="map"/> (carte de l'aventure) donne
        /// les routes et les champs du décor ; un nouveau combat sur le même espace garde le décor (<see cref="SpaceView.Key"/>).
        /// </summary>
        /// <remarks>
        /// Sous-lot V2.28b (3) : <paramref name="carry"/>, le personnage vient de passer dans un autre secteur (ou sa session d'être
        /// renouvelée) : son corps est gardé (même modèle, même pas, sans saut) sous sa nouvelle identité, et son glissement continue
        /// (<see cref="PassageGlide"/>). Le décor est celui de la carte (l'aire entière d'une zone à plusieurs secteurs), gardé au passage.
        /// </remarks>
        /// <param name="warmCenter">V3.05 (6e partie) : voir <see cref="PopulateSteps"/>.</param>
        /// <param name="warmBudgetMs">V3.05 (6e partie) : voir <see cref="PopulateSteps"/>.</param>
        public void Populate(ICombatClient combat, AdventureMap map = null, bool carry = false, Vector2? warmCenter = null, double warmBudgetMs = -1)
        {
            foreach (bool _ in PopulateSteps(combat, map, carry, warmCenter, warmBudgetMs)) { }
        }

        /// <summary>
        /// V3.01 (relevé du jeu construit : la zone d'un seul tenant, 10,7 s d'une image au lancement) : <see cref="Populate"/> par morceaux,
        /// un <c>true</c> entre deux (le sol, puis chaque morceau du décor : <see cref="SpaceView.Step"/>) ; le démarrage du jeu laisse passer
        /// une image entre deux morceaux.
        /// </summary>
        /// <param name="warmCenter">V3.05 (6e partie) : le personnage à l'arrivée d'une porte (cases du sol autour de lui d'abord) ; null : le centre.</param>
        /// <param name="warmBudgetMs">V3.05 (6e partie) : budget des cases du sol au chargement ; négatif : celui de l'ouverture du jeu.</param>
        public IEnumerable<bool> PopulateSteps(ICombatClient combat, AdventureMap map = null, bool carry = false, Vector2? warmCenter = null,
            double warmBudgetMs = -1)
        {
            // Sous-lot V2.28b (3) : relever le corps du personnage avant de défaire les autres (propager, puis remplacer plus bas).
            GameObject keptBody = null;
            StyleBody keptLook = null;
            Renderer keptRenderer = null;
            Color keptColor = default(Color);
            Material keptGlow = null;
            if (carry && _player != null && _playerId != null && _bodies.TryGetValue(_playerId, out GameObject mine) && mine == _player)
            {
                keptBody = mine;
                _bodies.Remove(_playerId);
                _looks.TryGetValue(_playerId, out keptLook);
                _renderers.TryGetValue(_playerId, out keptRenderer);
                _baseColors.TryGetValue(_playerId, out keptColor);
                // Relecture indépendante de la PR #162 : le matériau lumineux du corps gardé l'est aussi (pas détruit, pas perdu).
                if (_glowing.TryGetValue(_playerId, out keptGlow)) _glowing.Remove(_playerId);
            }
            if (!carry)
            {
                _glide.Reset();
                _crowdView?.Clear();
            }
            Reactions.Clear();   // V3.27.0 : avant que les corps partent
            foreach (GameObject body in _bodies.Values) Object.Destroy(body);
            _bodies.Clear();
            _steppedAside.Clear();   // V3.25.7 : corps refaits : plus personne à l'écart d'avant
            foreach (GameObject den in _cubs.Values) if (den != null) Object.Destroy(den);
            _cubs.Clear();
            _cubsPending.Clear();
            _looks.Clear();
            _wild.Clear();
            _aurochs.Clear();
            _aurochsFallen.Clear();
            _voices?.Clear();
            _renderers.Clear();
            foreach (Material material in _glowing.Values)
                if (material != null) Object.Destroy(material);
            _glowing.Clear();
            foreach (Material material in _echoMaterials.Values)
                if (material != null) Object.Destroy(material);
            _echoMaterials.Clear();
            DungeonCreatureLook.Release();   // V3.18 (relecture indépendante) : matières partagées des créatures des donjons
            RareCreatureLook.Release();   // V3.22 (relecture indépendante de la PR #372) : matières partagées des rares nommées et des champions
            _ghosts.Clear();
            _baseColors.Clear();
            if (_player != null && keptBody == null) Object.Destroy(_player);
            if (_targetRing != null) Object.Destroy(_targetRing);
            if (_allyRing != null) Object.Destroy(_allyRing);
            FrameProbe.Lap("zone : corps d'avant retirés");   // V2.90 : relevé des chargements de zone
            // Sous-lot V2.28b (3) : le décor est celui de l'espace de la carte (l'aire entière d'une zone à plusieurs secteurs : tous les
            // secteurs ouverts, gardé d'un passage à l'autre) ; sans carte, celui du combat.
            CombatSpace decor = combat.Space != null && map != null && map.Space != null ? map.Space : combat.Space;
            bool cellsAside = false;   // V3.05 (8e partie) : le décor quitté gardé de côté : ses cases du sol aussi
            if (_space != null && decor != null && _space.Key == SpaceView.KeyOf(decor, map)) _space.Reset();
            else
            {
                // V3.05 (8e partie) (portes sans écran) : le décor du dehors qu'on quitte est gardé de côté (un seul) ; celui de l'arrivée,
                // gardé de côté avec la même clé, est repris tel quel au lieu d'être refait.
                string key = decor != null ? SpaceView.KeyOf(decor, map) : null;
                SpaceView kept = _aside != null && key != null && _aside.Key == key ? _aside : null;
                if (kept != null) _aside = null;
                // Le décor caché de l'arrivée (porte ou fenêtre voisine, construit en approchant), sinon jeté (il ne vaut plus).
                SpaceView hidden = kept == null && _next != null && key != null && _next.Key == key ? _next : null;
                var hiddenRelief = _nextRelief;
                if (hidden != null)
                {
                    _next = null;
                    _nextMap = null;   // ses cases du sol préparées sont reprises plus bas (CellStreamView.UseSteps)
                }
                else DropNext();
                // Relecture indépendante de la PR #329 : le relief de la zone d'arrivée, déjà posé, survit à la destruction du décor quitté
                // (Destroy le remet à plat) : le décor repris ne le repose pas (le constructeur d'un décor neuf, si).
                var arrivalRelief = StyleWorld.ReliefState;
                if (_space != null)
                {
                    if (KeepAside && _space.Stashable)
                    {
                        DropAsideDecor();
                        _aside = _space;
                        _aside.Stash();
                        cellsAside = true;   // ses cases du sol aussi (CellStreamView.UseSteps)
                    }
                    else _space.Destroy();
                }
                _space = null;
                if (kept != null)
                {
                    _space = kept;
                    StyleWorld.RestoreRelief(arrivalRelief);
                    _space.Unstash();
                    _space.Reset();
                    _areaSight = CombatDisplay.SightObstacles(decor);
                    FrameProbe.Lap("zone : décor gardé repris");
                }
                else if (hidden != null)
                {
                    // Ce qui reste de sa construction se fait ici, sur son relief, puis il est montré.
                    _space = hidden;
                    _space.SliceMs = SpaceView.LoadSliceMs;
                    StyleWorld.RestoreRelief(hiddenRelief);
                    FrameProbe.Lap("zone : décor caché repris");
                    while (_space.Step())
                    {
                        _space.Conceal();
                        yield return !_space.Waiting;
                    }
                    _space.Conceal();
                    _space.Reveal();
                    _space.Reassert();
                    _space.Reset();
                    _areaSight = CombatDisplay.SightObstacles(decor);
                    FrameProbe.Lap("zone : décor caché fini");
                }
                else
                {
                    _space = decor != null ? new SpaceView(decor, _root.transform, map) : null;
                    _areaSight = decor != null ? CombatDisplay.SightObstacles(decor) : null;
                    if (_space != null)
                    {
                        yield return true;   // V3.01 : le sol posé
                        while (_space.Step()) yield return !_space.Waiting;   // V3.05 (2e partie) : false : attendre l'image suivante
                    }
                }
            }
            // Sous-lot V2.27 : terrain de la région chargé par cases autour de la caméra (gardé d'une session à l'autre de la même zone :
            // ressortir d'une maison ne le refait pas) ; caché dans une pièce, une arène ou une zone sans région.
            foreach (bool step in CellStreamView.UseSteps(_space != null ? map : null, _space != null ? _space.Covered : default(Rect),
                         _space != null ? _space.RegionForestRadius : -1, warmCenter, warmBudgetMs, _space?.Key, cellsAside))
                yield return step;   // V3.02 (6/n) : par morceaux
            FrameProbe.Lap("zone : cases du sol");   // V2.90 : relevé des chargements de zone
            _obstacles = CombatDisplay.SightObstacles(combat.Space);   // sous-lot 11.9 : la vue (obstacles bas exclus)
            _walls = CombatDisplay.Obstacles(combat.Space);   // V3.27.0
            _defaultGround.SetActive(_space == null);
            _from.Clear();
            _to.Clear();
            _shownTick = -1;
            _stance.Reset();   // V3.27.1 : une autre session, chacun à sa vraie place
            _conversing = null;

            if (keptBody != null)
            {
                // Sous-lot V2.28b (3) : remplacer : le même corps sous l'identité du moment (arme, bouclier et cape compris).
                _player = keptBody;
                _player.name = combat.PlayerId;
                _bodies[combat.PlayerId] = keptBody;
                if (keptLook != null) _looks[combat.PlayerId] = keptLook;
                if (keptRenderer != null) _renderers[combat.PlayerId] = keptRenderer;
                _baseColors[combat.PlayerId] = keptColor;
                if (keptGlow != null) _glowing[combat.PlayerId] = keptGlow;
                _playerId = combat.PlayerId;
            }
            else
            {
            // V3.23.18 (essai du 18 décembre 2026 : bouclier dédoublé) : le corps d'avant du héros, s'il n'était plus dans les corps défaits
            // plus haut (remplissage interrompu par un autre, corps relevé qui n'était plus le sien), est défait aussi, avec ce qu'il porte :
            // jamais deux corps du héros l'un dans l'autre, ni deux boucliers.
            _gear?.Clear();
            if (_player != null) Object.Destroy(_player);
            _player = Body(combat.PlayerId, PrimitiveType.Capsule, new Color(0.25f, 0.45f, 0.95f), Vector3.zero);
            _playerId = combat.PlayerId;
            Fit(_player, combat.Player().View);
            Look(combat.PlayerId, _player, true);
            _gear = new GearLook(_player.transform, _looks.ContainsKey(combat.PlayerId));   // sous-lot V1.2 : arme, bouclier et cape visibles
            _shield = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _shield.name = "Bouclier";
            Object.Destroy(_shield.GetComponent<Collider>());
            _shield.transform.SetParent(_player.transform, false);
            _shield.transform.localPosition = new Vector3(0f, 0.1f, 0.55f);
            _shield.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _shield.transform.localScale = new Vector3(0.9f, 0.04f, 1.1f);
            _shieldRenderer = _shield.GetComponent<Renderer>();
            _shield.SetActive(false);
            }

            List<OtherState> all = combat.Others().ToList();
            // V3.16 (défaut 9 de l'essai joué du 10 décembre 2026, soir : 5,7 à 8,4 s de créatures sous l'écran du voyage rapide) : dans un
            // combat positionné, seuls les corps proches du personnage se font sous l'écran (BodyBuild.AtLoad), les plus proches d'abord ; les
            // autres viennent ensuite, quelques-uns par image (Discover).
            List<OtherState> others = all;
            if (_space != null && combat.Player().View.Position is EdS.Domain.Space.GroundVector at)
            {
                var spots = new List<(double X, double Z)?>(all.Count);
                foreach (OtherState o in all)
                    spots.Add(o.View.IsPresent && o.View.Position is EdS.Domain.Space.GroundVector q ? (q.X.Raw / 10000.0, q.Z.Raw / 10000.0) : ((double, double)?)null);
                int[] now = BodyBuild.AtLoad(spots, at.X.Raw / 10000.0, at.Z.Raw / 10000.0, out int[] later);
                others = new List<OtherState>(now.Length);
                foreach (int k in now) others.Add(all[k]);
                if (later.Length > 0) Debug.Log("Corps faits après l'écran : " + later.Length + " sur " + all.Count + " (V3.16)");
            }
            var bodiesSlice = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < others.Count; i++)
            {
                // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,1 à 0,5 s d'une image) : les créatures par morceaux d'au plus LoadSliceMs ms.
                if (bodiesSlice.Elapsed.TotalMilliseconds >= SpaceView.LoadSliceMs)
                {
                    FrameProbe.Lap("zone : corps et créatures (morceau)");
                    yield return true;
                    bodiesSlice.Restart();
                }
                OtherState other = others[i];
                // Ennemis en arc de cercle devant le joueur, alliés à ses côtés.
                float spread = others.Count == 1 ? 0f : Mathf.Lerp(-40f, 40f, i / (float)(others.Count - 1));
                Vector3 position = other.IsEnemy
                    ? Quaternion.Euler(0f, spread, 0f) * new Vector3(0f, 0f, 6f)
                    : new Vector3(2.5f * (i % 2 == 0 ? -1f : 1f), 0f, -1.5f);
                double bodyStart = bodiesSlice.Elapsed.TotalMilliseconds;
                GameObject body = Body(other, position);
                body.transform.LookAt(new Vector3(0f, body.transform.position.y, 0f));
                // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,8 à 1,3 s d'une image au village, après les morceaux de créatures) : chaque
                // animation se prépare ici, comptée dans son morceau, et pas toutes ensemble à la fin de l'image.
                foreach (Animator animator in body.GetComponentsInChildren<Animator>()) animator.Update(0f);
                // V3.09 (essai joué du 8 décembre 2026, soir, défaut 3 : un morceau de 0,2 à 0,28 s à la reprise) : un corps lent est nommé
                // par Body (détail : corps, taille, aspect) ; ici, ce qui suit (orientation, animations préparées), s'il est lent.
                double afterMs = bodiesSlice.Elapsed.TotalMilliseconds - bodyStart - _lastBodyMs;
                if (afterMs >= SlowBodyMs) Debug.Log("Corps lent (animations) : " + other.Id + " · " + afterMs.ToString("0") + " ms");
            }
            if (_space != null) Place(combat, true);
            FrameProbe.Lap("zone : corps et créatures");   // V2.90 : relevé des chargements de zone

            _targetRing = GroundRing.Make("Cible", _root.transform, 0.85f, RingKind.Target) ?? Ring("Cible", 0.85f, new Color(1f, 0.85f, 0.42f), new Color(1f, 0.6f, 0.75f));   // V3.28.1 : un anneau fin
            _allyRing = GroundRing.Make("Allié visé", _root.transform, 0.75f, RingKind.Ally) ?? Ring("Allié visé", 0.75f, new Color(0.56f, 0.96f, 0.91f), new Color(0.75f, 1f, 0.95f));
            _allyRing.SetActive(false);
        }

        /// <summary>
        /// Anneau au sol sous la cible ou l'allié visé. Essai réaliste 6 (« Fragments du Seuil ») : un cercle de lumière (shader des
        /// annonces : bord lumineux et ondes qui s'éloignent, aux couleurs de l'aube) ; sans ce shader, le disque plat d'avant.
        /// </summary>
        private static readonly Dictionary<string, (Mesh Mesh, Material Material)> RingLooks = new Dictionary<string, (Mesh Mesh, Material Material)>();

        private GameObject Ring(string name, float radius, Color color, Color edge)
        {
            Material template = Annonces.Template;
            if (template == null)
            {
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = name;
                Object.Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(_root.transform, false);
                disc.transform.localScale = new Vector3(2f * radius, 0.01f, 2f * radius);
                disc.GetComponent<Renderer>().sharedMaterial = MakeMaterial(color);
                return disc;
            }
            var ring = new GameObject(name);
            ring.transform.SetParent(_root.transform, false);
            // Forme et matériau faits une fois par anneau (le combat suivant les reprend).
            if (!RingLooks.TryGetValue(name, out (Mesh Mesh, Material Material) look))
            {
                look.Mesh = new Mesh();
                Annonces.Fill(look.Mesh, TelegraphShapes.Circle(0, 0, radius), false);
                look.Material = new Material(template);
                look.Material.SetColor("_Color", color);
                look.Material.SetColor("_Hot", edge);
                look.Material.SetFloat("_Progress", 0f);
                look.Material.SetFloat("_Opacity", 0.9f);
                RingLooks[name] = look;
            }
            ring.AddComponent<MeshFilter>().sharedMesh = look.Mesh;
            MeshRenderer renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = look.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ring;
        }

        /// <summary>Corps d'un autre combattant (forme et couleur selon son genre et son camp), à sa taille.</summary>
        private GameObject Body(OtherState other, Vector3 position)
        {
            PrimitiveType shape = other.View.Kind == CombatantKind.Dummy ? PrimitiveType.Cylinder : PrimitiveType.Capsule;
            Color color = Paint?.Invoke(other.Id) ?? (!other.IsEnemy ? new Color(0.3f, 0.8f, 0.4f)
                : other.View.Kind == CombatantKind.Dummy ? new Color(0.6f, 0.45f, 0.3f)
                : new Color(0.85f, 0.2f, 0.2f));
            var watch = System.Diagnostics.Stopwatch.StartNew();   // V3.09 : relevé d'un corps lent (défaut 3 de l'essai du soir)
            GameObject body = Body(other.Id, shape, color, position);
            double made = watch.Elapsed.TotalMilliseconds;
            Fit(body, other.View);
            double fitted = watch.Elapsed.TotalMilliseconds;
            Look(other.Id, body, false);
            double total = watch.Elapsed.TotalMilliseconds;
            _lastBodyMs = total;
            if (total >= SlowBodyMs)
                Debug.Log("Corps lent (détail) : " + other.Id + " · corps " + made.ToString("0") + " · taille " + (fitted - made).ToString("0") + " · aspect "
                    + (total - fitted).ToString("0") + " ms (habit " + _lastDressMs.ToString("0") + ", écho " + _lastEchoMs.ToString("0") + ")");
            return body;
        }

        private double _lastDressMs, _lastEchoMs, _lastBodyMs;

        /// <summary>
        /// Essai de style : habille le corps s'il a un modèle (le chevalier, les loups, les sangliers ; depuis l'essai réaliste, l'archer, le
        /// rôdeur et le Gardien s'ils ont leur personnage Mixamo, à la hauteur réglée dans le catalogue).
        /// </summary>
        private void Look(string id, GameObject body, bool player)
        {
            // V3.23 : le Grand Solitaire (ses trois formes) : son modèle s'il est fourni (Resources/GrandSolitaire/Aurochs, par exemple le
            // « Bull » de Quaternius, CC0), sinon l'aurochs en formes simples (Wildlife.Parts) ; jamais un corps humain.
            if (!player && Wildlife.KindOf(id) == WildlifeKind.Aurochs)
            {
                GameObject model = AurochsModel.Dress(body);
                if (model == null) _wild[id] = new WildlifeLook(body, WildlifeKind.Aurochs);
                else _aurochs[id] = model;
                return;
            }
            StyleSlot slot = StyleRules.ForCombatant(id, player);
            // Sous-lot V1.9.8 : Croc-Gris est un loup bien plus grand que les autres (StyleRules.BeastHeight).
            var dressWatch = System.Diagnostics.Stopwatch.StartNew();
            StyleBody look = StyleLook.Dress(body, slot, id, slot == StyleSlot.Hero || slot == StyleSlot.Character ? 1.8f : (float)StyleRules.BeastHeight(id));
            _lastDressMs = dressWatch.Elapsed.TotalMilliseconds;
            if (look != null) _looks[id] = look;
            if (look != null && !player && StyleRules.Cubs(id) > 0 && !_cubs.ContainsKey(id)) _cubsPending.Add(id);
            // Sous-lot V2.4 : un cerf ou un lièvre sans modèle prend sa forme simple (corps, pattes, bois ou oreilles). Revue Codex
            // de la PR #115 : avant l'habit d'écho, pour qu'un gibier sorti du Seuil soit fantôme tout entier (pas seulement sa capsule cachée).
            if (!player && look == null && Wildlife.KindOf(id) is WildlifeKind kind && kind != WildlifeKind.None) _wild[id] = new WildlifeLook(body, kind);
            // V3.18 : un feu follet ou un éclat vivant sans modèle : une boule de lumière à la place de la capsule.
            if (!player && look == null) DungeonCreatureLook.Orb(body, id);
            // Sous-lot V2.1 : les échos de la nuit, pâles ; V2.9.1 : tous les échos (EchoLooks.Of), fantômes si le shader des échos est là.
            // Décision de Damien du 7 novembre 2026 : est un écho ce qui revient après sa mort ou ce qui sort du Seuil.
            EchoKind echo = player ? EchoKind.None
                : EchoLooks.Of(id, _fromSeuil != null && _fromSeuil.Contains(id), _slainBefore != null && _slainBefore(id),
                    _afterDeath != null && _afterDeath(id));
            if (echo != EchoKind.None && !_ghosts.Dress(id, body, echo, look != null ? look.Height : 1.6f)) Echo(body);
            _lastEchoMs = dressWatch.Elapsed.TotalMilliseconds - _lastDressMs;
        }

        /// <summary>
        /// Sous-lot V2.9.2 (décision de Damien du 8 novembre 2026 : « une ourse avec ses oursons, à ne pas déranger ») : deux oursons du
        /// modèle de l'ours, petits, posés à 3 m de leur mère à son arrivée ; décor seulement (jamais des combattants : on ne les tue pas) ; ils
        /// jouent leur attente, s'assoient ou se couchent, chacun à son moment. Une seule fois par ourse et par combat affiché.
        /// </summary>
        private void Cubs(string id, Vector3 mother)
        {
            int count = StyleRules.Cubs(id);
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (count <= 0 || _cubs.ContainsKey(id) || catalog == null || catalog.Bear == null) return;
            var den = new GameObject("Oursons de " + id);
            den.transform.SetParent(_root.transform, false);
            _cubs[id] = den;
            for (int i = 0; i < count; i++)
            {
                GameObject cub = StyleLook.Fit(catalog.Bear, 0.75f + 0.08f * i, 0f, null, false, out float bottom, out GameObject _, true);
                float k = cub.transform.localScale.y;
                cub.name = "Ourson " + (i + 1);
                cub.transform.SetParent(den.transform, false);
                (double cx, double cz) = StyleRules.CubSpot(mother.x, mother.z, i);
                var at = new Vector3((float)cx, 0f, (float)cz);
                cub.transform.position = new Vector3(at.x, StyleWorld.StandHeight(at.x, at.z) - bottom * k, at.z);
                cub.transform.rotation = Quaternion.Euler(0f, 40f + 150f * i, 0f);
                Animation animation = cub.GetComponentInChildren<Animation>();
                if (animation == null) continue;
                string pose = null;
                foreach (AnimationState state in animation)
                {
                    int bar = state.name.LastIndexOf('|');
                    string tail = StyleRules.Key(bar >= 0 ? state.name.Substring(bar + 1) : state.name);
                    state.wrapMode = WrapMode.Loop;
                    if (tail == (i == 0 ? "sit" : "idle2") || (pose == null && tail == "idle")) pose = state.name;
                }
                if (pose == null) continue;
                animation.Play(pose);
                AnimationState playing = animation[pose];
                if (playing != null) playing.time = playing.length * (0.3f + 0.4f * i);
            }
        }

        /// <summary>
        /// Sous-lot V2.1 : matériaux pâlis des échos, un par matériau d'origine, partagés par tous les échos (relecture de la PR #99 : pas une
        /// copie par écho qui revient) ; détruits au prochain Populate.
        /// </summary>
        private readonly Dictionary<Material, Material> _echoMaterials = new Dictionary<Material, Material>();

        /// <summary>
        /// Sous-lot V2.1 (MONDE.md : « une bête qu'on tue et qui revient, mon grand-père appelait ça un écho ») : un écho est un loup pâle,
        /// bleuté et faiblement lumineux, qu'on reconnaît de loin la nuit. Sans asset : les couleurs de son modèle (ou de sa forme simple).
        /// </summary>
        private void Echo(GameObject body)
        {
            var pale = new Color(0.72f, 0.86f, 1f);
            foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;   // les matériaux d'origine, jamais copiés ici
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null) continue;
                    if (_echoMaterials.TryGetValue(source, out Material shared) && shared != null)
                    {
                        materials[i] = shared;
                        continue;
                    }
                    var m = new Material(source);
                    _echoMaterials[source] = m;
                    materials[i] = m;
                    string color = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
                    if (color != null)
                    {
                        Color c = m.GetColor(color);
                        Color tinted = Color.Lerp(c, pale, 0.65f);
                        tinted.a = c.a;
                        m.SetColor(color, tinted);
                    }
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", new Color(0.18f, 0.32f, 0.55f));
                    }
                }
                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// Sous-lot V2.9.1 : avant <see cref="Sync"/>, la nuit (les échos y brillent plus) et les cicatrices du Seuil (null : aucune ; un écho
        /// sur une cicatrice est plus solide et plus vif, selon son palier).
        /// </summary>
        public void Echoes(bool night, IReadOnlyList<ScarView> scars, ICollection<string> fromSeuil = null, System.Func<string, bool> slainBefore = null,
            System.Func<string, bool> afterDeath = null)
        {
            _afterDeath = afterDeath;
            _nightTarget = night ? 1f : 0f;
            _scarList = scars;
            _fromSeuil = fromSeuil;
            _slainBefore = slainBefore;
        }

        // Décision de Damien du 7 novembre 2026 (PR #115) : les créatures sorties du Seuil (faille, échos rôdeurs) et les chefs déjà tués.
        private ICollection<string> _fromSeuil;
        private System.Func<string, bool> _slainBefore;
        private System.Func<string, bool> _afterDeath;   // revue Codex de la PR #115 : vie revenue après une vraie mort

        /// <summary>Sous-lot V2.9.1 : le combattant est-il un écho fantôme (il meurt en braises, sans la poussière d'une bête) ?</summary>
        public bool IsGhost(string id) => _ghosts.Has(id);

        private void SyncGhosts(ICombatClient combat)
        {
            _night = Mathf.MoveTowards(_night, _nightTarget, Time.deltaTime * 0.25f);   // quatre secondes de fondu
            _ghosts.BeginFrame();
            foreach (OtherState other in combat.Others())
            {
                if (!_ghosts.Has(other.Id) || !_bodies.TryGetValue(other.Id, out GameObject body) || body == null) continue;
                CombatantView v = other.View;
                // Relecture de la PR #115 : pas encore arrivé ou parti : il rejouera sa formation à son retour.
                if (!v.IsPresent || v.HasLeft)
                {
                    _ghosts.Absent(other.Id);
                    continue;
                }
                double health = v.MaxHealth is long max && max > 0 && v.Health is long h ? (double)h / max : 1.0;
                Vector3 at = body.transform.position;
                int stage = EchoLooks.ScarStageAt(_scarList, at.x, at.z);
                _ghosts.Update(other.Id, body, v.IsDead, health, stage, _night, Effects, Time.deltaTime);
            }
            _ghosts.EndFrame();
        }

        /// <summary>
        /// Sous-lot V1.9.8 : fait briller la forme simple d'un combattant (l'Écho de la Rupture, silhouette de lumière) ; sans effet sur un
        /// combattant habillé d'un modèle ou absent.
        /// </summary>
        public void Glow(string id, Color emission)
        {
            if (!_renderers.TryGetValue(id, out Renderer renderer) || renderer == null) return;
            if (_ghosts.Has(id)) return;   // relecture de la PR #115 : l'écho fantôme brille par son contour (matériau partagé gardé)
            // Relecture de la PR #96 : l'instance du matériau est gardée, et détruite au prochain Populate.
            if (!_glowing.TryGetValue(id, out Material material) || material == null)
            {
                material = renderer.material;
                _glowing[id] = material;
            }
            if (!material.HasProperty("_EmissionColor")) return;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        /// <summary>Essai de style : le joueur lance une compétence (son modèle joue l'attaque).</summary>
        public void Strike()
        {
            if (_playerId != null && _looks.TryGetValue(_playerId, out StyleBody look)) look.Strike();
        }

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : « coups variés ») : le joueur lance la compétence
        /// <paramref name="skillId"/> ; son modèle joue le geste de cette compétence.
        /// </summary>
        public void Strike(string skillId, bool ultimate)
        {
            if (_playerId != null && _looks.TryGetValue(_playerId, out StyleBody look)) look.Strike(skillId, ultimate);
        }

        /// <summary>Essai réaliste 7 : le combattant <paramref name="id"/> reçoit un coup, gardé ou non (son modèle réagit s'il le peut).</summary>
        public void Hurt(string id, bool guarded)
        {
            if (id != null && _looks.TryGetValue(id, out StyleBody look)) look.Hurt(guarded);
        }

        /// <summary>V3.27.0 : ce que les corps font des coups (pause, penché, recul, éclair, chute).</summary>
        public HitReactions Reactions { get; private set; }

        /// <summary>Tout le décor qui arrête la marche (rivière et murets compris) : un corps reculé n'y entre pas.</summary>
        private IReadOnlyList<ConvexPolygon> _walls;

        /// <summary>Le modèle montré du combattant <paramref name="id"/>, celui qui peut bouger dans son corps ; null : une forme simple, qui reste droite.</summary>
        private Transform Model(string id, out StyleBody look, out WildlifeLook wild)
        {
            look = null;
            wild = null;
            if (id == null || !_bodies.TryGetValue(id, out GameObject body) || !body.activeSelf) return null;
            if (_looks.TryGetValue(id, out look)) return look.Look;
            if (_wild.TryGetValue(id, out wild)) return wild.Root;
            return _aurochs.TryGetValue(id, out GameObject bull) && bull != null ? bull.transform : null;
        }

        /// <summary>V3.27.0 : l'animation de ce combattant se fige <paramref name="seconds"/> secondes (rien d'autre ne s'arrête).</summary>
        public void Hold(string id, double seconds)
        {
            Transform model = Model(id, out StyleBody look, out WildlifeLook wild);
            if (model != null) Reactions.Pause(id, look, wild, model, Height(id), seconds);
        }

        /// <summary>
        /// V3.27.0 : le combattant encaisse un coup dirigé vers <paramref name="push"/> : penché, puis reculé d'au plus <paramref name="metres"/>,
        /// moins s'il a un mur dans le dos ; il revient à sa place, que le moteur seul décide.
        /// </summary>
        public void Fling(string id, Vector3 push, double degrees, double metres)
        {
            Transform model = Model(id, out StyleBody look, out WildlifeLook wild);
            if (model == null) return;
            Transform body = _bodies[id].transform;
            Vector3 at = body.position;
            Reactions.Fling(id, look, wild, model, Height(id), push, degrees,
                ImpactRules.Room(at.x, at.z, push.x, push.z, metres, 0.5f * body.localScale.x, _walls));
        }

        /// <summary>V3.27.0 : le coup de grâce : il tombe du côté où le coup le pousse. Un écho se défait en braises : rien ne tombe.</summary>
        public void Slay(string id, Vector3 push)
        {
            Transform model = Model(id, out StyleBody look, out WildlifeLook wild);
            if (model != null && !_ghosts.Has(id)) Reactions.Fall(id, look, wild, model, Height(id), push);
        }

        /// <summary>V3.27.0 : la matière frappée s'éclaire un instant ; un écho brille par son contour.</summary>
        public void Flare(string id, MatterLook matter, float level)
        {
            if (_ghosts.Has(id)) _ghosts.Flash(id, level);
            else if (Model(id, out StyleBody look, out WildlifeLook wild) is Transform model) Reactions.Light(id, look, wild, model, Height(id), matter, level);
        }

        /// <summary>V3.27.0 : garde et pointe de l'arme du héros, dans le monde ; faux sans main reconnue.</summary>
        public bool Blade(out Vector3 grip, out Vector3 tip)
        {
            grip = tip = default;
            return _gear != null && _gear.Blade(out grip, out tip);
        }

        /// <summary>Essai réaliste 7 : pieds d'un combattant affiché (sur le tablier du pont s'il y est), ou null.</summary>
        /// <summary>Revue Codex de la PR #102 : hauteur du centre d'un corps au-dessus de ses pieds (m) ; partagée avec le compagnon.</summary>
        public const float FeetOffset = 1f;

        public Vector3? Feet(string id) => id != null && _bodies.TryGetValue(id, out GameObject body) && body.activeSelf ? body.transform.position - Vector3.up * FeetOffset : (Vector3?)null;

        /// <summary>Essai réaliste 7 : hauteur affichée d'un combattant (son modèle, sinon la capsule de 2 m).</summary>
        public float Height(string id) => id != null && _looks.TryGetValue(id, out StyleBody look) ? look.Height : 2f;

        /// <summary>Essai réaliste 7 : attaques déjà jouées par les modèles des adversaires (auteur, attaque, tick d'impact ou du tour).</summary>
        private readonly HashSet<(string, string, long)> _struck = new HashSet<(string, string, long)>();

        // Relecture de l'essai 7 : listes réutilisées d'une image à l'autre (rien d'alloué à chaque image pour les attaques).
        private readonly HashSet<(string, string, long)> _live = new HashSet<(string, string, long)>();
        private readonly List<(string Actor, string Attack)> _started = new List<(string Actor, string Attack)>();
        private readonly Dictionary<string, CombatantView> _views = new Dictionary<string, CombatantView>();

        /// <summary>Avance du geste d'un adversaire sur l'impact de son attaque (secondes).</summary>
        private const double WindUp = 0.45;

        /// <summary>
        /// Essai réaliste 7 : jusqu'ici, les adversaires ne jouaient jamais leur attaque. Chaque attaque annoncée au sol fait jouer le
        /// geste de son auteur un peu avant l'impact (<see cref="WindUp"/>), une seule fois. Relecture de l'essai 7 : les attaques
        /// immédiates (morsure du loup, flèche, éclat, griffe), qui ne sont jamais annoncées, font jouer le leur un peu avant le tour de
        /// l'assaillant si sa cible est à portée (<see cref="GameFeel.Imminent"/>). Le Gardien rugit pour son onde, bondit pour sa ruée
        /// (<see cref="StyleRules.AttackAnimation"/>). Rend les attaques qui viennent de commencer (auteur, attaque), pour leurs cris et
        /// leurs effets ; la liste rendue est réutilisée à l'appel suivant.
        /// </summary>
        public IReadOnlyList<(string Actor, string Attack)> PlayAttacks(ICombatClient combat)
        {
            _started.Clear();
            _live.Clear();
            double now = combat.Tick + combat.TickProgress;
            double lead = WindUp / combat.TickSeconds;
            foreach (AnnouncedAttack attack in combat.Announced())
            {
                if (attack.Actor == combat.PlayerId) continue;
                var key = (attack.Actor, attack.Attack, attack.ImpactTick);
                _live.Add(key);
                double toImpact = attack.ImpactTick - now;
                if (toImpact > lead || toImpact < -0.25 / combat.TickSeconds || !_struck.Add(key)) continue;
                if (_looks.TryGetValue(attack.Actor, out StyleBody look)) look.Attack(attack.Attack);
                _started.Add((attack.Actor, attack.Attack));
            }
            _views.Clear();
            CombatantView me = combat.Player().View;
            _views[me.Id] = me;
            IReadOnlyList<OtherState> others = combat.Others();
            foreach (OtherState other in others) _views[other.View.Id] = other.View;
            foreach (OtherState other in others)
            {
                CombatantView view = other.View;
                if (!other.IsEnemy || !(view.NextAttackTick is long tick)) continue;
                CombatantView target = view.CurrentTarget != null && _views.TryGetValue(view.CurrentTarget, out CombatantView t) ? t : null;
                if (!(GameFeel.Imminent(view, target, now, lead) is AssailantAttack attack)) continue;
                var key = (view.Id, attack.Id, tick);
                _live.Add(key);
                if (!_struck.Add(key)) continue;
                if (_looks.TryGetValue(view.Id, out StyleBody look)) look.Attack(attack.Id);
                _started.Add((view.Id, attack.Id));
            }
            // Les attaques finies sont oubliées (la liste ne grandit pas pendant l'aventure) ; un tour encore à venir reste retenu.
            _struck.RemoveWhere(k => !_live.Contains(k) && k.Item3 < now - 1);
            return _started;
        }

        /// <summary>
        /// V3.27.1 : un morceau de ce qui se posait après l'écran (corps restants, Bourg, plantes, habitants) ; vrai tant qu'il en reste. Les corps se
        /// placent, et se montrent, à la première image vue.
        /// </summary>
        public bool Settle(ICombatClient combat, Vector3 camera)
        {
            if (_space == null || _player == null) return false;
            Discover(combat, true);   // pas d'attente entre deux corps lointains : rien n'est encore à l'écran
            return _space.Settle(camera, _player.transform.position) | _missing.Count > 0;
        }

        /// <summary>V3.27.1 : instant du dernier corps lointain fait pendant le jeu (<see cref="BodyBuild.LaterDue"/>).</summary>
        private float _laterAt = float.NegativeInfinity;

        /// <summary>
        /// Sous-lot 12.8 : une zone du monde fait entrer des combattants en cours de route (réapparitions, formes du chef) : chacun reçoit
        /// son corps à sa première apparition dans le moteur, placé ensuite par <see cref="Place"/>.
        /// </summary>
        private void Discover(ICombatClient combat, bool hidden = false)
        {
            // V3.16 (défaut 9 de l'essai joué du 10 décembre 2026, soir) : les corps qui manquent (arrivés en route, ou laissés pour après
            // l'écran de chargement) se font les plus proches d'abord, dans le budget de l'image (au moins un par image : une réapparition
            // reste immédiate).
            _missing.Clear();
            _missingSpots.Clear();
            foreach (OtherState other in combat.Others())
                if (!_bodies.ContainsKey(other.Id))
                {
                    _missing.Add(other);
                    _missingSpots.Add(other.View.Position is EdS.Domain.Space.GroundVector q ? (q.X.Raw / 10000.0, q.Z.Raw / 10000.0) : ((double, double)?)null);
                }
            if (_missing.Count == 0) return;
            Vector3 me = _player != null ? _player.transform.position : Vector3.zero;
            int[] order = BodyBuild.AtLoad(_missingSpots, me.x, me.z, out int[] later, 0);
            _discoverWatch.Reset();
            _discoverWatch.Start();
            int built = 0;
            foreach (int[] part in new[] { order, later })
                foreach (int k in part)
                {
                    // V3.27.1 : un corps habillé dépasse à lui seul le budget ; les lointains viennent l'un après l'autre, pas un par image.
                    if (!hidden && ReferenceEquals(part, later))
                    {
                        if (!BodyBuild.LaterDue(Time.unscaledTime - _laterAt)) return;
                        _laterAt = Time.unscaledTime;
                    }
                    if (!BodyBuild.Continue(built, _discoverWatch.Elapsed.TotalMilliseconds)) return;
                    GameObject body = Body(_missing[k], Vector3.zero);
                    foreach (Animator animator in body.GetComponentsInChildren<Animator>()) animator.Update(0f);
                    body.SetActive(false);
                    built++;
                }
        }

        private readonly List<OtherState> _missing = new List<OtherState>();
        private readonly List<(double X, double Z)?> _missingSpots = new List<(double X, double Z)?>();
        private readonly System.Diagnostics.Stopwatch _discoverWatch = new System.Diagnostics.Stopwatch();

        private GameObject Body(string id, PrimitiveType shape, Color color, Vector3 position)
        {
            GameObject body = GameObject.CreatePrimitive(shape);
            body.name = id;
            body.transform.SetParent(_root.transform, false);
            body.transform.position = position + Vector3.up;
            Renderer renderer = body.GetComponent<Renderer>();
            renderer.material = MakeMaterial(color);
            _bodies[id] = body;
            _renderers[id] = renderer;
            _baseColors[id] = color;
            return body;
        }

        /// <summary>Position d'affichage d'un combattant (au-dessus de sa tête), ou null s'il n'est pas affiché.</summary>
        public Vector3? Head(string id) => _bodies.TryGetValue(id, out GameObject body) && body.activeSelf ? body.transform.position + Vector3.up * 1.3f : (Vector3?)null;

        /// <summary>
        /// Revue Codex de la PR #34 : le corps du combattant est-il affiché (présent et, pour un ennemi d'un combat positionné, en vue entre
        /// les places glissées) ? La fiche de la cible suit le corps.
        /// </summary>
        public bool Shown(string id) => Head(id) != null;

        /// <summary>Position au sol d'un combattant affiché, ou null.</summary>
        public Vector3? Ground(string id)
        {
            if (!_bodies.TryGetValue(id, out GameObject body) || !body.activeSelf) return null;
            Vector3 p = body.transform.position;
            return new Vector3(p.x, StyleWorld.StandHeight(p.x, p.z), p.z);   // V2.24 : le sol affiché
        }

        /// <summary>Sous-lot 11.6 : taille de l'emprise du moteur (capsule de 1 m de diamètre à l'échelle 1).</summary>
        private static void Fit(GameObject body, CombatantView view)
        {
            if (view.Radius is EdS.Domain.Numerics.Fixed r)
            {
                float d = r.Raw / 5000f;   // diamètre en mètres
                body.transform.localScale = new Vector3(d, 1f, d);
            }
        }

        private static Vector3 World(GroundVector p) => new Vector3(p.X.Raw / 10000f, 0f, p.Z.Raw / 10000f);

        private static float Yaw(GroundVector facing) => Mathf.Atan2(facing.X.Raw, facing.Z.Raw) * Mathf.Rad2Deg;

        /// <summary>
        /// Sous-lot 11.6 : places du moteur. Au changement de tick, la place affichée part de celle du tick précédent vers la nouvelle ;
        /// entre deux ticks, elle glisse selon <see cref="ICombatClient.TickProgress"/>. Un absent, ou un ennemi hors de vue du joueur,
        /// n'est pas affiché ; revue Codex de la PR #34 : la vue se juge entre les places affichées (glissées), pas entre celles du
        /// moteur, pour qu'un ennemi qui contourne une paroi n'apparaisse qu'une fois réellement sorti de derrière elle. Sous-lot 11.7 : en
        /// réseau, le joueur est montré à sa place prédite (<see cref="ICombatClient.PredictedPosition"/>), qui sert aussi d'œil pour la vue.
        /// </summary>
        private void Place(ICombatClient combat, bool snap)
        {
            CombatantView me = combat.Player().View;
            var views = new List<CombatantView> { me };
            // Revue Codex de la PR #32 (20e tour) : le joueur absent (avant son arrivée, après son départ) reste caché.
            var present = new Dictionary<string, bool> { [combat.PlayerId] = me.IsPresent };
            var enemies = new HashSet<string>();
            _companions.Clear();
            foreach (OtherState other in combat.Others())
            {
                views.Add(other.View);
                present[other.Id] = other.View.IsPresent;
                if (other.View.CompanionOwner == combat.PlayerId) _companions.Add(other.Id);   // V3.27.1
                if (other.IsEnemy) enemies.Add(other.Id);
            }
            bool newTick = combat.Tick != _shownTick;
            _shownTick = combat.Tick;
            float t = snap ? 1f : (float)combat.TickProgress;
            (double X, double Z)? predicted = combat.PredictedPosition();
            var shown = new Dictionary<string, Vector3>();
            foreach (CombatantView v in views)
            {
                if (!_bodies.TryGetValue(v.Id, out GameObject body)) continue;
                if (v.Id == combat.PlayerId && !predicted.HasValue)
                {
                    // Sous-lot V2.28b (3) : le personnage glisse d'un tick à l'autre et d'un moteur à l'autre ; pendant le tick de son arrivée
                    // dans un autre secteur (pas encore présent), il est montré à sa place d'arrivée, sans trou ni saut (PassageGlide).
                    bool glides = _glide.Follow(combat.PlayerId, combat.Tick, v);
                    present[v.Id] = glides;
                    if (!glides)
                    {
                        body.SetActive(false);
                        continue;
                    }
                    shown[v.Id] = new Vector3((float)_glide.Track.X(t), 0f, (float)_glide.Track.Z(t));
                }
                // Revue Codex de la PR #34 : un combattant sans place (renfort pas encore arrivé) est caché, barre comprise (Head le suit).
                else if (v.Position is not GroundVector p)
                {
                    body.SetActive(false);
                    continue;
                }
                else
                {
                Vector3 target = World(p);
                if (snap || !_to.ContainsKey(v.Id))
                {
                    _from[v.Id] = target;
                    _to[v.Id] = target;
                }
                else if (newTick)
                {
                    _from[v.Id] = _to[v.Id];
                    _to[v.Id] = target;
                }
                shown[v.Id] = Vector3.Lerp(_from[v.Id], _to[v.Id], t);
                }
                // Essai réaliste 5 : sur le pont cintré, le corps monte avec le tablier (affichage seulement).
                Vector3 place = shown[v.Id] + Vector3.up * (1f + StyleWorld.StandHeight(shown[v.Id].x, shown[v.Id].z));
                // Sous-lot 11.7 : en réseau, le joueur est montré à sa place prédite, rejointe en douceur (un écart corrigé glisse).
                if (v.Id == combat.PlayerId && predicted.HasValue)
                {
                    Vector3 aim = new Vector3((float)predicted.Value.X, 1f + StyleWorld.StandHeight((float)predicted.Value.X, (float)predicted.Value.Z),
                        (float)predicted.Value.Z);
                    place = snap ? aim : Vector3.Lerp(body.transform.position, aim, 1f - Mathf.Exp(-18f * Time.deltaTime));
                    shown[v.Id] = place - Vector3.up;
                }
                body.transform.position = place;
                // Revue Codex de la PR #117 (tour 3) : les oursons, une fois la vraie place de leur mère connue (et elle là).
                if (_cubsPending.Count > 0 && _cubsPending.Contains(v.Id) && present.TryGetValue(v.Id, out bool mother) && mother)
                {
                    _cubsPending.Remove(v.Id);
                    Cubs(v.Id, shown[v.Id]);
                }
                if (v.Facing is GroundVector f)
                {
                    // Sous-lot V2.15 : le corps tourne à vitesse angulaire bornée (selon son allure, une bête plus lentement), lissé, quelle que
                    // soit la cadence d'images : plus de demi-tour instantané. Le joueur tourne une fois et demie plus vite (réponse aux commandes).
                    float aim = Yaw(f);
                    if (snap) body.transform.rotation = Quaternion.Euler(0f, aim, 0f);
                    else
                    {
                        bool styled = _looks.TryGetValue(v.Id, out StyleBody gait);
                        bool quadruped = (styled && gait.IsBeast) || _wild.ContainsKey(v.Id);
                        double rate = Locomotion.MaxTurnRate(styled ? gait.Speed : 1f, quadruped) * (v.Id == combat.PlayerId ? 1.5 : 1.0);
                        float yaw = (float)Locomotion.TurnStep(body.transform.eulerAngles.y, aim, rate, 0.06, Time.deltaTime);
                        body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                }
            }
            bool meShown = shown.TryGetValue(combat.PlayerId, out Vector3 eye);
            foreach (CombatantView v in views)
            {
                if (!_bodies.TryGetValue(v.Id, out GameObject body) || !shown.TryGetValue(v.Id, out Vector3 at)) continue;
                bool visible = present.TryGetValue(v.Id, out bool here) && here;
                // V3.23.5 (essai en jeu du 14 décembre 2026 : « on ne voyait pas le corps du boss ») : le Grand Solitaire (3,4 m au garrot)
                // dépasse les murets et les haies : son corps reste montré hors de la ligne de vue (le ciblage, lui, la demande toujours).
                if (visible && meShown && enemies.Contains(v.Id) && !StyleRules.AlwaysShown(v.Id))
                    visible = CombatDisplay.InSightAt(Raw(eye.x), Raw(eye.z), Raw(at.x), Raw(at.z), _obstacles);
                body.SetActive(visible);
                // Les oursons ne sont là qu'avec leur mère (l'ourse n'est là que le jour).
                if (_cubs.TryGetValue(v.Id, out GameObject den) && den != null) den.SetActive(here);
            }
        }

        /// <summary>
        /// Sous-lot V2.28b (3), au passage, avant <see cref="Populate"/> (relever) : chaque créature de la session quittée (secteur
        /// <paramref name="sector"/>) reprend dans <paramref name="crowd"/> de la place où elle était montrée au dernier tick, sans saut.
        /// </summary>
        public void HandOver(WorldSession world, SectorCrowd crowd, string sector)
        {
            if (world == null || crowd == null || sector == null) return;
            foreach (KeyValuePair<string, Vector3> to in _to)
                if (to.Key != _playerId) crowd.Seed(world, sector, to.Key, to.Value.x, to.Value.z);
        }

        /// <summary>
        /// Sous-lot V2.28b (3), au passage, après <see cref="Populate"/> (remplacer) : chaque créature de la session d'arrivée, montrée
        /// jusque-là parmi celles des autres secteurs, glisse depuis la place où elle était montrée au dernier tick.
        /// </summary>
        public void Carry(ICombatClient combat, SectorCrowd crowd, string sector)
        {
            if (crowd == null || sector == null || _space == null) return;
            bool any = false;
            foreach (string id in _bodies.Keys)
            {
                if (id == _playerId || !_to.ContainsKey(id) || !crowd.TryLast(sector, id, out double x, out double z)) continue;
                _to[id] = new Vector3((float)x, 0f, (float)z);
                _from[id] = _to[id];
                any = true;
            }
            if (!any) return;
            _shownTick = -1;   // la prochaine image fait glisser de ces places vers celles du moteur
            Place(combat, false);
        }

        /// <summary>
        /// Sous-lot V2.28b (3) : créatures des autres secteurs ouverts, relues une fois par tick du monde et montrées à chaque image, après
        /// <see cref="Sync"/> (la place montrée du personnage sert d'œil).
        /// </summary>
        public void SyncCrowd(WorldSession world, SectorCrowd crowd, ICombatClient combat, float deltaTime)
        {
            if (_space == null || world == null || crowd == null) return;
            if (_crowdView == null) _crowdView = new SectorCrowdView(_root.transform);
            crowd.Refresh(world);
            Vector3? eye = _player != null && _player.activeSelf ? _player.transform.position : (Vector3?)null;
            _crowdView.Sync(crowd, combat.TickProgress, eye, _areaSight, Paint, deltaTime);
        }

        /// <summary>Sous-lot V2.28b (3) : ennemis des autres secteurs ouverts montrés, pour la carte.</summary>
        public void CrowdEnemies(SectorCrowd crowd, List<MapEnemy> into, System.Func<string, bool> boss)
        {
            if (_crowdView != null && crowd != null) _crowdView.Enemies(crowd, into, boss);
        }

        /// <summary>Corps des créatures des autres secteurs montrés à la dernière image (vérification).</summary>
        public int CrowdShown => _crowdView != null ? _crowdView.Visible : 0;

        /// <summary>Mètres affichés en dix-millièmes de mètre (unité des places du moteur).</summary>
        private static long Raw(float metres) => (long)System.Math.Round(metres * 10000.0);

        /// <summary>Sous-lot 11.6 : attaques annoncées au sol et coupe du décor qui cache le joueur (combat positionné seulement).</summary>
        /// <summary>Sous-lot V2.1 : le décor de la nuit (lanternes, fenêtres, feux follets, hiboux, villageois rentrés).</summary>
        public void Night(Vector3 camera, bool worldNight, float deltaTime) => _space?.Night(camera, worldNight, deltaTime);

        /// <summary>V2.25.2 : la barrière du moulin suit le passage ouvert par la quête.</summary>
        public void Gates(EdS.Runtime.AdventureSession adventure, float deltaTime) => _space?.Gates(adventure, deltaTime);

        /// <summary>V2.43.3 : le décor des chantiers suit l'état des lieux reconstruits.</summary>
        public void Rebuilds(EdS.Runtime.AdventureSession adventure, float deltaTime) => _space?.Rebuilds(adventure, deltaTime);

        /// <summary>V2.53.3 : les meubles posés de la maison du joueur, et l'aperçu du meuble que l'on pose.</summary>
        public void Home(EdS.Runtime.AdventureSession adventure, HomeGhost? ghost, float deltaTime) => _space?.Home(adventure, ghost, deltaTime);

        /// <summary>Sous-lot V2.9 (2e vague) : les bêtes de la ferme et des champs, et leurs cris (<see cref="SpaceView.Life"/>).</summary>
        public void Life(Vector3 player, int minute, float deltaTime) => _space?.Life(player, minute, deltaTime);

        /// <summary>Sous-lot V2.9 (2e vague) : le bruit d'un pas à cette place (herbe sans décor).</summary>
        public StyleSound StepSound(Vector3 at, bool forest) => _space != null ? _space.StepSound(at.x, at.z, forest) : StyleSound.StepGrass;

        /// <summary>Sous-lot V2.2 : le décor du temps (flaques, villageois qui s'abritent).</summary>
        public void Weather(WeatherLook look) => _space?.Weather(look);

        /// <summary>Sous-lot V2.3 : la minute du monde, pour les allers-retours des villageois du décor.</summary>
        public void Village(int minute, bool redNight = false) => _space?.Village(minute, redNight);

        /// <summary>V2.58 : la journée des habitants (minute avec sa fraction, saison, fête, jour de marché, allure en m par minute du monde).</summary>
        public void Residents(double minute, WardrobeSeason season, bool festive, bool marketDay, double metersPerMinute, bool redNight = false,
            WeddingScene wedding = null) => _space?.Residents(minute, season, festive, marketDay, metersPerMinute, redNight, wedding);

        /// <summary>V3.30.1 : l'aventure dont parlent les habitants ; <paramref name="covered"/> : une fenêtre couvre le jeu.</summary>
        public void Rumors(AdventureSession adventure, bool covered) => _space?.Rumors(adventure, covered);

        /// <summary>V2.58 : saluts et répliques des habitants proches.</summary>
        public void ResidentBubbles(Camera camera, Vector3 player, HudView hud) => _space?.ResidentBubbles(camera, player, hud);

        /// <summary>Sous-lot V2.14 : la foule du grand jour de marché (montrée pendant le marché seulement).</summary>
        public void MarketCrowd(System.Collections.Generic.IReadOnlyList<StyleVillager> spots, bool shown) => _space?.MarketCrowd(spots, shown);

        /// <summary>Revue Codex de la PR #103 : le corps visible d'un PNJ d'une pièce suit son repère (emploi du temps).</summary>
        public bool MoveSpeaker(string id, float x, float z, float deltaTime) => _space != null && _space.MoveSpeaker(id, x, z, deltaTime);

        /// <summary>Sous-lot V2.12.6 : boîtes des bâtiments de l'espace affiché, contre lesquelles la caméra s'arrête (null : aucun espace).</summary>
        public System.Collections.Generic.IReadOnlyList<CameraBox> CameraBlockers => _space?.CameraBlockers;

        /// <summary>V3.28.0 : le vide du dessous affiché, que la caméra ne quitte pas ; null ailleurs.</summary>
        public DungeonRoom CameraRoom => _space?.CameraRoom;

        /// <summary>V2.98 : trajets des passants et des bêtes paisibles de l'espace montré (null sans espace), pour en préparer la grille d'avance.</summary>
        public WalkPaths WalkPaths => _space?.WalkPaths;

        /// <summary>Sous-lot V2.3.1 : montre ou cache le corps visible d'un PNJ de la pièce (il sort par la porte, ou rentre).</summary>
        public bool ShowSpeaker(string id, bool shown) => _space != null && _space.ShowSpeaker(id, shown);

        public void SyncSpace(ICombatClient combat, Vector3 camera, float deltaTime)
        {
            if (_space == null || _player == null) return;
            // Essai réaliste 6 : une annonce d'attaque imparable est rouge vif et pulsée (attaque suivante de son auteur).
            var unblockable = new HashSet<string>();
            foreach (OtherState other in combat.Others())
                if (other.View.NextAttack is { } next && next.Unblockable) unblockable.Add(other.Id + "/" + next.Id);
            _space.Zones(combat.Announced(), combat.Tick + combat.TickProgress, Ground, (actor, attack) => unblockable.Contains(actor + "/" + attack));
            // V1.10 (revue Codex, 3e tour) : Cut attend le milieu du corps (la position du corps affiché, les pieds plus 1 m), pas les pieds :
            // les points sondés sont alors bien le bas des jambes, le milieu et la tête (0,3 / 1 / 2 m au-dessus des pieds).
            _space.Cut(camera, _player.transform.position, deltaTime);
            _space.Trees(camera);   // V2.25.4 : saison, veines du corrompu, imposteurs tournés vers la caméra
            FrameProbe.Lap("décor : arbres");   // V2.96 (défaut 35) : relevé détaillé
            CellStreamView.Frame(camera);   // V2.27 : au plus 2 ms de construction par image
            CountryView.Frame(camera, _player.transform.position);   // V3.29.2 : la rase campagne
        }

        /// <summary>V2.25.4 : saison du monde (0 printemps à 3 hiver) pour le feuillage des arbres de l'atelier.</summary>
        public void Season(int season) => _space?.Season(season);

        /// <summary>
        /// Met l'arène à l'état du combat : garde, parade, cible, allié visé (null : aucun), combattants hors de combat, adversaires
        /// tournés vers le joueur.
        /// </summary>
        /// <summary>V3.25.7 : au village, hors combat (<see cref="PeaceWatch"/>) : le héros et ses compagnons attendent calmement, arme basse.</summary>
        public bool Peaceful { get; set; }

        /// <summary>V3.25.7 : pendant la cérémonie, les compagnons attendent au bout du premier rang (<see cref="WeddingLooks.AsideSpots"/>). Affichage seulement.</summary>
        public bool StepAside { get; set; }

        /// <summary>Où est montré un compagnon qui s'écarte, ou qui revient, et vers où il est tourné (degrés) : <see cref="Place"/> ne le retourne pas.</summary>
        private readonly Dictionary<string, (Vector3 At, float Yaw)> _steppedAside = new Dictionary<string, (Vector3 At, float Yaw)>();

        /// <summary>La paire de places où ils attendent (<see cref="WeddingLooks.AsideFor"/>).</summary>
        private int _asidePair;

        /// <summary>
        /// Un plan vient de couper l'image : les compagnons sont aussitôt à leur place, hors de ce plan ; cérémonie finie, à la leur auprès du héros. Rien ne se voit.
        /// </summary>
        public void SettleAside(ICombatClient combat, int pair)
        {
            if (!StepAside)
            {
                _steppedAside.Clear();
                return;
            }
            _asidePair = pair;
            Aside(combat, true);
        }

        /// <summary>Place montrée des habitants du décor (la caméra de la cérémonie les évite).</summary>
        public void ResidentsAt(List<(double X, double Z)> into) => _space?.ResidentsAt(into);

        /// <summary>Place montrée des compagnons (la caméra de la cérémonie les évite).</summary>
        public void CompanionsAt(ICombatClient combat, List<(double X, double Z)> into)
        {
            foreach (OtherState other in combat.Others())
                if (other.View.CompanionOwner == combat.PlayerId && _bodies.TryGetValue(other.Id, out GameObject body) && body.activeSelf) into.Add((body.transform.position.x, body.transform.position.z));
        }

        private void Aside(ICombatClient combat, bool now = false)
        {
            if (!StepAside && _steppedAside.Count == 0) return;
            int slot = 0;
            foreach (OtherState other in combat.Others())
            {
                if (other.View.CompanionOwner != combat.PlayerId || !_bodies.TryGetValue(other.Id, out GameObject body)) continue;
                Vector3 own = body.transform.position;
                (double X, double Z) spot = WeddingLooks.AsideSpot(_asidePair, slot++);
                float dx = own.x - (float)WeddingLooks.ArchX, dz = own.z - (float)WeddingLooks.ArchZ, reach = (float)WeddingLooks.AsideReach;
                bool aside = StepAside && !other.View.IsDead && dx * dx + dz * dz < reach * reach;
                bool moving = _steppedAside.TryGetValue(other.Id, out (Vector3 At, float Yaw) kept);
                Vector3 at = kept.At;
                float yaw = kept.Yaw;
                if (!moving)
                {
                    if (!aside) continue;
                    at = own;
                    yaw = body.transform.eulerAngles.y;
                }
                Vector3 goal = aside ? new Vector3((float)spot.X, own.y, (float)spot.Z) : own;
                at.y = goal.y = 0f;
                Vector3 next = now ? goal : Vector3.MoveTowards(at, goal, (float)WeddingLooks.AsidePace * (aside ? 1f : 2.2f) * Time.deltaTime);
                if (!aside && (next - goal).sqrMagnitude < 0.01f)
                {
                    _steppedAside.Remove(other.Id);   // revenu à sa vraie place
                    continue;
                }
                Vector3 look = (goal - next).sqrMagnitude > 0.01f ? goal - next : new Vector3((float)WeddingLooks.BrideX, 0f, (float)WeddingLooks.AltarZ) - next;
                look.y = 0f;
                next.y = 1f + StyleWorld.StandHeight(next.x, next.z) + (own.y - 1f - StyleWorld.StandHeight(own.x, own.z));
                body.transform.position = next;
                // Son orientation est tenue ici, d'une image à l'autre : le moteur, lui, le tourne vers le héros à chaque image (il avançait de biais).
                if (look.sqrMagnitude > 0.001f)
                {
                    float aim = Quaternion.LookRotation(look).eulerAngles.y;
                    yaw = now ? aim : Mathf.LerpAngle(yaw, aim, 1f - Mathf.Exp(-8f * Time.deltaTime));
                }
                _steppedAside[other.Id] = (new Vector3(next.x, 0f, next.z), yaw);
                body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (now && _looks.TryGetValue(other.Id, out StyleBody shown)) shown.Placed(next);
            }
        }

        // --- V3.27.1 : la pose d'un dialogue, et les compagnons devant la caméra --------------------------------------------------------

        private readonly DialogueStance _stance = new DialogueStance();
        private float _stanceYaw;

        /// <summary>
        /// V3.27.1 (essai joué du 29 décembre 2026) : à qui le héros parle, ou null : son corps montré se tient à un pas d'elle, tourné vers elle
        /// (<see cref="DialogueStance"/>). <paramref name="room"/> : la place libre autour de lui. Affichage seulement : le moteur garde sa place.
        /// </summary>
        public void Converse((string Id, double X, double Z)? with, System.Func<double, double, string, System.Func<double, double, bool>> room)
        {
            _conversing = with;
            _room = room;
        }

        private (string Id, double X, double Z)? _conversing;
        private System.Func<double, double, string, System.Func<double, double, bool>> _room;
        private string _stanceWith;
        private System.Func<double, double, bool> _stanceFree;

        /// <summary>Après <see cref="Place"/>, qui remet les corps à leur vraie place à chaque image.</summary>
        private void Stance(ICombatClient combat)
        {
            string with = _conversing?.Id;
            if (with == null && !_stance.Shifted)
            {
                _stanceWith = null;
                _stance.Update(null, 0, 0, 0, 0, 0, _stanceFree, 0);
                if (_spokenIndoors != null && _space != null && !_space.TurnSpeaker(_spokenIndoors, null, null, Time.deltaTime)) _spokenIndoors = null;
                return;
            }
            Transform body = _player.transform;
            Vector3 own = body.position;
            float px = own.x, pz = own.z;
            if (with != null)
            {
                px = (float)_conversing.Value.X;
                pz = (float)_conversing.Value.Z;
                if (with != _stanceWith)
                {
                    _stanceFree = _room?.Invoke(own.x, own.z, with) ?? ((x, z) => true);
                    _stanceYaw = body.eulerAngles.y;
                }
            }
            _stanceWith = with;
            _stance.Update(with, own.x, own.z, body.eulerAngles.y, px, pz, _stanceFree, Time.deltaTime);
            var shown = new Vector3(own.x + (float)_stance.X, 0f, own.z + (float)_stance.Z);
            shown.y = own.y - StyleWorld.StandHeight(own.x, own.z) + StyleWorld.StandHeight(shown.x, shown.z);
            body.position = shown;
            if (with == null) return;   // il revient à sa place : son orientation est de nouveau celle du moteur, rejointe en douceur (Place)
            Vector2 toward = new Vector2(px - shown.x, pz - shown.z);
            if (toward.sqrMagnitude > 0.0025f)
            {
                _stanceYaw = (float)Locomotion.TurnStep(_stanceYaw, StyleRules.FaceYaw(0, 0, toward.x, toward.y), Locomotion.MaxTurnRate(0, false), 0.08, Time.deltaTime);
                body.rotation = Quaternion.Euler(0f, _stanceYaw, 0f);
                // La personne se tourne aussi : le corps d'un compagnon ici, celui d'une pièce dans le décor ; dehors, son repère s'en charge (WorldMarkers.Face).
                for (int i = 0; i < _companions.Count; i++)
                    if (_bodies.TryGetValue(_companions[i], out GameObject friend) && (new Vector2(friend.transform.position.x - px, friend.transform.position.z - pz)).sqrMagnitude < 0.09f)
                        friend.transform.rotation = Quaternion.Euler(0f, (float)Locomotion.TurnStep(friend.transform.eulerAngles.y, StyleRules.FaceYaw(0, 0, -toward.x, -toward.y),
                            2.0 * Locomotion.MaxTurnRate(0, false), 0.04, Time.deltaTime), 0f);
                if (_space != null && _space.TurnSpeaker(with, shown.x, shown.z, Time.deltaTime)) _spokenIndoors = with;
            }
        }

        private string _spokenIndoors;

        /// <summary>Identifiants des compagnons du héros à cette image (relevés par <see cref="Place"/>).</summary>
        private readonly List<string> _companions = new List<string>();

        private sealed class Veiled
        {
            public readonly NearCameraHide Hide = new NearCameraHide();
            public float Left;
        }

        private readonly Dictionary<string, Veiled> _veiled = new Dictionary<string, Veiled>();

        /// <summary>
        /// V3.27.1 : un compagnon entre la caméra (<paramref name="eye"/>) et le héros ne se dessine plus, son ombre reste (<see cref="CameraRules.HidesHero(double,
        /// double, double, double, double, double, double, double, double, double, double)"/>) ; null : tous se dessinent (photo, plan d'une cérémonie). À appeler
        /// une fois la caméra posée.
        /// </summary>
        public void VeilCompanions(Vector3? eye, float deltaTime)
        {
            if (_player == null) return;
            Vector3 hero = _player.transform.position;
            for (int i = 0; i < _companions.Count; i++)
            {
                if (!_bodies.TryGetValue(_companions[i], out GameObject body) || body == null) continue;
                if (!_veiled.TryGetValue(_companions[i], out Veiled veil)) _veiled[_companions[i]] = veil = new Veiled();
                Vector3 at = body.transform.position;
                // Relecture indépendante de la PR #446 : jamais celui à qui le héros parle.
                bool speaks = _conversing is (string _, double sx, double sz) && (at.x - sx) * (at.x - sx) + (at.z - sz) * (at.z - sz) < 0.09;
                bool hides = !speaks && eye is Vector3 e && CameraRules.HidesHero(e.x, e.y, e.z, hero.x, hero.y + 0.5f, hero.z, at.x, at.z, CameraRules.PasserRadius,
                    at.y - FeetOffset + Height(_companions[i]), CameraRules.CompanionKeptNear);
                veil.Left = eye == null || speaks ? 0f : CameraRules.CompanionHold(hides, veil.Left, deltaTime);
                veil.Hide.Update(body.transform, veil.Left <= 0f, Time.time);
            }
        }

        public void Sync(ICombatClient combat, PlayerState player, string allyId)
        {
            Reactions.Begin(Time.deltaTime);   // V3.27.0 : les poses des coups de l'image d'avant sont retirées avant tout placement
            CombatantView me = player.View;
            bool broken = me.States.Contains("guardBreak");
            // Revue Codex de la PR #32 (20e tour) : le joueur absent (avant son arrivée, après son départ) est caché, bouclier compris.
            // Sous-lot V2.28b (3) : ni caché pendant le tick d'arrivée d'un passage (PassageGlide).
            _player.SetActive(me.IsPresent || (_space != null && _glide.Shown));
            // Essai réaliste 6 (essai de Damien du 27 octobre 2026 : « Le bouclier se modélise comme ça quand je l'active c'est à corriger ») :
            // le disque ne sert plus qu'au corps sans modèle ; le chevalier garde son vrai bouclier, joue sa garde (clip « Block » s'il est
            // là) et l'interface affiche « Garde levée », « Parade » ou « Garde brisée ».
            bool styled = _looks.ContainsKey(combat.PlayerId);
            _shield.SetActive(!styled && me.IsPresent && (me.Guarding || me.ParryOpen || broken));
            _shieldRenderer.sharedMaterial = me.ParryOpen ? _shieldParry : broken ? _shieldBroken : _shieldGuard;
            if (_space != null)
            {
                Discover(combat);
                Place(combat, false);
                Aside(combat);   // V3.25.7
                Stance(combat);   // V3.27.1
            }

            foreach (OtherState other in combat.Others())
            {
                if (!_bodies.TryGetValue(other.Id, out GameObject body)) continue;
                if (_space != null)
                {
                    // Place gère déjà la visibilité en combat positionné (présent et en vue).
                    Tint(other.Id, other.View.IsDead, other.View.States.Contains("stun"));
                    continue;   // orientation donnée par le moteur
                }
                // Revue Codex de la PR #32 (16e tour) : un absent (attendu, refusé, parti) est caché ; il apparaît à son arrivée.
                body.SetActive(other.View.IsPresent);
                if (!other.View.IsPresent) continue;
                Vector3 look = _player.transform.position;
                look.y = body.transform.position.y;
                // Revue Codex de la PR #32 (30e tour) : pas vers un joueur caché (absent).
                if (me.IsPresent && other.IsEnemy && other.View.Kind != CombatantKind.Dummy && (look - body.transform.position).sqrMagnitude > 0.01f)
                    body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(look - body.transform.position), 0.15f);
                Tint(other.Id, other.View.IsDead, other.View.States.Contains("stun"));
            }
            Tint(combat.PlayerId, me.IsDead, me.States.Contains("stun"));
            SyncGhosts(combat);   // sous-lot V2.9.1
            // Essai de style : les modèles suivent l'allure affichée de leur corps.
            if (_looks.TryGetValue(combat.PlayerId, out StyleBody mine)) mine.Rest(Peaceful);   // V3.25.7
            if (mine != null) mine.Update(_player.transform.position, me.IsDead, Time.deltaTime, me.Guarding || me.ParryOpen);
            foreach (OtherState other in combat.Others())
            {
                if (_looks.TryGetValue(other.Id, out StyleBody look) && _bodies.TryGetValue(other.Id, out GameObject shown) && shown.activeSelf)
                {
                    if (other.View.CompanionOwner == combat.PlayerId) look.Rest(Peaceful);   // V3.25.7
                    look.Update(shown.transform.position, other.View.IsDead, Time.deltaTime, false, other.View.Wander);   // V2.4.1 : broute, fouille
                    // Sous-lot V2.15 : à moins de 9 m, la tête suit celle du héros (dans la limite du cou) ; sinon le regard erre.
                    Vector3 hero = _player.transform.position + Vector3.up * 0.6f;
                    bool near = me.IsPresent && !other.View.IsDead && (hero - shown.transform.position).sqrMagnitude < 81f;
                    look.Watch(near ? hero : (Vector3?)null);
                }
                // V3.23.12 (essai en jeu du 15 décembre 2026) : la forme vaincue du Grand Solitaire tombe (sa mort, ou couchée sur le flanc) au
                // lieu de rester debout à rejouer sa marche.
                if (other.View.IsDead && _aurochs.TryGetValue(other.Id, out GameObject fallen) && _aurochsFallen.Add(other.Id)) AurochsModel.Fall(fallen);
                // Sous-lot V2.4 : les bêtes paisibles galopent ou bondissent quand elles fuient. V2.4.1 : elles broutent, guettent, se tapissent.
                if (_wild.TryGetValue(other.Id, out WildlifeLook wild) && _bodies.TryGetValue(other.Id, out GameObject animal) && animal.activeSelf)
                    wild.Update(animal.transform.position, other.View.IsDead, Time.deltaTime, other.View.Wander);
                // Sous-lot V2.9 : les bêtes donnent de la voix (modèle ou formes simples).
                if (_voices != null && _bodies.TryGetValue(other.Id, out GameObject heard) && heard.activeSelf)
                    _voices.Hear(other.Id, heard.transform.position, other.View.IsDead, Time.deltaTime);
            }

            if (player.TargetId != null && _bodies.TryGetValue(player.TargetId, out GameObject target) && target.activeSelf)
            {
                _targetRing.SetActive(true);
                Vector3 p = target.transform.position;
                // Au sol, ou sur le tablier du pont (essai réaliste 5) ; essai réaliste 6 : à 8 cm, sous les annonces (16 cm).
                _targetRing.transform.position = new Vector3(p.x, p.y - 0.92f, p.z);
            }
            else _targetRing.SetActive(false);

            if (allyId != null && _bodies.TryGetValue(allyId, out GameObject ally))
            {
                _allyRing.SetActive(true);
                Vector3 p = ally.transform.position;
                _allyRing.transform.position = new Vector3(p.x, p.y - 0.93f, p.z);
            }
            else _allyRing.SetActive(false);
        }

        /// <summary>
        /// Sous-lot V2.9 : après <see cref="Sync"/>, les bêtes vues donnent de la voix (<see cref="BeastVoices"/>) ; rien sans catalogue de style.
        /// <paramref name="listener"/> : la caméra ; <paramref name="minute"/> : minute du jour du monde ; <paramref name="deltaTime"/> : 0 en pause.
        /// </summary>
        public void Voices(Vector3 listener, int minute, bool night, bool mist, float deltaTime)
        {
            if (_voices == null)
            {
                if (StyleCatalog.Loaded == null) return;
                _voices = new BeastVoices(_root.transform);
                return;   // les bêtes seront notées à la prochaine image
            }
            _voices.Update(listener, minute, night, mist, deltaTime);
        }

        private void Tint(string id, bool dead, bool stunned)
        {
            // Essai de style (revue Codex de la PR #55) : un corps habillé assombrit ou fait clignoter son modèle, à partir de ses couleurs.
            // Relecture de la PR #115 : un écho fantôme n'est pas teinté (ses matériaux sont partagés ; « renderer.material » en ferait une
            // copie à chaque corps, jamais détruite, sans effet sur le shader des échos) : sa mort passe par la dissolution.
            if (_ghosts.Has(id)) return;
            if (_looks.TryGetValue(id, out StyleBody look)) look.Tint(dead, stunned);
            if (!_renderers.TryGetValue(id, out Renderer renderer)) return;
            ApplyColor(renderer.material, Shade(_baseColors[id], dead, stunned));
        }

        /// <summary>Teinte d'un combattant : assombri s'il est mort, clignotant jaune s'il est étourdi, sinon sa couleur.</summary>
        internal static Color Shade(Color color, bool dead, bool stunned)
        {
            // V2.87 (défaut 9 de l'essai du 1er décembre 2026) : la transparence d'origine est gardée (le noir et le jaune sont opaques).
            Color shaded = dead ? Color.Lerp(color, Color.black, 0.75f)
                : stunned ? Color.Lerp(color, new Color(1f, 1f, 0.4f), 0.5f + 0.5f * Mathf.Sin(Time.time * 12f))
                : color;
            shaded.a = color.a;
            return shaded;
        }

        /// <summary>V3.09 : durée (ms) au-delà de laquelle la mise en place d'un corps est écrite dans le journal du jeu (relevé des saccades).</summary>
        public const double SlowBodyMs = 40.0;

        internal static void ApplyColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        /// <summary>Déplace le joueur dans l'arène (purement visuel) et l'oriente ; sans effet dans un combat positionné (le moteur le déplace).</summary>
        public void MovePlayer(Vector3 delta, float yaw)
        {
            if (_space != null) return;
            Vector3 p = _player.transform.position + delta;
            Vector3 flat = new Vector3(p.x, 0f, p.z);
            if (flat.magnitude > Radius - 1f) flat = flat.normalized * (Radius - 1f);
            _player.transform.position = new Vector3(flat.x, p.y, flat.z);
            // Sous-lot V2.15 : virage borné et lissé, indépendant de la cadence d'images.
            float turned = (float)Locomotion.TurnStep(_player.transform.eulerAngles.y, yaw, 1.5 * Locomotion.MaxTurnRate(delta.magnitude / Mathf.Max(0.0001f, Time.deltaTime), false),
                0.06, Time.deltaTime);
            _player.transform.rotation = Quaternion.Euler(0f, turned, 0f);
        }
    }
}
